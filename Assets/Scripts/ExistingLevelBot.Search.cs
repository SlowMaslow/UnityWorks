#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class SearchHeap
    {
        public struct Entry { public float priority; public int node, sequence; }
        private readonly List<Entry> entries = new List<Entry>();
        private int sequence;
        public int Count => entries.Count;
        public void Clear() { entries.Clear(); sequence = 0; }
        private static bool Before(Entry a, Entry b) => a.priority < b.priority ||
            a.priority == b.priority && (a.node < b.node || a.node == b.node && a.sequence < b.sequence);
        public void Add(float priority, int node)
        {
            var item = new Entry { priority = priority, node = node, sequence = sequence++ };
            int i = entries.Count; entries.Add(item);
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Before(item, entries[parent])) break;
                entries[i] = entries[parent]; i = parent;
            }
            entries[i] = item;
        }
        public Entry Pop()
        {
            var result = entries[0]; var last = entries[entries.Count - 1];
            entries.RemoveAt(entries.Count - 1);
            if (entries.Count == 0) return result;
            int i = 0;
            while (i * 2 + 1 < entries.Count)
            {
                int child = i * 2 + 1;
                if (child + 1 < entries.Count && Before(entries[child + 1], entries[child])) child++;
                if (!Before(entries[child], last)) break;
                entries[i] = entries[child]; i = child;
            }
            entries[i] = last; return result;
        }
    }
    private sealed class DragWorkspace
    {
        public float[] costs;
        public int[] previous;
        public byte[] flags;
        public readonly SearchHeap open = new SearchHeap();
        public void Reset(int count)
        {
            if (costs == null || costs.Length < count)
            { costs = new float[count]; previous = new int[count]; flags = new byte[count]; }
            for (int i = 0; i < count; i++) { costs[i] = float.PositiveInfinity; previous[i] = -1; flags[i] = 0; }
            open.Clear();
        }
    }
    private readonly Stack<DragWorkspace> dragWorkspaces = new Stack<DragWorkspace>();
    private sealed class RouteField
    {
        public bool[] goals;
        public float[] costs;
        public int[] next;
    }
    private readonly Dictionary<int, List<RouteField>> routeFields = new Dictionary<int, List<RouteField>>();
    private List<NavEdge>[] indexedGraph, incomingNavigation;
    private Dictionary<Vector2Int, List<int>> navigationCells;
    private int routeFieldBuilds, routeFieldHits;

    private void EnsureNavigationIndex()
    {
        if (indexedGraph == navigationGraph) return;
        indexedGraph = navigationGraph; routeFields.Clear();
        navigationCells = IndexNavigationPoints(navigationPoints);
        incomingNavigation = new List<NavEdge>[navigationPoints.Count];
        for (int i = 0; i < incomingNavigation.Length; i++) incomingNavigation[i] = new List<NavEdge>();
        for (int i = 0; i < navigationGraph.Length; i++)
            foreach (var edge in navigationGraph[i]) incomingNavigation[edge.index].Add(new NavEdge { index = i, cost = edge.cost });
    }
    private RouteField GetRouteField(bool[] goals)
    {
        long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
        EnsureNavigationIndex();
        int hash = 17;
        unchecked { for (int i = 0; i < goals.Length; i++) if (goals[i]) hash = hash * 31 + i; }
        if (routeFields.TryGetValue(hash, out var bucket))
            foreach (var saved in bucket) if (saved.goals.SequenceEqual(goals)) { routeFieldHits++; return saved; }
        var field = new RouteField { goals = goals, costs = new float[goals.Length], next = new int[goals.Length] };
        var open = new SearchHeap();
        for (int i = 0; i < goals.Length; i++)
        { field.costs[i] = goals[i] ? 0 : float.PositiveInfinity; field.next[i] = -1; if (goals[i]) open.Add(0, i); }
        while (open.Count > 0)
        {
            var item = open.Pop(); if (item.priority > field.costs[item.node]) continue;
            foreach (var edge in incomingNavigation[item.node])
            {
                float cost = item.priority + edge.cost;
                if (cost >= field.costs[edge.index]) continue;
                field.costs[edge.index] = cost; field.next[edge.index] = item.node; open.Add(cost, edge.index);
            }
        }
        if (routeFields.Count >= 16) routeFields.Clear();
        if (!routeFields.TryGetValue(hash, out bucket)) routeFields[hash] = bucket = new List<RouteField>();
        bucket.Add(field); routeFieldBuilds++; return field;
        }
        finally { RecordPlanning("route field", timestamp); }
    }
    private int NearestNavigationPoint(Vector3 point, float radius, bool actualGrip = false)
    {
        EnsureNavigationIndex(); int nearest = -1;
        foreach (int i in NearbyNavigationPoints(point, navigationCells))
        {
            int trigger = ButtonSupportTrigger(navigationPoints[i]);
            if (actualGrip && trigger >= 0 && !ButtonSupportMatchesGrip(trigger, point - Vector3.up * .04f)) continue;
            float d = Vector3.Distance(point, navigationPoints[i]);
            if (d < radius) { radius = d; nearest = i; }
        }
        return nearest;
    }
    private bool TryPlanCachedStance(out bool found)
    {
        found = false;
        if (navigationGraph == null) return false;
        int nearest = NearestNavigationPoint(previousStance, .35f, true);
        if (nearest < 0) return false;
        string oldObjective = objective; var oldTrigger = triggerGoal;
        long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        var goals = NavigationGoals();
        RecordPlanning("stance goals", timestamp);
        objective = oldObjective; triggerGoal = oldTrigger;
        var field = GetRouteField(goals);
        availableHolds = navigationPoints.Count; goalHolds = goals.Count(g => g); reachableHolds = 0;
        int first = -1; float best = float.PositiveInfinity;
        foreach (var edge in navigationGraph[nearest])
        {
            if (IsRejectedStance(navigationPoints[edge.index])) continue;
            float cost = Vector3.Distance(previousStance, navigationPoints[edge.index]) + .3f + field.costs[edge.index];
            if (cost < best) { best = cost; first = edge.index; }
        }
        if (first < 0)
        { reachablePoints = new[] { previousStance }; goalPoints = navigationPoints.Where((p, i) => goals[i]).ToArray(); return true; }
        plannedStanceRoute.Clear();
        int current = first;
        while (current >= 0)
        {
            plannedStanceRoute.Add(navigationPoints[current]); reachableHolds++;
            if (goals[current]) { IsGoal(navigationPoints[current], current); break; }
            current = field.next[current];
        }
        stance = navigationPoints[first]; found = true; return true;
    }
    private bool[] NavigationGoals(TriggerTile recoveryTrigger = null, bool recovery = false)
    {
        int count = navigationPoints.Count;
        var result = new bool[count];
        int trigger = recoveryTrigger != null ? Array.IndexOf(triggers, recoveryTrigger) : -1;
        if (recovery && trigger >= 0)
        { for (int i = 0; i < count; i++) result[i] = navigationTriggers[i][trigger]; return result; }
        if (!recovery && planForTrigger && mechanismIntent != null)
        {
            trigger = Array.IndexOf(triggers, mechanismIntent);
            if (trigger < 0 || !NeedsTrigger(mechanismIntent)) return result;
            for (int i = 0; i < count; i++) result[i] = navigationTriggers[i][trigger] &&
                Vector3.Distance(navigationPoints[i], mechanismIntentAnchor) <= .16f;
            return result;
        }
        if (controlledDrop != null)
        {
            var required = RequiredDropGroup();
            if (required == null)
            { for (int i = 0; i < count; i++) result[i] = Vector3.Distance(navigationPoints[i], controlledDrop.sourcePoint) < .22f; }
            else
                for (int t = 0; t < triggers.Length; t++)
                    if (triggers[t].groupId == required.groupId && NeedsTrigger(triggers[t]))
                        for (int i = 0; i < count; i++) result[i] |= navigationTriggers[i][t];
            return result;
        }
        if (!recovery && planForTrigger)
        {
            foreach (int t in triggerOrder)
                if (NeedsTrigger(triggers[t])) for (int i = 0; i < count; i++) result[i] |= navigationTriggers[i][t];
            return result;
        }
        bool remaining = collectKeys && keys.Any(k => !k.IsCollected);
        if (!remaining) { Array.Copy(navigationFinish, result, count); return result; }
        int preferred = OrderedKey();
        for (int k = 0; k < keys.Length; k++)
        {
            if (keys[k].IsCollected || keyOrder.Length > 0 && k != preferred) continue;
            for (int i = 0; i < count; i++) result[i] |= navigationKeys[i][k] &&
                (recovery || KeyReturnAnchorAllowed(k, navigationPoints[i]));
        }
        return result;
    }
}
#endif
