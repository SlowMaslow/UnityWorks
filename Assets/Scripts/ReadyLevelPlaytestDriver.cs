#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed class ReadyLevelPlaytestDriver : MonoBehaviour
{
    public ClimbController player;
    public GeneratedLevelInfo level;
    public string reportPath;
    public int nodeIndex;
    public string phase;
    private Artifact[] keys;
    private WinScript win;
    private CheckpointFlag[] checkpoints;
    private int checkpointIndex;
    private float started, phaseStarted, reachedAt = -1;
    private int movingPad = -1, half;
    private Vector3 target;
    private bool finished;
    private readonly HashSet<string> pressedGroups = new HashSet<string>();

    [Serializable] public sealed class Report
    {
        public bool passed;
        public string detail;
        public int seed, keys, nodes, totalNodes, mechanisms;
        public int checkpointRespawns;
        public float seconds;
        public Vector3 body, pad, target;
        public string phase;
        public string surfaces;
    }

    private void Start()
    {
        keys = level.GetComponentsInChildren<Artifact>(true);
        checkpoints = level.GetComponentsInChildren<CheckpointFlag>(true);
        win = player.GetComponent<WinScript>();
        if (GameManager.Instance != null || LevelManager.Instance != null) { Finish(false, "Тестовая сцена не изолирована от игры."); return; }
        Time.timeScale = 1;
        player.EditorTestInput = true;
        player.MoveTo(level.transform.Find("SpawnPoint").position);
        started = phaseStarted = Time.time;
        phase = "start";
        TriggerTile.Pressed += OnPressed;
    }

    private void OnDestroy() => TriggerTile.Pressed -= OnPressed;
    private void OnPressed(string id, Vector3 point) { pressedGroups.Add(id); }

    private void LateUpdate()
    {
        if (player != null && Camera.main != null)
        { var position = player.BodyPosition; Camera.main.transform.position = new Vector3(position.x, position.y + 1, -9); }
    }

    private void Update()
    {
        if (finished) return;
        if (player.EditorTestBroken) { Finish(false, "Персонаж сорвался на переходе " + nodeIndex); return; }
        if (Time.time - started > level.testRoute.Count * 8 + 15) { Finish(false, "Общий лимит времени превышен."); return; }
        if (phase == "start")
        {
            if (player.EditorTestGripped(0) && player.EditorTestGripped(1))
            { phase = "next"; nodeIndex = 1; phaseStarted = Time.time; }
            else if (Time.time - phaseStarted > 5) Finish(false, "Не удалось получить стартовый захват.");
            return;
        }
        if (phase == "finish")
        {
            if (win != null && win.WinValue >= 2 && !win.enabled)
            {
                phase = "respawn"; phaseStarted = Time.time;
                StartCheckpointRespawn();
            }
            else if (Time.time - phaseStarted > 6) Finish(false, "Финишный триггер не удержан.");
            return;
        }
        if (phase == "respawn")
        {
            if (player.EditorTestGripped(0) && player.EditorTestGripped(1) && Time.time - phaseStarted > .6f)
            {
                checkpointIndex++;
                StartCheckpointRespawn();
            }
            else if (Time.time - phaseStarted > 5) Finish(false, "Возврат на чекпоинт не даёт стартовый захват.");
            return;
        }
        if (phase == "next")
        {
            if (Time.time - phaseStarted < .12f) return;
            if (nodeIndex >= level.testRoute.Count) { phase = "finish"; phaseStarted = Time.time; return; }
            var center = level.testRoute[nodeIndex];
            int direction = center.x > level.testRoute[nodeIndex - 1].x ? 1 : -1;
            movingPad = half == 0 ? (direction > 0 ? 1 : 0) : (direction > 0 ? 0 : 1);
            target = center + Vector3.right * (movingPad == 0 ? -.18f : .18f);
            foreach (var button in level.GetComponentsInChildren<TriggerTile>())
            {
                var bounds = button.GetComponent<Collider>().bounds;
                if (target.x < bounds.min.x - player.EditorTestPadRadius || target.x > bounds.max.x + player.EditorTestPadRadius || Mathf.Abs(target.y - bounds.min.y) > .6f) continue;
                var top = button.GetComponentInChildren<PlatformCollisionLogic>();
                var gripBounds = top.BodyCollider.bounds;
                target.x = Mathf.Clamp(target.x, gripBounds.min.x + .03f, gripBounds.max.x - .03f);
                target.y = top.SurfaceY + player.EditorTestPadRadius;
            }
            foreach (var block in level.GetComponentsInChildren<BoxCollider>())
            {
                if (block.isTrigger || !block.enabled || (block.gameObject.layer != LayerMask.NameToLayer("Platforms") && block.gameObject.layer != LayerMask.NameToLayer("WallCollider"))) continue;
                var bounds = block.bounds;
                float radius = player.EditorTestPadRadius;
                if (bounds.max.y + radius <= target.y + .01f || target.y < bounds.min.y - radius || target.x <= bounds.min.x - radius || target.x >= bounds.max.x + radius) continue;
                target.x = player.padRb[movingPad].position.x < bounds.center.x ? bounds.min.x - radius - .025f : bounds.max.x + radius + .025f;
            }
            if (!player.EditorTestBeginDrag(movingPad, target + Vector3.up * .08f))
            { if (Time.time - phaseStarted > 4) Finish(false, "Нет опоры для начала перехвата."); return; }
            phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
        }
        if (phase == "drag")
        {
            var position = player.padRb[movingPad].position;
            // Lift over the edge before descending onto the actual collider surface.
            float horizontal = Mathf.Abs(position.x - target.x);
            player.EditorTestTarget = target + Vector3.up * (horizontal > .07f ? .08f : 0);
            if (Vector3.Distance(position, target) < .07f)
            {
                if (reachedAt < 0) reachedAt = Time.time;
                if (Time.time - reachedAt > .18f)
                {
                    if (!player.EditorTestRelease(movingPad)) { Finish(false, "Захват не сработал на переходе " + nodeIndex); return; }
                    half++;
                    if (half == 2) { half = 0; nodeIndex++; }
                    phase = "next"; phaseStarted = Time.time;
                }
            }
            else reachedAt = -1;
            if (phase == "drag" && Time.time - phaseStarted > 6) Finish(false, "Пэд не достигает опоры на переходе " + nodeIndex);
        }
    }

    private void StartCheckpointRespawn()
    {
        if (checkpointIndex >= checkpoints.Length) { Finish(keys.All(k => k.IsCollected), "Финишный отсчёт завершён; возврат на чекпоинты проверен."); return; }
        var checkpoint = checkpoints[checkpointIndex];
        var field = typeof(CheckpointFlag).GetField("_activated", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (!(bool)field.GetValue(checkpoint)) { Finish(false, "Маршрут не активировал чекпоинт."); return; }
        var serialized = new UnityEditor.SerializedObject(checkpoint);
        var point = serialized.FindProperty("spawnPoint").objectReferenceValue as Transform;
        var spawn = point != null ? point.position : checkpoint.transform.position + serialized.FindProperty("spawnOffset").vector3Value;
        player.MoveTo(spawn);
        phaseStarted = Time.time;
    }

    private void Finish(bool passed, string detail)
    {
        finished = true;
        var report = new Report { passed = passed, detail = detail, seed = level.seed, keys = keys.Count(k => k.IsCollected),
            nodes = nodeIndex, totalNodes = level.testRoute.Count, seconds = Time.time - started, mechanisms = pressedGroups.Count,
            body = player.BodyPosition, pad = movingPad >= 0 ? player.padRb[movingPad].position : Vector3.zero, target = target, phase = phase, checkpointRespawns = checkpointIndex,
            surfaces = string.Join("; ", PlatformCollisionLogic.All.Where(s=>s!=null && s.WithinXBounds(target.x,0)).Select(s=>s.name+":"+s.SurfaceY.ToString("F3"))) };
        if (report.keys != 3) { report.passed = false; report.detail += " Собрано ключей: " + report.keys; }
        int totalGroups = level.GetComponentsInChildren<DisappearingPlatform>().Length;
        if (report.mechanisms != totalGroups) { report.passed = false; report.detail += " Не проверены все механизмы."; }
        File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
        Debug.Log("[ReadyGenerator] " + (report.passed ? "PASS: " : "FAIL: ") + report.detail);
        UnityEditor.EditorApplication.isPlaying = false;
    }
}
#endif
