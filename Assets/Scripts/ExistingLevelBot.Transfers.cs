#if UNITY_EDITOR
using System.Collections.Generic;
using System.Collections;
using System;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class TransferHistory
    {
        public readonly HashSet<string> poses = new HashSet<string>();
        public readonly HashSet<string> rejected = new HashSet<string>();
    }
    private readonly Dictionary<uint, TransferHistory> transferHistory = new Dictionary<uint, TransferHistory>();
    private HashSet<string> visitedGripPoses = new HashSet<string>();
    private HashSet<string> rejectedTransfers = new HashSet<string>();
    private uint historyState;
    private HashSet<string> attemptedHistory;
    private string attemptedTransfer;
    private int historyKeys = -1;
    public int repeatTransfersRejected;
    private struct PreparedTransfer
    {
        public int pad;
        public Vector3 hold;
        public string signature;
    }
    private readonly HashSet<string> failedPreparedSequences = new HashSet<string>();
    private string activePreparedSequence;
    private readonly Queue<PreparedTransfer> preparedTransfers = new Queue<PreparedTransfer>();
    private uint preparedTransferState;
    private float[] transferRouteCosts;
    private GripRecord observedDragRecord;
    private Vector3 observedDragPosition;
    private void ObserveDragTravel(Vector3 position)
    {
        if (trace.Count == 0) return;
        var record = trace[trace.Count - 1];
        if (record.pad != movingPad) return;
        if (record != observedDragRecord) { observedDragRecord = record; observedDragPosition = record.from; }
        record.travelledDistance += Vector3.Distance(observedDragPosition, position);
        observedDragPosition = position;
    }
    private float EstimatedTravelDistance(Vector3 from, List<Vector3> path)
    {
        if (!fastInput) return PathLength(from, path);
        float distance = 0;
        for (int i = 0; i < path.Count; i++)
        {
            int next = i;
            var start = Clear(from) ? from : from + Vector3.up * .04f;
            for (int j = path.Count - 1; j > i; j--)
                if (SegmentClear(start, path[j]) && ButtonSupportSegmentClear(start, path[j])) { next = j; break; }
            distance += Vector3.Distance(from, path[next]); from = path[next]; i = next;
        }
        return distance;
    }

    private IEnumerator BuildTransferRouteCosts(TriggerTile routeTrigger)
    {
        var goals = NavigationGoals(routeTrigger, true);
        transferRouteCosts = GetRouteField(goals).costs;
        yield break;
    }
    private float TransferRouteCost(Vector3 point)
    {
        int nearest = NearestNavigationPoint(point, .36f);
        return nearest < 0 ? float.PositiveInfinity : transferRouteCosts[nearest] + Vector3.Distance(point, navigationPoints[nearest]);
    }

    private bool ContinuePreparedTransfer()
    {
        using (new PlanningScope(this, "prepared transfer"))
        {
            if (preparedTransfers.Count == 0) return false;
            if (CurrentGroupMask() != preparedTransferState)
            { preparedTransfers.Clear(); return false; }
            var step = preparedTransfers.Dequeue();
            if (!player.EditorTestGripped(1 - step.pad))
            { preparedTransfers.Clear(); return false; }
            var landing = Landing(step.hold, step.pad);
            var path = TransferPath(step.pad, landing);
            if (path != null && StartRecoveredTransfer(step.pad, step.hold, landing, path, "complete prepared transfer", step.signature)) return true;
            if (step.signature != null) failedPreparedSequences.Add(step.signature);
            preparedTransfers.Clear();
            return false;
        }
    }

    private static string GripPointKey(Vector3 point) => Mathf.RoundToInt(point.x * 20) + "," + Mathf.RoundToInt(point.y * 20);
    private static string GripPoseKey(Vector3 left, Vector3 right) => GripPointKey(left) + "/" + GripPointKey(right);
    private string CurrentGripPoseKey() => GripPoseKey(player.padRb[0].position, player.padRb[1].position);
    private void ResetTransferHistory()
    {
        if (historyKeys != CollectedKeys) transferHistory.Clear();
        historyKeys = CollectedKeys;
        historyState = CurrentGroupMask();
        if (!transferHistory.TryGetValue(historyState, out var history))
            transferHistory[historyState] = history = new TransferHistory();
        visitedGripPoses = history.poses; rejectedTransfers = history.rejected;
    }
    private void EnsureTransferContext()
    {
        if (historyKeys != CollectedKeys || historyState != CurrentGroupMask()) ResetTransferHistory();
    }
    private void RememberGripPose()
    {
        EnsureTransferContext();
        visitedGripPoses.Add(CurrentGripPoseKey());
        RecordGripProgress();
    }
    private bool IsRejectedStance(Vector3 destination)
    {
        EnsureTransferContext();
        return rejectedTransfers.Contains(CurrentGripPoseKey() + ">" + GripPointKey(destination));
    }
    private void RejectStance(Vector3 destination)
    {
        EnsureTransferContext();
        rejectedTransfers.Add(CurrentGripPoseKey() + ">" + GripPointKey(destination));
    }
    private void RememberTransferAttempt()
    {
        EnsureTransferContext();
        attemptedHistory = rejectedTransfers;
        attemptedTransfer = CurrentGripPoseKey() + ">" + GripPointKey(stance);
    }
    private void RejectInterruptedTransfer()
    {
        RejectApproachPositioning();
        if (activePreparedSequence != null) failedPreparedSequences.Add(activePreparedSequence);
        foreach (var step in preparedTransfers)
            if (step.signature != null) failedPreparedSequences.Add(step.signature);
        activePreparedSequence = null;
        preparedTransfers.Clear();
        dynamicGripTarget = null;
        preparedApproachTrigger = null;
        if (attemptedHistory != null && attemptedTransfer != null) attemptedHistory.Add(attemptedTransfer);
        attemptedHistory = null; attemptedTransfer = null;
    }
    private List<Vector3> TransferPath(int pad, Vector3 landing)
    {
        EnsureTransferContext();
        var resting = landing - Vector3.up * .04f;
        var left = pad == 0 ? resting : player.padRb[0].position;
        var right = pad == 1 ? resting : player.padRb[1].position;
        if (!CanMaintainGripPose(left, right)) return null;
        if (Vector3.Distance(resting, player.padRb[pad].position) < .06f || visitedGripPoses.Contains(GripPoseKey(left, right)))
        { repeatTransfersRejected++; return null; }
        return FindDragPath(player.padRb[pad].position, landing, player.padRb[1 - pad].position);
    }
    private void BeginTransferRecovery(int trailingPad, Vector3 requestedStance)
    {
        phase = "transfer-recovery";
        StartCoroutine(RecoverTransfer(trailingPad, requestedStance));
    }
    private IEnumerator RecoverTransfer(int trailingPad, Vector3 requestedStance)
    {
        yield return null;
        uint state = CurrentGroupMask();
        yield return BuildTransferRouteCosts(triggerGoal != null ? triggerGoal : mechanismIntent);
        if (CurrentGroupMask() != state) { phase = "plan"; phaseStarted = Time.time; yield break; }
        var holds = Holds();
        var costs = new Dictionary<Vector3, float>();
        Func<Vector3, float> routeCost = p =>
        {
            if (!costs.TryGetValue(p, out var value)) costs[p] = value = TransferRouteCost(p);
            return value;
        };
        float originCost = Mathf.Min(TransferRouteCost(player.padRb[0].position), TransferRouteCost(player.padRb[1].position));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Vector3 bestHold = Vector3.zero;
        Vector3 bestExit = Vector3.zero;
        int bestPad = -1;
        int bestExitPad = -1;
        string bestSignature = null;
        string originPose = ProgressPointKey(player.padRb[0].position) + "/" + ProgressPointKey(player.padRb[1].position);
        float bestCost = float.PositiveInfinity;
        foreach (int pad in new[] { trailingPad, 1 - trailingPad })
        {
        int second = 1 - pad;
        if (!player.EditorTestGripped(second)) continue;
        var anchor = player.padRb[second].position;
        var candidates = holds.Where(p => InReach(anchor, Landing(p, pad)) && !IsRejectedStance(p) && !float.IsPositiveInfinity(routeCost(p)))
            .OrderBy(p => routeCost(p) * .25f + Vector3.Distance(player.padRb[pad].position, p)).Take(16).ToArray();
        foreach (var candidate in candidates)
        {
            if (watch.Elapsed.TotalMilliseconds >= 3)
            {
                maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
                yield return null; watch.Restart();
            }
            if (CurrentGroupMask() != state || !player.EditorTestGripped(second)) break;
            var landing = Landing(candidate, pad);
            var stagingPath = TransferPath(pad, landing);
            if (stagingPath == null) continue;
            float stagingSeconds = EstimateTransferSeconds(player.padRb[pad].position, landing, stagingPath) + .2f;
            if (SupportWindowRemaining(anchor, second) <= stagingSeconds + .18f) continue;
            var requestedLanding = Landing(requestedStance, pad);
            var requestedLeft = pad == 0 ? requestedLanding : anchor;
            var requestedRight = pad == 1 ? requestedLanding : anchor;
            if (pad == trailingPad && Vector3.Distance(landing, requestedLanding) > .12f && InReach(anchor, requestedLanding) &&
                CanMaintainGripPose(requestedLeft, requestedRight))
            {
                string signature = CollectedKeys + "/" + state + "/" + originPose + "/" + pad + ":" +
                    ProgressPointKey(candidate) + ">same:" + ProgressPointKey(requestedStance);
                var followUp = failedPreparedSequences.Contains(signature) ? null :
                    FindDragPath(landing - Vector3.up * .04f, requestedLanding, anchor);
                if (followUp != null)
                {
                    float cost = TransferRouteCost(requestedStance) + PathLength(player.padRb[pad].position, stagingPath) * .35f +
                        PathLength(landing - Vector3.up * .04f, followUp) * .35f + ExpiringSupportPenalty(requestedLanding);
                    if (cost < bestCost)
                    {
                        bestCost = cost; bestHold = candidate; bestExit = requestedStance; bestPad = pad;
                        bestExitPad = pad; bestSignature = signature;
                    }
                }
            }
            foreach (var exit in holds.Where(p => InReach(landing - Vector3.up * .04f, Landing(p, second)) &&
                (routeCost(p) < originCost - .1f || second == trailingPad && Vector3.Distance(p, requestedStance) < .35f))
                .OrderBy(routeCost).Take(8))
            {
                if (watch.Elapsed.TotalMilliseconds >= 3)
                {
                    maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
                    yield return null; watch.Restart();
                }
                if (CurrentGroupMask() != state || !player.EditorTestGripped(second)) break;
                var exitLanding = Landing(exit, second);
                string signature = CollectedKeys + "/" + state + "/" + originPose + "/" + pad + ":" +
                    ProgressPointKey(candidate) + ">" + ProgressPointKey(exit);
                if (failedPreparedSequences.Contains(signature)) continue;
                var left = pad == 0 ? landing : exitLanding;
                var right = pad == 1 ? landing : exitLanding;
                if (!CanMaintainGripPose(left, right)) continue;
                if (visitedGripPoses.Contains(GripPoseKey(left - Vector3.up * .04f, right - Vector3.up * .04f))) continue;
                var exitPath = FindDragPath(anchor, exitLanding, landing - Vector3.up * .04f);
                if (exitPath == null) continue;
                if (SupportWindowRemaining(landing - Vector3.up * .04f) <= stagingSeconds +
                    EstimateTransferSeconds(anchor, exitLanding, exitPath) + .2f) continue;
                float cost = routeCost(exit) + PathLength(player.padRb[pad].position, stagingPath) * .35f +
                    PathLength(anchor, exitPath) * .35f + ExpiringSupportPenalty(landing) + ExpiringSupportPenalty(exitLanding);
                if (cost >= bestCost) continue;
                bestCost = cost; bestHold = candidate; bestExit = exit; bestPad = pad; bestExitPad = second; bestSignature = signature;
            }
        }
        }
        maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        if (CurrentGroupMask() == state && bestPad >= 0 && player.EditorTestGripped(1 - bestPad))
        {
            var landing = Landing(bestHold, bestPad);
            var path = TransferPath(bestPad, landing);
            preparedTransferState = state;
            preparedTransfers.Enqueue(new PreparedTransfer { pad = bestExitPad, hold = bestExit, signature = bestSignature });
            if (path != null && StartRecoveredTransfer(bestPad, bestHold, landing, path, "prepare two-hand transfer", bestSignature)) yield break;
            preparedTransfers.Clear();
        }
        if (TryReopenSeparatingGate()) yield break;
        RejectStance(requestedStance);
        if (!player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
        else { phase = "plan"; phaseStarted = Time.time; }
    }
    private bool StartRecoveredTransfer(int pad, Vector3 center, Vector3 landing, List<Vector3> path, string reason, string sequence = null)
    {
        float reserve = EstimateTransferSeconds(player.padRb[pad].position, landing, path) + .35f;
        if (preparedTransfers.Count > 0 && preparedTransfers.Peek().pad == pad)
        {
            var next = Landing(preparedTransfers.Peek().hold, pad);
            var nextPath = FindDragPath(landing - Vector3.up * .04f, next, player.padRb[1 - pad].position);
            if (nextPath != null) reserve += EstimateTransferSeconds(landing - Vector3.up * .04f, next, nextPath) + .1f;
        }
        if (TryRefreshTransferWindow(landing, reserve, pad))
        {
            if (phase == "trigger" && preparedTransfers.Count > 0 && preparedTransfers.Peek().pad == pad)
                resumeAfterRefresh = Landing(preparedTransfers.Peek().hold, pad);
            preparedTransfers.Clear(); return true;
        }
        if (!AnchorWindowAllows(pad, reserve, landing) || !player.EditorTestBeginDrag(pad, path[0])) return false;
        activePreparedSequence = sequence;
        dynamicGripTarget = MovingGripSurface(landing);
        movingPad = pad; stance = center; target = landing; dragPath = path; dragIndex = 0;
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = pad, from = player.padRb[pad].position,
            requested = landing, objective = reason });
        RememberTransferAttempt(); phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
        return true;
    }
    private float EstimateTransferSeconds(Vector3 from, Vector3 to, List<Vector3> path)
    {
        float rise = to.y - from.y;
        float distance = EstimatedTravelDistance(from, path);
        var samples = trace.Where(r => r.durationSeconds > 0 &&
            r.travelledDistance > .2f && Vector3.Distance(r.actual, r.requested) < .16f &&
            !r.objective.StartsWith("press group") && !r.objective.StartsWith("touch key") &&
            Mathf.Abs((r.requested.y - r.from.y) - rise) < .6f)
            .Reverse().Take(6).ToArray();
        float fallback = .4f + distance / 2.5f + Mathf.Max(0, rise - 1f) * 1.2f;
        if (samples.Length == 0) return fallback;
        var rates = samples.Select(r => (r.durationSeconds - r.settleSeconds) / r.travelledDistance).OrderBy(r => r).ToArray();
        // Estimate the observed pace, with one settling allowance per move.
        // Compounding an upper percentile and a multiplier on every leg can
        // reject a complete key/return/renewal cycle that fits the native timer.
        float rate = (rates[(rates.Length - 1) / 2] + rates[rates.Length / 2]) * .5f;
        float learned = distance * rate + .12f;
        return samples.Length >= 3 ? learned : Mathf.Max(fallback, learned);
    }
}
#endif
