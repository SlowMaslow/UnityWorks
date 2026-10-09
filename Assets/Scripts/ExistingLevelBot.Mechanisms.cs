#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    [Serializable] public sealed class TriggerPress
    {
        public string group;
        public float seconds;
        public Vector3 position;
    }
    private readonly List<TriggerPress> triggerPresses = new List<TriggerPress>();
    private TriggerTile[] triggers;
    private DisappearingPlatform[] groups;
    private bool[][] navigationTriggers;
    private bool navigationDirty, collisionDirty, planForTrigger, triggerTouched;
    private TriggerTile triggerGoal;
    private Dictionary<PlatformCollisionLogic, string> topologyKeys;
    private string topology;
    private HashSet<PlatformCollisionLogic> animatedButtonSurfaces;

    private void InitializeMechanisms()
    {
        triggers = levelRoot.GetComponentsInChildren<TriggerTile>(true);
        groups = levelRoot.GetComponentsInChildren<DisappearingPlatform>(true);
        animatedButtonSurfaces = new HashSet<PlatformCollisionLogic>(triggers.Select(t => t.GetComponentInParent<Animator>())
            .Where(a => a != null).SelectMany(a => a.GetComponentsInChildren<PlatformCollisionLogic>(true)).Where(t => t.dynamicSurface));
        topologyKeys = groups.SelectMany(g => g.GetComponentsInChildren<PlatformCollisionLogic>(true)).Distinct()
            .ToDictionary(t => t, t => t.transform.parent.position.ToString("F4") + "/" + t.transform.parent.lossyScale.ToString("F4"));
        topology = Topology();
        TriggerTile.Pressed += OnTriggerPressed;
        DisappearingPlatform.GroupStateChanged += OnGroupChanged;
    }
    private void OnDestroy()
    {
        TriggerTile.Pressed -= OnTriggerPressed;
        DisappearingPlatform.GroupStateChanged -= OnGroupChanged;
    }
    private void OnGroupChanged(string id, bool active)
    {
        if (groups == null || !groups.Any(g => g.groupId == id)) return;
        string current = Topology();
        if (current != topology) { navigationDirty = true; collisionDirty = true; }
        topology = current;
    }
    private string Topology() => string.Join("|", topologyKeys.Where(pair => pair.Key != null && pair.Key.enabled)
        .Select(pair => pair.Value).Distinct().OrderBy(key => key));
    private void OnTriggerPressed(string id, Vector3 position)
    {
        if (!triggers.Any(t => t.groupId == id)) return;
        triggerPresses.Add(new TriggerPress { group = id, position = position, seconds = Time.time - started });
        if (triggerGoal != null && triggerGoal.groupId == id) triggerTouched = true;
    }
    private bool NeedsTrigger(TriggerTile trigger)
    {
        if (trigger == null || !trigger.enabled || !trigger.gameObject.activeInHierarchy) return false;
        var collider = trigger.GetComponent<Collider>();
        return collider != null && collider.enabled && groups.Any(g => g.groupId == trigger.groupId && !g.inverted &&
            g.GetComponentsInChildren<PlatformCollisionLogic>(true).Any(t => !t.enabled));
    }
    private void CacheTriggerReach(int index, Vector3 anchor)
    {
        if (index == 0) navigationTriggers = new bool[navigationPoints.Count][];
        navigationTriggers[index] = new bool[triggers.Length];
        for (int i = 0; i < triggers.Length; i++)
        {
            var collider = triggers[i].GetComponent<Collider>();
            navigationTriggers[index][i] = collider != null && collider.enabled && CanReachKeyFromAnchor(anchor, collider);
        }
    }
    private bool IsTriggerGoal(Vector3 anchor, int cachedIndex)
    {
        for (int i = 0; i < triggers.Length; i++)
        {
            if (!NeedsTrigger(triggers[i])) continue;
            var collider = triggers[i].GetComponent<Collider>();
            bool reachable = cachedIndex >= 0 && navigationTriggers != null ? navigationTriggers[cachedIndex][i] :
                CanReachKeyFromAnchor(anchor, collider);
            if (!reachable) continue;
            triggerGoal = triggers[i]; objective = "activate group " + triggerGoal.groupId;
            return true;
        }
        return false;
    }
    private bool PlanNextStance(Vector3? contact = null)
    {
        planForTrigger = false; triggerGoal = null;
        if (PlanFromHands(contact)) return true;
        planForTrigger = true;
        bool found = PlanFromHands(contact);
        planForTrigger = false;
        return found;
    }
    private bool PlanFromHands(Vector3? contact)
    {
        if (PlanStance(contact)) return true;
        // A wall can separate the two grips. Exhausting routes from the last
        // moved hand does not mean the other hand cannot reposition its support.
        for (int pad = 0; pad < 2; pad++)
        {
            if (!player.EditorTestGripped(pad) || Vector3.Distance(player.padRb[pad].position + Vector3.up * .04f, previousStance) < .06f) continue;
            if (PlanStance(null, pad)) return true;
        }
        return false;
    }
    private bool TryBeginTriggerTouch()
    {
        if (!NeedsTrigger(triggerGoal)) return false;
        int pad = lastMovedPad >= 0 ? 1 - lastMovedPad : 0;
        if (!player.EditorTestGripped(1 - pad)) return false;
        var anchor = player.padRb[1 - pad].position;
        var collider = triggerGoal.GetComponent<Collider>();
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var point in TouchPoints(collider, anchor))
        {
            if (Vector3.Distance(anchor, point) > span || Mathf.Abs(point.y - anchor.y) > 1.65f || !Clear(point)) continue;
            var path = FindDragPath(player.padRb[pad].position, point, anchor);
            if (path == null || path.Any(p => Mathf.Abs(p.y - anchor.y) > 1.65f)) continue;
            if (!player.EditorTestBeginDrag(pad, path[0])) break;
            movingPad = pad; dragPath = path; dragIndex = 0; target = point; triggerTouched = false;
            trace.Add(new GripRecord { seconds = Time.time - started, pad = pad,
                from = player.padRb[pad].position, requested = target, objective = "press group " + triggerGoal.groupId });
            phase = "trigger"; phaseStarted = Time.time; reachedAt = -1;
            maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
            return true;
        }
        maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        return false;
    }
    private void UpdateTriggerTouch()
    {
        if (!triggerTouched)
        {
            if (Time.time - phaseStarted > 5) Finish(false, "Бот не смог нажать кнопку пэдом.");
            return;
        }
        RefreshBounds(); cachedLandings.Clear();
        var anchor = player.padRb[1 - movingPad].position;
        var from = player.padRb[movingPad].position;
        foreach (var landing in Holds().Select(p => Landing(p, movingPad)).OrderBy(p => Vector3.Distance(from, p)))
        {
            if (!InReach(anchor, landing)) continue;
            var path = FindDragPath(from, landing, anchor);
            if (path == null) continue;
            trace[trace.Count - 1].actual = from;
            trace.Add(new GripRecord { seconds = Time.time - started, pad = movingPad,
                from = from, requested = landing, objective = "grip after trigger" });
            target = landing; dragPath = path; dragIndex = 0; phase = "drag";
            phaseStarted = Time.time; reachedAt = -1; triggerGoal = null;
            return;
        }
        Finish(false, "Кнопка нажата, но бот не нашёл опору для свободной руки.");
    }
}
#endif
