#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class KeyRenewal
    {
        public TriggerTile trigger;
        public int anchorPad;
        public Vector3 anchor, freeHand;
        public float seconds;
    }
    private KeyRenewal pendingKeyRenewal;
    private readonly HashSet<string> keyWindowRenewals = new HashSet<string>();
    private float ForecastSupportRemaining(Vector3 point, int renewedGroup, float renewedRemaining) =>
        renewedGroup >= 0 && TimedSupportGroup(point) == renewedGroup ? renewedRemaining : SupportWindowRemaining(point);
    private sealed class KeyFinishPlan
    {
        public Vector3 returning;
        public List<Vector3> path;
        public KeyRenewal renewal;
        public Vector3? exit;
        public float afterReturnSeconds;
    }
    private IEnumerable<KeyFinishPlan> KeyFinishPlans(int pad, Vector3 anchor, Vector3 contact, float beforeReturn,
        int renewedGroup = -1, float renewedRemaining = 0)
    {
        var returns = SingleHandPermanentHolds().Where(p => InReach(anchor, p))
            .OrderBy(p => Vector3.Distance(p, contact))
            .Concat(new[] { player.padRb[pad].position + Vector3.up * .04f })
            .Concat(NearbyPostTriggerLandings(anchor, pad)).Distinct().ToArray();
        foreach (var returning in returns)
        {
            yield return null;
            var rest = returning - Vector3.up * .04f;
            if (!CanMaintainGripPose(pad == 0 ? rest : anchor, pad == 1 ? rest : anchor)) continue;
            var path = FindDragPath(contact, returning, anchor);
            if (path == null) continue;
            float before = beforeReturn + EstimateTransferSeconds(contact, returning, path) + .2f;
            if (ForecastSupportRemaining(anchor, renewedGroup, renewedRemaining) <= before) continue;
            if (IsPermanentHold(returning))
            { yield return new KeyFinishPlan { returning = returning, path = path }; yield break; }
            foreach (var exit in SingleHandPermanentHolds().Where(p => InReach(rest, p))
                .OrderBy(p => Vector3.Distance(p, anchor)))
            {
                yield return null;
                var exitRest = exit - Vector3.up * .04f;
                if (!CanMaintainGripPose(pad == 0 ? rest : exitRest, pad == 1 ? rest : exitRest)) continue;
                var escape = FindDragPath(anchor, exit, rest);
                if (escape == null) continue;
                float after = EstimateTransferSeconds(anchor, exit, escape) + .2f;
                if (ForecastSupportRemaining(rest, renewedGroup, renewedRemaining) <= before + after) continue;
                yield return new KeyFinishPlan { returning = returning, path = path, exit = exit, afterReturnSeconds = after };
                yield break;
            }
            var renewal = PlanKeyRenewal(pad, rest, anchor, before, renewedGroup, renewedRemaining);
            if (renewal == null) continue;
            yield return new KeyFinishPlan { returning = returning, path = path, renewal = renewal, afterReturnSeconds = renewal.seconds };
            yield break;
        }
    }
    private void QueueKeyFinish(int pad, KeyFinishPlan finish)
    {
        preparedTransfers.Clear(); pendingKeyRenewal = finish != null ? finish.renewal : null;
        if (finish == null || !finish.exit.HasValue) return;
        preparedTransferState = CurrentGroupMask();
        preparedTransfers.Enqueue(new PreparedTransfer { pad = 1 - pad, hold = finish.exit.Value });
    }
    private KeyRenewal PlanKeyRenewal(int anchorPad, Vector3 anchor, Vector3 freeHand, float beforeSeconds,
        int renewedGroup = -1, float renewedRemaining = 0)
    {
        int group = TimedSupportGroup(anchor);
        if (group < 0) return null;
        foreach (var trigger in triggers.Where(t => t.groupId == groups[group].groupId))
        {
            var collider = trigger.GetComponent<Collider>();
            if (!trigger.isActiveAndEnabled || collider == null || !collider.enabled) continue;
            foreach (var contact in TouchPoints(collider, anchor))
            {
                var path = FindTouchPath(freeHand, contact, anchor);
                if (path == null) continue;
                var touch = PathToFirstContact(freeHand, path, collider);
                float seconds = EstimateTransferSeconds(freeHand, touch[touch.Count - 1], touch) + .2f;
                float remaining = group == renewedGroup ? renewedRemaining : GroupWindowRemaining(group);
                if (remaining <= beforeSeconds + seconds) continue;
                return new KeyRenewal { trigger = trigger, anchorPad = anchorPad, anchor = anchor,
                    freeHand = freeHand, seconds = seconds };
            }
        }
        return null;
    }
    private IEnumerable<bool> RenewForKeyCycle(int pad, int key, Vector3 anchor, Vector3 contact, float outgoing)
    {
        int group = TimedSupportGroup(anchor, 1 - pad);
        if (group < 0) yield break;
        string attempt = key + "/" + group + "/" + GripPoseKey(player.padRb[0].position, player.padRb[1].position);
        if (keyWindowRenewals.Contains(attempt)) yield break;
        var from = player.padRb[pad].position;
        var landing = from + Vector3.up * .04f;
        foreach (var trigger in triggers.Where(t => t.groupId == groups[group].groupId))
        {
            var collider = trigger.GetComponent<Collider>();
            if (!trigger.isActiveAndEnabled || collider == null || !collider.enabled || Touches(collider, from)) continue;
            foreach (var point in TouchPoints(collider, anchor))
            {
                yield return false;
                var pressing = FindTouchPath(from, point, anchor);
                if (pressing == null) continue;
                pressing = PathToFirstContact(from, pressing, collider);
                var pressed = pressing[pressing.Count - 1];
                if (GroupWindowRemaining(group) <= EstimateTransferSeconds(from, pressed, pressing) + .2f) continue;
                var back = FindTouchPath(pressed, landing, anchor);
                if (back == null) continue;
                float before = EstimateTransferSeconds(pressed, landing, back) + .1f + outgoing + .15f;
                bool viable = false;
                foreach (var finish in KeyFinishPlans(pad, anchor, contact, before, group, GroupWindowDuration(group)))
                { yield return false; if (finish != null) { viable = true; break; } }
                if (!viable) continue;
                var oldGoal = triggerGoal;
                int oldAnchor = refreshAnchorPad;
                triggerGoal = trigger; refreshAnchorPad = 1 - pad;
                bool startedAction;
                try { startedAction = TryBeginTriggerTouch(true, 2, true); }
                finally { refreshAnchorPad = oldAnchor; }
                if (!startedAction) { triggerGoal = oldGoal; continue; }
                keyWindowRenewals.Add(attempt); resumeAfterRefresh = landing;
                objective = "renew before key round trip " + trigger.groupId;
                yield return true; yield break;
            }
        }
    }
    private bool TryKeyRenewal()
    {
        var plan = pendingKeyRenewal;
        if (plan == null) return false;
        pendingKeyRenewal = null;
        if (plan.trigger == null || !player.EditorTestGripped(plan.anchorPad) || !player.EditorTestGripped(1 - plan.anchorPad) ||
            Vector3.Distance(player.padRb[plan.anchorPad].position, plan.anchor) > .15f ||
            Vector3.Distance(player.padRb[1 - plan.anchorPad].position, plan.freeHand) > .15f) return false;
        var oldGoal = triggerGoal; int oldAnchor = refreshAnchorPad;
        refreshAnchorPad = plan.anchorPad; triggerGoal = plan.trigger;
        bool started;
        try { started = TryBeginTriggerTouch(true, 2, true); }
        finally { refreshAnchorPad = oldAnchor; }
        if (started) { objective = "renew after key " + plan.trigger.groupId; return true; }
        triggerGoal = oldGoal;
        return false;
    }
}
#endif
