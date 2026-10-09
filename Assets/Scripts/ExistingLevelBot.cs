#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;

// Supplies input to the real controller. No route is authored into the level.
public sealed partial class ExistingLevelBot : MonoBehaviour
{
    public ClimbController player;
    public GameObject levelRoot;
    public int levelNumber;
    public bool collectKeys = true;
    public bool fastInput;
    public bool alternatingHands = true;
    public int[] keyOrder = Array.Empty<int>();
    public bool allowKeyTouches = true;
    public bool exitPlayModeOnFinish = true;
    public float maxRunSeconds = 240;
    public Report Result { get; private set; }
    public DevFrameMetrics FrameMetrics { get; } = new DevFrameMetrics();
    public string reportPath;
    public string phase, objective;
    public Vector3 target;
    public int successfulGrips, replans;
    public int availableHolds, reachableHolds, goalHolds;
    public float maxPlanningMilliseconds, maxDragPlanningMilliseconds, preparationMilliseconds;
    public float maxPreparationSliceMilliseconds;
    private Artifact[] keys;
    private Collider finishCollider;
    private WinScript win;
    private Collider[] obstacles;
    private Bounds[] solidBounds;
    private List<Vector3> navigationPoints;
    private List<NavEdge>[] navigationGraph;
    private bool[][] navigationKeys;
    private bool[] navigationFinish;
    private readonly Dictionary<Vector3, Vector3[]> cachedLandings = new Dictionary<Vector3, Vector3[]>();
    private struct NavEdge { public int index; public float cost; }
    private float started, phaseStarted, reachedAt = -1;
    private int movingPad = -1, half;
    private int lastMovedPad = -1;
    private Vector3 stance;
    private List<Vector3> dragPath;
    private int dragIndex;
    private bool finished;
    private bool navigationStarted;
    public float ElapsedSeconds => navigationStarted ? Time.time - started : 0;
    public int CollectedKeys => keys != null ? keys.Count(k => k.IsCollected) : 0;
    public int TotalKeys => keys != null ? keys.Length : 0;
    private readonly List<GripRecord> trace = new List<GripRecord>();
    private readonly Dictionary<string, bool> edgeClearance = new Dictionary<string, bool>();
    private Vector3 previousStance;
    private Vector3[] reachablePoints, goalPoints;

    [Serializable] public sealed class GripRecord
    {
        public float seconds;
        public int pad, keys;
        public Vector3 from, requested, actual;
        public string objective;
    }
    [Serializable] public sealed class Report
    {
        public bool passed;
        public bool requireAllKeys;
        public bool fastInput;
        public bool alternatingHands;
        public int[] requestedKeyOrder;
        public KeyPickup[] pickups;
        public string detail, phase, objective;
        public int level, keys, totalKeys, successfulGrips, replans;
        public int repeatTransfersRejected;
        public int availableHolds, reachableHolds, goalHolds;
        public float seconds;
        public float timeStarThreshold;
        public bool timeStarMet;
        public float maxPlanningMilliseconds, maxDragPlanningMilliseconds, preparationMilliseconds;
        public float maxPreparationSliceMilliseconds;
        public DevFrameMetrics.Summary performance;
        public TriggerPress[] triggerPresses;
        public Vector3 body, leftPad, rightPad, target;
        public GripRecord[] trace;
        public Vector3[] reachablePoints, goalPoints;
    }

    private void Start()
    {
        FrameMetrics.Reset();
        if (GameManager.Instance != null || LevelManager.Instance != null)
        { Finish(false, "Тест не изолирован от сохранений игры."); return; }
        keys = levelRoot.GetComponentsInChildren<Artifact>(true);
        InitializeMechanisms();
        if (keyOrder.Length > 0 && (keyOrder.Length != keys.Length || keyOrder.Distinct().Count() != keys.Length || keyOrder.Any(i => i < 0 || i >= keys.Length)))
        { Finish(false, "Неверный порядок ключей."); return; }
        observedKeys = new bool[keys.Length];
        var finish = levelRoot.transform.Find("Flag_finish");
        finishCollider = finish != null ? finish.GetComponentInChildren<Collider>() : null;
        win = player.GetComponent<WinScript>();
        obstacles = levelRoot.GetComponentsInChildren<Collider>(true).Where(c =>
            !c.isTrigger && (c.gameObject.layer == LayerMask.NameToLayer("Platforms") || c.gameObject.layer == LayerMask.NameToLayer("WallCollider"))).ToArray();
        var spawn = levelRoot.transform.Find("SpawnPoint");
        if (spawn == null || finishCollider == null) { Finish(false, "Нет спавна или финиша."); return; }
        player.EditorTestInput = true;
        Time.timeScale = 1;
        player.MoveTo(spawn.position);
        phase = "prepare";
        StartCoroutine(PrepareNavigation(spawn.position));
    }

