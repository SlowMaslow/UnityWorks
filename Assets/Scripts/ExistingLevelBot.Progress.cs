#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    [Serializable] public sealed class SupportUse
    {
        public string group;
        public int pad;
        public float seconds;
        public Vector3 position;
    }
    [Serializable] public sealed class MechanismSetting
    {
        public string group;
        public bool inverted;
        public float windowSeconds;
    }
    [Serializable] private sealed class ProgressSnapshot
    {
        public int level, keys, totalKeys, grips, distinctPoses;
        public string phase, objective;
        public float seconds, idleSeconds, fps, worstFrameMilliseconds;
        public float preparationProgress;
        public bool completed, passed;
        public PlanningMetric[] planningMetrics;
        public PhaseMetric[] phaseMetrics;
    }
    private readonly HashSet<string> progressPoses = new HashSet<string>();
    private readonly List<SupportUse> supportUses = new List<SupportUse>();
    private float lastProgressAt, nextProgressWrite;
    private int distinctGripPoses;
    private int interruptedDrags, automaticGrips;
    private int fallEpisodes, fallRecoveries;
    private void EnterFall()
    {
        CancelKeyEvaluation();
        CancelPostTriggerExit();
        preparedKeyDescent = null;
        postTriggerKeyTouch = null;
        pendingKeyRenewal = null;
        preparedTransfers.Clear();
        resumeAfterRefresh = null; preparedKeyReturn = null;
        if (phase != "fall") fallEpisodes++;
        phase = "fall"; phaseStarted = Time.time; reachedAt = -1;
    }
    private void CompleteGrip()
    {
        activePreparedSequence = null;
        dynamicGripTarget = null;
        attemptedHistory = null; attemptedTransfer = null;
        successfulGrips++; lastMovedPad = movingPad; RememberGripPose();
        var record = trace[trace.Count - 1];
        ObserveDragTravel(player.padRb[movingPad].position);
        record.durationSeconds = Time.time - phaseStarted;
        record.settleSeconds = reachedAt >= phaseStarted ? Time.time - reachedAt : 0;
        record.actual = player.padRb[movingPad].position; record.keys = CollectedKeys;
        if (Vector3.Distance(record.actual, record.requested) > .16f) preparedTransfers.Clear();
        half++;
        phase = win.WinValue >= 2 && (!collectKeys || CollectedKeys == TotalKeys) ? "finish" : alternatingHands ? "plan" : half < 2 ? "next" : "plan";
        phaseStarted = Time.time;
    }
    private static string ProgressPointKey(Vector3 p) => Mathf.RoundToInt(p.x * 5) + "," + Mathf.RoundToInt(p.y * 5);
    private void RecordKeyProgress()
    {
        progressPoses.Clear(); lastProgressAt = Time.time;
    }
    private void RecordGripProgress()
    {
        string pose = ProgressPointKey(player.padRb[0].position) + "/" + ProgressPointKey(player.padRb[1].position);
        if (progressPoses.Add(pose)) { lastProgressAt = Time.time; distinctGripPoses++; }
        foreach (var group in groups)
        foreach (var surface in group.GetComponentsInChildren<PlatformCollisionLogic>(true))
        {
            if (!surface.enabled || !surface.gameObject.activeInHierarchy) continue;
            for (int pad = 0; pad < 2; pad++)
            {
                var p = player.padRb[pad].position;
                if (!player.EditorTestGripped(pad) || Mathf.Abs(p.y - surface.SurfaceY - player.EditorTestPadRadius) > .065f || !surface.WithinXBounds(p.x, .015f)) continue;
                supportUses.Add(new SupportUse { group = group.groupId, pad = pad, seconds = ElapsedSeconds, position = p });
            }
        }
    }
    private void WriteProgress(bool force = false)
    {
        if (string.IsNullOrEmpty(reportPath) || (!force && Time.unscaledTime < nextProgressWrite)) return;
        nextProgressWrite = Time.unscaledTime + 5;
        var snapshot = new ProgressSnapshot { level = levelNumber, keys = CollectedKeys, totalKeys = TotalKeys,
            grips = successfulGrips, distinctPoses = distinctGripPoses, phase = phase, objective = objective,
            seconds = ElapsedSeconds, idleSeconds = navigationStarted ? Time.time - lastProgressAt : 0,
            fps = FrameMetrics.Fps, worstFrameMilliseconds = FrameMetrics.WorstMilliseconds,
            preparationProgress = preparationProgress,
            completed = finished, passed = Result != null && Result.passed };
        snapshot.planningMetrics = planningMetrics.Values.ToArray();
        snapshot.phaseMetrics = phaseMetrics.Values.ToArray();
        try { File.WriteAllText(reportPath + ".progress.json", JsonUtility.ToJson(snapshot)); }
        catch (IOException) { } // A live diagnostic reader must not interrupt gameplay input.
    }
}
#endif
