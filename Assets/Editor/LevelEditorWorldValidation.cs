using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class LevelEditorWorldValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Set(LevelEditorWindow window, string field, object value) => typeof(LevelEditorWindow).GetField(field, Private).SetValue(window, value);
    private static object Get(LevelEditorWindow window, string field) => typeof(LevelEditorWindow).GetField(field, Private).GetValue(window);
    private static object Call(LevelEditorWindow window, string method, params object[] args) => typeof(LevelEditorWindow).GetMethods(Private).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(window, args);
    private static void Check(bool valid, string message) { if (!valid) throw new InvalidOperationException(message); }

    public static string Validate()
    {
        var window = ScriptableObject.CreateInstance<LevelEditorWindow>();
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            for (int world = 0; world < 2; world++)
            {
                Set(window, "_worldIndex", world);
                Call(window, "LoadTiles");
                var palette = (Sprite[])Get(window, "_tileSprites");
                Check(palette.Length == (world == 0 ? 12 : 13), "Palette contains wrong number of sprites");
                Check(palette.All(s => AssetDatabase.GetAssetPath(s).Contains("/DesertRuins/") == (world == 1)), "World palettes are mixed");
                Call(window, "AutoLevelName");
                string nextName = (string)Get(window, "_levelName");
                if (!string.IsNullOrEmpty(nextName))
                {
                    int number = int.Parse(nextName.Substring(6));
                    Check(number >= WorldCatalog.Instance.worlds[world].firstLevel, "Next level precedes its world");
                    Check(!File.Exists($"Assets/Resources/Levels/{nextName}.prefab"), "Next level already exists");
                    if (world == 0) Check(number < WorldCatalog.Instance.worlds[1].firstLevel, "Next level overlaps another world");
                }
                var root = (GameObject)Call(window, "BuildLevelScaffold", "Level_Validation");
                SceneManager.MoveGameObjectToScene(root, preview);
                Check(root.GetComponent<LevelConfig>().worldIndex == world, "Missing world identity");
                Check(root.GetComponent<LevelConfig>().excludeFromCollection == (world == 1), "Wrong collection policy");
                Check((root.GetComponent<LevelEnvironment>() != null) == (world == 1), "Wrong backdrop");
                var parent = root.transform.Find("Tiles");
                for (int number = 1; number <= 12; number++)
                {
                    var sprite = (Sprite)Call(window, "FindTile", number);
                    Check(sprite != null, "Missing auto tile " + number);
                    var tile = (GameObject)Call(window, "SpawnTileSprite", parent, new Vector3(number, 0, 0), sprite);
                    var renderer = tile.GetComponent<SpriteRenderer>();
                    Check(renderer.sprite == sprite, "Tile sprite was not applied");
                    if (world == 1 && sprite.name.StartsWith("Ground"))
                        Check(Mathf.Abs(renderer.bounds.size.x - renderer.bounds.size.y) < .001f, "Desert ground height seam");
                }
                string tempPath = AssetDatabase.GenerateUniqueAssetPath("Assets/Editor/WorldValidation.prefab");
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(root, tempPath);
                    var roundTrip = AssetDatabase.LoadAssetAtPath<GameObject>(tempPath);
                    Check(roundTrip.GetComponent<LevelConfig>().worldIndex == world, "World identity did not survive save");
                }
                finally { AssetDatabase.DeleteAsset(tempPath); }
                Object.DestroyImmediate(root);
            }
            var loaded = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Levels/Level_13.prefab"), preview);
            Set(window, "_root", loaded); Set(window, "_levelName", "Level_13");
            Call(window, "RestoreLevelWorld");
            Check((int)Get(window, "_worldIndex") == 1, "Existing desert level did not restore its world");
            Set(window, "_root", null);
            return "PASS: world palettes, 24 auto tile slots, square desert ground, backdrop, prefab round trip, existing level 13, next level names";
        }
        finally
        {
            Set(window, "_root", null);
            EditorSceneManager.ClosePreviewScene(preview);
            Object.DestroyImmediate(window);
        }
    }

    public static string Probe(string mode, int seed, bool small)
    {
        var window = ScriptableObject.CreateInstance<LevelEditorWindow>();
        string cache = LevelSpecIO.DefaultPath;
        byte[] backup = File.Exists(cache) ? File.ReadAllBytes(cache) : null;
        var random = UnityEngine.Random.state;
        try
        {
            Set(window, "_mazeSeed", seed);
            if (small)
            {
                Set(window, "_mazeW", 4); Set(window, "_mazeH", 4);
                Set(window, "_freeRooms", 12); Set(window, "_mazeMechCount", 4);
                Set(window, "_mazeMechs", 12); Set(window, "_mazeChain", 1); Set(window, "_mazeExcursion", 0);
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string scheme = (string)Call(window, mode == "free" ? "GenerateFreeScheme" : "GenerateMazeScheme");
            watch.Stop();
            Set(window, "_schemeText", scheme);
            var spec = (LevelSpec)Call(window, "SpecForCurrentScheme");
            object report = spec != null ? Call(window, "AnalyseSpec", spec)
                : Call(window, "AnalyseScheme", Call(window, "ParseScheme", scheme), Call(window, "InvertedGroupsFor", scheme), Call(window, "ButtonHostsFor", scheme));
            Func<string, object> field = name => report.GetType().GetField(name).GetValue(report);
            var result = new ProbeResult { mode = mode, seed = seed, small = small, seconds = (float)watch.Elapsed.TotalSeconds,
                bad = (bool)report.GetType().GetProperty("Bad").GetValue(report), playable = (bool)field("playable"), finish = (bool)field("finishOk"),
                keys = (int)field("artOk"), totalKeys = (int)field("artTotal"), groups = (int)field("groupCount"), chain = (int)field("chainDepth"), stuck = (int)field("stuckStates"),
                deadGroups = ((System.Collections.Generic.List<string>)field("deadGroups")).Count,
                idleGroups = ((System.Collections.Generic.List<string>)field("idleGroups")).Count,
                recipe = (string)Get(window, "_mazeRecipeText") };
            Directory.CreateDirectory("Temp/LevelEditorAudit");
            string json = JsonUtility.ToJson(result, true);
            File.WriteAllText($"Temp/LevelEditorAudit/{mode}_{seed}_{(small ? "small" : "default")}.json", json);
            return json;
        }
        finally
        {
            UnityEngine.Random.state = random;
            if (backup != null) File.WriteAllBytes(cache, backup); else if (File.Exists(cache)) File.Delete(cache);
            Object.DestroyImmediate(window);
        }
    }

    public static string ProbeLimits()
    {
        var spec = new LevelSpec();
        for (int i = 0; i < 33; i++) spec.groups.Add(new LevelGroup { id = "G" + i });
        var maskModel = new LevelModel(spec, 6, 3) { G = 33 };
        var fields = typeof(LevelModel);
        ((System.Collections.Generic.List<int>)fields.GetField("_stMask", Private).GetValue(maskModel)).Add(0);
        ((System.Collections.Generic.List<long>)fields.GetField("_maskOf", Private).GetValue(maskModel)).Add(1L << 32);
        maskModel.Seen.Add(true);
        var dead = maskModel.DeadGroups();
        var keySpec = new LevelSpec { hasSpawn = true, spawn = new Vector2Int(0, 1),
            finish = new LevelTarget { exists = true, cell = new Vector2Int(1, 1), center = new Vector2(1, 1) } };
        for (int x = 0; x < 5; x++) keySpec.rock.Add(new Vector2Int(x, 0));
        for (int i = 0; i < 7; i++) keySpec.artifacts.Add(new LevelTarget { exists = true,
            cell = i < 6 ? new Vector2Int(1, 1) : new Vector2Int(100, 100),
            center = i < 6 ? new Vector2(1, 1) : new Vector2(100, 100) });
        var keyModel = new LevelModel(keySpec, 6, 3);
        keyModel.Search();
        var saveSpec = new LevelSpec(); saveSpec.groups.Add(new LevelGroup { id = "A", returnValve = true, window = 12 });
        string path = "Temp/LevelEditorAudit/roundtrip.json";
        Directory.CreateDirectory("Temp/LevelEditorAudit");
        LevelSpecIO.Save(saveSpec, path);
        var loaded = LevelSpecIO.Load(path);
        string result = JsonUtility.ToJson(new LimitsResult { activatedG32ReportedDead = dead.Contains("G32"),
            inactiveG31ReportedActive = !dead.Contains("G31"), keyCount = keyModel.K, actualKeys = keySpec.artifacts.Count,
            unreachableSeventhKeyAccepted = keyModel.AllKeysAndFinish(), returnValveLostOnSave = !loaded.groups[0].returnValve }, true);
        File.WriteAllText("Temp/LevelEditorAudit/limits.json", result);
        return result;
    }

    [Serializable] private class LimitsResult
    {
        public bool activatedG32ReportedDead, inactiveG31ReportedActive, unreachableSeventhKeyAccepted, returnValveLostOnSave;
        public int keyCount, actualKeys;
    }

    [Serializable] private class ProbeResult
    {
        public string mode, recipe;
        public int seed, keys, totalKeys, groups, chain, stuck, deadGroups, idleGroups;
        public float seconds;
        public bool small, bad, playable, finish;
    }
}
