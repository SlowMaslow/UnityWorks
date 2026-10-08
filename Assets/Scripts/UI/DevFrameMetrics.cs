#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class DevFrameMetrics
{
    [Serializable] public sealed class Summary
    {
        public int frames, framesOver50Milliseconds;
        public float averageFps, averageMilliseconds, p95Milliseconds, worstMilliseconds;
    }

    private readonly List<float> samples = new List<float>();
    private readonly bool keepHistory;
    private double previous, total, windowTime;
    private int windowFrames, slowFrames, frameCount;
    private float windowWorst;
    public float Fps { get; private set; }
    public float FrameMilliseconds { get; private set; }
    public float WindowWorstMilliseconds { get; private set; }
    public float WorstMilliseconds { get; private set; }

    public DevFrameMetrics(bool keepHistory = true) { this.keepHistory = keepHistory; }

    public void Reset()
    {
        samples.Clear(); total = windowTime = 0; windowFrames = slowFrames = frameCount = 0;
        windowWorst = Fps = FrameMilliseconds = WindowWorstMilliseconds = WorstMilliseconds = 0;
        previous = Time.realtimeSinceStartupAsDouble;
    }
    public void Sample()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        if (previous <= 0) { previous = now; return; }
        double elapsed = now - previous;
        previous = now;
        if (elapsed <= 0) return;
        float milliseconds = (float)(elapsed * 1000);
        if (keepHistory) samples.Add(milliseconds);
        frameCount++; total += elapsed; windowTime += elapsed; windowFrames++;
        windowWorst = Mathf.Max(windowWorst, milliseconds);
        WorstMilliseconds = Mathf.Max(WorstMilliseconds, milliseconds);
        if (milliseconds > 50) slowFrames++;
        if (windowTime < .5) return;
        Fps = (float)(windowFrames / windowTime);
        FrameMilliseconds = (float)(windowTime * 1000 / windowFrames);
        WindowWorstMilliseconds = windowWorst;
        windowTime = 0; windowFrames = 0; windowWorst = 0;
    }
    public Summary Snapshot()
    {
        var ordered = samples.ToArray(); Array.Sort(ordered);
        return new Summary { frames = frameCount, framesOver50Milliseconds = slowFrames,
            averageFps = total > 0 ? (float)(frameCount / total) : 0,
            averageMilliseconds = frameCount > 0 ? (float)(total * 1000 / frameCount) : 0,
            p95Milliseconds = ordered.Length > 0 ? ordered[Mathf.CeilToInt(ordered.Length * .95f) - 1] : 0,
            worstMilliseconds = WorstMilliseconds };
    }
}
#endif
