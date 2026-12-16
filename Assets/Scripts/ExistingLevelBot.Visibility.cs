#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private bool useVisibilityPaths = true;
    private const float DragWaypointRadius = .025f;
    private List<Vector3> VisibilityPath(Vector3 from, Vector3 to, Vector3 anchor, float span, float drop, float margin)
    {
        var points = new List<Vector3> { from, to };
        float radiusSquared = span * span;
        System.Action<Vector3> add = p =>
        {
            if ((p - anchor).sqrMagnitude > radiusSquared || p.y < anchor.y - drop || !Clear(p)) return;
            foreach (var existing in points) if ((existing - p).sqrMagnitude < 1e-8f) return;
            points.Add(p);
        };
        System.Action<Vector3, Vector3> corners = (min, max) =>
        {
            if (min.z >= 0 || max.z <= 0 || min.x > anchor.x + span || max.x < anchor.x - span ||
                min.y > anchor.y + span || max.y < anchor.y - drop) return;
            add(new Vector3(min.x - margin, min.y - margin, 0));
            add(new Vector3(min.x - margin, max.y + margin, 0));
            add(new Vector3(max.x + margin, min.y - margin, 0));
            add(new Vector3(max.x + margin, max.y + margin, 0));
        };
        foreach (var region in CurrentCollisionRegions()) corners(region.min, region.max);
        if (avoidButtonContacts)
            foreach (var bounds in buttonContactBounds)
            {
                var extent = Vector3.one * (player.EditorTestPadRadius + .005f);
                corners(bounds.min - extent, bounds.max + extent);
            }
        var costs = new float[points.Count]; var parents = new int[points.Count];
        var visited = new bool[points.Count]; var open = new SearchHeap();
        for (int i = 0; i < points.Count; i++) { costs[i] = float.PositiveInfinity; parents[i] = -1; }
        costs[0] = 0; open.Add(Vector3.Distance(from, to), 0);
        while (open.Count > 0)
        {
            int current = open.Pop().node;
            if (visited[current]) continue;
            visited[current] = true;
            if (current == 1)
            {
                var path = new List<Vector3>();
                for (int i = 1; i != 0; i = parents[i]) path.Add(points[i]);
                path.Reverse(); return path;
            }
            for (int next = 1; next < points.Count; next++)
            {
                if (visited[next]) continue;
                float cost = costs[current] + Vector3.Distance(points[current], points[next]);
                if (cost >= costs[next] || !SegmentClear(points[current], points[next])) continue;
                costs[next] = cost; parents[next] = current;
                open.Add(cost + Vector3.Distance(points[next], to), next);
            }
        }
        return null;
    }
}
#endif
