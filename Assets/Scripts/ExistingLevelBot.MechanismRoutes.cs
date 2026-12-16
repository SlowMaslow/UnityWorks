#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private TriggerTile mechanismIntent;
    private Vector3 mechanismIntentAnchor;
    private TriggerTile buttonSupportIntent;
    private Vector3 buttonSupportIntentPoint;
    private Vector3 buttonSupportIntentExit;
    private readonly Dictionary<string, bool> buttonSupportTransfers = new Dictionary<string, bool>();
    private bool mechanismRouteUnavailable;
    [Serializable] public sealed class MechanismPlan
    {
        public float seconds;
        public int expansions;
        public bool found, limited, stale;
        public Vector3 source, destination;
        public string[] activations;
    }
    private readonly List<MechanismPlan> mechanismPlans = new List<MechanismPlan>();

    private float[] MechanismGoalEstimates()
    {
        var goals = new List<Bounds>();
        var dropGroup = RequiredDropGroup();
        if (optimisticFinishDistances != null)
        {
            if (controlledDrop == null)
                return collectKeys && keys.Any(k => !k.IsCollected) ?
                    MinimumOptimisticDistances(Enumerable.Range(0, keys.Length)
                        .Where(k => !keys[k].IsCollected && (keyOrder.Length == 0 || k == OrderedKey()))
                        .Select(k => optimisticKeyDistances[k])) : optimisticFinishDistances;
            if (dropGroup != null)
                return MinimumOptimisticDistances(Enumerable.Range(0, triggers.Length)
                    .Where(t => triggers[t].groupId == dropGroup.groupId).Select(t => optimisticTriggerDistances[t]));
        }
        if (controlledDrop != null)
        {
            if (dropGroup == null) goals.Add(new Bounds(controlledDrop.sourcePoint, Vector3.zero));
            else goals.AddRange(triggers.Where(t => t.groupId == dropGroup.groupId).Select(t => t.GetComponent<Collider>().bounds));
        }
        else if (collectKeys && keys.Any(k => !k.IsCollected))
            goals.AddRange(keys.Where((k, i) => !k.IsCollected && (keyOrder.Length == 0 || i == OrderedKey()))
                .Select(k => k.GetComponent<Collider>().bounds));
        else goals.Add(finishCollider.bounds);
        float contactReach = player.armLength * 2 + player.shoulderOffsetX * 2 + 1;
        return preparedNodes.Select(n => goals.Count == 0 ? 0 :
            Mathf.Max(0, goals.Min(g => Vector3.Distance(n.point, g.ClosestPoint(n.point))) - contactReach)).ToArray();
    }

    private sealed class MechanismRouteNode
    {
        public int node, trigger = -1, support = -1;
        public PreparedDrop drop;
        public uint state;
        public float cost;
        public MechanismRouteNode previous;
    }

    private ulong MechanismRouteKey(int node, uint state) => ((ulong)state << 32) | (uint)node;
    private bool BeginMechanismRoute()
    {
        if (mechanismRouteUnavailable || preparedNodes.Count == 0 || triggers.Length == 0) return false;
        mechanismIntent = null; triggerGoal = null;
        phase = "mechanism-route";
        StartCoroutine(SearchMechanismRoute());
        return true;
    }

    private IEnumerator SearchMechanismRoute(bool allowButtonSupports = true)
    {
        yield return null;
        var edges = preparedOutgoing;
        var buttonSupports = preparedButtonNodes;
        var distance = new Dictionary<ulong, float>();
        var estimates = MechanismGoalEstimates();
        var open = new SortedSet<Tuple<float, int, MechanismRouteNode>>();
        int sequence = 0;
        Action<MechanismRouteNode> enqueue = n =>
        {
            if (float.IsPositiveInfinity(estimates[n.node])) return;
            ulong key = MechanismRouteKey(n.node, n.state);
            if (distance.TryGetValue(key, out var old) && old <= n.cost) return;
            distance[key] = n.cost;
            open.Add(Tuple.Create(n.cost + estimates[n.node], sequence++, n));
        };
        uint initial = CurrentGroupMask();
        for (int pad = 0; pad < 2; pad++)
        {
            if (!player.EditorTestGripped(pad)) continue;
            var anchor = player.padRb[pad].position + Vector3.up * .04f;
            var nearby = Enumerable.Range(0, preparedNodes.Count).Where(i =>
                preparedNodes[i].variants[initial & preparedNodes[i].dependencies].valid &&
                (preparedNodes[i].supportTrigger < 0 || ButtonSupportMatchesGrip(preparedNodes[i].supportTrigger, player.padRb[pad].position)) &&
                Vector3.Distance(anchor, preparedNodes[i].point) < .35f).ToArray();
            foreach (int node in nearby) enqueue(new MechanismRouteNode
                { node = node, state = initial, cost = Vector3.Distance(anchor, preparedNodes[node].point) });
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        MechanismRouteNode solution = null;
        int expansions = 0;
        while (open.Count > 0 && expansions < 50000)
        {
            if (watch.Elapsed.TotalMilliseconds >= 3)
            {
                maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
                yield return null; watch.Restart();
            }
            var item = open.Min; open.Remove(item);
            var current = item.Item3;
            if (distance[MechanismRouteKey(current.node, current.state)] < current.cost) continue;
            expansions++;
            var profile = preparedNodes[current.node];
            var variant = profile.variants[current.state & profile.dependencies];
            var dropGroup = RequiredDropGroup();
            bool goal = controlledDrop != null ? dropGroup != null ?
                Enumerable.Range(0, triggers.Length).Any(t => triggers[t].groupId == dropGroup.groupId && variant.triggers[t]) :
                Vector3.Distance(profile.point, controlledDrop.sourcePoint) < .22f :
                collectKeys && keys.Any(k => !k.IsCollected) ?
                Enumerable.Range(0, keys.Length).Any(k => !keys[k].IsCollected &&
                    (keyOrder.Length == 0 || k == OrderedKey()) && variant.keys[k]) : variant.finish;
            if (goal) { solution = current; break; }
            foreach (var edge in edges[current.node])
            {
                if (!edge.passable.Contains(current.state & edge.dependencies)) continue;
                var next = preparedNodes[edge.to];
                if (!next.variants[current.state & next.dependencies].valid) continue;
                enqueue(new MechanismRouteNode { node = edge.to, state = current.state, previous = current,
                    cost = current.cost + Vector3.Distance(profile.point, next.point) + .3f });
            }
            foreach (var drop in preparedDrops[current.node])
                if (CanUsePreparedDrop(drop, current.state))
                    enqueue(new MechanismRouteNode { node = drop.to, state = current.state & ~(1u << drop.source),
                        drop = drop, previous = current, cost = current.cost + drop.cost });
            for (int t = 0; t < triggers.Length; t++)
            {
                if (!variant.triggers[t] || FailedTriggerFrom(triggers[t], profile.point)) continue;
                uint state = current.state;
                for (int g = 0; g < groups.Length; g++)
                    if (groups[g].groupId == triggers[t].groupId)
                        state = groups[g].inverted ? state & ~(1u << g) : state | (1u << g);
                if (state == current.state || !profile.variants[state & profile.dependencies].valid) continue;
                enqueue(new MechanismRouteNode { node = current.node, state = state, trigger = t, previous = current,
                    cost = current.cost + 1.6f });
                if (allowButtonSupports && variant.supportPresses[t])
                    foreach (int n in buttonSupports[t])
                    {
                        var support = preparedNodes[n];
                        if (!support.variants[state & support.dependencies].valid) continue;
                        foreach (var exitEdge in edges[n])
                        {
                            if (watch.Elapsed.TotalMilliseconds >= 3) { yield return null; watch.Restart(); }
                            var exit = preparedNodes[exitEdge.to];
                            if (exit.supportTrigger >= 0 || !exitEdge.passable.Contains(state & exitEdge.dependencies) ||
                                !exit.variants[state & exit.dependencies].valid) continue;
                            uint relevant = state & (profile.dependencies | support.dependencies | exitEdge.dependencies);
                            string transferKey = current.node + "/" + n + "/" + exitEdge.to + "/" + relevant;
                            bool clear = buttonSupportTransfers.TryGetValue(transferKey, out var saved) && saved;
                            if (!clear) continue;
                            enqueue(new MechanismRouteNode { node = exitEdge.to, state = state, trigger = t, support = n, previous = current,
                                cost = current.cost + 1.6f + Vector3.Distance(profile.point, support.point) +
                                    Vector3.Distance(support.point, exit.point) * 2 });
                        }
                    }
            }
        }
        maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        var actions = new List<MechanismRouteNode>();
        for (var n = solution; n != null; n = n.previous) if (n.trigger >= 0 || n.drop != null) actions.Add(n);
        var origin = solution;
        while (origin != null && origin.previous != null) origin = origin.previous;
        var liveState = CurrentGroupMask();
        bool stale = origin != null && (!preparedNodes[origin.node].variants[liveState & preparedNodes[origin.node].dependencies].valid ||
            !Enumerable.Range(0, 2).Any(p => player.EditorTestGripped(p) &&
                Vector3.Distance(player.padRb[p].position + Vector3.up * .04f, preparedNodes[origin.node].point) < .35f));
        mechanismPlans.Add(new MechanismPlan { seconds = ElapsedSeconds, expansions = expansions,
            found = solution != null, limited = solution == null && open.Count > 0, stale = stale,
            source = origin == null ? Vector3.zero : preparedNodes[origin.node].point,
            destination = solution == null ? Vector3.zero : preparedNodes[solution.node].point,
            activations = actions.AsEnumerable().Reverse().Select(a => a.drop != null ?
                "drop " + groups[a.drop.source].groupId + ">" + groups[a.drop.landing].groupId : triggers[a.trigger].groupId).ToArray() });
        if (solution == null && !allowButtonSupports)
        { StartCoroutine(SearchMechanismRoute(true)); yield break; }
        if (stale) { phase = "plan"; phaseStarted = Time.time; yield break; }
        if (actions.Count > 0)
        {
            var first = actions[actions.Count - 1];
            if (first.drop != null)
            {
                controlledDrop = new ControlledDrop { source = groups[first.drop.source], landing = groups[first.drop.landing],
                    sourcePoint = preparedNodes[first.previous.node].point, score = first.cost };
                mechanismIntent = null; buttonSupportIntent = null; triggerGoal = null;
                objective = "prepare controlled drop";
                phase = "plan"; phaseStarted = Time.time; yield break;
            }
            mechanismIntent = triggers[first.trigger];
            mechanismIntentAnchor = preparedNodes[first.previous.node].point;
            buttonSupportIntent = first.support >= 0 ? mechanismIntent : null;
            buttonSupportIntentPoint = first.support >= 0 ? preparedNodes[first.support].point : Vector3.zero;
            buttonSupportIntentExit = preparedNodes[first.node].point;
            objective = "prepare group " + mechanismIntent.groupId;
        }
        else mechanismRouteUnavailable = true;
        phase = "plan"; phaseStarted = Time.time;
    }
}
#endif
