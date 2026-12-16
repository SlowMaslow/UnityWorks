#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private readonly Dictionary<uint, GeometryState> liveGeometryStates = new Dictionary<uint, GeometryState>();
    private HashSet<PlatformCollisionLogic> movingSurfaces;
    private HashSet<Collider> movingSolids;
    private CollisionRegion[] liveMovingRegions = System.Array.Empty<CollisionRegion>();
    private int collisionRevision;
    private int holdsRevision = -1;
    private List<Vector3> cachedHolds;
    private List<NavEdge>[] holdsGraph;
    private bool holdsIncludeButtons;
    private int permanentHoldsRevision = -1;
    private Vector3[] permanentHolds;
    private GeometryState currentLiveGeometry;
    private Bounds[] currentMovingBounds = System.Array.Empty<Bounds>();
    private void RefreshLiveGeometry()
    {
        long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        if (movingSurfaces == null)
        {
            movingSurfaces = new HashSet<PlatformCollisionLogic>(levelRoot.GetComponentsInChildren<PlatformCollisionLogic>(true)
                .Where(s => s.dynamicSurface || animatedButtonSurfaces.Contains(s)));
            movingSolids = new HashSet<Collider>(obstacles.Where(c => c != null &&
                (c.GetComponentInParent<Animator>() != null || movingSurfaces.Any(s => s.BodyCollider == c))));
        }
        uint state = CurrentGroupMask();
        if (!liveGeometryStates.TryGetValue(state, out var geometry))
        {
            solidBounds = MergeSolidBounds(obstacles.Where(c => c != null && !movingSolids.Contains(c) && c.enabled && c.gameObject.activeInHierarchy)
                .Select(c => c.bounds).ToArray());
            BuildCollisionIndex(); BuildSupportIndex(true);
            geometry = CaptureNavigationGeometry();
            if (liveGeometryStates.Count >= 16) liveGeometryStates.Clear();
            liveGeometryStates[state] = geometry;
        }
        var moving = movingSolids.Where(c => c != null && c.enabled && c.gameObject.activeInHierarchy).Select(c => c.bounds).ToArray();
        bool changed = currentLiveGeometry != geometry || !currentMovingBounds.SequenceEqual(moving);
        currentLiveGeometry = geometry; currentMovingBounds = moving;
        float radius = player.EditorTestPadRadius + .008f;
        liveMovingRegions = moving.Select(b => new CollisionRegion { min = b.min - Vector3.one * radius, max = b.max + Vector3.one * radius }).ToArray();
        solidBounds = geometry.solids.Concat(moving).ToArray();
        collisionRegions = geometry.regions; collisionCells = geometry.cells;
        broadCollisionRegions.Clear(); broadCollisionRegions.AddRange(geometry.broad);
        regionQueryStamps = geometry.stamps; System.Array.Clear(regionQueryStamps, 0, regionQueryStamps.Length); regionQuery = 0;
        supportCells = geometry.supports; collisionDirty = false;
        if (changed) collisionRevision++;
        if (liveButtonNodes) holdsRevision = -1;
        RecordPlanning("collision refresh", timestamp);
    }
    private bool HasMovingSupport(Vector3 point)
    {
        if (movingSurfaces == null) return false;
        foreach (var surface in movingSurfaces)
            if (surface != null && surface.enabled && surface.gameObject.activeInHierarchy && surface.BodyCollider != null &&
                surface.BodyCollider.enabled && Mathf.Abs(surface.SurfaceY + player.EditorTestPadRadius - point.y) < .08f &&
                point.x >= surface.BodyCollider.bounds.min.x + .015f && point.x <= surface.BodyCollider.bounds.max.x - .015f) return true;
        return false;
    }
    private IEnumerable<CollisionRegion> CurrentCollisionRegions()
    {
        foreach (var region in collisionRegions) yield return region;
        if (!preparationMode) foreach (var region in liveMovingRegions) yield return region;
    }
}
#endif
