#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private float[][] optimisticKeyDistances, optimisticTriggerDistances;
    private float[] optimisticFinishDistances;

    private IEnumerator PrepareOptimisticDistances()
    {
        var incoming = new List<NavEdge>[preparedNodes.Count];
        for (int i = 0; i < incoming.Length; i++) incoming[i] = new List<NavEdge>();
        var slice = System.Diagnostics.Stopwatch.StartNew();
        LoadingProgress(.995f, "Изучаем обходы препятствий");
        foreach (var edge in preparedEdges)
        {
            if (edge.passable.Count > 0)
            {
                float length = Vector3.Distance(preparedNodes[edge.from].point, preparedNodes[edge.to].point);
                float cost = preparedNodes[edge.from].supportTrigger >= 0 ? Mathf.Min(length + .3f, length * 2) : length + .3f;
                incoming[edge.to].Add(new NavEdge { index = edge.from, cost = cost });
            }
            if (slice.Elapsed.TotalMilliseconds >= 3) { yield return null; slice.Restart(); }
        }
        for (int i = 0; i < preparedNodes.Count; i++)
        {
            var source = preparedNodes[i];
            foreach (var drop in preparedDrops[i])
                incoming[drop.to].Add(new NavEdge { index = i, cost = drop.cost });
            for (int t = 0; t < triggers.Length; t++)
                if (source.variants.Values.Any(v => v.valid && v.supportPresses[t]))
                    foreach (int support in preparedButtonNodes[t])
                        incoming[support].Add(new NavEdge { index = i,
                            cost = 1.6f + Vector3.Distance(source.point, preparedNodes[support].point) });
            if (slice.Elapsed.TotalMilliseconds >= 3) { yield return null; slice.Restart(); }
        }
        int fields = keys.Length + triggers.Length + 1;
        var goals = new bool[fields][];
        var distances = new float[fields][];
        for (int f = 0; f < fields; f++) goals[f] = new bool[preparedNodes.Count];
        for (int i = 0; i < preparedNodes.Count; i++)
        {
            foreach (var variant in preparedNodes[i].variants.Values)
            {
                if (!variant.valid) continue;
                for (int k = 0; k < keys.Length; k++) goals[k][i] |= variant.keys[k];
                for (int t = 0; t < triggers.Length; t++) goals[keys.Length + t][i] |= variant.triggers[t];
                goals[fields - 1][i] |= variant.finish;
            }
            if (slice.Elapsed.TotalMilliseconds >= 3) { yield return null; slice.Restart(); }
        }
        // Ignore state restrictions here to obtain a lower bound, then enforce
        // every actual state and action in SearchMechanismRoute.
        for (int f = 0; f < fields; f++)
        {
            var costs = new float[preparedNodes.Count]; var open = new SearchHeap();
            for (int i = 0; i < costs.Length; i++)
            { costs[i] = goals[f][i] ? 0 : float.PositiveInfinity; if (goals[f][i]) open.Add(0, i); }
            while (open.Count > 0)
            {
                var item = open.Pop();
                if (item.priority > costs[item.node]) continue;
                foreach (var edge in incoming[item.node])
                {
                    float cost = item.priority + edge.cost;
                    if (cost >= costs[edge.index]) continue;
                    costs[edge.index] = cost; open.Add(cost, edge.index);
                }
                if (slice.Elapsed.TotalMilliseconds >= 3) { yield return null; slice.Restart(); }
            }
            distances[f] = costs;
        }
        optimisticKeyDistances = distances.Take(keys.Length).ToArray();
        optimisticTriggerDistances = distances.Skip(keys.Length).Take(triggers.Length).ToArray();
        optimisticFinishDistances = distances[fields - 1];
    }

    private float[] MinimumOptimisticDistances(IEnumerable<float[]> fields)
    {
        var selected = fields.ToArray();
        if (selected.Length == 1) return selected[0];
        var costs = new float[preparedNodes.Count];
        for (int i = 0; i < costs.Length; i++)
        {
            costs[i] = float.PositiveInfinity;
            foreach (var field in selected) costs[i] = Mathf.Min(costs[i], field[i]);
        }
        return costs;
    }
}
#endif
