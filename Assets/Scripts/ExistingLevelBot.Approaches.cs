#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class MechanismApproach
    {
        public int anchorPad;
        public Vector3 anchor, contact, exit, stance, freeAnchor;
        public bool stageFreeHand, remote;
        public List<Vector3> positioning;
        public float score;
    }
    private readonly Dictionary<string, int> approachAttempts = new Dictionary<string, int>();
    private readonly Dictionary<string, int> failedApproachPositions = new Dictionary<string, int>();
    private List<MechanismApproach> approachCandidates;
    private int approachIndex;
    private MechanismApproach bestApproach, preparedApproach;
    private TriggerTile approachTrigger, preparedApproachTrigger;
    private IEnumerator approachEvaluation;
    private TriggerTile approachTravelTrigger;
    private Vector3 approachTravelStance;
    private MechanismApproach approachTravelPlan;
    private uint approachTravelState;
    private int approachTravelContactVersion;

    private bool ShouldPrepareMechanismApproach(TriggerTile trigger) =>
        groups.Any(g => g.groupId == trigger.groupId && g.activeWindow > 0) &&
        (preparedApproachTrigger != trigger || preparedApproach != null &&
            !PreferredApproachAnchor(trigger, preparedApproach.anchorPad));

    private bool PreferredApproachAnchor(TriggerTile trigger, int pad) => preparedApproachTrigger == trigger &&
        preparedApproach != null && preparedApproach.anchorPad == pad && player.EditorTestGripped(pad) &&
        Vector3.Distance(player.padRb[pad].position, preparedApproach.anchor) < .12f;

    private bool PreferredApproachExit(TriggerTile trigger, Vector3 point) => preparedApproachTrigger == trigger &&
        preparedApproach != null && PreferredApproachAnchor(trigger, preparedApproach.anchorPad) &&
        Vector3.Distance(point, preparedApproach.exit) < .08f;

    private bool PreferredApproachContact(TriggerTile trigger, int anchorPad, Vector3 point) =>
        PreferredApproachAnchor(trigger, anchorPad) && Vector3.Distance(point, preparedApproach.contact) < .06f;

    private string ApproachKey(TriggerTile trigger, MechanismApproach candidate) => CollectedKeys + "/" +
        trigger.transform.position.ToString("F2") + "/" + candidate.anchorPad + "/" + ProgressPointKey(candidate.anchor) +
        "/" + ContactSide(trigger.GetComponent<Collider>(), candidate.contact) +
        (candidate.stageFreeHand ? "/both:" + ProgressPointKey(candidate.freeAnchor) : "/single");

    private string ApproachPositionKey(TriggerTile trigger, MechanismApproach candidate) =>
        CurrentGroupMask() + "/" + ApproachKey(trigger, candidate);

    private void RejectApproachPositioning()
    {
        if (preparedApproachTrigger == null || preparedApproach == null || phase != "drag" ||
            movingPad != preparedApproach.anchorPad || Vector3.Distance(target, preparedApproach.anchor) > .06f) return;
        string key = ApproachPositionKey(preparedApproachTrigger, preparedApproach);
        failedApproachPositions[key] = failedApproachPositions.TryGetValue(key, out var count) ? count + 1 : 1;
    }

    private void BeginMechanismApproach(TriggerTile trigger)
    {
        if (ResumeLookAhead(trigger)) return;
        DiscardLookAhead(); InitializeApproachCandidates(trigger);
        phase = "approach"; phaseStarted = Time.time;
    }
    private void InitializeApproachCandidates(TriggerTile trigger)
    {
        approachTrigger = trigger; approachIndex = 0; bestApproach = null;
        approachEvaluation = null;
        approachCandidates = new List<MechanismApproach>();
        var local = NearbyLiveHolds(trigger.transform.position, 3)
            .GroupBy(p => ContactSide(trigger.GetComponent<Collider>(), p))
            .SelectMany(side => side.OrderBy(p => Vector3.Distance(p, trigger.transform.position)).Take(8)).ToArray();
        for (int pad = 0; pad < 2; pad++)
        {
            if (ApproachGripped(pad)) approachCandidates.Add(new MechanismApproach
                { anchorPad = pad, anchor = ApproachHand(pad),
                    stance = ApproachHand(pad) + Vector3.up * .04f + Vector3.right * (pad == 0 ? .12f : -.12f) });
            if (!ApproachGripped(1 - pad)) continue;
            foreach (var hold in local)
            {
                var landing = Landing(hold, pad);
                if (Vector3.Distance(landing, ApproachHand(pad)) < .12f) continue;
                approachCandidates.Add(new MechanismApproach { anchorPad = pad, anchor = landing, stance = hold });
            }
        }
    }

    private static float PathLength(Vector3 from, List<Vector3> path)
    {
        float length = 0;
        foreach (var point in path) { length += Vector3.Distance(from, point); from = point; }
        return length;
    }

    private void UpdateMechanismApproach()
    {
        if (!NeedsTrigger(approachTrigger)) { phase = "plan"; phaseStarted = Time.time; return; }
        if (approachIndex < approachCandidates.Count)
        {
            AdvanceApproachEvaluation();
            return;
        }
        preparedApproachTrigger = approachTrigger; preparedApproach = bestApproach;
        triggerGoal = approachTrigger;
        if (bestApproach == null) { phase = "plan"; phaseStarted = Time.time; return; }
        if (bestApproach.remote)
        {
            approachTravelTrigger = approachTrigger; approachTravelStance = bestApproach.stance;
            approachTravelPlan = bestApproach;
            approachTravelState = CurrentGroupMask(); approachTravelContactVersion = approachTrigger.ContactGeometryVersion;
            mechanismIntent = approachTrigger; mechanismIntentAnchor = bestApproach.stance;
            preparedApproachTrigger = null; preparedApproach = null;
            phase = "plan"; phaseStarted = Time.time;
            return;
        }
        if (Vector3.Distance(player.padRb[bestApproach.anchorPad].position, bestApproach.anchor) < .12f)
        { phase = "plan"; phaseStarted = Time.time; return; }
        movingPad = bestApproach.anchorPad; target = bestApproach.anchor;
        bool poseFits = CanMaintainGripPose(movingPad == 0 ? target : player.padRb[0].position,
            movingPad == 1 ? target : player.padRb[1].position);
        dragPath = poseFits ? FindDragPath(player.padRb[movingPad].position, target, player.padRb[1 - movingPad].position) : null;
        dragIndex = 0;
        if (dragPath == null || !player.EditorTestBeginDrag(movingPad, dragPath[0]))
        { preparedApproachTrigger = null; phase = "plan"; phaseStarted = Time.time; return; }
        stance = target;
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = movingPad, from = player.padRb[movingPad].position,
            requested = target, objective = "position before group " + approachTrigger.groupId });
        RememberTransferAttempt();
        phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
    }

    private void AdvanceApproachEvaluation()
    {
        if (approachCandidates == null || approachIndex >= approachCandidates.Count) return;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        do
        {
            if (approachEvaluation == null) approachEvaluation = EvaluateMechanismApproach(approachCandidates[approachIndex]);
            if (!approachEvaluation.MoveNext()) { approachEvaluation = null; approachIndex++; }
        }
        while (approachIndex < approachCandidates.Count && watch.Elapsed.TotalMilliseconds < 2);
        maxPlanningMilliseconds = Mathf.Max(maxPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
    }

    private IEnumerator EvaluateMechanismApproach(MechanismApproach candidate)
    {
        int freePad = 1 - candidate.anchorPad;
        if (Vector3.Distance(ApproachHand(candidate.anchorPad), candidate.anchor) >= .12f)
        {
            if (!ApproachGripped(freePad)) yield break;
            if (IsRejectedStance(candidate.anchor)) yield break;
            bool poseFits = CanMaintainGripPose(
                candidate.anchorPad == 0 ? candidate.anchor : ApproachHand(freePad),
                candidate.anchorPad == 1 ? candidate.anchor : ApproachHand(freePad));
            candidate.positioning = poseFits ? FindDragPath(ApproachHand(candidate.anchorPad), candidate.anchor,
                ApproachHand(freePad)) : null;
            candidate.remote = candidate.positioning == null;
            yield return null;
        }
        else if (!ApproachGripped(candidate.anchorPad)) yield break;
        if (!candidate.remote)
        {
            var current = EvaluateApproachContact(candidate, ApproachHand(freePad), false, 0);
            while (current.MoveNext()) yield return null;
        }
        var staged = Landing(candidate.stance, freePad);
        if (Vector3.Distance(staged, ApproachHand(freePad)) < .12f || !Clear(staged) || !HasSupport(staged)) yield break;
        var staging = candidate.remote ? null : FindDragPath(ApproachHand(freePad), staged, candidate.anchor);
        if (!candidate.remote && staging == null) yield break;
        var together = EvaluateApproachContact(candidate, staged, true, candidate.remote ?
            Vector3.Distance(ApproachHand(freePad), staged) : PathLength(ApproachHand(freePad), staging));
        while (together.MoveNext()) yield return null;
    }

    private IEnumerator EvaluateApproachContact(MechanismApproach candidate, Vector3 freeStart, bool stageFree, float stagingLength)
    {
        int freePad = 1 - candidate.anchorPad;
        var collider = approachTrigger.GetComponent<Collider>();
        var contacts = new List<KeyValuePair<Vector3, List<Vector3>>>();
        var sides = new HashSet<int>();
        foreach (var point in TouchPoints(collider, candidate.anchor))
        {
            int side = ContactSide(collider, point);
            if (sides.Contains(side) || !Clear(point) || point.y - candidate.anchor.y > 1.65f ||
                FailedTriggerFrom(approachTrigger, candidate.anchor, candidate.anchorPad, point, freeStart)) continue;
            var path = FindTouchPath(freeStart, point, candidate.anchor);
            if (path == null) { yield return null; continue; }
            contacts.Add(new KeyValuePair<Vector3, List<Vector3>>(point, path)); sides.Add(side);
            yield return null;
        }
        if (contacts.Count == 0) yield break;
        yield return null;
        uint state = CurrentGroupMask();
        var enabledSurfaces = new List<Bounds>();
        var removedSolids = new List<Bounds>();
        for (int i = 0; i < groups.Length; i++)
            if (groups[i].groupId == approachTrigger.groupId)
            {
                if (groups[i].inverted) state &= ~(1u << i); else state |= 1u << i;
                if (groups[i].inverted) removedSolids.AddRange(preparationSolids.Where(s => s.group == i).Select(s => s.bounds));
                else enabledSurfaces.AddRange(preparationSurfaces.Where(s => s.group == i && !s.animated).Select(s => s.bounds));
            }
        var destination = RouteDestination(collider.bounds.center);
        var exits = preparedNodes.Where(n => n.variants[state & n.dependencies].valid && (enabledSurfaces.Any(b =>
            n.point.x >= b.min.x && n.point.x <= b.max.x && Mathf.Abs(n.point.y - b.max.y - player.EditorTestPadRadius - .04f) < .06f) ||
            removedSolids.Any(b => destination.x < candidate.anchor.x ?
                candidate.anchor.x > b.max.x && n.point.x < b.min.x - .2f :
                candidate.anchor.x < b.min.x && n.point.x > b.max.x + .2f)))
            .Where(n => InReach(candidate.anchor, n.variants[state & n.dependencies].landings[freePad]))
            .OrderBy(n => Vector3.Distance(n.point, destination)).Take(8).ToArray();
        foreach (var contact in contacts)
        foreach (var node in exits)
        {
            var liveGeometry = CaptureNavigationGeometry();
            try
            {
                UsePreparationGeometry(state);
                var landing = node.variants[state & node.dependencies].landings[freePad];
                if (!InReach(candidate.anchor, landing) || !CanMaintainGripPose(
                    freePad == 0 ? landing : candidate.anchor, freePad == 1 ? landing : candidate.anchor)) continue;
                var touch = contact.Key; var pressPath = contact.Value;
                if (!PressRouteSurvivesActivation(freeStart, pressPath, collider)) continue;
                var path = FindTouchPath(touch, landing, candidate.anchor);
                if (path != null)
                {
                    candidate.contact = touch; candidate.stageFreeHand = stageFree; candidate.freeAnchor = freeStart;
                    failedApproachPositions.TryGetValue(ApproachPositionKey(approachTrigger, candidate), out var failures);
                    if (failures >= 2) continue;
                    approachAttempts.TryGetValue(ApproachKey(approachTrigger, candidate), out var attempts);
                    float score = PathLength(touch, path) + PathLength(freeStart, pressPath) * .6f + stagingLength * .35f +
                        Vector3.Distance(candidate.anchor, landing) * .5f +
                        (candidate.positioning == null ? 0 : PathLength(ApproachHand(candidate.anchorPad), candidate.positioning) * .05f) +
                        Vector3.Distance(landing, destination) * .12f + (attempts + failures) * 2;
                    if (bestApproach == null || score < bestApproach.score)
                        bestApproach = new MechanismApproach { anchorPad = candidate.anchorPad, anchor = candidate.anchor,
                            contact = touch, exit = landing, stance = candidate.stance, stageFreeHand = stageFree,
                            freeAnchor = freeStart, positioning = candidate.positioning, remote = candidate.remote, score = score };
                }
            }
            finally
            {
                preparationMode = false;
                RestoreNavigationGeometry(liveGeometry);
            }
            yield return null;
        }
    }

    private bool PressRouteSurvivesActivation(Vector3 from, List<Vector3> path, Collider button)
    {
        var bounds = ContactBounds(button);
        bool activated = Touches(button, from);
        foreach (var to in path)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / .02f));
            var previous = from;
            for (int i = 1; i <= steps; i++)
            {
                var point = Vector3.Lerp(from, to, (float)i / steps);
                if (activated && !SegmentClear(previous, point)) return false;
                if (Vector3.Distance(bounds.ClosestPoint(point), point) < player.EditorTestPadRadius * .99f)
                { activated = true; if (!Clear(point)) return false; }
                previous = point;
            }
            from = to;
        }
        return activated;
    }

    private bool PositionFreeHandBeforePress(TriggerTile trigger)
    {
        if (preparedApproachTrigger != trigger || preparedApproach == null || !preparedApproach.stageFreeHand ||
            !PreferredApproachAnchor(trigger, preparedApproach.anchorPad)) return false;
        int pad = 1 - preparedApproach.anchorPad;
        var landing = preparedApproach.freeAnchor;
        if (Vector3.Distance(player.padRb[pad].position, landing) < .12f) return false;
        var path = TransferPath(pad, landing);
        if (path != null && StartRecoveredTransfer(pad, landing, landing, path, "position both hands before group " + trigger.groupId)) return true;
        preparedApproachTrigger = null;
        return false;
    }

    private bool ContinueApproachTravel()
    {
        if (approachTravelTrigger == null) return false;
        if (!NeedsTrigger(approachTravelTrigger)) { approachTravelTrigger = null; return false; }
        if (approachTravelState != CurrentGroupMask() || approachTravelContactVersion != approachTravelTrigger.ContactGeometryVersion)
        {
            var trigger = approachTravelTrigger;
            approachTravelTrigger = null; approachTravelPlan = null;
            if (mechanismIntent == trigger) mechanismIntent = null;
            preparedTransfers.Clear(); preparedApproachTrigger = null; preparedApproach = null;
            BeginMechanismApproach(trigger);
            return true;
        }
        if (Enumerable.Range(0, 2).All(p => player.EditorTestGripped(p) &&
            Vector3.Distance(player.padRb[p].position, approachTravelStance) < .35f))
        {
            var trigger = approachTravelTrigger; approachTravelTrigger = null;
            preparedApproachTrigger = trigger; preparedApproach = approachTravelPlan;
            triggerGoal = trigger;
            phase = "plan"; phaseStarted = Time.time;
            return true;
        }
        for (int anchor = 0; anchor < 2; anchor++)
        {
            if (!player.EditorTestGripped(anchor) || Vector3.Distance(player.padRb[anchor].position, approachTravelStance) >= .35f) continue;
            int pad = 1 - anchor;
            var landing = Landing(approachTravelStance, pad);
            var path = TransferPath(pad, landing);
            if (path != null && StartRecoveredTransfer(pad, approachTravelStance, landing, path,
                "bring both hands to button approach")) return true;
        }
        return false;
    }
}
#endif
