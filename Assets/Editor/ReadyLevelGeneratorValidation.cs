using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class ReadyLevelGeneratorValidation
{
    private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

    public static string ValidateBatch()
    {
        int count = 0;
        for (int seed = 0; seed < 300; seed++)
            foreach (ReadyLevelDifficulty difficulty in Enum.GetValues(typeof(ReadyLevelDifficulty)))
            {
                var result = ReadyLevelGenerator.Generate(seed, difficulty);
                var same = ReadyLevelGenerator.Generate(seed, difficulty);
                Check(result.route.SequenceEqual(same.route), "Seed is not reproducible");
                Check(result.modules.SequenceEqual(same.modules), "Modules are not reproducible");
                Check(result.spec.groups.Count == (int)difficulty + 1, "Difficulty does not change mechanisms");
                count++;
            }
        ExpectFailure(r => r.spec.artifacts.RemoveAt(0));
        ExpectFailure(r => r.spec.finish.exists = false);
        ExpectFailure(r => r.spec.rock.Remove(r.spec.groups[0].buttons[0].cell + Vector2Int.down));
        ExpectFailure(r => r.spec.rock.Add(r.spec.groups[0].tiles[0]));
        ExpectFailure(r => r.route[3] += Vector2Int.up * 3);
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("CertificateValidation", typeof(GeneratedLevelInfo));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Editor/ReadyCertificateValidation.prefab");
        try
        {
            var info = root.GetComponent<GeneratedLevelInfo>();
            info.testRoute.Add(Vector3.zero);
            var child = new GameObject("Ledge", typeof(BoxCollider));
            child.transform.SetParent(root.transform, false);
            string hash = ReadyLevelPlaytest.Fingerprint(root);
            info.playtestPassed = true; info.testedFingerprint = hash; info.testReport = "PASS";
            Check(hash == ReadyLevelPlaytest.Fingerprint(root), "Certificate changes its own fingerprint");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Check(hash == ReadyLevelPlaytest.Fingerprint(prefab), "Certificate does not survive prefab save");
            child.GetComponent<BoxCollider>().size = Vector3.one * 2;
            Check(hash != ReadyLevelPlaytest.Fingerprint(root), "Collider edit did not invalidate the certificate");
        }
        finally { AssetDatabase.DeleteAsset(path); Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); }
        return $"PASS: {count} deterministic candidates, 5 rejection cases, prefab certificate round-trip and edit invalidation.";
    }

    private static void ExpectFailure(Action<ReadyLevelResult> mutation)
    {
        var result = ReadyLevelGenerator.Generate(12345, ReadyLevelDifficulty.Normal);
        mutation(result);
        bool rejected = false;
        try { ReadyLevelGenerator.Validate(result); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "Invalid candidate was accepted");
    }

    public static string StartCase(int seed, int difficulty, int world)
    {
        ReadyLevelPlaytest.StartSingle(BuildCase(seed, difficulty, world));
        return "Started world " + world + ", difficulty " + difficulty + ", seed " + seed;
    }

    public static GameObject BuildCase(int seed, int difficulty, int world)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Wait for previous playtest");
        var window = Resources.FindObjectsOfTypeAll<LevelEditorWindow>().FirstOrDefault();
        if (window == null) window = EditorWindow.GetWindow<LevelEditorWindow>();
        var type = typeof(LevelEditorWindow);
        var rootField = type.GetField("_root", Private);
        var root = (GameObject)rootField.GetValue(window);
        if (root != null)
        {
            Check(root.GetComponent<GeneratedLevelInfo>() != null, "A manually edited level is open");
            Object.DestroyImmediate(root); rootField.SetValue(window, null);
        }
        type.GetField("_worldIndex", Private).SetValue(window, world);
        type.GetField("_levelName", Private).SetValue(window, world == 0 ? "Level_01" : "Level_14");
        type.GetMethod("LoadPrefabs", Private).Invoke(window, null);
        var result = ReadyLevelGenerator.Generate(seed, (ReadyLevelDifficulty)difficulty);
        type.GetMethod("BuildReadyLevel", Private).Invoke(window, new object[] { result });
        root = (GameObject)rootField.GetValue(window);
        return root;
    }
}