    private void LateUpdate()
    {
        if (player != null && Camera.main != null)
            Camera.main.transform.position = new Vector3(player.BodyPosition.x, player.BodyPosition.y + 1, -9);
    }

    private void Update()
    {
        FrameMetrics.Sample();
        if (finished) return;
        if (phase == "prepare") return;
        if (collisionDirty) RefreshBounds();
        ObservePickups();
        if (player.EditorTestBroken) { Finish(false, "Бот сорвался. Это не доказательство непроходимости уровня."); return; }
        if (Time.time - started > maxRunSeconds) { Finish(false, $"Лимит времени бота ({maxRunSeconds:F0} с)."); return; }
        if (phase == "start")
        {
            if (player.EditorTestGripped(0) && player.EditorTestGripped(1) && Time.time - started > .3f)
            { RememberGripPose(); phase = "plan"; phaseStarted = Time.time; }
            else if (Time.time - started > 5) Finish(false, "Бот не получил стартовый захват.");
            return;
        }
        if (phase == "finish")
        {
            if (win.WinValue >= 2 && !win.enabled) Finish(true, "Настоящий финишный отсчёт завершён.");
            else if (Time.time - phaseStarted > 5) { phase = "plan"; phaseStarted = Time.time; }
            return;
        }
        if (phase == "plan")
        {
            if (Time.time - phaseStarted < .06f) return;
            if (navigationDirty)
            { phase = "prepare"; StartCoroutine(PrepareNavigation(Vector3.zero, false)); return; }
            if (win.WinValue >= 2 && (!collectKeys || keys.All(k => k.IsCollected)))
            { phase = "finish"; phaseStarted = Time.time; return; }
            if (allowKeyTouches && TryBeginKeyTouch()) return;
            if (TryBeginTriggerTouch()) return;
            var planning = System.Diagnostics.Stopwatch.StartNew();
            bool planned = PlanNextStance();
            maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)planning.Elapsed.TotalMilliseconds);
            if (!planned) { Finish(false, "Поиск бота не нашёл следующую опору к цели."); return; }
            half = 0;
            phase = "next";
        }
        if (phase == "next")
        {
            int direction = stance.x >= (player.padRb[0].position.x + player.padRb[1].position.x) * .5f ? 1 : -1;
            movingPad = alternatingHands && lastMovedPad >= 0 ? 1 - lastMovedPad : half == 0 ? (direction > 0 ? 1 : 0) : (direction > 0 ? 0 : 1);
            target = Landing(stance, movingPad);
            var planning = System.Diagnostics.Stopwatch.StartNew();
            dragPath = TransferPath(movingPad, target);
            if (dragPath == null && alternatingHands)
            {
                int other = 1 - movingPad;
                var otherTarget = Landing(stance, other);
                var otherPath = TransferPath(other, otherTarget);
                if (otherPath != null)
                { movingPad = other; target = otherTarget; dragPath = otherPath; }
            }
            maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)planning.Elapsed.TotalMilliseconds);
            if (dragPath == null)
            {
                RejectStance(stance);
                phase = "plan"; phaseStarted = Time.time;
                return;
            }
            dragIndex = 0;
            if (!player.EditorTestBeginDrag(movingPad, dragPath[0]))
            { Finish(false, "Нет закреплённой второй руки."); return; }
            trace.Add(new GripRecord { seconds = Time.time - started, pad = movingPad, from = player.padRb[movingPad].position,
                requested = target, objective = objective });
            phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
        }
        if (phase == "drag" || phase == "touch" || phase == "trigger")
        {
            var pad = player.padRb[movingPad].position;
            if (fastInput && Clear(pad))
                for (int next = dragPath.Count - 1; next > dragIndex; next--)
                    if (SegmentClear(pad, dragPath[next])) { dragIndex = next; break; }
            if (dragIndex < dragPath.Count - 1 && Vector3.Distance(pad, dragPath[dragIndex]) < .025f && SegmentClear(pad, dragPath[dragIndex + 1])) dragIndex++;
            var cursor = dragPath[dragIndex];
            if (fastInput)
            {
                float anchorExtension = Vector3.Distance(player.EditorTestShoulder(1 - movingPad), player.padRb[1 - movingPad].position) / player.armLength;
                float movingExtension = Vector3.Distance(player.EditorTestShoulder(movingPad), pad) / player.armLength;
                cursor = Vector3.MoveTowards(pad, cursor, anchorExtension > 1.02f ? .09f : .24f);
                if (anchorExtension > 1.06f && movingExtension > 1.06f)
                    cursor = Vector3.MoveTowards(pad, player.EditorTestShoulder(movingPad), .045f);
            }
            player.EditorTestTarget = cursor;
            if (phase == "trigger")
            {
                UpdateTriggerTouch();
                return;
            }
            if (phase == "touch")
            {
                if (keys[touchKey].IsCollected)
                {
                    if (!ContinueAfterKeyTouch()) { Finish(false, "Ключ взят, но бот не нашёл следующую опору."); return; }
                }
                else if (Time.time - phaseStarted > 6) Finish(false, "Бот не смог коснуться ключа.");
                return;
            }
            if (Vector3.Distance(pad, target) < .028f)
            {
                if (reachedAt < 0) reachedAt = Time.time;
                if (Time.time - reachedAt > .08f)
                {
                    if (!player.EditorTestRelease(movingPad)) { Finish(false, "Пэд дошёл до цели, но захват не состоялся."); return; }
                    successfulGrips++;
                    lastMovedPad = movingPad;
                    RememberGripPose();
                    var record = trace[trace.Count - 1];
                    record.actual = player.padRb[movingPad].position;
                    record.keys = keys.Count(k => k.IsCollected);
                    half++;
                    phase = win.WinValue >= 2 && (!collectKeys || keys.All(k => k.IsCollected)) ? "finish" : alternatingHands ? "plan" : half < 2 ? "next" : "plan";
                    phaseStarted = Time.time;
                }
            }
            else reachedAt = -1;
            if (phase == "drag" && Time.time - phaseStarted > 5)
                Finish(false, "Пэд упёрся или не дотянулся: необходим другой перехват.");
        }
    }

    private bool Clear(Vector3 p)
    {
        foreach (int i in broadCollisionRegions) if (RegionContains(collisionRegions[i], p)) return false;
        if (collisionCells.TryGetValue(CollisionCell(p), out var list))
            foreach (int i in list) if (RegionContains(collisionRegions[i], p)) return false;
        return true;
    }

    private void RefreshBounds()
    {
        solidBounds = MergeSolidBounds(obstacles.Where(c => c != null && c.enabled && c.gameObject.activeInHierarchy).Select(c => c.bounds).ToArray());
        BuildCollisionIndex(); collisionDirty = false;
    }

    private IEnumerator PrepareNavigation(Vector3 spawn, bool initial = true)
    {
        yield return null;
        var total = System.Diagnostics.Stopwatch.StartNew();
        var slice = System.Diagnostics.Stopwatch.StartNew();
        RefreshBounds();
        navigationDirty = false;
        cachedLandings.Clear(); edgeClearance.Clear(); ResetTransferHistory();
        {
            navigationPoints = Holds();
            navigationGraph = new List<NavEdge>[navigationPoints.Count];
            navigationKeys = new bool[navigationPoints.Count][];
            navigationFinish = new bool[navigationPoints.Count];
            for (int i = 0; i < navigationPoints.Count; i++)
            {
                var landings = new[] { Landing(navigationPoints[i], 0), Landing(navigationPoints[i], 1) };
                cachedLandings[navigationPoints[i]] = landings;
                navigationKeys[i] = new bool[keys.Length];
                CacheTriggerReach(i, navigationPoints[i]);
                for (int k = 0; collectKeys && k < keys.Length; k++)
                {
                    var collider = keys[k].GetComponent<Collider>();
                    navigationKeys[i][k] = collider != null && (Touches(collider, landings[0]) || Touches(collider, landings[1]) ||
                        (allowKeyTouches && CanReachKeyFromAnchor(navigationPoints[i], collider)));
                }
                navigationFinish[i] = Touches(finishCollider, landings[0]) && Touches(finishCollider, landings[1]);
                navigationGraph[i] = new List<NavEdge>();
                for (int j = 0; j < navigationPoints.Count; j++)
                {
                    if (i != j && InReach(navigationPoints[i], navigationPoints[j]) && TransferClear(navigationPoints[i], navigationPoints[j]))
                        navigationGraph[i].Add(new NavEdge { index = j, cost = Vector3.Distance(navigationPoints[i], navigationPoints[j]) + .3f });
                    if (slice.Elapsed.TotalMilliseconds >= 3)
                    { maxPreparationSliceMilliseconds = Mathf.Max(maxPreparationSliceMilliseconds, (float)slice.Elapsed.TotalMilliseconds); yield return null; slice.Restart(); }
                }
            }
        }
        maxPreparationSliceMilliseconds = Mathf.Max(maxPreparationSliceMilliseconds, (float)slice.Elapsed.TotalMilliseconds);
        preparationMilliseconds += (float)total.Elapsed.TotalMilliseconds;
        if (initial) { player.MoveTo(spawn); started = Time.time; navigationStarted = true; }
        phaseStarted = Time.time;
        phase = initial ? "start" : "plan";
    }

    private bool InReach(Vector3 from, Vector3 to)
    {
        var delta = to - from;
        float reach = Mathf.Min(2.15f, player.armLength * 2 + player.shoulderOffsetX * 2 - .25f);
        return delta.magnitude <= reach && delta.y <= 1.75f && delta.y >= -1.8f && delta.magnitude >= .1f;
    }

    private List<Vector3> Holds()
    {
        var points = new List<Vector3>();
        foreach (var surface in PlatformCollisionLogic.All)
        {
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy || surface.BodyCollider == null || !surface.BodyCollider.enabled) continue;
            // Press animated buttons with a free hand, then grip stable terrain.
            // A transit graph cannot treat their depressing caps as static steps.
            if (animatedButtonSurfaces != null && animatedButtonSurfaces.Contains(surface)) continue;
            var b = surface.BodyCollider.bounds;
            float width = b.size.x;
            int samples = Mathf.Max(1, Mathf.CeilToInt(width / .3f));
            for (int j = 0; j <= samples; j++)
            {
                var p = new Vector3(Mathf.Lerp(b.min.x + .03f, b.max.x - .03f, (float)j / samples), surface.SurfaceY + player.EditorTestPadRadius + .04f, 0);
                if (Clear(p) && Clear(Landing(p, 0)) && Clear(Landing(p, 1)) && !points.Any(q => Vector3.Distance(q, p) < .07f)) points.Add(p);
            }
        }
        return points;
    }

    private Vector3 Landing(Vector3 center, int pad)
    {
        Vector3[] cached;
        if (cachedLandings.TryGetValue(center, out cached)) return cached[pad];
        var p = center + Vector3.right * (pad == 0 ? -.12f : .12f);
        // Use the union of adjacent supports, not a tile pivot or a fixed cell grid.
        if (!PlatformCollisionLogic.All.Any(s => s != null && Mathf.Abs(s.SurfaceY + player.EditorTestPadRadius - p.y) < .08f && s.WithinXBounds(p.x, .015f))) p.x = center.x;
        return p;
    }

    private bool PlanStance(Vector3? contact = null, int originPad = -1)
    {
        replans++;
        if (navigationGraph == null) { RefreshBounds(); edgeClearance.Clear(); }
        previousStance = (alternatingHands && lastMovedPad >= 0 ? player.padRb[lastMovedPad].position :
            (player.padRb[0].position + player.padRb[1].position) * .5f) + Vector3.up * .04f;
        if (originPad >= 0) previousStance = player.padRb[originPad].position + Vector3.up * .04f;
        if (contact.HasValue && navigationPoints != null && navigationPoints.Any(p => Vector3.Distance(p, contact.Value) < .35f))
            previousStance = contact.Value;
        if (!Clear(previousStance)) previousStance = (player.padRb[0].position.y >= player.padRb[1].position.y ? player.padRb[0].position : player.padRb[1].position) + Vector3.up * .04f;
        var nodes = navigationPoints != null ? new List<Vector3>(navigationPoints) : Holds();
        availableHolds = nodes.Count;
        goalHolds = nodes.Where((p, i) => IsGoal(p, i)).Count();
        reachableHolds = 0;
        nodes.Insert(0, previousStance);
        int count = nodes.Count;
        var distance = Enumerable.Repeat(float.PositiveInfinity, count).ToArray();
        var previous = Enumerable.Repeat(-1, count).ToArray();
        var visited = new bool[count];
        distance[0] = 0;
        int goal = -1;
        for (int iteration = 0; iteration < count; iteration++)
        {
            int current = -1;
            for (int i = 0; i < count; i++) if (!visited[i] && (current < 0 || distance[i] < distance[current])) current = i;
            if (current < 0 || float.IsPositiveInfinity(distance[current])) break;
            visited[current] = true;
            reachableHolds++;
            if (current != 0 && IsGoal(nodes[current], current - 1)) { goal = current; break; }
            if (current == 0 && navigationGraph != null)
            {
                int nearest = -1;
                float nearestDistance = .35f;
                for (int i = 0; i < navigationPoints.Count; i++)
                {
                    float d = Vector3.Distance(previousStance, navigationPoints[i]);
                    if (d < nearestDistance) { nearestDistance = d; nearest = i; }
                }
                if (nearest >= 0)
                {
                    // The hands can settle a few centimetres away from a sampled stance.
                    // Reuse its neighbours; the actual hand trajectory is validated before dragging.
                    foreach (var edge in navigationGraph[nearest])
                    {
                        int next = edge.index + 1;
                        if (IsRejectedStance(nodes[next])) continue;
                        distance[next] = Vector3.Distance(nodes[0], nodes[next]) + .3f;
                        previous[next] = 0;
                    }
                    continue;
                }
            }
            if (current > 0 && navigationGraph != null)
            {
                foreach (var edge in navigationGraph[current - 1])
                {
                    int next = edge.index + 1;
                    if (visited[next]) continue;
                    float cost = distance[current] + edge.cost;
                    if (cost < distance[next]) { distance[next] = cost; previous[next] = current; }
                }
                continue;
            }
            for (int next = 1; next < count; next++)
            {
                if (visited[next] || (current == 0 && IsRejectedStance(nodes[next]))) continue;
                var delta = nodes[next] - nodes[current];
                if (!InReach(nodes[current], nodes[next])) continue;
                // Swept clearance is checked again for the actual moving hand.
                if (!TransferClear(nodes[current], nodes[next])) continue;
                float cost = distance[current] + delta.magnitude + .3f;
                if (cost < distance[next]) { distance[next] = cost; previous[next] = current; }
            }
        }
        if (goal < 0)
        {
            reachablePoints = nodes.Where((p, i) => visited[i]).ToArray();
            goalPoints = nodes.Where((p, i) => IsGoal(p, i - 1)).ToArray();
            return false;
        }
        while (previous[goal] > 0) goal = previous[goal];
        stance = nodes[goal];
        return true;
    }

    private bool Touches(Collider collider, Vector3 p) => (collider.ClosestPoint(p) - p).magnitude < player.EditorTestPadRadius * .99f;

    private bool IsGoal(Vector3 p, int cachedIndex = -1)
    {
        if (planForTrigger) return IsTriggerGoal(p, cachedIndex);
        if (collectKeys && keys.Any(k => !k.IsCollected))
        {
            for (int k = 0; k < keys.Length; k++)
            {
                var key = keys[k];
                if (key.IsCollected) continue;
                if (keyOrder.Length > 0 && k != OrderedKey()) continue;
                if (navigationKeys != null && cachedIndex >= 0)
                {
                    if (navigationKeys[cachedIndex][k]) { objective = "key " + key.transform.position; return true; }
                    continue;
                }
                var collider = key.GetComponent<Collider>();
                if (collider != null && (Touches(collider, Landing(p, 0)) || Touches(collider, Landing(p, 1))))
                { objective = "key " + key.transform.position; return true; }
            }
            return false;
        }
        objective = "finish";
        if (navigationFinish != null && cachedIndex >= 0) return navigationFinish[cachedIndex];
        return Touches(finishCollider, Landing(p, 0)) && Touches(finishCollider, Landing(p, 1));
    }

    private static string EdgeKey(Vector3 a, Vector3 b) =>
        Mathf.RoundToInt(a.x * 1000) + "," + Mathf.RoundToInt(a.y * 1000) + ">" + Mathf.RoundToInt(b.x * 1000) + "," + Mathf.RoundToInt(b.y * 1000);

    private List<Vector3> FindDragPath(Vector3 from, Vector3 to, Vector3 anchor, bool broadSearch = false)
    {
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        if (Vector3.Distance(to, anchor) > span || to.y - anchor.y > 1.75f || to.y - anchor.y < -1.8f) return null;
        bool needsLift = !Clear(from);
        if (needsLift)
        {
            foreach (var direction in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.down })
            {
                // Contact poses can sit inside the planner's inflated clearance shell,
                // particularly when a button depresses underneath a gripping pad.
                for (float lift = .045f; lift <= player.EditorTestPadRadius * 2 + .09f; lift += .045f)
                {
                    var escape = from + direction * lift;
                    if (!Clear(escape) || !ContactEscapeClear(from, escape)) continue;
                    var rest = FindDragPath(escape, to, anchor, broadSearch);
                    if (rest == null) break;
                    rest.Insert(0, escape);
                    return rest;
                }
            }
            return null;
        }
        if (SegmentClear(from, to)) return new List<Vector3> { to };
        const float step = .08f;
        var origin = broadSearch ? anchor - new Vector3(span, span, 0) : new Vector3(Mathf.Min(from.x, to.x) - .65f, Mathf.Min(from.y, to.y) - .65f, 0);
        int width = Mathf.CeilToInt((broadSearch ? span * 2 : Mathf.Abs(from.x - to.x) + 1.3f) / step) + 1;
        int height = Mathf.CeilToInt((broadSearch ? span * 2 : Mathf.Abs(from.y - to.y) + 1.3f) / step) + 1;
        int total = width * height;
        Func<int, Vector3> point = i => origin + new Vector3(i % width * step, i / width * step, 0);
        int start = Mathf.Clamp(Mathf.RoundToInt((from.x - origin.x) / step), 0, width - 1) + Mathf.Clamp(Mathf.RoundToInt((from.y - origin.y) / step), 0, height - 1) * width;
        var cost = Enumerable.Repeat(float.PositiveInfinity, total).ToArray();
        var previous = Enumerable.Repeat(-1, total).ToArray();
        var visited = new bool[total];
        var clear = new Dictionary<int, bool>();
        cost[start] = 0;
        var open = new SortedSet<Tuple<float, int, int>>();
        int sequence = 0;
        open.Add(Tuple.Create(Vector3.Distance(from, to), start, sequence++));
        for (int iteration = 0; iteration < total; iteration++)
        {
            if (open.Count == 0) break;
            var entry = open.Min;
            open.Remove(entry);
            int current = entry.Item2;
            if (visited[current]) { iteration--; continue; }
            visited[current] = true;
            var p = current == start ? from : point(current);
            if (Vector3.Distance(p, to) < .3f && SegmentClear(p, to))
            {
                var route = new List<Vector3> { to };
                for (int i = current; i != start && i >= 0; i = previous[i]) route.Add(point(i));
                route.Reverse(); return route;
            }
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0) continue;
                int nx = current % width + x, ny = current / width + y;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                int next = ny * width + nx;
                var q = point(next);
                if (visited[next] || Vector3.Distance(q, anchor) > span || q.y - anchor.y > 1.75f || q.y - anchor.y < -1.8f) continue;
                bool passable;
                if (!clear.TryGetValue(next, out passable)) { passable = Clear(q); clear[next] = passable; }
                if (!passable || !SegmentClear(p, q)) continue;
                float value = cost[current] + Vector3.Distance(p, q);
                if (value < cost[next])
                {
                    cost[next] = value; previous[next] = current;
                    open.Add(Tuple.Create(value + Vector3.Distance(q, to), next, sequence++));
                }
            }
        }
        return broadSearch ? null : FindDragPath(from, to, anchor, true);
    }

    private bool SegmentClear(Vector3 from, Vector3 to)
    {
        return IndexedSegmentClear(from, to);
    }

    private bool ContactEscapeClear(Vector3 from, Vector3 to)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / .02f));
        foreach (var solid in solidBounds)
        {
            var shell = solid; shell.Expand((player.EditorTestPadRadius + .008f) * 2);
            bool contact = shell.Contains(from);
            float depth = contact ? ShellDepth(shell, from) : 0;
            for (int i = 1; i <= steps; i++)
            {
                var point = Vector3.Lerp(from, to, (float)i / steps);
                if (!shell.Contains(point)) continue;
                if (!contact || ShellDepth(shell, point) > depth + .001f) return false;
            }
        }
        return true;
    }
    private static float ShellDepth(Bounds shell, Vector3 point) => Mathf.Min(
        Mathf.Min(point.x - shell.min.x, shell.max.x - point.x),
        Mathf.Min(point.y - shell.min.y, shell.max.y - point.y),
        Mathf.Min(point.z - shell.min.z, shell.max.z - point.z));

    private bool TransferClear(Vector3 from, Vector3 to)
    {
        string key = EdgeKey(from, to);
        bool passable;
        if (!edgeClearance.TryGetValue(key, out passable))
        {
            // A centre-point path may fit around a corner while trapping the
            // trailing arm. A graph edge must let both hands reach the new support.
            passable = TransferOrderClear(from, to, 0) || TransferOrderClear(from, to, 1);
            edgeClearance[key] = passable;
        }
        return passable;
    }

    private bool TransferOrderClear(Vector3 from, Vector3 to, int first)
    {
        int second = 1 - first;
        var firstFrom = Landing(from, first) - Vector3.up * .04f;
        var secondFrom = Landing(from, second) - Vector3.up * .04f;
        var firstTo = Landing(to, first);
        var secondTo = Landing(to, second);
        return FindDragPath(firstFrom, firstTo, secondFrom) != null &&
            FindDragPath(secondFrom, secondTo, firstTo - Vector3.up * .04f) != null;
    }

    private void Finish(bool passed, string detail)
    {
        finished = true;
        var report = new Report { passed = passed, requireAllKeys = collectKeys, fastInput = fastInput, alternatingHands = alternatingHands,
            requestedKeyOrder = keyOrder, pickups = pickups.ToArray(), detail = detail, level = levelNumber,
            keys = keys != null ? keys.Count(k => k.IsCollected) : 0, totalKeys = keys != null ? keys.Length : 0,
            seconds = Time.time - started, successfulGrips = successfulGrips, replans = replans,
            repeatTransfersRejected = repeatTransfersRejected,
            maxPlanningMilliseconds = maxPlanningMilliseconds, maxDragPlanningMilliseconds = maxDragPlanningMilliseconds, preparationMilliseconds = preparationMilliseconds,
            maxPreparationSliceMilliseconds = maxPreparationSliceMilliseconds,
            performance = FrameMetrics.Snapshot(), triggerPresses = triggerPresses.ToArray(),
            availableHolds = availableHolds, reachableHolds = reachableHolds, goalHolds = goalHolds,
            phase = phase, objective = objective, body = player.BodyPosition,
            leftPad = player.padRb[0].position, rightPad = player.padRb[1].position, target = target, trace = trace.ToArray(),
            reachablePoints = reachablePoints, goalPoints = goalPoints };
        if (collectKeys && report.keys != report.totalKeys) report.passed = false;
        var config = levelRoot.GetComponent<LevelConfig>();
        if (config != null)
        {
            var timed = config.Tasks.FirstOrDefault(t => t.type == LevelConfig.StarTaskType.BeatTime);
            report.timeStarThreshold = timed.timeThreshold;
            report.timeStarMet = report.passed && timed.timeThreshold > 0 && report.seconds <= timed.timeThreshold;
        }
        File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
        Result = report;
        Debug.Log($"[ExistingLevelBot] Level {levelNumber:00} {(report.passed ? "PASS" : "FAIL")}: {detail} Ключи {report.keys}/{report.totalKeys}, {report.seconds:F1} сек.");
        if (exitPlayModeOnFinish) UnityEditor.EditorApplication.isPlaying = false;
        else enabled = false;
    }
}
#endif
