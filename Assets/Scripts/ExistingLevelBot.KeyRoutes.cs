#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class CollectionRouteNode
    {
        public int node;
        public uint platforms, collected;
        public float cost;
        public CollectionRouteNode previous;
    }
    private struct CollectionRouteKey : IEquatable<CollectionRouteKey>
    {
        public int node;
        public uint platforms, collected;
        public bool Equals(CollectionRouteKey other) => node == other.node && platforms == other.platforms && collected == other.collected;
        public override bool Equals(object obj) => obj is CollectionRouteKey other && Equals(other);
        public override int GetHashCode() => unchecked((node * 397 ^ (int)platforms) * 397 ^ (int)collected);
    }
    private float keyRoutePlanningMilliseconds;
    private int keyRouteExpansions;
    private bool estimatedCollectionOrder;
    private IEnumerator PrepareCollectionOrder()
    {
        if (!collectKeys || keyOrder.Length > 0 || keys.Length < 2 || keys.Length > 12) yield break;
        // This search models platform states, but not elapsed activation windows.
        // Do not impose its estimated order on routes with short-lived mechanisms.
        if (groups.Any(g => g.activeWindow <= 3.1f)) yield break;
        var total = System.Diagnostics.Stopwatch.StartNew();
        var slice = System.Diagnostics.Stopwatch.StartNew();
        LoadingProgress(.99f, "Выбираем порядок ключей и финиш");
        var edges = preparedOutgoing;
        var drops = preparedDrops;
        var distances = new Dictionary<CollectionRouteKey, float>();
        var open = new SortedSet<Tuple<float, int, CollectionRouteNode>>();
        int sequence = 0;
        uint allKeys = (1u << keys.Length) - 1;
        Action<CollectionRouteNode> enqueue = n =>
        {
            var key = new CollectionRouteKey { node = n.node, platforms = n.platforms, collected = n.collected };
            if (distances.TryGetValue(key, out var previous) && previous <= n.cost) return;
            distances[key] = n.cost;
            open.Add(Tuple.Create(n.cost, sequence++, n));
        };
        uint initial = CurrentGroupMask();
        for (int pad = 0; pad < 2; pad++)
        {
            var anchor = player.padRb[pad].position + Vector3.up * .04f;
            var starts = Enumerable.Range(0, preparedNodes.Count).Where(i =>
                preparedNodes[i].variants[initial & preparedNodes[i].dependencies].valid &&
                Mathf.Abs(anchor.x - preparedNodes[i].point.x) < .35f && preparedNodes[i].point.y <= anchor.y + .2f)
                .OrderByDescending(i => preparedNodes[i].point.y).ToArray();
            if (starts.Length == 0) continue;
            float height = preparedNodes[starts[0]].point.y;
            foreach (int i in starts.Where(i => preparedNodes[i].point.y > height - .05f))
                enqueue(new CollectionRouteNode { node = i, platforms = initial,
                    cost = Mathf.Abs(anchor.x - preparedNodes[i].point.x) });
        }
        CollectionRouteNode solution = null;
        while (open.Count > 0 && keyRouteExpansions++ < 200000)
        {
            if (slice.Elapsed.TotalMilliseconds >= 3)
            {
                maxPreparationSliceMilliseconds = Mathf.Max(maxPreparationSliceMilliseconds, (float)slice.Elapsed.TotalMilliseconds);
                yield return null; slice.Restart();
            }
            var item = open.Min; open.Remove(item);
            var current = item.Item3;
            var routeKey = new CollectionRouteKey { node = current.node, platforms = current.platforms, collected = current.collected };
            if (distances[routeKey] < current.cost) continue;
            var profile = preparedNodes[current.node];
            var variant = profile.variants[current.platforms & profile.dependencies];
            if (current.collected == allKeys && variant.finish) { solution = current; break; }
            for (int k = 0; k < keys.Length; k++)
                if ((current.collected & (1u << k)) == 0 && variant.keys[k])
                    enqueue(new CollectionRouteNode { node = current.node, platforms = current.platforms,
                        collected = current.collected | (1u << k), previous = current, cost = current.cost + 1.4f });
            foreach (var edge in edges[current.node])
            {
                if (!edge.passable.Contains(current.platforms & edge.dependencies)) continue;
                var next = preparedNodes[edge.to];
                if (!next.variants[current.platforms & next.dependencies].valid) continue;
                enqueue(new CollectionRouteNode { node = edge.to, platforms = current.platforms, collected = current.collected,
                    previous = current, cost = current.cost + Vector3.Distance(profile.point, next.point) + .3f });
            }
            foreach (var drop in drops[current.node])
            {
                if (!CanUsePreparedDrop(drop, current.platforms)) continue;
                uint state = current.platforms & ~(1u << drop.source);
                enqueue(new CollectionRouteNode { node = drop.to, platforms = state, collected = current.collected,
                    previous = current, cost = current.cost + drop.cost });
            }
            for (int t = 0; t < triggers.Length; t++)
            {
                if (!variant.triggers[t]) continue;
                uint state = current.platforms;
                for (int g = 0; g < groups.Length; g++)
                    if (groups[g].groupId == triggers[t].groupId)
                        state = groups[g].inverted ? state & ~(1u << g) : state | (1u << g);
                if (state == current.platforms || !profile.variants[state & profile.dependencies].valid) continue;
                enqueue(new CollectionRouteNode { node = current.node, platforms = state, collected = current.collected,
                    previous = current, cost = current.cost + 1.6f });
            }
        }
        if (solution != null)
        {
            var order = new List<int>();
            for (var n = solution; n.previous != null; n = n.previous)
            {
                uint gained = n.collected & ~n.previous.collected;
                for (int k = 0; k < keys.Length; k++) if ((gained & (1u << k)) != 0) order.Add(k);
            }
            order.Reverse(); keyOrder = order.ToArray(); estimatedCollectionOrder = true;
        }
        keyRoutePlanningMilliseconds = (float)total.Elapsed.TotalMilliseconds;
    }
}
#endif
