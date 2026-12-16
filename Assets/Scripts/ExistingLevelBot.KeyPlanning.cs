#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private IEnumerator keyEvaluation;
    private bool keyEvaluationChecked;
    private uint keyEvaluationState;
    private int keyEvaluationRevision, keyEvaluationKeys, keyEvaluationPresses, keyEvaluationGrips, keyEvaluationPad;
    private readonly Vector3[] keyEvaluationHands = new Vector3[2];
    private readonly bool[] keyEvaluationGripped = new bool[2];
    private int keyEvaluationGuardedKey, keyPlanningCancellations;
    private Vector3[] keyEvaluationReturnSupports;
    private sealed class PreparedKeyTouch
    {
        public int pad, key;
        public uint state;
        public Vector3 anchor, from, contact;
        public Vector3? returning;
        public KeyDescent descent;
        public KeyRenewal renewal;
        public KeyFinishPlan finish;
    }
    private PreparedKeyTouch postTriggerKeyTouch;
    private bool TryPreparedKeyTouch()
    {
        var prepared = postTriggerKeyTouch;
        if (prepared == null) return false;
        postTriggerKeyTouch = null;
        int pad = prepared.pad, anchorPad = 1 - pad;
        if (keys[prepared.key].IsCollected || prepared.state != CurrentGroupMask() ||
            !player.EditorTestGripped(anchorPad) || !player.EditorTestGripped(pad) ||
            Vector3.Distance(player.padRb[anchorPad].position, prepared.anchor) > .12f ||
            Vector3.Distance(player.padRb[pad].position, prepared.from) > .12f) return false;
        var from = player.padRb[pad].position; var anchor = player.padRb[anchorPad].position;
        var path = FindDragPath(from, prepared.contact, anchor);
        if (path == null) return false;
        float seconds = EstimateTransferSeconds(from, prepared.contact, path) + .15f;
        if (prepared.descent != null)
        {
            prepared.descent = PlanKeyDescent(pad, prepared.contact, seconds);
            if (prepared.descent == null) return false;
        }
        else if (prepared.returning.HasValue)
        {
            var returning = FindDragPath(prepared.contact, prepared.returning.Value, anchor);
            if (returning == null) return false;
            seconds += EstimateTransferSeconds(prepared.contact, prepared.returning.Value, returning) + .3f;
            if (prepared.finish != null && SupportWindowRemaining(prepared.returning.Value - Vector3.up * .04f) <=
                seconds + prepared.finish.afterReturnSeconds) return false;
        }
        if (!AnchorWindowAllows(pad, seconds, prepared.contact) || !player.EditorTestBeginDrag(pad, path[0])) return false;
        CancelKeyEvaluation(); preparedKeyReturn = prepared.returning; preparedKeyDescent = prepared.descent;
        QueueKeyFinish(pad, prepared.finish);
        movingPad = pad; touchKey = prepared.key; target = prepared.contact; dragPath = path; dragIndex = 0;
        objective = "touch key " + prepared.key;
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = pad, from = from, requested = target, objective = objective });
        phase = "touch"; phaseStarted = Time.time; reachedAt = -1;
        return true;
    }

    private void CaptureKeyEvaluationContext()
    {
        keyEvaluationState = CurrentGroupMask(); keyEvaluationRevision = collisionRevision;
        keyEvaluationKeys = CollectedKeys; keyEvaluationPresses = triggerPresses.Count;
        keyEvaluationGrips = successfulGrips; keyEvaluationPad = lastMovedPad;
        keyEvaluationGuardedKey = guardedKey; keyEvaluationReturnSupports = keyReturnSupports;
        for (int pad = 0; pad < 2; pad++)
        { keyEvaluationHands[pad] = player.padRb[pad].position; keyEvaluationGripped[pad] = player.EditorTestGripped(pad); }
    }
    private bool KeyEvaluationContextMatches()
    {
        if (keyEvaluationState != CurrentGroupMask() || keyEvaluationRevision != collisionRevision ||
            keyEvaluationKeys != CollectedKeys || keyEvaluationPresses != triggerPresses.Count ||
            keyEvaluationGrips != successfulGrips || keyEvaluationPad != lastMovedPad) return false;
        for (int pad = 0; pad < 2; pad++)
            if (keyEvaluationGripped[pad] != player.EditorTestGripped(pad) ||
                Vector3.Distance(keyEvaluationHands[pad], player.padRb[pad].position) > .04f) return false;
        return true;
    }
    private void CancelKeyEvaluation()
    {
        if (keyEvaluation != null)
        {
            (keyEvaluation as IDisposable)?.Dispose();
            guardedKey = keyEvaluationGuardedKey; keyReturnSupports = keyEvaluationReturnSupports;
            keyPlanningCancellations++;
        }
        keyEvaluation = null; keyEvaluationChecked = false;
    }
    private bool TryBeginKeyTouch()
    {
        if (!collectKeys || keys.All(k => k.IsCollected)) return false;
        if (TryPreparedKeyTouch()) return true;
        if (keyEvaluationChecked && KeyEvaluationContextMatches()) return false;
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        bool nearby = keys.Any(k => !k.IsCollected && k.GetComponent<Collider>() != null &&
            Enumerable.Range(0, 2).Any(p => player.EditorTestGripped(p) &&
                Vector3.Distance(player.padRb[p].position, k.GetComponent<Collider>().bounds.center) <=
                span + k.GetComponent<Collider>().bounds.extents.magnitude));
        if (!nearby) return false;
        CancelKeyEvaluation(); CaptureKeyEvaluationContext();
        keyEvaluation = EvaluateKeyTouch(); phase = "key-plan";
        AdvanceKeyEvaluation();
        return phase != "plan";
    }
    private void AdvanceKeyEvaluation()
    {
        using (new PlanningScope(this, "key planning slice"))
        {
            if (keyEvaluation == null || !KeyEvaluationContextMatches())
            { CancelKeyEvaluation(); phase = "plan"; return; }
            var budget = Stopwatch.StartNew();
            do
            {
                bool more = keyEvaluation.MoveNext();
                if (!more || phase != "key-plan")
                {
                    (keyEvaluation as IDisposable)?.Dispose(); keyEvaluation = null; keyEvaluationChecked = true;
                    if (phase == "key-plan") phase = "plan";
                    return;
                }
            }
            while (budget.Elapsed.TotalMilliseconds < 2);
        }
    }
    private IEnumerator PreparePermanentHandHolds()
    {
        if (permanentHolds != null && permanentHoldsRevision == collisionRevision) yield break;
        var points = new List<Vector3>();
        foreach (var point in EnumerateSingleHandPermanentHolds())
        { points.Add(point); yield return null; }
        permanentHolds = points.ToArray(); permanentHoldsRevision = collisionRevision;
    }
}
#endif
