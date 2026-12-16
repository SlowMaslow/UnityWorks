#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    [Serializable] public sealed class PlanningMetric
    {
        public string operation;
        public int calls;
        public float totalMilliseconds, maxMilliseconds;
        public float peakAtSeconds;
        public string peakObjective;
    }
    [Serializable] public sealed class PhaseMetric
    {
        public string phase;
        public float seconds;
    }
    private readonly Dictionary<string, PlanningMetric> planningMetrics = new Dictionary<string, PlanningMetric>();
    private readonly Dictionary<string, PhaseMetric> phaseMetrics = new Dictionary<string, PhaseMetric>();
    private static float Since(long timestamp) => (float)((Stopwatch.GetTimestamp() - timestamp) * 1000.0 / Stopwatch.Frequency);
    private void RecordPlanning(string operation, long timestamp)
    {
        if (!navigationStarted) return;
        if (!planningMetrics.TryGetValue(operation, out var metric))
            planningMetrics[operation] = metric = new PlanningMetric { operation = operation };
        float elapsed = Since(timestamp); metric.calls++; metric.totalMilliseconds += elapsed;
        if (elapsed > metric.maxMilliseconds)
        {
            metric.maxMilliseconds = elapsed;
            metric.peakAtSeconds = ElapsedSeconds;
            metric.peakObjective = objective;
        }
    }
    private readonly struct PlanningScope : IDisposable
    {
        private readonly ExistingLevelBot bot;
        private readonly string operation;
        private readonly long timestamp;
        public PlanningScope(ExistingLevelBot bot, string operation)
        { this.bot = bot; this.operation = operation; timestamp = Stopwatch.GetTimestamp(); }
        public void Dispose() => bot.RecordPlanning(operation, timestamp);
    }
    private void Update()
    {
        var current = phase ?? "start";
        if (navigationStarted && !finished)
        {
            if (!phaseMetrics.TryGetValue(current, out var metric)) phaseMetrics[current] = metric = new PhaseMetric { phase = current };
            metric.seconds += Time.unscaledDeltaTime;
        }
        long start = Stopwatch.GetTimestamp();
        try { Tick(); }
        finally { RecordPlanning("Update/" + current, start); }
        AdvanceLookAhead();
    }
}
#endif
