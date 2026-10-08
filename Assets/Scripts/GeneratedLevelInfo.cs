using System.Collections.Generic;
using UnityEngine;

public sealed class GeneratedLevelInfo : MonoBehaviour
{
    public int seed;
    public int requestedSeed;
    public int generationAttempts = 1;
    public int difficulty;
    public int generatorVersion;
    public List<Vector3> testRoute = new List<Vector3>();
    public string[] modules;
    public bool playtestPassed;
    public string testedFingerprint;
    public float testedSeconds;
    public string testReport;
}
