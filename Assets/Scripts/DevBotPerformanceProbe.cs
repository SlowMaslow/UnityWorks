#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

// Transient diagnostics for an isolated dev run; never added to a game scene asset.
[DefaultExecutionOrder(-200)]
public sealed class DevBotPerformanceProbe : MonoBehaviour
{
    [Serializable] public sealed class MarkerResult
    {
        public string name, unit;
        public double average, maximum;
    }
    [Serializable] public sealed class StageResult
    {
        public string stage;
        public DevFrameMetrics.Summary frames;
        public MarkerResult[] markers;
    }
    [Serializable] private sealed class Capture
    {
        public string label;
        public int vSyncCount, targetFrameRate;
        public bool completed;
        public StageResult[] stages;
    }
    private sealed class Counter
    {
        public string name, unit;
        public double sum, maximum;
        public ProfilerRecorder recorder;
    }
    private static readonly string[] Names = { "Main Thread", "EditorLoop", "PlayerLoop", "BehaviourUpdate",
        "FixedBehaviourUpdate", "LateBehaviourUpdate", "Physics.Simulate", "Camera.Render", "SceneCamera.Render",
        "GC.Collect", "GC Allocated In Frame", "Gfx.WaitForPresentOnGfxThread", "WaitForTargetFPS" };
    private readonly List<Counter> counters = new List<Counter>();
    private readonly List<StageResult> stages = new List<StageResult>();
    private readonly DevFrameMetrics frames = new DevFrameMetrics();
    private ExistingLevelBot bot;
    private Camera gameCamera;
    private string label, output, stage = "waiting", reportPath;
    private bool compare, suspended, finished, originalCameraEnabled;
    private float originalTimeScale;
    private double stageStarted, nextWrite;
    private int frameCount, idleIndex;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static void Arm(string label, bool compareIdle)
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode first.");
        if (FindFirstObjectByType<DevBotPerformanceProbe>() != null) throw new InvalidOperationException("A probe is already active.");
        var root = new GameObject("DevBotPerformanceProbe");
        DontDestroyOnLoad(root);
        var probe = root.AddComponent<DevBotPerformanceProbe>();
        probe.label = label; probe.compare = compareIdle;
        const string directory = "Temp/ExistingLevelPlaytests";
        Directory.CreateDirectory(directory);
        probe.output = Path.GetFullPath(Path.Combine(directory, "Performance_" + label + ".json"));
        var handles = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(handles);
        foreach (var handle in handles)
        {
            var description = ProfilerRecorderHandle.GetDescription(handle);
            if (!Names.Contains(description.Name)) continue;
            probe.counters.Add(new Counter { name = description.Name, unit = description.UnitType.ToString(),
                recorder = new ProfilerRecorder(handle, 1, ProfilerRecorderOptions.StartImmediately |
                    ProfilerRecorderOptions.WrapAroundWhenCapacityReached | ProfilerRecorderOptions.SumAllSamplesInFrame) });
        }
    }
    private void BeginStage(string name)
    {
        stage = name; stageStarted = Time.realtimeSinceStartupAsDouble; frameCount = 0; frames.Reset();
        foreach (var counter in counters) counter.sum = counter.maximum = 0;
    }
    private StageResult Snapshot() => new StageResult { stage = stage, frames = frames.Snapshot(),
        markers = counters.Select(c => new MarkerResult { name = c.name, unit = c.unit,
            average = frameCount > 0 ? c.sum / frameCount : 0, maximum = c.maximum }).ToArray() };
    private void Save(bool completed)
    {
        var all = new List<StageResult>(stages); if (stage != "waiting") all.Add(Snapshot());
        File.WriteAllText(output, JsonUtility.ToJson(new Capture { label = label, completed = completed,
            vSyncCount = QualitySettings.vSyncCount, targetFrameRate = Application.targetFrameRate, stages = all.ToArray() }, true));
    }
    private void Update()
    {
        if (finished) return;
        if (stage == "waiting")
        {
            bot = FindFirstObjectByType<ExistingLevelBot>();
            if (bot == null || bot.phase == "prepare") return;
            reportPath = bot.reportPath;
            if (compare)
            {
                if (bot.phase != "start" || !bot.player.EditorTestGripped(0) || !bot.player.EditorTestGripped(1)) return;
                suspended = true; bot.enabled = false;
                gameCamera = Camera.main; originalCameraEnabled = gameCamera != null && gameCamera.enabled;
                originalTimeScale = Time.timeScale;
                BeginStage("idle before");
            }
            else BeginStage("bot running");
            nextWrite = Time.realtimeSinceStartupAsDouble + 5;
            return;
        }
        if (bot == null || bot.Result != null)
        {
            Save(File.Exists(reportPath)); finished = true; Restore(); Destroy(gameObject); return;
        }
        double elapsed = Time.realtimeSinceStartupAsDouble - stageStarted;
        // Let fixed steps and the previous frame's recorder values settle after each control change.
        if (stage == "bot running" || elapsed > 1)
        {
            if (stage != "bot running" && frameCount == 0) frames.Reset();
            else frames.Sample();
            frameCount++;
            foreach (var counter in counters)
            {
                double value = counter.recorder.Count > 0 ? counter.recorder.LastValue : 0;
                counter.sum += value; counter.maximum = Math.Max(counter.maximum, value);
            }
        }
        if (suspended && elapsed >= 7)
        {
            stages.Add(Snapshot()); idleIndex++;
            if (idleIndex == 1) { Time.timeScale = 0; BeginStage("fixed loop paused"); }
            else if (idleIndex == 2)
            { Time.timeScale = originalTimeScale; if (gameCamera != null) gameCamera.enabled = false; BeginStage("game camera disabled"); }
            else if (idleIndex == 3)
            { if (gameCamera != null) gameCamera.enabled = originalCameraEnabled; BeginStage("idle after"); }
            else
            {
                Restore();
                foreach (string name in new[] { "started", "phaseStarted", "lastProgressAt" })
                    typeof(ExistingLevelBot).GetField(name, Private).SetValue(bot, Time.time);
                bot.FrameMetrics.Reset(); BeginStage("bot running");
            }
        }
        if (Time.realtimeSinceStartupAsDouble >= nextWrite)
        { Save(false); nextWrite = Time.realtimeSinceStartupAsDouble + 5; }
    }
    private void Restore()
    {
        if (!suspended) return;
        Time.timeScale = originalTimeScale;
        if (gameCamera != null) gameCamera.enabled = originalCameraEnabled;
        if (bot != null) bot.enabled = true;
        suspended = false;
    }
    private void OnDestroy()
    {
        Restore(); foreach (var counter in counters) counter.recorder.Dispose();
    }
}
#endif
