#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private struct CollisionRegion { public Vector3 min, max; }
    private const float CollisionCellSize = .5f;
    private CollisionRegion[] collisionRegions;
    private Dictionary<Vector2Int, List<int>> collisionCells;
    private readonly List<int> broadCollisionRegions = new List<int>();
    private int[] regionQueryStamps;
    private int regionQuery;
    private static Vector2Int CollisionCell(Vector3 point) => new Vector2Int(Mathf.FloorToInt(point.x / CollisionCellSize), Mathf.FloorToInt(point.y / CollisionCellSize));
    private void BuildCollisionIndex()
    {
        float radius = player.EditorTestPadRadius + .008f;
        collisionRegions = solidBounds.Select(b => new CollisionRegion { min = b.min - Vector3.one * radius, max = b.max + Vector3.one * radius }).ToArray();
        collisionCells = new Dictionary<Vector2Int, List<int>>(); broadCollisionRegions.Clear();
        regionQueryStamps = new int[collisionRegions.Length]; regionQuery = 0;
        for (int i = 0; i < collisionRegions.Length; i++)
        {
            var min = CollisionCell(collisionRegions[i].min); var max = CollisionCell(collisionRegions[i].max);
            if ((long)(max.x - min.x + 1) * (max.y - min.y + 1) > 4096)
            { broadCollisionRegions.Add(i); continue; }
            for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
            {
                var cell = new Vector2Int(x, y);
                if (!collisionCells.TryGetValue(cell, out var list)) collisionCells[cell] = list = new List<int>();
                list.Add(i);
            }
        }
    }
    private static bool RegionContains(CollisionRegion r, Vector3 p) => p.x > r.min.x && p.x < r.max.x &&
        p.y > r.min.y && p.y < r.max.y && p.z > r.min.z && p.z < r.max.z;
    private bool IndexedSegmentClear(Vector3 from, Vector3 to)
    {
        foreach (int i in broadCollisionRegions) if (SegmentIntersectsRegion(from, to, collisionRegions[i])) return false;
        var min = CollisionCell(Vector3.Min(from, to)); var max = CollisionCell(Vector3.Max(from, to));
        if ((long)(max.x - min.x + 1) * (max.y - min.y + 1) > 64)
        {
            foreach (var region in collisionRegions) if (SegmentIntersectsRegion(from, to, region)) return false;
            return true;
        }
        if (++regionQuery <= 0) { System.Array.Clear(regionQueryStamps, 0, regionQueryStamps.Length); regionQuery = 1; }
        for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
        {
            if (!collisionCells.TryGetValue(new Vector2Int(x, y), out var list)) continue;
            foreach (int i in list)
            {
                if (regionQueryStamps[i] == regionQuery) continue;
                regionQueryStamps[i] = regionQuery;
                if (SegmentIntersectsRegion(from, to, collisionRegions[i])) return false;
            }
        }
        return true;
    }
    private static Bounds[] MergeSolidBounds(Bounds[] bounds)
    {
        var merged = bounds;
        int previousCount;
        do
        {
            previousCount = merged.Length;
            merged = MergeAlignedBounds(MergeAlignedBounds(merged, 0), 1);
        } while (merged.Length < previousCount);
        return merged;
    }
    private static Bounds[] MergeAlignedBounds(Bounds[] bounds, int axis)
    {
        int perpendicular = 1 - axis;
        var result = new List<Bounds>();
        foreach (var row in bounds.GroupBy(b => new Vector4(b.min[perpendicular], b.max[perpendicular], b.min.z, b.max.z)))
        {
            bool first = true;
            Bounds current = default;
            foreach (var next in row.OrderBy(b => b.min[axis]))
            {
                if (first) { current = next; first = false; continue; }
                if (next.min[axis] <= current.max[axis]) current.Encapsulate(next);
                else { result.Add(current); current = next; }
            }
            if (!first) result.Add(current);
        }
        return result.ToArray();
    }
    private static bool SegmentIntersectsInterior(Vector3 from, Vector3 to, Bounds bounds, float radius)
    {
        return SegmentIntersectsRegion(from, to, new CollisionRegion { min = bounds.min - Vector3.one * radius, max = bounds.max + Vector3.one * radius });
    }
    private static bool SegmentIntersectsRegion(Vector3 from, Vector3 to, CollisionRegion region)
    {
        var min = region.min; var max = region.max;
        if (Mathf.Max(from.x, to.x) <= min.x || Mathf.Min(from.x, to.x) >= max.x ||
            Mathf.Max(from.y, to.y) <= min.y || Mathf.Min(from.y, to.y) >= max.y ||
            Mathf.Max(from.z, to.z) <= min.z || Mathf.Min(from.z, to.z) >= max.z) return false;
        var delta = to - from;
        float enter = 0, exit = 1;
        for (int axis = 0; axis < 3; axis++)
        {
            if (Mathf.Abs(delta[axis]) < 1e-8f)
            {
                if (from[axis] <= min[axis] || from[axis] >= max[axis]) return false;
                continue;
            }
            float a = (min[axis] - from[axis]) / delta[axis];
            float b = (max[axis] - from[axis]) / delta[axis];
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            if (enter >= exit) return false;
        }
        return enter < 1 && exit > 0;
    }
}
#endif
