using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ExistingLevelRouteStudy
{
    private const string StateKey = "ClimbUp.RouteStudy";
    private const string PolicyVersion = "alternating-key-touch-1";
    private static double resumeAfter;
    public static Study Current
    {
        get
        {
            string value = SessionState.GetString(StateKey, "");
            return string.IsNullOrEmpty(value) ? null : JsonUtility.FromJson<Study>(value);
        }
    }

    [Serializable] public sealed class Study
    {
        public int level, next;
        public string fingerprint;
        public bool active, completed, stable;
        public int[] bestOrder;
        public List<ExistingLevelBot.Report> runs = new List<ExistingLevelBot.Report>();
    }

    private static readonly int[][] Orders =
    {
        new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 },
        new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 }
    };
    public static int[][] KeyOrders => Orders.Select(o => (int[])o.Clone()).ToArray();

    static ExistingLevelRouteStudy()
    {
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                resumeAfter = EditorApplication.timeSinceStartup + 1;
        };
    }

    [MenuItem("Tools/ClimbUp/Автотест/Level 01 — сравнить порядок ключей")]
    public static void StartFirst() => StartStudy(1);

    public static void StartStudy(int level)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Остановите игру перед сравнением маршрутов.");
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Levels/Level_{level:00}.prefab");
        if (source == null || source.GetComponentsInChildren<Artifact>(true).Length != 3)
            throw new InvalidOperationException("Это сравнение рассчитано на уровни с тремя ключами.");
        var study = new Study { level = level, fingerprint = Fingerprint(level), active = true };
        SaveState(study);
        try { ExistingLevelPlaytest.StartLevelWithOrder(level, Orders[0]); }
        catch { SessionState.EraseString(StateKey); throw; }
    }

    [MenuItem("Tools/ClimbUp/Автотест/Остановить сравнение маршрутов")]
    public static void Cancel()
    {
        SessionState.EraseString(StateKey);
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
    }

    public static int[] ValidatedOrder(int level)
    {
        string path = SummaryPath(level);
        if (!File.Exists(path)) return Array.Empty<int>();
        try
        {
            var study = JsonUtility.FromJson<Study>(File.ReadAllText(path));
            if (study.completed && study.stable && study.fingerprint == Fingerprint(level))
                return study.bestOrder;
        }
        catch (Exception e) { Debug.LogWarning("Не удалось прочитать сравнение маршрутов: " + e.Message); }
        return Array.Empty<int>();
    }

    private static void Update()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            EditorApplication.isUpdating || EditorApplication.timeSinceStartup < resumeAfter) return;
        string state = SessionState.GetString(StateKey, "");
        if (string.IsNullOrEmpty(state)) return;
        var study = JsonUtility.FromJson<Study>(state);
        if (!study.active) return;
        int[] order = study.next < Orders.Length ? Orders[study.next] : study.bestOrder;
        string reportPath = ExistingLevelPlaytest.ReportFor(study.level, true, true, order);
        if (!File.Exists(reportPath))
        {
            SessionState.EraseString(StateKey);
            Debug.Log("[RouteStudy] Сравнение остановлено: прохождение прервано до записи результата.");
            return;
        }
        var report = JsonUtility.FromJson<ExistingLevelBot.Report>(File.ReadAllText(reportPath));
        if (RecordResult(study, report))
        {
            SaveSummary(study);
            SessionState.EraseString(StateKey);
            Debug.Log("[RouteStudy] Сравнение завершено. Проверенный порядок: " +
                (study.stable ? string.Join(" → ", study.bestOrder) : "стабильный маршрут не найден") +
                ". Отчёт: " + SummaryPath(study.level));
            return;
        }
        SaveState(study);
        try { ExistingLevelPlaytest.StartLevelWithOrder(study.level, study.next < Orders.Length ? Orders[study.next] : study.bestOrder); }
        catch (Exception e) { SessionState.EraseString(StateKey); Debug.LogException(e); }
    }

    private static void SaveState(Study study) => SessionState.SetString(StateKey, JsonUtility.ToJson(study));
    public static bool RecordResult(Study study, ExistingLevelBot.Report report)
    {
        study.runs.Add(report);
        study.next++;
        if (study.next == Orders.Length)
            study.bestOrder = study.runs.Where(r => r.passed).OrderBy(r => r.seconds).FirstOrDefault()?.requestedKeyOrder;
        bool completed = study.next >= Orders.Length + 2 || (study.next >= Orders.Length && study.bestOrder == null);
        if (!completed) return false;
        study.active = false; study.completed = true;
        study.stable = study.bestOrder != null && study.runs.Skip(Orders.Length).Count() == 2 &&
            study.runs.Skip(Orders.Length).All(r => r.passed);
        return true;
    }
    public static void SaveSummary(Study study)
    {
        Directory.CreateDirectory(ExistingLevelPlaytest.ReportDirectory);
        File.WriteAllText(SummaryPath(study.level), JsonUtility.ToJson(study, true));
    }
    public static string SummaryPath(int level) => $"{ExistingLevelPlaytest.ReportDirectory}/Level_{level:00}_route_study.json";
    public static string Fingerprint(int level) => PolicyVersion + ":" +
        AssetDatabase.GetAssetDependencyHash($"Assets/Resources/Levels/Level_{level:00}.prefab") + ":" +
        AssetDatabase.GetAssetDependencyHash("Assets/Prefabs/Player.prefab");
}
