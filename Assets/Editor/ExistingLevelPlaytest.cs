using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ExistingLevelPlaytest
{
    private const string Prefix = "ClimbUp.ExistingTest.";
    private const string ScenePath = "Assets/Editor/ExistingLevelPlaytestScene.unity";
    public const string ReportDirectory = "Temp/ExistingLevelPlaytests";

    static ExistingLevelPlaytest() => EditorApplication.playModeStateChanged += OnState;

    [MenuItem("Tools/ClimbUp/Автотест/Level 01 — все ключи")]
    public static void StartFirst() => StartLevel(1, true);

    [MenuItem("Tools/ClimbUp/Автотест/Level 01 — до финиша")]
    public static void StartFirstFinish() => StartLevel(1, false);

    [MenuItem("Tools/ClimbUp/Автотест/Level 01 — быстрый финиш")]
    public static void StartFirstFastFinish() => StartLevelWithPace(1, false, true);

    [MenuItem("Tools/ClimbUp/Автотест/Level 01 — быстрый сбор ключей")]
    public static void StartFirstFastKeys()
    {
        var order = ExistingLevelRouteStudy.ValidatedOrder(1);
        if (order.Length > 0) StartLevelWithOrder(1, order);
        else StartLevelWithPace(1, true, true);
    }

    public static void StartLevel(int number, bool collectKeys) => StartLevelWithPace(number, collectKeys, false);

    public static void StartLevelWithPace(int number, bool collectKeys, bool fastInput)
        => StartRun(number, collectKeys, fastInput, Array.Empty<int>());

    public static void StartLevelWithOrder(int number, int[] keyOrder)
        => StartRun(number, true, true, keyOrder);

    private static void StartRun(int number, bool collectKeys, bool fastInput, int[] keyOrder)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Остановите игру перед автотестом.");
        if (EditorSettings.enterPlayModeOptionsEnabled && EditorSettings.enterPlayModeOptions != EnterPlayModeOptions.None)
            throw new InvalidOperationException("Автотесту нужна обычная перезагрузка сцены и домена.");
        string path = $"Assets/Resources/Levels/Level_{number:00}.prefab";
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        if (source == null || playerPrefab == null) throw new InvalidOperationException("Уровень или Player.prefab не найден.");
        string report = PrepareReport(number, collectKeys, fastInput, keyOrder);
        var previous = SceneManager.GetActiveScene();
        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var level = (GameObject)PrefabUtility.InstantiatePrefab(source, fixture);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, fixture);
            var camera = new GameObject("BotCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camera, fixture);
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 3, -9);
            var light = new GameObject("BotLight", typeof(Light));
            SceneManager.MoveGameObjectToScene(light, fixture);
            light.GetComponent<Light>().type = LightType.Directional;
            var driver = player.AddComponent<ExistingLevelBot>();
            driver.player = player.GetComponent<ClimbController>();
            driver.levelRoot = level;
            driver.levelNumber = number;
            driver.collectKeys = collectKeys;
            driver.fastInput = fastInput;
            driver.keyOrder = keyOrder;
            driver.reportPath = report;
            if (!EditorSceneManager.SaveScene(fixture, ScenePath)) throw new InvalidOperationException("Не удалось сохранить тестовую сцену.");
        }
        finally
        {
            EditorSceneManager.CloseScene(fixture, true);
            SceneManager.SetActiveScene(previous);
        }
        SessionState.SetString(Prefix + "Previous", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetFloat(Prefix + "TimeScale", Time.timeScale);
        SessionState.SetBool(Prefix + "Pending", true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        EditorApplication.isPlaying = true;
    }

    public static string ReportFor(int number, bool collectKeys, bool fastInput, int[] order)
        => $"{ReportDirectory}/Level_{number:00}_{(collectKeys ? "keys" : "finish")}{(fastInput ? "_fast" : "")}" +
           (order.Length > 0 ? "_order" + string.Join("", order) : "") + ".json";

    public static string PrepareReport(int number, bool collectKeys, bool fastInput, int[] order)
    {
        Directory.CreateDirectory(ReportDirectory);
        string report = Path.GetFullPath(ReportFor(number, collectKeys, fastInput, order));
        if (File.Exists(report))
        {
            string history = Path.Combine(ReportDirectory, "History");
            Directory.CreateDirectory(history);
            File.Move(report, Path.Combine(history, Path.GetFileNameWithoutExtension(report) + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".json"));
        }
        return report;
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Prefix + "Pending", false)) return;
        SessionState.SetBool(Prefix + "Pending", false);
        Time.timeScale = SessionState.GetFloat(Prefix + "TimeScale", 1);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Prefix + "Previous", ""));
        AssetDatabase.DeleteAsset(ScenePath);
    }
}
