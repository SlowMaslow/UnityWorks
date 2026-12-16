#if UNITY_EDITOR
using UnityEngine;
using System.Collections.Generic;

public sealed partial class ExistingLevelBot
{
    private int cursorCorrections, unsafeInputsRejected;
    private int stretchInterruptions;
    private Bounds[] cursorContactBounds = System.Array.Empty<Bounds>();

    private void FixedUpdate()
    {
        if (!navigationStarted || finished || player == null || player.EditorTestBroken || !player.breakEnabled ||
            player.EditorTestDraggingPad != movingPad || movingPad < 0 ||
            player.EditorTestBreakTimer <= 0 || player.EditorTestBreakTimer < player.breakHoldTime - Time.fixedDeltaTime * 2) return;
        float threshold = player.armLength * player.breakFactor;
        if (Vector3.Distance(player.EditorTestShoulder(0), player.padRb[0].position) <= threshold ||
            Vector3.Distance(player.EditorTestShoulder(1), player.padRb[1].position) <= threshold) return;
        stretchInterruptions++;
        StopAllCoroutines();
        CancelPostTriggerExit();
        if (phase == "trigger" && !triggerTouched) RejectTriggerAttempt();
        else RejectInterruptedTransfer();
        buttonSupportIntent = null;
        player.EditorTestRelease(movingPad);
        if (trace.Count > 0) trace[trace.Count - 1].actual = player.padRb[movingPad].position;
        if (!player.EditorTestGripped(0) && !player.EditorTestGripped(1)) EnterFall();
        else
        {
            lastMovedPad = player.EditorTestGripped(movingPad) ? movingPad : 1 - movingPad;
            RememberGripPose(); phase = "plan"; phaseStarted = Time.time; reachedAt = -1;
        }
    }

    private bool TrySafeCursor(Vector3 pad, Vector3 requested, out Vector3 cursor)
    {
        cursor = requested;
        bool previous = avoidButtonContacts;
        var previousBounds = buttonContactBounds;
        var contacts = ChangingButtonContacts();
        if (cursorContactBounds.Length != contacts.Length) cursorContactBounds = new Bounds[contacts.Length];
        avoidButtonContacts = true; buttonContactBounds = cursorContactBounds;
        float drift = (player.bodyRb.linearVelocity.magnitude +
            Mathf.Abs(player.bodyRb.angularVelocity.z) * player.shoulderOffsetX) * Time.fixedDeltaTime + .008f;
        for (int i = 0; i < buttonContactBounds.Length; i++)
        {
            var bounds = contacts[i]; bounds.Expand(drift * 2);
            buttonContactBounds[i] = bounds;
        }
        try
        {
            var shoulder = player.EditorTestShoulder(movingPad);
            if (CursorStepClear(pad, requested)) return true;
            float best = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < 32; i++)
            {
                float angle = i * Mathf.PI * 2 / 32;
                var candidate = shoulder + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * player.armLength;
                if (!CursorStepClear(pad, candidate)) continue;
                var next = player.EditorTestPredictDragPosition(movingPad, candidate);
                float score = (next - requested).sqrMagnitude;
                if (score >= best) continue;
                best = score; cursor = candidate; found = true;
            }
            if (found) cursorCorrections++; else unsafeInputsRejected++;
            return found;
        }
        finally { avoidButtonContacts = previous; buttonContactBounds = previousBounds; }
    }

    private bool CursorStepClear(Vector3 pad, Vector3 cursor)
    {
        var next = player.EditorTestPredictDragPosition(movingPad, cursor);
        return SegmentClear(pad, next) || !Clear(pad) &&
            (ContactEscapeClear(pad, next) || SharedContactEscapeClear(pad, next));
    }

    private bool SharedContactEscapeClear(Vector3 from, Vector3 to)
    {
        var contacts = new List<Bounds>();
        float initialDepth = 0;
        foreach (var solid in solidBounds)
        {
            var shell = solid; shell.Expand((player.EditorTestPadRadius + .008f) * 2);
            if (!shell.Contains(from)) continue;
            contacts.Add(shell); initialDepth += ShellDepth(shell, from);
        }
        if (contacts.Count < 2) return false;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / .02f));
        for (int i = 1; i <= steps; i++)
        {
            var point = Vector3.Lerp(from, to, (float)i / steps);
            float depth = 0;
            foreach (var solid in solidBounds)
            {
                var shell = solid; shell.Expand((player.EditorTestPadRadius + .008f) * 2);
                if (!shell.Contains(point)) continue;
                if (!shell.Contains(from)) return false;
                depth += ShellDepth(shell, point);
            }
            if (depth > initialDepth + .001f) return false;
            foreach (var contact in buttonContactBounds)
            {
                var shell = contact; shell.Expand((player.EditorTestPadRadius + .008f) * 2);
                if (shell.Contains(point) && (!shell.Contains(from) || ShellDepth(shell, point) > ShellDepth(shell, from) + .001f))
                    return false;
            }
        }
        return true;
    }
}
#endif
