#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private Bounds[][] returningGates;
    private int gateEvacuations;
    private readonly HashSet<string> gateRecoveryAttempts = new HashSet<string>();

    private bool GateSeparates(int group, Vector3 from, Vector3 to) =>
        preparationSolids.Any(s => s.group == group && SegmentIntersectsInterior(from, to, s.bounds, .02f));

    private bool TryReopenSeparatingGate()
    {
        if (!player.EditorTestGripped(0) || !player.EditorTestGripped(1)) return false;
        uint state = CurrentGroupMask();
        var previousGoal = triggerGoal;
        for (int g = 0; g < groups.Length; g++)
        {
            if (!groups[g].inverted || !GroupEnabled(g, state) ||
                !GateSeparates(g, player.padRb[0].position, player.padRb[1].position)) continue;
            foreach (var trigger in triggers.Where(t => t.groupId == groups[g].groupId && NeedsTrigger(t))
                .OrderBy(t => Enumerable.Range(0, 2).Min(p => Vector3.Distance(player.padRb[p].position, t.transform.position))))
            {
                string attempt = state + "/" + CollectedKeys + "/" + CurrentGripPoseKey() + "/" +
                    trigger.GetInstanceID() + "/" + trigger.ContactGeometryVersion;
                if (gateRecoveryAttempts.Contains(attempt)) continue;
                triggerGoal = trigger;
                if (!TryBeginTriggerTouch()) continue;
                gateRecoveryAttempts.Add(attempt);
                objective = "reopen separating gate " + trigger.groupId;
                return true;
            }
        }
        triggerGoal = previousGoal;
        return false;
    }

    private bool TryRenewSeparatingGate(Vector3 landing, float transferSeconds, string departure)
    {
        if (WindowAnchorPad < 0 || renewedDepartures.Contains(departure)) return false;
        var anchor = player.padRb[WindowAnchorPad].position;
        var rest = landing - Vector3.up * .04f;
        uint state = CurrentGroupMask();
        var previousGoal = triggerGoal;
        for (int g = 0; g < groups.Length; g++)
        {
            if (!groups[g].inverted || groups[g].activeWindow <= 0 || GroupEnabled(g, state) ||
                !GateSeparates(g, anchor, rest)) continue;
            var press = triggerPresses.LastOrDefault(p => p.group == groups[g].groupId);
            if (press == null) continue;
            // The passage is clear only after the trailing hand also crosses it.
            float reserve = transferSeconds + .45f + Vector3.Distance(anchor, rest) / 2.5f;
            float remaining = press.seconds + Mathf.Max(groups[g].activeWindow, groups[g].warningTime) - ElapsedSeconds;
            if (remaining >= reserve) continue;
            foreach (var trigger in triggers.Where(t => t.groupId == groups[g].groupId)
                .OrderBy(t => Vector3.Distance(anchor, t.transform.position)))
            {
                triggerGoal = trigger;
                if (!TryBeginTriggerTouch(true, reserve, true)) continue;
                resumeAfterRefresh = landing;
                renewedDepartures.Add(departure);
                objective = "renew gate " + trigger.groupId;
                return true;
            }
        }
        triggerGoal = previousGoal;
        return false;
    }
    private void CaptureReturningGates()
    {
        returningGates = groups.Select(g => g.inverted && g.crushOnReturn ?
            g.GetComponentsInChildren<Collider>(true).Select(FullBounds).ToArray() : System.Array.Empty<Bounds>()).ToArray();
    }
    private bool InsideReturningGate(int group, Vector3 point, float margin = 0)
    {
        foreach (var closed in returningGates[group])
        {
            var bounds = closed; bounds.Expand(margin * 2);
            if (bounds.Contains(point)) return true;
        }
        return false;
    }
    private bool TryEvacuateReturningGate()
    {
        using (new PlanningScope(this, "gate evacuation"))
        {
            uint state = CurrentGroupMask();
            for (int g = 0; g < groups.Length; g++)
            {
                if (returningGates[g].Length == 0 || GroupEnabled(g, state)) continue;
                var press = triggerPresses.LastOrDefault(p => p.group == groups[g].groupId);
                if (press == null) continue;
                float remaining = press.seconds + Mathf.Max(groups[g].activeWindow, groups[g].warningTime) - ElapsedSeconds;
                if (remaining > 2) continue;
                for (int pad = 0; pad < 2; pad++)
                {
                    if (!player.EditorTestGripped(pad) || !player.EditorTestGripped(1 - pad)) continue;
                    var from = player.padRb[pad].position; var anchor = player.padRb[1 - pad].position;
                    if (!InsideReturningGate(g, from)) continue;
                    foreach (var hold in NearbyLiveHolds(anchor, GripSearchReach).Where(p => InReach(anchor, Landing(p, pad)))
                        .OrderBy(p => Vector3.Distance(from, Landing(p, pad))))
                    {
                        var landing = Landing(hold, pad); var rest = landing - Vector3.up * .04f;
                        if (!PermanentSupportAt(landing) || IsRejectedStance(hold) ||
                            !CanMaintainGripPose(pad == 0 ? rest : anchor, pad == 1 ? rest : anchor)) continue;
                        bool safe = true;
                        for (int other = 0; other < groups.Length; other++)
                            if (!GroupEnabled(other, state) && InsideReturningGate(other, rest, .15f)) { safe = false; break; }
                        if (!safe) continue;
                        var path = TransferPath(pad, landing);
                        if (path == null) continue;
                        preparedTransfers.Clear(); preparedApproachTrigger = null; preparedApproach = null;
                        approachTravelTrigger = null; buttonSupportIntent = null; resumeAfterRefresh = null;
                        if (!StartRecoveredTransfer(pad, hold, landing, path, "clear returning gate " + groups[g].groupId)) continue;
                        if (phase == "drag") gateEvacuations++;
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
#endif
