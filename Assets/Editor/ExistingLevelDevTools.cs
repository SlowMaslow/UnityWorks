using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ExistingLevelDevTools
{
    public const string PrefabPath = "Assets/Editor/DevBotPanel.prefab";
    private const string Prefix = "ClimbUp.DevBot.";
    private static double resumeAfter;
    private static bool creating;
    [Serializable] private sealed class Job
    {
        public int[] levels;
        public int index, originalLevel, passed, failed;
        public bool keys, fast, compare;
        public string phase, report, startedUtc, originalScene, startScene;
    }

    static ExistingLevelDevTools()
    {
        var pending = GetJob();
        if (pending != null && pending.phase == "resume") LevelLoader.PendingLevel = pending.originalLevel;
        DevBotPanel.Requested += Handle;
        DevBotPanel.SettingsChanged += (level, keys, fast, expanded) =>
        {
            SessionState.SetInt(Prefix + "Level", level);
            SessionState.SetBool(Prefix + "Keys", keys);
            SessionState.SetBool(Prefix + "Fast", fast);
            SessionState.SetBool(Prefix + "Expanded", expanded);
        };
        DevBotPanel.Status = Status;
        DevBotPanel.Busy = () => GetJob() != null || ExistingLevelRouteStudy.Current != null || Object.FindFirstObjectByType<ExistingLevelBot>() != null;
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += OnState;
        SceneManager.sceneLoaded += (_, __) => { if (EditorApplication.isPlaying) EnsurePanel(); };
    }

    public static DevBotPanel.LevelEntry[] Levels()
    {
        var catalog = WorldCatalog.Instance;
        return AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/Levels" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(path => new { path, name = Path.GetFileNameWithoutExtension(path) })
            .Where(p => p.name.StartsWith("Level_") && int.TryParse(p.name.Substring(6), out _))
            .Select(p =>
            {
                int number = int.Parse(p.name.Substring(6));
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(p.path);
                var world = catalog?.worlds?.FirstOrDefault(w => number >= w.firstLevel && number < w.firstLevel + w.levelCount);
                bool mechanisms = root.GetComponentsInChildren<DisappearingPlatform>(true).Length > 0 ||
                    root.GetComponentsInChildren<TriggerTile>(true).Length > 0;
                return new DevBotPanel.LevelEntry { number = number, keys = root.GetComponentsInChildren<Artifact>(true).Length,
                    label = $"{number:00} · {world?.title ?? "Без мира"}",
                    note = mechanisms ? "Есть переключаемые платформы: бот пока может не освоить этот маршрут." :
                        "Тест подаёт ввод в настоящий контроллер. Сохранения не меняются." };
            }).OrderBy(e => e.number).ToArray();
    }

    private static void EnsurePanel()
    {
        if (!EditorApplication.isPlaying || creating) return;
        creating = true;
        try
        {
            var view = Object.FindFirstObjectByType<DevBotPanel>();
            if (view == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null) return;
                var instance = Object.Instantiate(prefab);
                Object.DontDestroyOnLoad(instance);
                view = instance.GetComponent<DevBotPanel>();
                view.Initialize(Levels(), SessionState.GetInt(Prefix + "Level", LevelLoader.PendingLevel),
                    SessionState.GetBool(Prefix + "Keys", false), SessionState.GetBool(Prefix + "Fast", true),
                    SessionState.GetBool(Prefix + "Expanded", false));
            }
            var own = view.transform.Find("DevEventSystem");
            bool other = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Any(e => own == null || e.transform != own);
            if (own == null && !other)
            {
                var system = new GameObject("DevEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                system.transform.SetParent(view.transform, false);
            }
            else if (own != null) own.gameObject.SetActive(!other);
        }
        finally { creating = false; }
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode) resumeAfter = EditorApplication.timeSinceStartup + 1.2;
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        var job = GetJob();
        if (job != null && job.phase == "resume")
        {
            LevelLoader.PendingLevel = job.originalLevel;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(job.startScene);
            SessionState.EraseString(Prefix + "Job");
        }
        EnsurePanel();
    }

    private static void Handle(DevBotPanel.Request request)
    {
        try
        {
            if (request.command == DevBotPanel.Command.Reports)
            {
                Directory.CreateDirectory(ExistingLevelPlaytest.ReportDirectory);
                EditorUtility.RevealInFinder(Path.GetFullPath(ExistingLevelPlaytest.ReportDirectory));
                return;
            }
            if (request.command == DevBotPanel.Command.Stop)
            {
                var previous = GetJob();
                if (previous == null) { ExistingLevelRouteStudy.Cancel(); return; }
                previous.phase = "return";
                SaveJob(previous);
                SessionState.SetString(Prefix + "Status", "Тест остановлен. Уже записанные отчёты сохранены.");
                ExistingLevelRouteStudy.Cancel();
                return;
            }
            if (GetJob() != null) return;
            if (EditorSettings.enterPlayModeOptionsEnabled && EditorSettings.enterPlayModeOptions != EnterPlayModeOptions.None)
                throw new InvalidOperationException("Для тестов включите обычную перезагрузку сцены и домена в Enter Play Mode Settings.");
            var levels = Levels();
            var selected = levels.FirstOrDefault(e => e.number == request.level);
            if (selected == null) throw new InvalidOperationException("Уровень не найден.");
            if (request.command == DevBotPanel.Command.Compare && selected.keys != 3)
                throw new InvalidOperationException("Сравнение порядков рассчитано на 3 ключа.");
            var job = new Job { levels = request.command == DevBotPanel.Command.Batch ? levels.Select(e => e.number).ToArray() : new[] { request.level },
                originalLevel = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelIndex : LevelLoader.PendingLevel,
                originalScene = SceneManager.GetActiveScene().path,
                startScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
                keys = request.keys, fast = request.fast, compare = request.command == DevBotPanel.Command.Compare,
                phase = "launch", startedUtc = DateTime.UtcNow.ToString("O") };
            SaveJob(job);
            SessionState.SetString(Prefix + "Status", "Подготовка изолированного теста…");
            EditorApplication.isPlaying = false;
        }
        catch (Exception e) { SessionState.SetString(Prefix + "Status", e.Message); Debug.LogWarning("[DevBot] " + e.Message); }
    }

    private static void Update()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.timeSinceStartup < resumeAfter) return;
        var job = GetJob();
        if (job == null || job.phase == "resume") return;
        try
        {
            if (job.phase == "return") { ResumeGame(job); return; }
            if (job.phase == "running")
            {
                if (job.compare && ExistingLevelRouteStudy.Current != null) return;
                if (!File.Exists(job.report) || (job.compare && File.GetLastWriteTimeUtc(job.report) < DateTime.Parse(job.startedUtc).ToUniversalTime()))
                {
                    SessionState.EraseString(Prefix + "Job");
                    SessionState.SetString(Prefix + "Status", "Тест прерван через Stop в Unity. Серия отменена.");
                    return;
                }
                if (job.compare)
                {
                    var study = JsonUtility.FromJson<ExistingLevelRouteStudy.Study>(File.ReadAllText(job.report));
                    string result = study.stable ? "Проверенный порядок: " + string.Join(" → ", study.bestOrder.Select(i => i + 1)) : "Стабильный маршрут не найден";
                    SessionState.SetString(Prefix + "Status", $"Уровень {job.levels[job.index]:00}: сравнение завершено.\n" + result);
                }
                else
                {
                    var report = JsonUtility.FromJson<ExistingLevelBot.Report>(File.ReadAllText(job.report));
                    if (report.passed) job.passed++; else job.failed++;
                    string result = $"{report.level:00}: {(report.passed ? "ПРОШЁЛ" : "НЕ ПРОШЁЛ")} · {report.seconds:F1} с · {report.keys}/{report.totalKeys} ключей";
                    string log = SessionState.GetString(Prefix + "Batch", "");
                    log += result + "\n";
                    SessionState.SetString(Prefix + "Batch", log);
                    SessionState.SetString(Prefix + "Status", result + "\n" + report.detail);
                    File.WriteAllText(ExistingLevelPlaytest.ReportDirectory + "/last_dev_batch.txt", log);
                }
                job.index++;
                if (job.index >= job.levels.Length)
                {
                    if (job.levels.Length > 1)
                        SessionState.SetString(Prefix + "Status", $"Серия завершена: {job.levels.Length} уровней.\nПрошёл: {job.passed}, не прошёл: {job.failed}.\nПодробности — в отчётах.");
                    ResumeGame(job); return;
                }
                job.phase = "launch";
            }
            if (job.index == 0) SessionState.SetString(Prefix + "Batch", "");
            int level = job.levels[job.index];
            job.phase = "running";
            job.startedUtc = DateTime.UtcNow.ToString("O");
            if (job.compare)
            {
                job.report = ExistingLevelRouteStudy.SummaryPath(level);
                SaveJob(job);
                ExistingLevelRouteStudy.StartStudy(level);
            }
            else
            {
                var order = job.keys && job.fast ? ExistingLevelRouteStudy.ValidatedOrder(level) : Array.Empty<int>();
                job.report = ExistingLevelPlaytest.ReportFor(level, job.keys, job.fast, order);
                SaveJob(job);
                if (order.Length > 0) ExistingLevelPlaytest.StartLevelWithOrder(level, order);
                else ExistingLevelPlaytest.StartLevelWithPace(level, job.keys, job.fast);
            }
        }
        catch (Exception e)
        {
            SessionState.SetString(Prefix + "Status", "Запуск не удался: " + e.Message);
            ExistingLevelRouteStudy.Cancel();
            ResumeGame(job);
            Debug.LogException(e);
        }
    }

    private static void ResumeGame(Job job)
    {
        job.phase = "resume";
        SaveJob(job);
        if (!string.IsNullOrEmpty(job.originalScene))
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(job.originalScene);
        EditorApplication.isPlaying = true;
    }
    private static Job GetJob()
    {
        string value = SessionState.GetString(Prefix + "Job", "");
        return string.IsNullOrEmpty(value) ? null : JsonUtility.FromJson<Job>(value);
    }
    private static void SaveJob(Job job) => SessionState.SetString(Prefix + "Job", JsonUtility.ToJson(job));
    private static string Status()
    {
        var job = GetJob();
        var study = ExistingLevelRouteStudy.Current;
        if (study != null) return $"Сравнение маршрутов: попытка {study.next + 1}/8";
        if (job != null && job.phase == "running") return $"Серия: {job.index + 1}/{job.levels.Length} · {(job.keys ? "ключи + финиш" : "до финиша")}";
        return SessionState.GetString(Prefix + "Status", "Выберите уровень и режим. F8 — свернуть панель.");
    }
}
