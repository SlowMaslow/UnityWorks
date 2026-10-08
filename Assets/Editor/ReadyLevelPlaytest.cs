using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ReadyLevelPlaytest
{
    private const string Prefix = "ClimbUp.ReadyTest.";
    private const string ScenePath = "Assets/Editor/ReadyGeneratorPlaytest.unity";
    public const string ReportPath = "Temp/ReadyGenerator/playtest.json";
    public static string LastReport => File.Exists(ReportPath) ? File.ReadAllText(ReportPath) : "Нет отчёта.";

    static ReadyLevelPlaytest()
    {
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += ContinueRetry;
    }

    public static string Fingerprint(GameObject root)
    {
        var info = root.GetComponent<GeneratedLevelInfo>();
        var builder = new StringBuilder();
        builder.Append(ReadyLevelGenerator.Version).Append('|').Append(info.generatorVersion).Append('|').Append(info.seed).Append('|').Append(info.difficulty);
        builder.Append(Time.fixedDeltaTime).Append(JsonUtility.ToJson(new PoseRecord { position = Physics.gravity }));
        foreach (var path in new[] { "Assets/Prefabs/Player.prefab", "Assets/Prefabs/Tile.prefab", "Assets/Prefabs/Button.prefab", "Assets/Prefabs/Artifact.prefab", "Assets/Prefabs/Flag_finish.prefab", "Assets/Prefabs/Flag_checkpoint.prefab", "Assets/Scripts/DisappearingPlatform.cs", "Assets/Scripts/TriggerTile.cs" })
            builder.Append(AssetDatabase.GetAssetDependencyHash(path));
        foreach (var transform in root.GetComponentsInChildren<Transform>(true))
        {
            builder.Append('|').Append(AnimationUtility.CalculateTransformPath(transform, root.transform)).Append(transform.gameObject.layer);
            builder.Append(JsonUtility.ToJson(new PoseRecord { position = transform.localPosition, rotation = transform.localRotation, scale = transform.localScale, active = transform.gameObject.activeSelf }));
            foreach (var component in transform.GetComponents<Component>())
            {
                if (component == null || component is Transform || component is GeneratedLevelInfo) continue;
                builder.Append(component.GetType().FullName);
                var behaviour = component as Behaviour;
                if (behaviour != null) builder.Append(behaviour.enabled);
                var collider = component as Collider;
                if (collider != null)
                {
                    builder.Append(collider.enabled).Append(collider.isTrigger);
                    var box = collider as BoxCollider;
                    if (box != null) builder.Append(JsonUtility.ToJson(new PoseRecord { position = box.center, scale = box.size }));
                    var sphere = collider as SphereCollider;
                    if (sphere != null) builder.Append(JsonUtility.ToJson(new PoseRecord { position = sphere.center })).Append(sphere.radius);
                    var capsule = collider as CapsuleCollider;
                    if (capsule != null) builder.Append(JsonUtility.ToJson(new PoseRecord { position = capsule.center })).Append(capsule.radius).Append(capsule.height).Append(capsule.direction);
                }
                var group = component as DisappearingPlatform;
                if (group != null) builder.Append(group.groupId).Append(group.activeWindow).Append(group.inverted).Append(group.crushOnReturn);
                var button = component as TriggerTile;
                if (button != null) builder.Append(button.groupId).Append(button.cooldown);
                var surface = component as PlatformCollisionLogic;
                if (surface != null) builder.Append(surface.dynamicSurface).Append(surface.surfaceColliderOverride != null ? AnimationUtility.CalculateTransformPath(surface.surfaceColliderOverride.transform, root.transform) : "default");
            }
        }
        foreach (var point in info.testRoute) builder.Append(JsonUtility.ToJson(new PoseRecord { position = point }));
        using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString()))).Replace("-", "");
    }

    [Serializable] private sealed class PoseRecord { public Vector3 position, scale; public Quaternion rotation; public bool active; }

    public static void Start(GameObject source) => StartRun(source, true, 0);
    public static void StartSingle(GameObject source) => StartRun(source, false, 0);

    private static void StartRun(GameObject source, bool retry, int attempt)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Остановите игру перед автотестом.");
        if (EditorSettings.enterPlayModeOptionsEnabled && EditorSettings.enterPlayModeOptions != EnterPlayModeOptions.None)
            throw new InvalidOperationException("Для изолированного автотеста включите обычную перезагрузку сцены и домена в Enter Play Mode Settings.");
        var info = source.GetComponent<GeneratedLevelInfo>();
        if (info == null || info.testRoute.Count < 2) throw new InvalidOperationException("Нет маршрута автотеста.");
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
        if (playerPrefab == null) throw new InvalidOperationException("Player.prefab не найден.");
        Directory.CreateDirectory("Temp/ReadyGenerator");
        if (File.Exists(ReportPath)) File.Delete(ReportPath);
        var previousActive = SceneManager.GetActiveScene();
        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var level = Object.Instantiate(source);
            level.name = "ReadyTestLevel";
            SceneManager.MoveGameObjectToScene(level, fixture);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, fixture);
            var camera = new GameObject("TestCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camera, fixture);
            camera.tag = "MainCamera"; camera.transform.position = new Vector3(0, 1, -10);
            var light = new GameObject("TestLight", typeof(Light));
            SceneManager.MoveGameObjectToScene(light, fixture);
            light.GetComponent<Light>().type = LightType.Directional;
            var driver = player.AddComponent<ReadyLevelPlaytestDriver>();
            driver.player = player.GetComponent<ClimbController>();
            driver.level = level.GetComponent<GeneratedLevelInfo>();
            driver.reportPath = Path.GetFullPath(ReportPath);
            if (!EditorSceneManager.SaveScene(fixture, ScenePath)) throw new InvalidOperationException("Не удалось сохранить тестовую сцену.");
        }
        finally
        {
            EditorSceneManager.CloseScene(fixture, true);
            SceneManager.SetActiveScene(previousActive);
        }
        SessionState.SetString(Prefix + "Source", source.name);
        SessionState.SetString(Prefix + "Hash", Fingerprint(source));
        SessionState.SetString(Prefix + "PreviousScene", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(Prefix + "Pending", true);
        SessionState.SetBool(Prefix + "Retry", retry);
        SessionState.SetInt(Prefix + "Attempt", attempt);
        SessionState.SetFloat(Prefix + "TimeScale", Time.timeScale);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        EditorApplication.isPlaying = true;
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Prefix + "Pending", false)) return;
        SessionState.SetBool(Prefix + "Pending", false);
        Time.timeScale = SessionState.GetFloat(Prefix + "TimeScale", 1);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Prefix + "PreviousScene", ""));
        var report = File.Exists(ReportPath) ? JsonUtility.FromJson<ReadyLevelPlaytestDriver.Report>(File.ReadAllText(ReportPath)) : null;
        var hash = SessionState.GetString(Prefix + "Hash", "");
        var sourceName = SessionState.GetString(Prefix + "Source", "");
        foreach (var info in Object.FindObjectsByType<GeneratedLevelInfo>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (info.name != sourceName || Fingerprint(info.gameObject) != hash) continue;
            info.playtestPassed = report != null && report.passed;
            info.testedFingerprint = info.playtestPassed ? hash : "";
            info.testedSeconds = report != null ? report.seconds : 0;
            info.testReport = report == null ? "Тест прерван; уровень не подтверждён." :
                $"{(report.passed ? "PASS" : "FAIL")}: {report.detail} Ключи {report.keys}/3, опоры {report.nodes}/{report.totalNodes}, {report.seconds:F1} сек.";
            EditorUtility.SetDirty(info);
            EditorSceneManager.MarkSceneDirty(info.gameObject.scene);
            Debug.Log("[ReadyGenerator] " + info.testReport);
            if (report != null)
            {
                string history = "Temp/ReadyGenerator/History";
                Directory.CreateDirectory(history);
                File.Copy(ReportPath, history + "/" + info.requestedSeed + "_" + info.seed + "_" + info.difficulty + "_" + info.GetComponent<LevelConfig>().worldIndex + ".json", true);
            }
            int attempt = SessionState.GetInt(Prefix + "Attempt", 0);
            if (report != null && !report.passed && attempt >= 7)
                info.testReport += " Все 8 попыток отклонены; сохранение заблокировано.";
            if (report != null && !report.passed && SessionState.GetBool(Prefix + "Retry", false) && attempt < 7)
            {
                SessionState.SetInt(Prefix + "NextAttempt", attempt + 1);
                SessionState.SetBool(Prefix + "RetryQueued", true);
            }
        }
        AssetDatabase.DeleteAsset(ScenePath);
        foreach (var window in Resources.FindObjectsOfTypeAll<LevelEditorWindow>()) window.Repaint();
    }

    private static void ContinueRetry()
    {
        if (!SessionState.GetBool(Prefix + "RetryQueued", false) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        SessionState.SetBool(Prefix + "RetryQueued", false);
        var sourceName = SessionState.GetString(Prefix + "Source", "");
        var hash = SessionState.GetString(Prefix + "Hash", "");
        var source = Object.FindObjectsByType<GeneratedLevelInfo>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(i => i.name == sourceName && Fingerprint(i.gameObject) == hash);
        if (source == null) return;
        try { Retry(source, SessionState.GetInt(Prefix + "NextAttempt", 1)); }
        catch (Exception error) { source.testReport += " Повторный поиск остановлен: " + error.Message; Debug.LogException(error); }
    }

    private static void Retry(GeneratedLevelInfo previous, int attempt)
    {
        if (previous == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var type = typeof(LevelEditorWindow);
        var window = Resources.FindObjectsOfTypeAll<LevelEditorWindow>().FirstOrDefault(w => (GameObject)type.GetField("_root", flags).GetValue(w) == previous.gameObject);
        if (window == null) return;
        int requested = previous.requestedSeed;
        int seed = unchecked(requested + attempt * 104729);
        var difficulty = (ReadyLevelDifficulty)previous.difficulty;
        Object.DestroyImmediate(previous.gameObject);
        type.GetField("_root", flags).SetValue(window, null);
        type.GetMethod("BuildReadyLevel", flags).Invoke(window, new object[] { ReadyLevelGenerator.Generate(seed, difficulty) });
        var root = (GameObject)type.GetField("_root", flags).GetValue(window);
        var info = root.GetComponent<GeneratedLevelInfo>();
        info.requestedSeed = requested;
        info.generationAttempts = attempt + 1;
        Debug.Log($"[ReadyGenerator] Повторный поиск: попытка {attempt + 1}/8, seed {seed}.");
        StartRun(root, true, attempt);
    }
}
