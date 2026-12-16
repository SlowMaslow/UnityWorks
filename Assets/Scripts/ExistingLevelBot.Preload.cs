#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class SurfaceModel
    {
        public Bounds bounds;
        public int group;
        public bool animated;
        public int trigger = -1;
    }
    private sealed class SolidModel { public Bounds bounds; public int group; }
    private sealed class ContactModel
    {
        public Bounds bounds, localBox;
        public Matrix4x4 localToWorld, worldToLocal;
        public bool sphere;
        public bool available;
        public int group;
        public Vector3 Closest(Vector3 point)
        {
            if (!sphere) return localToWorld.MultiplyPoint3x4(localBox.ClosestPoint(worldToLocal.MultiplyPoint3x4(point)));
            var delta = point - bounds.center;
            return delta.magnitude <= bounds.extents.x ? point : bounds.center + delta.normalized * bounds.extents.x;
        }
    }
    private sealed class NodeVariant
    {
        public bool valid, finish;
        public Vector3[] landings;
        public bool[] keys, triggers, supportPresses;
    }
    private sealed class NodeProfile
    {
        public Vector3 point;
        public uint dependencies;
        public int supportTrigger = -1;
        public readonly Dictionary<uint, NodeVariant> variants = new Dictionary<uint, NodeVariant>();
    }
    private sealed class EdgeProfile
    {
        public int from, to;
        public uint dependencies;
        public readonly HashSet<uint> passable = new HashSet<uint>();
    }
    private sealed class GeometryState
    {
        public Bounds[] solids;
        public CollisionRegion[] regions;
        public Dictionary<Vector2Int, List<int>> cells;
        public int[] broad, stamps;
        public Dictionary<Vector2Int, List<SupportRegion>> supports;
        public Dictionary<Vector3, Vector3[]> landings = new Dictionary<Vector3, Vector3[]>();
        public Dictionary<string, bool> edges = new Dictionary<string, bool>();
    }
    private sealed class PreparedLevel
    {
        public NodeProfile[] nodes;
        public EdgeProfile[] edges;
        public int geometryStates;
        public Dictionary<string, bool> buttonTransfers;
        public float[][] keyDistances, triggerDistances;
        public float[] finishDistances;
        public List<PreparedDrop>[] drops;
    }
    private static readonly Dictionary<string, PreparedLevel> preparedLevels = new Dictionary<string, PreparedLevel>();
    private static readonly Queue<string> preparedLevelOrder = new Queue<string>();
    private List<SurfaceModel> preparationSurfaces;
    private SurfaceModel[] preparationButtonSupports;
    private List<SolidModel> preparationSolids;
    private Dictionary<Collider, ContactModel> preparationContacts;
    private PlatformCollisionLogic[][] groupSurfaces;
    private Dictionary<Vector2Int, List<SolidModel>> dependencyCells;
    private readonly Dictionary<uint, GeometryState> preparationGeometry = new Dictionary<uint, GeometryState>();
    private readonly List<NodeProfile> preparedNodes = new List<NodeProfile>();
    private readonly List<EdgeProfile> preparedEdges = new List<EdgeProfile>();
    private List<EdgeProfile>[] preparedOutgoing;
    private int[][] preparedButtonNodes;
    private uint preparationMask;
    private bool preparationMode, loading;
    private BotLoadingView loadingView;
    public Action onPreparationCanceled;
    public int preparedNodeCount, preparedEdgeCount, preparedGeometryStates;
    public float maxCompositionMilliseconds;
    public bool preparationCacheHit;
    private float preparationProgress;
    private void LoadingProgress(float value, string message)
    {
        preparationProgress = value;
        if (loadingView != null) loadingView.SetProgress(value, message);
    }
    private string PreparationKey() => "local-profiles-18/" +
        UnityEditor.AssetDatabase.GetAssetDependencyHash($"Assets/Resources/Levels/Level_{levelNumber:00}.prefab") + "/" +
        UnityEditor.AssetDatabase.GetAssetDependencyHash("Assets/Prefabs/Player.prefab") + "/" +
        player.armLength.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "/" +
        player.shoulderOffsetX.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "/" +
        player.EditorTestPadRadius.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "/" +
        player.breakEnabled + "/" + player.breakFactor.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "/" +
        collectKeys + "/" + allowKeyTouches;

    private static bool GroupEnabled(int group, uint state) => group < 0 || (state & (1u << group)) != 0;
    private static IEnumerable<uint> Variants(uint dependencies)
    {
        uint state = dependencies;
        while (true) { yield return state; if (state == 0) break; state = (state - 1) & dependencies; }
    }
    private static long VariantCount(uint dependencies)
    {
        int bits = 0;
        while (dependencies != 0) { dependencies &= dependencies - 1; bits++; }
        return 1L << bits;
    }
    private int groupStateFrame = -1, groupStateReads, groupStateScans;
    private uint frameGroupState;
    private uint CurrentGroupMask()
    {
        groupStateReads++;
        if (groupStateFrame == Time.frameCount) return frameGroupState;
        groupStateFrame = Time.frameCount; groupStateScans++;
        return frameGroupState = ReadGroupMask();
    }
    private uint ReadGroupMask()
    {
        uint state = 0;
        for (int i = 0; i < groupSurfaces.Length; i++)
            if (groupSurfaces[i].Any(t => t != null && t.enabled)) state |= 1u << i;
        return state;
    }
    private static Bounds FullBounds(Collider collider)
    {
        if (collider is SphereCollider sphere)
        {
            var scale = sphere.transform.lossyScale;
            float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            return new Bounds(sphere.transform.TransformPoint(sphere.center), Vector3.one * radius * 2);
        }
        Bounds local;
        if (collider is BoxCollider box) local = new Bounds(box.center, box.size);
        else if (collider is MeshCollider mesh && mesh.sharedMesh != null) local = mesh.sharedMesh.bounds;
        else if (collider.enabled) return collider.bounds;
        else throw new InvalidOperationException("Неизвестная геометрия выключенного коллайдера: " + collider.name);
        var bounds = new Bounds(collider.transform.TransformPoint(local.min), Vector3.zero);
        for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) for (int z = 0; z < 2; z++)
            bounds.Encapsulate(collider.transform.TransformPoint(new Vector3(x == 0 ? local.min.x : local.max.x,
                y == 0 ? local.min.y : local.max.y, z == 0 ? local.min.z : local.max.z)));
        return bounds;
    }
    private void CapturePreparationGeometry()
    {
        if (groups.Length > 31) throw new InvalidOperationException("Предрасчёт поддерживает до 31 группы платформ.");
        var owners = new Dictionary<Component, int>();
        groupSurfaces = new PlatformCollisionLogic[groups.Length][];
        for (int i = 0; i < groups.Length; i++)
        {
            groupSurfaces[i] = groups[i].GetComponentsInChildren<PlatformCollisionLogic>(true);
            foreach (var component in groups[i].GetComponentsInChildren<Component>(true)) owners[component] = i;
        }
        groupStateFrame = -1;
        CaptureReturningGates();
        Func<Component, int> owner = component => owners.TryGetValue(component, out var index) ? index : -1;
        preparationSurfaces = new List<SurfaceModel>();
        foreach (var surface in levelRoot.GetComponentsInChildren<PlatformCollisionLogic>(true))
        {
            int group = owner(surface);
            if (!surface.gameObject.activeInHierarchy || (group < 0 && !surface.enabled)) continue;
            var collider = surface.BodyCollider != null ? surface.BodyCollider : surface.surfaceColliderOverride != null ?
                surface.surfaceColliderOverride : surface.transform.parent.GetComponent<Collider>();
            if (collider == null || (group < 0 && !collider.enabled)) continue;
            preparationSurfaces.Add(new SurfaceModel { bounds = FullBounds(collider), group = group,
                animated = animatedButtonSurfaces.Contains(surface),
                trigger = animatedButtonSurfaces.Contains(surface) ?
                    Array.FindIndex(triggers, t => ButtonSupportSurfaces(t).Contains(surface)) : -1 });
        }
        preparationButtonSupports = preparationSurfaces.Where(s => s.animated && s.trigger >= 0).ToArray();
        preparationSolids = obstacles.Where(c => c != null && c.gameObject.activeInHierarchy && (c.enabled || owner(c) >= 0))
            .Select(c => new SolidModel { bounds = FullBounds(c), group = owner(c) }).ToList();
        preparationContacts = new Dictionary<Collider, ContactModel>();
        foreach (var collider in keys.Select(k => k.GetComponent<Collider>()).Concat(triggers.Select(t => t.GetComponent<Collider>())).Append(finishCollider).Distinct())
        {
            if (collider == null) continue;
            var bounds = FullBounds(collider);
            if (!(collider is BoxCollider) && !(collider is SphereCollider))
                throw new InvalidOperationException("Контакт цели требует BoxCollider или SphereCollider: " + collider.name);
            var box = collider as BoxCollider;
            preparationContacts[collider] = new ContactModel { bounds = bounds, group = owner(collider), sphere = collider is SphereCollider,
                available = collider.gameObject.activeInHierarchy && (collider.enabled || owner(collider) >= 0),
                localBox = box != null ? new Bounds(box.center, box.size) : default,
                localToWorld = collider.transform.localToWorldMatrix, worldToLocal = collider.transform.worldToLocalMatrix };
        }
        dependencyCells = new Dictionary<Vector2Int, List<SolidModel>>();
        var contributors = preparationSolids.Concat(preparationSurfaces.Select(s => new SolidModel { bounds = s.bounds, group = s.group }))
            .Concat(preparationContacts.Values.Select(c => new SolidModel { bounds = c.bounds, group = c.group }))
            .Where(s => s.group >= 0).GroupBy(s => Tuple.Create(s.group, s.bounds)).Select(g => g.First());
        foreach (var contributor in contributors)
        {
            var min = DependencyCell(contributor.bounds.min); var max = DependencyCell(contributor.bounds.max);
            for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
            {
                var cell = new Vector2Int(x, y);
                if (!dependencyCells.TryGetValue(cell, out var list)) dependencyCells[cell] = list = new List<SolidModel>();
                list.Add(contributor);
            }
        }
    }
    private Bounds ContactBounds(Collider collider) => preparationMode ? preparationContacts[collider].bounds : collider.bounds;
    private bool ContactAvailable(Collider collider) => collider != null && (preparationMode ?
        preparationContacts.TryGetValue(collider, out var model) && model.available && GroupEnabled(model.group, preparationMask) : collider.enabled);
    private Vector3 ContactClosest(Collider collider, Vector3 point) => preparationMode ? preparationContacts[collider].Closest(point) : collider.ClosestPoint(point);

    private GeometryState CaptureNavigationGeometry() => new GeometryState
    {
        solids = solidBounds, regions = collisionRegions, cells = collisionCells,
        broad = broadCollisionRegions.ToArray(), stamps = regionQueryStamps, supports = supportCells,
        landings = cachedLandings, edges = edgeClearance
    };

    private void RestoreNavigationGeometry(GeometryState geometry)
    {
        solidBounds = geometry.solids; collisionRegions = geometry.regions; collisionCells = geometry.cells;
        broadCollisionRegions.Clear(); broadCollisionRegions.AddRange(geometry.broad);
        regionQueryStamps = geometry.stamps; Array.Clear(regionQueryStamps, 0, regionQueryStamps.Length); regionQuery = 0;
        supportCells = geometry.supports; cachedLandings = geometry.landings; edgeClearance = geometry.edges;
    }

    private void UsePreparationGeometry(uint state)
    {
        if (preparationMode && preparationMask == state && collisionRegions != null) return;
        preparationMode = true; preparationMask = state;
        if (!preparationGeometry.TryGetValue(state, out var geometry))
        {
            solidBounds = MergeSolidBounds(preparationSolids.Where(s => GroupEnabled(s.group, state)).Select(s => s.bounds).ToArray());
            BuildCollisionIndex(); BuildSupportIndex();
            geometry = new GeometryState { solids = solidBounds, regions = collisionRegions, cells = collisionCells,
                broad = broadCollisionRegions.ToArray(), stamps = regionQueryStamps, supports = supportCells };
            preparationGeometry.Add(state, geometry);
        }
        solidBounds = geometry.solids; collisionRegions = geometry.regions; collisionCells = geometry.cells;
        broadCollisionRegions.Clear(); broadCollisionRegions.AddRange(geometry.broad);
        regionQueryStamps = geometry.stamps; Array.Clear(regionQueryStamps, 0, regionQueryStamps.Length); regionQuery = 0;
        supportCells = geometry.supports; cachedLandings = geometry.landings; edgeClearance = geometry.edges;
    }
    private uint Dependencies(Vector3 from, Vector3 to)
    {
        var area = new Bounds(from, Vector3.zero); area.Encapsulate(to);
        area.Expand((player.armLength * 2 + player.shoulderOffsetX * 2 + .5f) * 2);
        uint result = 0;
        var min = DependencyCell(area.min); var max = DependencyCell(area.max);
        for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
            if (dependencyCells.TryGetValue(new Vector2Int(x, y), out var list))
                foreach (var solid in list) if ((result & (1u << solid.group)) == 0 && solid.bounds.Intersects(area)) result |= 1u << solid.group;
        return result;
    }
    private static Vector2Int DependencyCell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / 3), Mathf.FloorToInt(p.y / 3));
    private List<Vector3> PotentialHolds()
    {
        var points = new List<Vector3>(); var cells = new Dictionary<Vector2Int, List<Vector3>>();
        foreach (var surface in preparationSurfaces)
        {
            var bounds = surface.bounds; int samples = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / .3f));
            for (int j = 0; j <= samples; j++)
            {
                var point = new Vector3(Mathf.Lerp(bounds.min.x + .03f, bounds.max.x - .03f, j / (float)samples), bounds.max.y + player.EditorTestPadRadius + .04f, 0);
                if (AddDistinctHold(cells, point)) points.Add(point);
            }
        }
        return points;
    }
    private NodeVariant PrepareNode(Vector3 point)
    {
        int supportTrigger = ButtonSupportTrigger(point);
        var landings = new[] { Landing(point, 0), Landing(point, 1) };
        var result = new NodeVariant { valid = HasSupport(point) && (supportTrigger >= 0 ||
                Clear(point) && Clear(landings[0]) && Clear(landings[1])),
            landings = landings, keys = new bool[keys.Length], triggers = new bool[triggers.Length],
            supportPresses = new bool[triggers.Length] };
        if (!result.valid) return result;
        for (int k = 0; collectKeys && k < keys.Length; k++)
        {
            var collider = keys[k].GetComponent<Collider>();
            result.keys[k] = ContactAvailable(collider) && (Touches(collider, landings[0]) || Touches(collider, landings[1]) ||
                (allowKeyTouches && CanReachContactFromAnchor(point, collider)));
        }
        for (int i = 0; i < triggers.Length; i++)
        {
            var collider = triggers[i].GetComponent<Collider>();
            result.triggers[i] = ContactAvailable(collider) && CanReachContactFromAnchor(point, collider, true);
            result.supportPresses[i] = result.triggers[i] && CanPressForButtonSupport(point, triggers[i]);
        }
        result.finish = ContactAvailable(finishCollider) && Touches(finishCollider, landings[0]) && Touches(finishCollider, landings[1]);
        return result;
    }
    private IEnumerator PreloadNavigation(Vector3 spawn)
    {
        loading = true; Time.timeScale = 0;
        var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<BotLoadingView>("Assets/Prefabs/UI/BotLoading.prefab");
        if (asset == null) throw new InvalidOperationException("Не найден префаб BotLoading.");
        if (asset != null)
        {
            loadingView = Instantiate(asset); loadingView.Present(levelNumber);
            loadingView.Canceled += CancelPreparation;
        }
        yield return null;
        var total = System.Diagnostics.Stopwatch.StartNew();
        string cacheKey = PreparationKey();
        if (preparedLevels.TryGetValue(cacheKey, out var prepared))
        {
            preparationCacheHit = true;
            CapturePreparationGeometry();
            preparedNodes.AddRange(prepared.nodes); preparedEdges.AddRange(prepared.edges);
            BuildPreparedIndex();
            optimisticKeyDistances = prepared.keyDistances;
            optimisticTriggerDistances = prepared.triggerDistances;
            optimisticFinishDistances = prepared.finishDistances;
            preparedDrops = prepared.drops;
            if (prepared.buttonTransfers != null)
                foreach (var pair in prepared.buttonTransfers) buttonSupportTransfers[pair.Key] = pair.Value;
            preparedNodeCount = preparedNodes.Count; preparedEdgeCount = preparedEdges.Count; preparedGeometryStates = prepared.geometryStates;
            RefreshBounds(); ApplyPreparedNavigation(); navigationDirty = false;
            var collection = PrepareCollectionOrder();
            while (collection.MoveNext()) yield return collection.Current;
            preparationMilliseconds = (float)total.Elapsed.TotalMilliseconds;
            LoadingProgress(1, "Маршрут готов. Поехали!");
            yield return new WaitForSecondsRealtime(.3f);
            BeginPreparedRun(spawn); yield break;
        }
        coldNavigationBuilds++;
        CapturePreparationGeometry();
        var points = PotentialHolds(); var neighbours = IndexNavigationPoints(points);
        foreach (var point in points) preparedNodes.Add(new NodeProfile { point = point, dependencies = Dependencies(point, point),
            supportTrigger = ButtonSupportTrigger(point) });
        var slice = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < points.Count; i++)
        {
            foreach (int j in NearbyNavigationPoints(points[i], neighbours))
                if (i != j && InReach(points[i], points[j])) preparedEdges.Add(new EdgeProfile { from = i, to = j,
                    dependencies = Dependencies(points[i], points[j]) | preparedNodes[i].dependencies | preparedNodes[j].dependencies });
            if (slice.Elapsed.TotalMilliseconds >= 3)
            {
                LoadingProgress(.01f + .03f * i / points.Count, "Составляем карту уровня");
                yield return null; slice.Restart();
            }
        }
        long work = preparedNodes.Sum(n => VariantCount(n.dependencies)) + preparedEdges.Sum(e => VariantCount(e.dependencies));
        long done = 0;
        slice.Restart();
        foreach (var node in preparedNodes)
        foreach (uint state in Variants(node.dependencies))
        {
            UsePreparationGeometry(state); node.variants[state] = PrepareNode(node.point); done++;
            if (slice.Elapsed.TotalMilliseconds >= 3)
            {
                maxPreparationSliceMilliseconds = Mathf.Max(maxPreparationSliceMilliseconds, (float)slice.Elapsed.TotalMilliseconds);
                LoadingProgress(.04f + .95f * done / work, "Изучаем опоры и цели");
                yield return null; slice.Restart();
            }
        }
        foreach (var edge in preparedEdges)
        foreach (uint state in Variants(edge.dependencies))
        {
            var from = preparedNodes[edge.from]; var to = preparedNodes[edge.to];
            if (to.supportTrigger < 0 && from.variants[state & from.dependencies].valid && to.variants[state & to.dependencies].valid)
            {
                UsePreparationGeometry(state);
                if (TransferClear(from.point, to.point)) edge.passable.Add(state);
            }
            done++;
            if (slice.Elapsed.TotalMilliseconds >= 3)
            {
                maxPreparationSliceMilliseconds = Mathf.Max(maxPreparationSliceMilliseconds, (float)slice.Elapsed.TotalMilliseconds);
                LoadingProgress(.04f + .95f * done / work, "Проверяем перехваты и механизмы");
                yield return null; slice.Restart();
            }
        }
        BuildPreparedIndex();
        var buttonTransfers = PreloadButtonTransfers();
        while (buttonTransfers.MoveNext()) yield return buttonTransfers.Current;
        var dropTransitions = PrepareDropTransitions();
        while (dropTransitions.MoveNext()) yield return dropTransitions.Current;
        var distanceFields = PrepareOptimisticDistances();
        while (distanceFields.MoveNext()) yield return distanceFields.Current;
        preparationMilliseconds = (float)total.Elapsed.TotalMilliseconds;
        preparedNodeCount = preparedNodes.Count; preparedEdgeCount = preparedEdges.Count; preparedGeometryStates = preparationGeometry.Count;
        preparationMode = false;
        preparedLevels[cacheKey] = new PreparedLevel { nodes = preparedNodes.ToArray(), edges = preparedEdges.ToArray(),
            geometryStates = preparedGeometryStates, buttonTransfers = new Dictionary<string, bool>(buttonSupportTransfers),
            keyDistances = optimisticKeyDistances, triggerDistances = optimisticTriggerDistances, finishDistances = optimisticFinishDistances,
            drops = preparedDrops };
        preparedLevelOrder.Enqueue(cacheKey);
        while (preparedLevelOrder.Count > 4) preparedLevels.Remove(preparedLevelOrder.Dequeue());
        cachedLandings = new Dictionary<Vector3, Vector3[]>(); edgeClearance = new Dictionary<string, bool>();
        foreach (var geometry in preparationGeometry.Values) { geometry.landings.Clear(); geometry.edges.Clear(); }
        RefreshBounds(); ApplyPreparedNavigation(); navigationDirty = false;
        var collectionOrder = PrepareCollectionOrder();
        while (collectionOrder.MoveNext()) yield return collectionOrder.Current;
        LoadingProgress(1, "Маршрут готов. Поехали!");
        yield return new WaitForSecondsRealtime(.3f);
        BeginPreparedRun(spawn);
    }
    private void BeginPreparedRun(Vector3 spawn)
    {
        EnsureNavigationIndex();
        BuildPermanentSupportIndex();
        BuildTimedSupportIndex();
        PrepareKeyDescentFloors();
        player.MoveTo(spawn); EndPreparation(); Time.timeScale = 1;
        FrameMetrics.Reset(); started = Time.time; lastProgressAt = started; navigationStarted = true;
        phase = "start"; phaseStarted = Time.time;
    }
    private void ApplyPreparedNavigation()
    {
        liveButtonsAttempted = false; liveButtonNodes = false;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        uint state = CurrentGroupMask();
        var index = Enumerable.Repeat(-1, preparedNodes.Count).ToArray();
        navigationPoints = new List<Vector3>(); var selected = new List<NodeVariant>();
        cachedLandings.Clear(); edgeClearance.Clear();
        for (int i = 0; i < preparedNodes.Count; i++)
        {
            var node = preparedNodes[i]; var variant = node.variants[state & node.dependencies];
            if (!variant.valid) continue;
            index[i] = navigationPoints.Count; navigationPoints.Add(node.point); selected.Add(variant); cachedLandings[node.point] = variant.landings;
        }
        navigationGraph = new List<NavEdge>[navigationPoints.Count];
        for (int i = 0; i < navigationGraph.Length; i++) navigationGraph[i] = new List<NavEdge>();
        foreach (var edge in preparedEdges)
            if (index[edge.from] >= 0 && index[edge.to] >= 0 && edge.passable.Contains(state & edge.dependencies))
                navigationGraph[index[edge.from]].Add(new NavEdge { index = index[edge.to], cost = Vector3.Distance(preparedNodes[edge.from].point, preparedNodes[edge.to].point) + .3f });
        navigationKeys = selected.Select(n => n.keys).ToArray(); navigationTriggers = selected.Select(n => n.triggers).ToArray(); navigationFinish = selected.Select(n => n.finish).ToArray();
        ResetTransferHistory(); warmNavigationRestores++;
        maxCompositionMilliseconds = Mathf.Max(maxCompositionMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
    }
    private void CancelPreparation()
    {
        if (onPreparationCanceled != null) onPreparationCanceled();
        else Finish(false, "Подготовка отменена пользователем.");
    }
    private void EndPreparation()
    {
        if (loadingView != null) { loadingView.Canceled -= CancelPreparation; Destroy(loadingView.gameObject); }
        if (loading) { Time.timeScale = 1; loading = false; }
    }
    private IEnumerator PrepareRunSafely(Vector3 spawn)
    {
        var routine = PreloadNavigation(spawn);
        while (true)
        {
            bool more = false; Exception error = null;
            try { more = routine.MoveNext(); }
            catch (Exception e) { error = e; }
            if (error != null) { Debug.LogException(error); Finish(false, "Ошибка предрасчёта: " + error.Message); yield break; }
            if (!more) yield break;
            yield return routine.Current;
        }
    }
}
#endif
