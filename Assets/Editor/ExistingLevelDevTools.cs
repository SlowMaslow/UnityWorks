using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ExistingLevelDevTools
{
    public const string PrefabPath = "Assets/Editor/DevBotPanel.prefab";
    private const string Prefix = "ClimbUp.DevBot.";
    private const string TestSceneName = "ClimbUp Dev Bot";
    private const string RunRootName = "DevBotRun";
    private static Job currentJob;
    private static bool creating;
    [Serializable] private sealed class Job
    {
        public int[] levels;
        public int transitionFrame;
        public int index, originalLevel, passed, failed;
        public bool keys, fast, compare, canceled, done, paused;
        public float originalTimeScale;
        public string phase, originalScene, log = "";
        public string[] originalScenes;
        public ExistingLevelRouteStudy.Study study;
    }

    static ExistingLevelDevTools()
    {
        if (!EditorApplication.isPlaying) ClearJob();
        else if (GetJob() != null)
        {
            currentJob.canceled = true;
            SaveJob(currentJob);
            SessionState.SetString(Prefix + "Status", "Тест прерван перекомпиляцией. Возвращаемся в игру.");
        }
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
        if (EditorApplication.isPlaying) EditorApplication.delayCall += EnsurePanel;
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
        if (!EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode || creating) return;
        var job = GetJob();
        if (job != null && (job.phase == "unload" || job.phase == "unload-settle" &&
            Time.frameCount <= job.transitionFrame)) return;
        if (job != null && job.phase == "restore-load" &&
            job.originalScenes.Any(p => !SceneManager.GetSceneByPath(p).isLoaded)) return;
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
            var other = Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).FirstOrDefault(e =>
                (own == null || e.transform != own) && e.isActiveAndEnabled && e.gameObject.scene.isLoaded);
            if (other != null)
            {
                if (own != null) own.gameObject.SetActive(false);
                EventSystem.current = other;
            }
            else
            {
                if (own == null)
                {
                    var system = new GameObject("DevEventSystem");
                    system.SetActive(false);
                    system.transform.SetParent(view.transform, false);
                    system.AddComponent<EventSystem>();
                    system.AddComponent<StandaloneInputModule>();
                    own = system.transform;
                }
                own.gameObject.SetActive(true);
                var systemComponent = own.GetComponent<EventSystem>();
                systemComponent.enabled = true;
                own.GetComponent<StandaloneInputModule>().enabled = true;
                systemComponent.UpdateModules();
                EventSystem.current = systemComponent;
            }
        }
        finally { creating = false; }
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode && GetJob() == null && ExistingLevelRouteStudy.Current == null)
            SessionState.SetBool(Prefix + "Expanded", false);
        if (state == PlayModeStateChange.EnteredEditMode && GetJob() != null)
        {
            SessionState.SetString(Prefix + "Status", "Play Mode остановлен. Серия тестов отменена.");
            ClearJob();
        }
        if (state == PlayModeStateChange.EnteredPlayMode) EnsurePanel();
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
                previous.canceled = true;
                SaveJob(previous);
                SessionState.SetString(Prefix + "Status", "Тест остановлен. Уже записанные отчёты сохранены.");
                return;
            }
            if (GetJob() != null) return;
            var levels = Levels();
            var selected = levels.FirstOrDefault(e => e.number == request.level);
            if (selected == null) throw new InvalidOperationException("Уровень не найден.");
            if (request.command == DevBotPanel.Command.Compare && selected.keys != 3)
                throw new InvalidOperationException("Сравнение порядков рассчитано на 3 ключа.");
            var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            if (scenes.Any(s => string.IsNullOrEmpty(s.path)))
                throw new InvalidOperationException("Перед тестом сохраните открытые сцены.");
            var series = request.command == DevBotPanel.Command.Batch ? levels
                .Where(e => request.lastLevel <= 0 || (e.number >= request.level && e.number <= request.lastLevel)).Select(e => e.number).ToArray() : new[] { request.level };
            if (series.Length == 0) throw new InvalidOperationException("Нет уровней в диапазоне теста.");
            var job = new Job { levels = series,
                originalLevel = LevelManager.Instance != null ? LevelManager.Instance.CurrentLevelIndex : LevelLoader.PendingLevel,
                originalScene = SceneManager.GetActiveScene().path,
                originalScenes = scenes.Select(s => s.path).ToArray(),
                originalTimeScale = Time.timeScale, paused = GameManager.Instance != null && GameManager.Instance.IsPaused,
                keys = request.keys, fast = request.fast, compare = request.command == DevBotPanel.Command.Compare,
                phase = "unload" };
            if (job.compare) job.study = new ExistingLevelRouteStudy.Study { level = request.level,
                active = true, fingerprint = ExistingLevelRouteStudy.Fingerprint(request.level) };
            var testScene = SceneManager.CreateScene(TestSceneName);
            SceneManager.SetActiveScene(testScene);
            SaveJob(job);
            SessionState.SetString(Prefix + "Status", "Подготовка изолированного теста…");
            Time.timeScale = 1;
            foreach (var scene in scenes) SceneManager.UnloadSceneAsync(scene);
        }
        catch (Exception e) { SessionState.SetString(Prefix + "Status", e.Message); Debug.LogWarning("[DevBot] " + e.Message); }
    }

    public static void StartRange(int firstLevel, int lastLevel, bool keys, bool fast)
    {
        if (!EditorApplication.isPlaying) throw new InvalidOperationException("Запустите Play Mode перед серией тестов.");
        if (lastLevel < firstLevel) throw new ArgumentException("Конец диапазона меньше начала.");
        Handle(new DevBotPanel.Request { command = DevBotPanel.Command.Batch,
            level = firstLevel, lastLevel = lastLevel, keys = keys, fast = fast });
    }

    private static void Update()
    {
        if (!EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        var job = GetJob();
        var system = EventSystem.current;
        if (system == null || !system.isActiveAndEnabled || system.currentInputModule == null ||
            !system.currentInputModule.isActiveAndEnabled) EnsurePanel();
        if (job == null) return;
        try
        {
            if (job.phase == "unload")
            {
                if (job.originalScenes.Any(p => SceneManager.GetSceneByPath(p).isLoaded)) return;
                job.phase = "unload-settle"; job.transitionFrame = Time.frameCount;
                SaveJob(job); return;
            }
            if (job.phase == "unload-settle")
            {
                if (Time.frameCount <= job.transitionFrame) return;
                EnsurePanel();
                job.phase = "launch"; SaveJob(job);
            }
            if (job.canceled && (job.phase == "running" || job.phase == "launch"))
            {
                DestroyRun(); job.phase = "cleanup"; SaveJob(job);
            }
            if (job.phase == "launch") { StartAttempt(job); return; }
            if (job.phase == "running")
            {
                var bot = Object.FindFirstObjectByType<ExistingLevelBot>();
                if (bot == null) throw new InvalidOperationException("Тестовый игрок был удалён.");
                if (bot.Result == null) return;
                RecordResult(job, bot.Result);
                DestroyRun(); job.phase = "cleanup"; SaveJob(job);
            }
            if (job.phase == "cleanup")
            {
                if (RunRoot() != null) return;
                if (job.done || job.canceled) BeginRestore(job);
                else { job.phase = "launch"; SaveJob(job); }
                return;
            }
            if (job.phase == "restore-load")
            {
                if (job.originalScenes.Any(p => !SceneManager.GetSceneByPath(p).isLoaded)) return;
                SceneManager.SetActiveScene(SceneManager.GetSceneByPath(job.originalScene));
                var test = SceneManager.GetSceneByName(TestSceneName);
                if (test.IsValid() && test.isLoaded) SceneManager.UnloadSceneAsync(test);
                if (job.paused && GameManager.Instance != null) GameManager.Instance.SetState(GameState.Paused);
                else Time.timeScale = job.originalTimeScale;
                job.phase = "restore-unload";
                SaveJob(job);
            }
            if (job.phase == "restore-unload" && !SceneManager.GetSceneByName(TestSceneName).isLoaded)
            {
                ClearJob(); EnsurePanel();
            }
        }
        catch (Exception e)
        {
            SessionState.SetString(Prefix + "Status", "Запуск не удался: " + e.Message);
            job.canceled = true;
            DestroyRun(); job.phase = "cleanup"; SaveJob(job);
            Debug.LogException(e);
        }
    }

    private static void StartAttempt(Job job)
    {
        Time.timeScale = 0;
        var scene = SceneManager.GetSceneByName(TestSceneName);
        SceneManager.SetActiveScene(scene);
        int level = job.levels[job.index];
        var source = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Levels/Level_{level:00}.prefab");
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        if (source == null || playerPrefab == null) throw new InvalidOperationException("Уровень или Player.prefab не найден.");
        int[] order = job.compare ? (job.study.next < 6 ? ExistingLevelRouteStudy.KeyOrders[job.study.next] : job.study.bestOrder) :
            job.keys && job.fast ? ExistingLevelRouteStudy.ValidatedOrder(level) : Array.Empty<int>();
        bool keys = job.compare || job.keys, fast = job.compare || job.fast;
        Object.FindFirstObjectByType<DevBotPanel>()?.SelectTestSettings(level, keys, fast);
        string report = ExistingLevelPlaytest.PrepareReport(level, keys, fast, order);
        var root = new GameObject(RunRootName);
        var camera = new GameObject("BotCamera", typeof(Camera), typeof(AudioListener));
        camera.transform.SetParent(root.transform, false); camera.tag = "MainCamera";
        camera.transform.position = new Vector3(0, 3, -9);
        var light = new GameObject("BotLight", typeof(Light));
        light.transform.SetParent(root.transform, false); light.GetComponent<Light>().type = LightType.Directional;
        var instance = Object.Instantiate(source, root.transform);
        var player = Object.Instantiate(playerPrefab);
        SceneManager.MoveGameObjectToScene(player, scene);
        var driver = root.AddComponent<ExistingLevelBot>();
        driver.player = player.GetComponent<ClimbController>(); driver.levelRoot = instance;
        driver.levelNumber = level; driver.collectKeys = keys; driver.fastInput = fast;
        driver.keyOrder = order; driver.reportPath = report; driver.exitPlayModeOnFinish = false;
        driver.onPreparationCanceled = () => Handle(new DevBotPanel.Request { command = DevBotPanel.Command.Stop });
        job.phase = "running";
        SaveJob(job);
    }
    private static void RecordResult(Job job, ExistingLevelBot.Report report)
    {
        if (job.compare)
        {
            job.done = ExistingLevelRouteStudy.RecordResult(job.study, report);
            if (!job.done) return;
            ExistingLevelRouteStudy.SaveSummary(job.study);
            string result = job.study.stable ? "Проверенный порядок: " + string.Join(" → ", job.study.bestOrder.Select(i => i + 1)) : "Стабильный маршрут не найден";
            SessionState.SetString(Prefix + "Status", $"Уровень {report.level:00}: сравнение завершено.\n" + result);
            return;
        }
        if (report.passed) job.passed++; else job.failed++;
        string row = $"{report.level:00}: {(report.passed ? "ПРОШЁЛ" : "НЕ ПРОШЁЛ")} · {report.seconds:F1} с · {report.keys}/{report.totalKeys} ключей";
        job.log += row + "\n";
        File.WriteAllText(ExistingLevelPlaytest.ReportDirectory + "/last_dev_batch.txt", job.log);
        SessionState.SetString(Prefix + "Status", row + "\n" + report.detail);
        job.done = ++job.index >= job.levels.Length;
        if (job.done && job.levels.Length > 1)
            SessionState.SetString(Prefix + "Status", $"Серия завершена: {job.levels.Length} уровней.\nПрошёл: {job.passed}, не прошёл: {job.failed}.\nПодробности — в отчётах.");
    }
    private static GameObject RunRoot()
    {
        var scene = SceneManager.GetSceneByName(TestSceneName);
        return scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects().FirstOrDefault(r => r.name == RunRootName) : null;
    }
    private static void DestroyRun()
    {
        var root = RunRoot();
        if (root != null)
        {
            var bot = root.GetComponent<ExistingLevelBot>();
            if (bot != null && bot.player != null) Object.Destroy(bot.player.gameObject);
            Object.Destroy(root);
        }
    }
    private static void BeginRestore(Job job)
    {
        LevelLoader.PendingLevel = job.originalLevel;
        Time.timeScale = 1;
        job.phase = "restore-load"; SaveJob(job);
        // The loaded scene enables its EventSystem before sceneLoaded is raised.
        var panel = Object.FindFirstObjectByType<DevBotPanel>();
        var ownSystem = panel != null ? panel.transform.Find("DevEventSystem") : null;
        if (ownSystem != null) ownSystem.gameObject.SetActive(false);
        foreach (string path in job.originalScenes)
            if (!SceneManager.GetSceneByPath(path).isLoaded) SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
    }
    private static Job GetJob()
    {
        if (currentJob == null)
        {
            string value = SessionState.GetString(Prefix + "Job", "");
            if (!string.IsNullOrEmpty(value)) currentJob = JsonUtility.FromJson<Job>(value);
        }
        return currentJob;
    }
    private static void SaveJob(Job job) { currentJob = job; SessionState.SetString(Prefix + "Job", JsonUtility.ToJson(job)); }
    private static void ClearJob() { currentJob = null; SessionState.EraseString(Prefix + "Job"); }
    private static string Status()
    {
        var job = GetJob();
        var study = job?.study ?? ExistingLevelRouteStudy.Current;
        if (job != null && job.phase != "running") return job.phase.StartsWith("restore") ? "Возврат в исходную сцену…" : "Переключение теста…";
        if (study != null) return $"Сравнение маршрутов: попытка {study.next + 1}/8";
        if (job != null && job.phase == "running") return $"Серия: {job.index + 1}/{job.levels.Length} · {(job.keys ? "ключи + финиш" : "до финиша")}";
        return SessionState.GetString(Prefix + "Status", "Выберите уровень и режим. F8 — свернуть панель.");
    }
}
