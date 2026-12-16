#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class ControlledDrop
    {
        public DisappearingPlatform source, landing;
        public Vector3 sourcePoint;
        public float score;
    }
    private ControlledDrop controlledDrop;
    private string DropDiagnostic()
    {
        if (controlledDrop == null) return "";
        var required = RequiredDropGroup();
        return controlledDrop.source.groupId + ">" + controlledDrop.landing.groupId + " required=" +
            (required != null ? required.groupId : "position") + "\n" + string.Join("\n", triggers.Select(t =>
                t.groupId + " " + t.transform.position + " needs=" + NeedsTrigger(t) + " collider=" +
                t.GetComponent<Collider>().enabled + " active=" + t.gameObject.activeInHierarchy + " reach=" +
                string.Join("/", player.padRb.Select(r => CanReachContactFromAnchor(r.position, t.GetComponent<Collider>(), true).ToString()))));
    }
    private int plannedDrops;
    private bool DropGroupActive(DisappearingPlatform group) =>
        groupSurfaces[System.Array.IndexOf(groups, group)].Any(s => s.enabled);

    private void SelectControlledDrop()
    {
        using (new PlanningScope(this, "drop selection"))
        {
            if (!collectKeys || keys.All(k => k.IsCollected)) return;
            float height = Mathf.Min(player.padRb[0].position.y, player.padRb[1].position.y);
            int preferred = OrderedKey();
            if (preferred >= 0 ? keys[preferred].transform.position.y > height - 2 :
                keys.Where(k => !k.IsCollected).Any(k => k.transform.position.y > height - 2)) return;
            var goal = RouteDestination(player.BodyPosition);
            uint state = CurrentGroupMask();
            for (int landingIndex = 0; landingIndex < groups.Length; landingIndex++)
            {
                var landing = groups[landingIndex];
                if (landing.inverted || landing.activeWindow < 5) continue;
                var floors = new List<Bounds>();
                foreach (var surface in preparationSurfaces.Where(s => s.group == landingIndex && !s.animated))
                {
                    int adjacent = floors.FindIndex(b => Mathf.Abs(b.max.y - surface.bounds.max.y) < .02f &&
                        b.min.x <= surface.bounds.max.x + .02f && b.max.x >= surface.bounds.min.x - .02f);
                    if (adjacent < 0) floors.Add(surface.bounds);
                    else { var joined = floors[adjacent]; joined.Encapsulate(surface.bounds); floors[adjacent] = joined; }
                }
                foreach (var floor in floors)
                foreach (var sourceSurface in preparationSurfaces.Where(s => s.group >= 0 && s.group != landingIndex &&
                    !s.animated && !groups[s.group].inverted && s.bounds.max.y > floor.max.y + 2 &&
                    s.bounds.max.y <= height + .5f && floor.size.x > player.EditorTestPadRadius * 2 + .25f &&
                    floor.center.x >= s.bounds.min.x && floor.center.x <= s.bounds.max.x))
                {
                    float x = floor.center.x;
                    if (preparationSolids.Any(s => s.group != sourceSurface.group && s.group != landingIndex &&
                        GroupEnabled(s.group, state) && x >= s.bounds.min.x - player.EditorTestPadRadius &&
                        x <= s.bounds.max.x + player.EditorTestPadRadius && s.bounds.min.y < sourceSurface.bounds.min.y - .1f &&
                        s.bounds.max.y > floor.max.y + .4f)) continue;
                    var bottom = new Vector3(x, floor.max.y + player.EditorTestPadRadius + .04f, 0);
                    if (Vector3.Distance(bottom, goal) + 1 >= Vector3.Distance(player.BodyPosition, goal)) continue;
                    var point = new Vector3(x, sourceSurface.bounds.max.y + player.EditorTestPadRadius + .04f, 0);
                    float score = Vector3.Distance(point, player.padRb[lastMovedPad >= 0 ? lastMovedPad : 0].position) +
                        Vector3.Distance(bottom, goal);
                    if (controlledDrop != null && controlledDrop.score <= score) continue;
                    controlledDrop = new ControlledDrop { source = groups[sourceSurface.group], landing = landing,
                        sourcePoint = point, score = score };
                }
            }
        }
    }

    private DisappearingPlatform RequiredDropGroup() => controlledDrop == null ? null :
        !DropGroupActive(controlledDrop.source) ? controlledDrop.source :
        !DropGroupActive(controlledDrop.landing) ? controlledDrop.landing : null;

    private bool TryBeginControlledDropTriggerTouch()
    {
        var required = RequiredDropGroup();
        if (required == null) return false;
        var previous = triggerGoal;
        foreach (var trigger in triggers.Where(t => t.groupId == required.groupId && NeedsTrigger(t)))
        {
            var collider = trigger.GetComponent<Collider>();
            if (!Enumerable.Range(0, 2).Any(p => player.EditorTestGripped(p) &&
                CanReachContactFromAnchor(player.padRb[p].position, collider, true))) continue;
            triggerGoal = trigger;
            if (!TryBeginTriggerTouch()) continue;
            objective = "prepare drop group " + required.groupId;
            return true;
        }
        triggerGoal = previous;
        return false;
    }

    private bool IsControlledDropGoal(Vector3 point, int index)
    {
        var required = RequiredDropGroup();
        if (required != null)
        {
            for (int i = 0; i < triggers.Length; i++)
            {
                if (triggers[i].groupId != required.groupId || !NeedsTrigger(triggers[i])) continue;
                bool reachable = index >= 0 ? navigationTriggers[index][i] :
                    CanReachContactFromAnchor(point, triggers[i].GetComponent<Collider>(), true);
                if (!reachable) continue;
                triggerGoal = triggers[i]; objective = "prepare drop group " + required.groupId;
                return true;
            }
            return false;
        }
        objective = "position for controlled drop";
        return Vector3.Distance(point, controlledDrop.sourcePoint) < .22f;
    }

    private bool AtControlledDropColumn(int pad) => player.EditorTestGripped(pad) &&
        Mathf.Abs(player.padRb[pad].position.x - controlledDrop.sourcePoint.x) < .2f &&
        Mathf.Abs(player.padRb[pad].position.y + .04f - controlledDrop.sourcePoint.y) < .09f;

    private bool PositionForControlledDrop()
    {
        if (controlledDrop == null || !DropGroupActive(controlledDrop.source) || !DropGroupActive(controlledDrop.landing)) return false;
        if (AtControlledDropColumn(0) && AtControlledDropColumn(1))
        {
            phase = "drop-wait"; phaseStarted = Time.time; plannedDrops++;
            objective = "wait for group " + controlledDrop.source.groupId + " to expire";
            return true;
        }
        int anchorPad = AtControlledDropColumn(0) ? 0 : AtControlledDropColumn(1) ? 1 : -1;
        if (anchorPad < 0) return false;
        movingPad = 1 - anchorPad;
        target = Landing(controlledDrop.sourcePoint, movingPad);
        var path = FindDragPath(player.padRb[movingPad].position, target, player.padRb[anchorPad].position);
        if (path == null || !player.EditorTestBeginDrag(movingPad, path[0])) return false;
        dragPath = path; dragIndex = 0; stance = controlledDrop.sourcePoint;
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = movingPad, from = player.padRb[movingPad].position,
            requested = target, objective = "align pads for controlled drop" });
        RememberTransferAttempt();
        phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
        return true;
    }
}
#endif
