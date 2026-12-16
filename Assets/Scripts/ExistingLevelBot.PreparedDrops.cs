#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class PreparedDrop
    {
        public int to, source, landing;
        public uint blockedBy;
        public float cost;
    }
    private List<PreparedDrop>[] preparedDrops;
    private IEnumerator PrepareDropTransitions()
    {
        preparedDrops = new List<PreparedDrop>[preparedNodes.Count];
        var columns = new Dictionary<int, List<int>>();
        for (int i = 0; i < preparedNodes.Count; i++)
        {
            preparedDrops[i] = new List<PreparedDrop>();
            int column = Mathf.FloorToInt(preparedNodes[i].point.x / .16f);
            if (!columns.TryGetValue(column, out var points)) columns[column] = points = new List<int>();
            points.Add(i);
        }
        var sources = preparationSurfaces.Where(s => s.group >= 0 && !groups[s.group].inverted && !s.animated).ToArray();
        var landings = sources.Where(s => groups[s.group].activeWindow >= 5).ToArray();
        var slice = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < preparedNodes.Count; i++)
        {
            var from = preparedNodes[i].point;
            var source = sources.FirstOrDefault(s => AboveDropSurface(from, s));
            if (source == null) continue;
            int column = Mathf.FloorToInt(from.x / .16f);
            var candidates = new List<int>();
            for (int c = column - 1; c <= column + 1; c++)
                if (columns.TryGetValue(c, out var points)) candidates.AddRange(points);
            candidates.Sort();
            foreach (int j in candidates)
            {
                var to = preparedNodes[j].point;
                if (Mathf.Abs(to.x - from.x) > .16f || from.y - to.y < 2) continue;
                var landing = landings.FirstOrDefault(s => s.group != source.group && AboveDropSurface(to, s));
                if (landing == null) continue;
                uint blockedBy = 0; bool permanentObstacle = false;
                foreach (var solid in preparationSolids)
                {
                    if (solid.group == source.group || solid.group == landing.group ||
                        from.x < solid.bounds.min.x - player.EditorTestPadRadius || from.x > solid.bounds.max.x + player.EditorTestPadRadius ||
                        solid.bounds.max.y <= to.y + .25f || solid.bounds.min.y >= from.y - .5f) continue;
                    if (solid.group < 0) { permanentObstacle = true; break; }
                    blockedBy |= 1u << solid.group;
                }
                if (!permanentObstacle) preparedDrops[i].Add(new PreparedDrop { to = j, source = source.group,
                    landing = landing.group, blockedBy = blockedBy, cost = groups[source.group].activeWindow +
                    Mathf.Sqrt(2 * (from.y - to.y) / Mathf.Max(.1f, Mathf.Abs(Physics.gravity.y))) + 1 });
                if (slice.Elapsed.TotalMilliseconds >= 3) { yield return null; slice.Restart(); }
            }
            if (slice.Elapsed.TotalMilliseconds >= 3) { yield return null; slice.Restart(); }
        }
    }
    private bool AboveDropSurface(Vector3 point, SurfaceModel surface) =>
        point.x >= surface.bounds.min.x && point.x <= surface.bounds.max.x &&
        Mathf.Abs(point.y - surface.bounds.max.y - player.EditorTestPadRadius - .04f) < .06f;
    private bool CanUsePreparedDrop(PreparedDrop drop, uint state) =>
        GroupEnabled(drop.source, state) && GroupEnabled(drop.landing, state) && (drop.blockedBy & state) == 0 &&
        preparedNodes[drop.to].variants[(state & ~(1u << drop.source)) & preparedNodes[drop.to].dependencies].valid;
}
#endif
