#if UNITY_EDITOR
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private Vector3[] predictedHands;
    private TriggerTile aheadTrigger;
    private Vector3[] aheadHands;
    private uint aheadState;
    private uint aheadDependencies;
    private int lastAheadTrace = -1;
    private int aheadKeys, aheadPad;
    private Vector3 aheadTarget;
    private int lookAheadStarted, lookAheadUsed, lookAheadDiscarded;
    private Vector3 ApproachHand(int pad) => predictedHands != null ? predictedHands[pad] : player.padRb[pad].position;
    private bool ApproachGripped(int pad) => predictedHands != null || player.EditorTestGripped(pad);
    private void DiscardLookAhead()
    {
        if (aheadTrigger != null) lookAheadDiscarded++;
        aheadTrigger = null; aheadHands = null; predictedHands = null;
    }
    private bool ResumeLookAhead(TriggerTile trigger)
    {
        if (aheadTrigger != trigger) return false;
        if ((CurrentGroupMask() & aheadDependencies) != (aheadState & aheadDependencies) || CollectedKeys != aheadKeys ||
            !Enumerable.Range(0, 2).All(p => player.EditorTestGripped(p) && Vector3.Distance(player.padRb[p].position, aheadHands[p]) < .12f))
        { DiscardLookAhead(); return false; }
        aheadTrigger = null; aheadHands = null; predictedHands = null; lookAheadUsed++;
        phase = "approach"; phaseStarted = Time.time;
        return true;
    }
    private void AdvanceLookAhead()
    {
        if (!navigationStarted || finished || player == null) return;
        if (aheadTrigger != null && ((aheadState & aheadDependencies) != (CurrentGroupMask() & aheadDependencies) ||
            aheadKeys != CollectedKeys || !NeedsTrigger(aheadTrigger)))
            DiscardLookAhead();
        if (phase == "plan" && aheadTrigger != null) return;
        if (phase != "drag")
        { if (aheadTrigger != null) DiscardLookAhead(); return; }
        if (aheadTrigger != null && (movingPad != aheadPad || Vector3.Distance(target, aheadTarget) > .08f)) DiscardLookAhead();
        if (aheadTrigger == null)
        {
            var trigger = triggerGoal != null ? triggerGoal : mechanismIntent;
            if (lastAheadTrace == trace.Count || plannedStanceRoute.Count == 0 ||
                Vector3.Distance(stance, plannedStanceRoute[plannedStanceRoute.Count - 1]) > .16f) return;
            if (trigger == null || buttonSupportIntent == trigger || !ShouldPrepareMechanismApproach(trigger) || !NeedsTrigger(trigger) ||
                !player.EditorTestGripped(1 - movingPad)) return;
            var bounds = trigger.GetComponent<Collider>().bounds;
            float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
            var hands = new[] { player.padRb[0].position, player.padRb[1].position };
            hands[movingPad] = target - Vector3.up * .04f;
            if (!hands.Any(p => Vector3.Distance(p, bounds.center) <= span + bounds.extents.magnitude && bounds.center.y - p.y <= 1.65f)) return;
            aheadTrigger = trigger; aheadHands = hands; aheadState = CurrentGroupMask(); aheadKeys = CollectedKeys;
            aheadDependencies = Dependencies(bounds.min - Vector3.one * 3, bounds.max + Vector3.one * 3);
            lastAheadTrace = trace.Count;
            aheadPad = movingPad; aheadTarget = target; lookAheadStarted++;
            predictedHands = aheadHands;
            try { InitializeApproachCandidates(trigger); }
            finally { predictedHands = null; }
        }
        predictedHands = aheadHands;
        long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        try { AdvanceApproachEvaluation(); }
        finally { predictedHands = null; RecordPlanning("approach look ahead", timestamp); }
    }
}
#endif
