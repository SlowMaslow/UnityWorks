#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private IEnumerable<Vector3> NearbyLiveHolds(Vector3 point, float radius)
    {
        uint state = CurrentGroupMask();
        float square = radius * radius;
        var min = NavigationCell(point - Vector3.one * radius);
        var max = NavigationCell(point + Vector3.one * radius);
        for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
        {
            if (!preparedPointCells.TryGetValue(new Vector2Int(x, y), out var indices)) continue;
            foreach (int index in indices)
            {
                var node = preparedNodes[index]; var p = node.point;
                if ((p - point).sqrMagnitude > square || node.supportTrigger >= 0 && !liveButtonNodes ||
                    !node.variants[state & node.dependencies].valid) continue;
                if (HasSupport(p) && Clear(p) && Clear(Landing(p, 0)) && Clear(Landing(p, 1))) yield return p;
            }
        }
        if (movingSurfaces == null) yield break;
        foreach (var surface in movingSurfaces)
        {
            if (surface == null || !surface.enabled || surface.BodyCollider == null || !surface.BodyCollider.enabled ||
                !surface.gameObject.activeInHierarchy || animatedButtonSurfaces.Contains(surface) && !liveButtonNodes) continue;
            var bounds = surface.BodyCollider.bounds;
            if ((bounds.ClosestPoint(point) - point).sqrMagnitude > square) continue;
            int samples = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / .3f));
            for (int j = 0; j <= samples; j++)
            {
                var p = new Vector3(Mathf.Lerp(bounds.min.x + .03f, bounds.max.x - .03f, (float)j / samples),
                    surface.SurfaceY + player.EditorTestPadRadius + .04f, 0);
                if ((p - point).sqrMagnitude <= square && Clear(p) && Clear(Landing(p, 0)) && Clear(Landing(p, 1))) yield return p;
            }
        }
    }
    private int coldNavigationBuilds, warmNavigationRestores;
    private Vector2Int NavigationCell(Vector3 point) => new Vector2Int(Mathf.FloorToInt(point.x / GripSearchReach), Mathf.FloorToInt(point.y / GripSearchReach));
    private Dictionary<Vector2Int, List<int>> IndexNavigationPoints(List<Vector3> points)
    {
        var cells = new Dictionary<Vector2Int, List<int>>();
        for (int i = 0; i < points.Count; i++)
        {
            var cell = NavigationCell(points[i]);
            if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = new List<int>();
            list.Add(i);
        }
        return cells;
    }
    private List<int> NearbyNavigationPoints(Vector3 point, Dictionary<Vector2Int, List<int>> cells)
    {
        var result = new List<int>(); var cell = NavigationCell(point);
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            if (cells.TryGetValue(cell + new Vector2Int(x, y), out var list)) result.AddRange(list);
        result.Sort(); return result;
    }
    private static bool AddDistinctHold(Dictionary<Vector2Int, List<Vector3>> cells, Vector3 point)
    {
        const float distance = .07f;
        var cell = new Vector2Int(Mathf.FloorToInt(point.x / distance), Mathf.FloorToInt(point.y / distance));
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++)
            if (cells.TryGetValue(cell + new Vector2Int(x, y), out var neighbours) && neighbours.Any(p => Vector3.Distance(p, point) < distance)) return false;
        if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = new List<Vector3>();
        list.Add(point); return true;
    }
    private struct SupportRegion { public float minX, maxX, y; }
    private Dictionary<Vector2Int, List<SupportRegion>> supportCells;
    private void BuildSupportIndex(bool staticOnly = false)
    {
        supportCells = new Dictionary<Vector2Int, List<SupportRegion>>();
        var regions = preparationMode ? preparationSurfaces.Where(s => GroupEnabled(s.group, preparationMask)).Select(s => new SupportRegion
            { minX = s.bounds.min.x + .015f, maxX = s.bounds.max.x - .015f, y = s.bounds.max.y + player.EditorTestPadRadius }) :
            PlatformCollisionLogic.All.Where(s => s != null && (!staticOnly || !movingSurfaces.Contains(s)) &&
                s.enabled && s.gameObject.activeInHierarchy && s.BodyCollider != null && s.BodyCollider.enabled)
            .Select(s => new SupportRegion { minX = s.BodyCollider.bounds.min.x + .015f, maxX = s.BodyCollider.bounds.max.x - .015f, y = s.SurfaceY + player.EditorTestPadRadius });
        foreach (var region in regions)
        {
            var min = CollisionCell(new Vector3(region.minX, region.y - .08f, 0));
            var max = CollisionCell(new Vector3(region.maxX, region.y + .08f, 0));
            for (int x = min.x; x <= max.x; x++) for (int y = min.y; y <= max.y; y++)
            {
                var cell = new Vector2Int(x, y);
                if (!supportCells.TryGetValue(cell, out var list)) supportCells[cell] = list = new List<SupportRegion>();
                list.Add(region);
            }
        }
    }
    private bool HasSupport(Vector3 point)
    {
        if (!preparationMode && HasMovingSupport(point)) return true;
        if (!supportCells.TryGetValue(CollisionCell(point), out var list)) return false;
        foreach (var region in list)
            if (Mathf.Abs(region.y - point.y) < .08f && point.x >= region.minX && point.x <= region.maxX) return true;
        return false;
    }
}
#endif
