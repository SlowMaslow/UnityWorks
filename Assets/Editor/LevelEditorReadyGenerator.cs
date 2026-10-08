using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public partial class LevelEditorWindow
{
    [SerializeField] private int _readySeed = 12345;
    [SerializeField] private ReadyLevelDifficulty _readyDifficulty = ReadyLevelDifficulty.Normal;
    [SerializeField] private bool _showReadyGenerator = true;
    private string _readyReport;
    private string _readyFingerprint;
    private int _readyFingerprintRoot;
    private double _readyFingerprintTime;

    private void DrawReadyGenerator()
    {
        _showReadyGenerator = EditorGUILayout.Foldout(_showReadyGenerator, "ЭКСПЕРИМЕНТАЛЬНЫЙ ГЕНЕРАТОР", true);
        if (!_showReadyGenerator) return;
        _readySeed = EditorGUILayout.IntField("Seed", _readySeed);
        _readyDifficulty = (ReadyLevelDifficulty)EditorGUILayout.EnumPopup("Сложность", _readyDifficulty);
        EditorGUILayout.HelpBox("Проверочный стенд для сборки модулей и физического автотеста. Успешный тест подтверждает только прохождение; качество маршрута и баланс времени ещё не подтверждены.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || _root != null || string.IsNullOrEmpty(_levelName)))
            if (GUILayout.Button("Собрать и проверить"))
            {
                try
                {
                    var result = ReadyLevelGenerator.Generate(_readySeed, _readyDifficulty, _tileCell);
                    BuildReadyLevel(result);
                    if (_root != null) ReadyLevelPlaytest.Start(_root);
                    _readyReport = result.report;
                }
                catch (Exception error) { _readyReport = error.Message; Debug.LogException(error); }
            }
        var info = _root != null ? _root.GetComponent<GeneratedLevelInfo>() : null;
        if (info != null)
        {
            if (_readyFingerprintRoot != _root.GetInstanceID() || EditorApplication.timeSinceStartup - _readyFingerprintTime > 1)
            {
                _readyFingerprint = ReadyLevelPlaytest.Fingerprint(_root);
                _readyFingerprintRoot = _root.GetInstanceID();
                _readyFingerprintTime = EditorApplication.timeSinceStartup;
            }
            bool certified = info.playtestPassed && info.testedFingerprint == _readyFingerprint;
            EditorGUILayout.HelpBox(certified ? info.testReport : "Уровень ещё не прошёл автотест, либо был изменён после проверки. " + info.testReport,
                certified ? MessageType.Info : MessageType.Warning);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("Повторить игровой автотест")) ReadyLevelPlaytest.Start(_root);
        }
        else if (!string.IsNullOrEmpty(_readyReport)) EditorGUILayout.HelpBox(_readyReport, MessageType.None);
    }

    private void BuildReadyLevel(ReadyLevelResult result)
    {
        if (_root != null) throw new InvalidOperationException("Выгрузите текущий уровень перед новой генерацией.");
        BuildLevelFromSpec(result.spec);
        if (_root == null) throw new InvalidOperationException("Не удалось собрать уровень; проверьте набор тайлов и префабы.");
        var info = _root.AddComponent<GeneratedLevelInfo>();
        info.seed = result.seed;
        info.requestedSeed = result.seed;
        info.difficulty = (int)result.difficulty;
        info.generatorVersion = ReadyLevelGenerator.Version;
        info.modules = result.modules.ToArray();
        foreach (var button in _root.GetComponentsInChildren<TriggerTile>())
        {
            var surface = button.GetComponentInChildren<PlatformCollisionLogic>();
            var solid = button.transform.Find("SolidBlock");
            if (surface == null || solid == null) throw new InvalidOperationException("У кнопки нет поверхности или корпуса.");
            surface.surfaceColliderOverride = solid.GetComponent<Collider>();
        }
        info.testRoute = result.route.Select(k => new Vector3(k.x * result.spec.cell,
            k.y * result.spec.cell + ReadyLevelGenerator.TileHalf + ReadyLevelGenerator.PadRadius, 0)).ToList();
        _root.transform.Find("SpawnPoint").position = info.testRoute[0] - Vector3.up * 1.2f;
        var fall = _root.transform.Find("FallCollider");
        if (fall != null)
        {
            float minX = info.testRoute.Min(k => k.x), maxX = info.testRoute.Max(k => k.x);
            fall.position = new Vector3((minX + maxX) * .5f, -6, 0);
            fall.localScale = new Vector3(maxX - minX + 12, 1, 6);
        }
        info.testReport = result.report;
        Selection.activeGameObject = _root;
        EditorSceneManager.MarkSceneDirty(_root.scene);
        SceneView.FrameLastActiveSceneView();
    }

    private bool ValidateReadyLevelSave()
    {
        var info = _root.GetComponent<GeneratedLevelInfo>();
        if (info == null) return true;
        if (info.playtestPassed && info.testedFingerprint == ReadyLevelPlaytest.Fingerprint(_root)) return true;
        EditorUtility.DisplayDialog("Нужна проверка", "Этот сгенерированный уровень ещё не прошёл игровой автотест или изменён после проверки. Запустите автотест в разделе модульного генератора.", "OK");
        return false;
    }
}
