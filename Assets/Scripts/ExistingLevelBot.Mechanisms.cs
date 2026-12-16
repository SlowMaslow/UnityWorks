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
    private int[] triggerOrder;
    private DisappearingPlatform[] groups;
    private bool[][] navigationTriggers;
    private bool navigationDirty, collisionDirty, planForTrigger, triggerTouched;
    private TriggerTile triggerGoal;
    private TriggerTile unexpectedTrigger;
    private Dictionary<PlatformCollisionLogic, string> topologyKeys;
    private string topology;
    private HashSet<PlatformCollisionLogic> animatedButtonSurfaces;
    private sealed class FailedTriggerApproach
    {
        public TriggerTile trigger;
        public Vector3 anchor, contact, freeHand;
        public int pad, keys;
        public uint state;
    }
    private readonly List<FailedTriggerApproach> failedTriggerApproaches = new List<FailedTriggerApproach>();
    private FailedTriggerApproach triggerAttempt;
    private PlatformCollisionLogic dynamicGripTarget;
    private Vector3? resumeAfterRefresh;
    private int refreshAnchorPad = -1;
    private float triggerAttemptSeconds = 3;
    private int[] triggerGeometryVersions;
    private bool triggerRearming;
    private Vector3 pendingTriggerContact, triggerContactCenter;
    private int WindowAnchorPad => refreshAnchorPad >= 0 ? refreshAnchorPad : lastMovedPad;
    private List<EdgeProfile>[] continuationEdges;
    private readonly HashSet<string> renewedDepartures = new HashSet<string>();
    [Serializable] public sealed class WindowDecision
    {
        public float seconds, remaining, reserveSeconds, transferSeconds;
        public string group;
        public Vector3 anchor, freeHand, landing;
        public bool renewed, canPress;
    }
    private readonly List<WindowDecision> windowDecisions = new List<WindowDecision>();
    private PlatformCollisionLogic ActualGripSurface(Vector3 point)
    {
        for (int pad = 0; pad < 2; pad++)
            if (Vector3.Distance(player.padRb[pad].position, point) < .06f && player.EditorTestGripped(pad))
                return player.EditorTestGripSurface(pad);
        return null;
    }
    private bool TryGripPressedButton(Vector3 anchor, Vector3 from)
    {
        var animator = triggerGoal.GetComponentInParent<Animator>();
        if (animator == null) return false;
        foreach (var surface in animator.GetComponentsInChildren<PlatformCollisionLogic>(true))
        {
            if (!surface.enabled || !surface.gameObject.activeInHierarchy || surface.BodyCollider == null || !surface.BodyCollider.enabled) continue;
            var bounds = surface.BodyCollider.bounds;
            var landing = new Vector3(Mathf.Clamp(from.x, bounds.min.x + .03f, bounds.max.x - .03f),
                surface.SurfaceY + player.EditorTestPadRadius + .04f, 0);
            if (!InReach(anchor, landing)) continue;
            var path = FindTouchPath(from, landing, anchor);
            if (path == null) continue;
            trace[trace.Count - 1].actual = from;
            trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = movingPad, from = from,
                requested = landing, objective = "grip pressed button" });
            dynamicGripTarget = surface; target = landing; stance = landing;
            dragPath = path; dragIndex = 0; phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
            RememberTransferAttempt(); triggerGoal = null;
            return true;
        }
        return false;
    }
    private int ContactSide(Collider collider, Vector3 point)
    {
        var delta = point - ContactBounds(collider).center;
        if (delta.sqrMagnitude < .0001f) return 4;
        return Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) ? delta.x < 0 ? 0 : 1 : delta.y > 0 ? 2 : 3;
    }
    private bool FailedTriggerFrom(TriggerTile trigger, Vector3 anchor, int pad = -1, Vector3? contact = null, Vector3? freeHand = null)
    {
        if (pad < 0) return false;
        var start = freeHand ?? player.padRb[1 - pad].position;
        var attempts = failedTriggerApproaches.Where(a => a.trigger == trigger && a.keys == CollectedKeys &&
            a.state == CurrentGroupMask() && a.pad == pad && Vector3.Distance(a.anchor, anchor) < .28f &&
            Vector3.Distance(a.freeHand, start) < .28f).ToArray();
        if (attempts.Length == 0) return false;
        var collider = trigger.GetComponent<Collider>();
        if (contact.HasValue) return attempts.Any(a => ContactSide(collider, a.contact) == ContactSide(collider, contact.Value));
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        return !TouchPoints(collider, anchor).Any(p => Clear(p) && Vector3.Distance(p, anchor) <= span &&
            p.y - anchor.y <= 1.65f && !attempts.Any(a => ContactSide(collider, a.contact) == ContactSide(collider, p)));
    }
    private void RejectTriggerAttempt()
    {
        resumeAfterRefresh = null;
        if (triggerAttempt != null) failedTriggerApproaches.Add(triggerAttempt);
        triggerAttempt = null; preparedApproachTrigger = null; mechanismIntent = null;
        buttonSupportIntent = null;
    }

    private void InitializeMechanisms()
    {
        triggers = levelRoot.GetComponentsInChildren<TriggerTile>(true);
        triggerGeometryVersions = triggers.Select(t => t.ContactGeometryVersion).ToArray();
        groups = levelRoot.GetComponentsInChildren<DisappearingPlatform>(true);
        groupExpiresAt = Enumerable.Repeat(float.NegativeInfinity, groups.Length).ToArray();
        triggerOrder = Enumerable.Range(0, triggers.Length).OrderBy(i =>
            groups.Any(g => g.groupId == triggers[i].groupId && g.inverted) ? 1 : 0).ToArray();
        animatedButtonSurfaces = new HashSet<PlatformCollisionLogic>(triggers.Select(t => t.GetComponentInParent<Animator>())
            .Where(a => a != null).SelectMany(a => a.GetComponentsInChildren<PlatformCollisionLogic>(true)).Where(t => t.dynamicSurface));
        topologyKeys = groups.SelectMany(g => g.GetComponentsInChildren<PlatformCollisionLogic>(true)).Distinct()
            .ToDictionary(t => t, t => t.transform.parent.position.ToString("F4") + "/" + t.transform.parent.lossyScale.ToString("F4"));
        topology = Topology();
        TriggerTile.Pressed += OnTriggerPressed;
        DisappearingPlatform.GroupStateChanged += OnGroupChanged;
        FailCollider.EditorTestContact += OnFailContact;
    }
    private void OnDestroy()
    {
        CancelKeyEvaluation();
        CancelPostTriggerExit();
        EndPreparation();
        TriggerTile.Pressed -= OnTriggerPressed;
        DisappearingPlatform.GroupStateChanged -= OnGroupChanged;
        FailCollider.EditorTestContact -= OnFailContact;
    }
    private string failContact;
    private void OnFailContact(ClimbController contactedPlayer, FailCollider zone)
    {
        if (contactedPlayer == player) failContact = zone.name;
    }
    private void OnGroupChanged(string id, bool active)
    {
        if (groups == null || !groups.Any(g => g.groupId == id)) return;
        groupStateFrame = -1; buttonContactFrame = -1;
        string current = Topology();
        if (current != topology)
        {
            navigationDirty = true; collisionDirty = true;
            // The pending approach was selected for the old topology. Preserve
            // the mechanism being pressed now; invalidate plans for other ones.
            if (mechanismIntent != null && mechanismIntent.groupId != id)
            {
                var pending = mechanismIntent; mechanismIntent = null;
                if (buttonSupportIntent == pending) buttonSupportIntent = null;
                if (triggerGoal == pending) triggerGoal = null;
                if (approachTravelTrigger == pending) { approachTravelTrigger = null; approachTravelPlan = null; }
                if (preparedApproachTrigger == pending) { preparedApproachTrigger = null; preparedApproach = null; }
                preparedTransfers.Clear();
                if (phase == "approach" && approachTrigger == pending)
                { approachEvaluation = null; phase = "plan"; phaseStarted = Time.time; }
            }
        }
        topology = current;
        mechanismRouteUnavailable = false;
    }
    private string Topology() => string.Join("|", topologyKeys.Where(pair => pair.Key != null && pair.Key.enabled)
        .Select(pair => pair.Value).Distinct().OrderBy(key => key));
    private void OnTriggerPressed(string id, Vector3 position)
    {
        if (!triggers.Any(t => t.groupId == id)) return;
        triggerPresses.Add(new TriggerPress { group = id, position = position, seconds = Time.time - started });
        for (int g = 0; g < groups.Length; g++)
            if (groups[g].groupId == id) groupExpiresAt[g] = ElapsedSeconds + GroupWindowDuration(g);
        if (phase == "drag")
            unexpectedTrigger = triggers.FirstOrDefault(t => t.groupId == id &&
                Vector3.Distance(t.transform.position, position) < .01f && NeedsTrigger(t));
        if (phase == "trigger" && !triggerRearming && triggerGoal != null && triggerGoal.groupId == id &&
            Vector3.Distance(triggerGoal.transform.position, position) < .01f)
        { triggerTouched = true; }
        if (mechanismIntent != null && mechanismIntent.groupId == id) mechanismIntent = null;
    }

    private bool ReactToUnexpectedTrigger()
    {
        if (unexpectedTrigger == null) return false;
        var trigger = unexpectedTrigger; unexpectedTrigger = null;
        if (phase != "drag" || movingPad < 0 || player.EditorTestDraggingPad != movingPad ||
            !player.EditorTestGripped(1 - movingPad)) return false;
        var point = player.padRb[movingPad].position;
        if (trace.Count > 0)
        {
            trace[trace.Count - 1].actual = point;
            trace[trace.Count - 1].durationSeconds = Time.time - phaseStarted;
        }
        RejectInterruptedTransfer();
        approachTravelTrigger = null; resumeAfterRefresh = null;
        triggerGoal = trigger; triggerTouched = true; triggerRearming = false; triggerAttempt = null;
        preparedApproachTrigger = trigger; preparedApproach = null; postTriggerKeyPlanAttempted = false;
        pendingTriggerContact = point; target = point;
        dragPath = new List<Vector3> { point }; dragIndex = 0;
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = movingPad, from = point,
            requested = point, objective = "react to activation of group " + trigger.groupId });
        phase = "trigger"; phaseStarted = Time.time; reachedAt = -1;
        UpdateTriggerTouch();
        return true;
    }
    private bool NeedsTrigger(TriggerTile trigger)
    {
        if (trigger == null || !trigger.enabled || !trigger.gameObject.activeInHierarchy) return false;
        var collider = trigger.GetComponent<Collider>();
        return collider != null && collider.enabled && groups.Where((g, i) => g.groupId == trigger.groupId &&
            groupSurfaces[i].Any(t => g.inverted ? t.enabled : !t.enabled)).Any();
    }
    private bool IsTriggerGoal(Vector3 anchor, int cachedIndex)
    {
        foreach (int i in triggerOrder)
        {
            if (mechanismIntent != null && (triggers[i] != mechanismIntent ||
                Vector3.Distance(anchor, mechanismIntentAnchor) > .16f)) continue;
            if (!NeedsTrigger(triggers[i])) continue;
            if (FailedTriggerFrom(triggers[i], anchor)) continue;
            var collider = triggers[i].GetComponent<Collider>();
            bool reachable = cachedIndex >= 0 && navigationTriggers != null ? navigationTriggers[cachedIndex][i] :
                CanReachContactFromAnchor(anchor, collider, true);
            if (!reachable) continue;
            triggerGoal = triggers[i]; objective = "activate group " + triggerGoal.groupId;
            return true;
        }
        return false;
    }
    private bool PlanNextStance(Vector3? contact = null, bool searchMechanisms = false)
    {
        planForTrigger = false; triggerGoal = null;
        if (approachTravelTrigger != null)
        {
            planForTrigger = true;
            bool approachFound = PlanFromHands(contact);
            planForTrigger = false;
            if (approachFound) return true;
            BeginTransferRecovery(lastMovedPad >= 0 ? 1 - lastMovedPad : 0, approachTravelStance);
            return true;
        }
        if (PlanFromHands(contact)) return true;
        if (searchMechanisms && mechanismIntent == null && BeginMechanismRoute()) return true;
        planForTrigger = true;
        bool found = PlanFromHands(contact);
        planForTrigger = false;
        if (found) return true;
        if (TryReopenSeparatingGate()) return true;
        if (BeginLiveButtonNavigation()) return true;
        if (!found && player.EditorTestDraggingPad < 0 && mechanismIntent != null && !IsRejectedStance(mechanismIntentAnchor))
        {
            triggerGoal = mechanismIntent;
            BeginTransferRecovery(lastMovedPad >= 0 ? 1 - lastMovedPad : 0, mechanismIntentAnchor);
            return true;
        }
        if (!found) mechanismIntent = null;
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
    private bool TryBeginTriggerTouch(bool refreshWindow = false, float reserveSeconds = 2, bool destinationNeedsRefresh = false)
    {
        using (new PlanningScope(this, "button touch preparation"))
        {
            if (!refreshWindow && approachTravelTrigger != null) return false;
            if (!refreshWindow && controlledDrop != null &&
                triggerGoal != mechanismIntent &&
                (RequiredDropGroup() == null || triggerGoal == null || triggerGoal.groupId != RequiredDropGroup().groupId)) return false;
            if (!NeedsTrigger(triggerGoal) && !(refreshWindow &&
                (destinationNeedsRefresh || NeedsWindowRefresh(triggerGoal, reserveSeconds)))) return false;
            if (!refreshWindow && PositionFreeHandBeforePress(triggerGoal)) return true;
            bool preparingDropLanding = controlledDrop != null && DropGroupActive(controlledDrop.source) &&
                triggerGoal.groupId == controlledDrop.landing.groupId;
            if (!refreshWindow && buttonSupportIntent != triggerGoal && !preparingDropLanding && ShouldPrepareMechanismApproach(triggerGoal) &&
                Enumerable.Range(0, 2).Any(p => player.EditorTestGripped(p) &&
                    CanReachContactFromAnchor(player.padRb[p].position, triggerGoal.GetComponent<Collider>(), true)))
            { BeginMechanismApproach(triggerGoal); return true; }
            var collider = triggerGoal.GetComponent<Collider>();
            float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var destination = RouteDestination(collider.bounds.center);
            foreach (int pad in Enumerable.Range(0, 2).Where(p => player.EditorTestGripped(1 - p) &&
                    (!refreshWindow || 1 - p == WindowAnchorPad))
                .OrderBy(p => !refreshWindow && PreferredApproachAnchor(triggerGoal, 1 - p) ? -100 :
                    Vector3.Distance(player.padRb[1 - p].position, destination) + ExpiringSupportPenalty(player.padRb[1 - p].position)))
            {
                var anchor = player.padRb[1 - pad].position;
                if (FailedTriggerFrom(triggerGoal, anchor, 1 - pad)) continue;
                if (!refreshWindow && buttonSupportIntent == triggerGoal && !ButtonSupportTransferClear(anchor,
                    buttonSupportIntentPoint, buttonSupportIntentExit, pad, StateAfterButton(triggerGoal, CurrentGroupMask()))) continue;
                var contacts = TouchPoints(collider, anchor);
                if (!refreshWindow && buttonSupportIntent == triggerGoal)
                    contacts = contacts.Select(p => new Vector3(buttonSupportIntentPoint.x, p.y, 0)).Distinct();
                foreach (var point in contacts.OrderBy(p =>
                    PreferredApproachContact(triggerGoal, 1 - pad, p) ? -100 : Vector3.Distance(p, anchor)))
                {
                    if (!refreshWindow && buttonSupportIntent == triggerGoal && !ButtonGripContact(triggerGoal, point)) continue;
                    if (Vector3.Distance(anchor, point) > span || point.y - anchor.y > 1.65f || !Clear(point) ||
                        FailedTriggerFrom(triggerGoal, anchor, 1 - pad, point)) continue;
                    var path = !refreshWindow && buttonSupportIntent == triggerGoal ?
                        ButtonSupportTouchPath(player.padRb[pad].position, point, anchor, triggerGoal) :
                        FindTouchPath(player.padRb[pad].position, point, anchor);
                    if (path == null || path.Any(p => p.y - anchor.y > 1.65f)) continue;
                    List<Vector3> rearmPath = null;
                    if (Touches(collider, player.padRb[pad].position))
                    {
                        rearmPath = TriggerExitPath(collider, player.padRb[pad].position, anchor);
                        if (rearmPath == null) continue;
                        path = !refreshWindow && buttonSupportIntent == triggerGoal ?
                            ButtonSupportTouchPath(rearmPath[rearmPath.Count - 1], point, anchor, triggerGoal) :
                            FindTouchPath(rearmPath[rearmPath.Count - 1], point, anchor);
                        if (path == null) continue;
                    }
                    var fullPath = rearmPath == null ? path : rearmPath.Concat(path).ToList();
                    var initialPath = rearmPath ?? path;
                    var untilPress = PathToFirstContact(player.padRb[pad].position, fullPath, collider);
                    if (!AnchorWindowAllows(pad, EstimateTransferSeconds(player.padRb[pad].position,
                        untilPress[untilPress.Count - 1], untilPress) + .1f, point)) continue;
                    if (!player.EditorTestBeginDrag(pad, initialPath[0])) break;
                    if (!refreshWindow && preparedApproachTrigger == triggerGoal && preparedApproach != null)
                    {
                        string approachKey = ApproachKey(triggerGoal, preparedApproach);
                        approachAttempts[approachKey] = approachAttempts.TryGetValue(approachKey, out var attempts) ? attempts + 1 : 1;
                    }
                    // A refresh must advance the trailing hand from the newest grip.
                    // The original button approach describes an earlier, lower pose.
                    if (refreshWindow) { preparedApproachTrigger = null; preparedApproach = null; }
                    movingPad = pad; dragPath = initialPath; dragIndex = 0;
                    triggerRearming = rearmPath != null; pendingTriggerContact = point;
                    target = triggerRearming ? rearmPath[rearmPath.Count - 1] : point;
                    triggerContactCenter = collider.bounds.center; triggerTouched = false;
                    postTriggerKeyPlanAttempted = false;
                    triggerAttempt = new FailedTriggerApproach { trigger = triggerGoal, anchor = anchor, contact = point,
                        freeHand = player.padRb[pad].position,
                        pad = 1 - pad, keys = CollectedKeys, state = CurrentGroupMask() };
                    trace.Add(new GripRecord { seconds = Time.time - started, pad = pad,
                        from = player.padRb[pad].position, requested = point, plannedPath = fullPath.ToArray(), objective = "press group " + triggerGoal.groupId });
                    triggerAttemptSeconds = Mathf.Max(3, EstimateTransferSeconds(player.padRb[pad].position, point, fullPath) + .75f);
                    phase = "trigger"; phaseStarted = Time.time; reachedAt = -1;
                    maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
                    return true;
                }
            }
            maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
            return false;
        }
    }
    private List<Vector3> TriggerExitPath(Collider collider, Vector3 from, Vector3 anchor)
    {
        var bounds = collider.bounds;
        foreach (var direction in new[] { Vector3.up, Vector3.left, Vector3.right, Vector3.down })
        {
            float extent = Mathf.Abs(direction.x) > 0 ? bounds.extents.x : bounds.extents.y;
            var exit = bounds.center + direction * (extent + player.EditorTestPadRadius + .05f);
            exit.z = 0;
            if (!Clear(exit) || Touches(collider, exit)) continue;
            var path = FindTouchPath(from, exit, anchor);
            if (path != null) return path;
        }
        return null;
    }
    private void ObserveTriggerGeometry()
    {
        if (triggerGeometryVersions == null) return;
        for (int i = 0; i < triggers.Length; i++)
        {
            if (triggers[i] == null || triggerGeometryVersions[i] == triggers[i].ContactGeometryVersion) continue;
            triggerGeometryVersions[i] = triggers[i].ContactGeometryVersion; collisionDirty = true;
            buttonContactFrame = -1;
            if (liveButtonNodes) navigationDirty = true;
        }
        if (phase != "trigger" || triggerGoal == null || triggerTouched) return;
        var center = triggerGoal.GetComponent<Collider>().bounds.center;
        var delta = center - triggerContactCenter;
        if (delta.sqrMagnitude < .000001f) return;
        pendingTriggerContact += delta;
        if (!triggerRearming) { target = pendingTriggerContact; dragPath[dragPath.Count - 1] = target; }
        triggerContactCenter = center;
    }
    private Vector3 RouteDestination(Vector3 from)
    {
        if (controlledDrop != null) return controlledDrop.sourcePoint;
        int preferred = OrderedKey();
        if (collectKeys && keys.Any(k => !k.IsCollected))
            return preferred >= 0 ? keys[preferred].transform.position : keys.Where(k => !k.IsCollected)
                .OrderBy(k => Vector3.Distance(from, k.transform.position)).First().transform.position;
        return finishCollider.bounds.center;
    }
    private float ExpiringSupportPenalty(Vector3 point)
    {
        int group = TimedSupportGroup(point);
        if (group < 0 || controlledDrop != null && groups[group] == controlledDrop.source) return 0;
        return Mathf.Max(0, 2 - GroupWindowRemaining(group)) * 4;
    }
    private bool NeedsWindowRefresh(TriggerTile trigger) => NeedsWindowRefresh(trigger, 2);
    private bool NeedsWindowRefresh(TriggerTile trigger, float reserveSeconds)
    {
        if (trigger == null || !trigger.enabled || !trigger.gameObject.activeInHierarchy || WindowAnchorPad < 0 ||
            !player.EditorTestGripped(WindowAnchorPad)) return false;
        if (controlledDrop != null && trigger.groupId == controlledDrop.source.groupId &&
            DropGroupActive(controlledDrop.landing) && Enumerable.Range(0, 2).Any(AtControlledDropColumn)) return false;
        var anchor = player.padRb[WindowAnchorPad].position;
        var actualSupport = player.EditorTestGripSurface(WindowAnchorPad);
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            if (reserveSeconds > 2 && reserveSeconds > group.activeWindow - .5f) continue;
            if (group.groupId != trigger.groupId || group.inverted ||
                (actualSupport != null ? !groupSurfaces[i].Contains(actualSupport) : !groupSurfaces[i].Any(s => s != null && s.enabled &&
                s.WithinXBounds(anchor.x, .015f) && Mathf.Abs(anchor.y - s.SurfaceY - player.EditorTestPadRadius) < .09f))) continue;
            var press = triggerPresses.LastOrDefault(t => t.group == group.groupId);
            if (press != null && press.seconds + group.activeWindow - ElapsedSeconds < Mathf.Max(2, reserveSeconds)) return true;
        }
        return false;
    }
    private bool TryRefreshSupportWindow(float reserveSeconds = 2)
    {
        foreach (bool acted in RefreshSupportWindowSteps(reserveSeconds)) if (acted) return true;
        return false;
    }
    private IEnumerable<bool> RefreshSupportWindowSteps(float reserveSeconds)
    {
        var previousGoal = triggerGoal;
        bool startedAction = false;
        try
        {
            foreach (var trigger in triggers.Where(t => NeedsWindowRefresh(t, reserveSeconds)).OrderBy(t =>
            Vector3.Distance(player.padRb[WindowAnchorPad].position, t.transform.position)))
            {
                foreach (bool acted in LeaveTimedSupportSteps(trigger))
                {
                    if (acted) { startedAction = true; yield return true; yield break; }
                    yield return false;
                }
                yield return false;
                triggerGoal = trigger;
                if (!TryBeginTriggerTouch(true, reserveSeconds)) continue;
                objective = "refresh group " + trigger.groupId;
                startedAction = true;
                yield return true; yield break;
            }
        }
        finally { if (!startedAction) triggerGoal = previousGoal; }
    }
    private IEnumerable<bool> LeaveTimedSupportSteps(TriggerTile trigger)
    {
        if (!fastInput || !alternatingHands) yield break;
        var anchor = player.padRb[WindowAnchorPad].position;
        int pad = 1 - WindowAnchorPad;
        var from = player.padRb[pad].position;
        if (IsPermanentHold(from + Vector3.up * .04f)) yield break;
        var press = triggerPresses.LastOrDefault(t => t.group == trigger.groupId);
        if (press == null) yield break;
        var destination = RouteDestination(anchor);
        foreach (var hold in NearbyLiveHolds(anchor, GripSearchReach).OrderBy(p => Vector3.Distance(p, destination)))
        {
            yield return false;
            var landing = Landing(hold, pad);
            if (!InReach(anchor, landing) || IsRejectedStance(hold) ||
                Vector3.Distance(landing, destination) >= Vector3.Distance(anchor, destination) - .15f) continue;
            bool permanent = PermanentSupportAt(landing, true);
            if (!permanent) continue;
            if (!HasPermanentExitContinuation(landing, trigger.groupId)) continue;
            var path = TransferPath(pad, landing);
            float remaining = groups.Where(g => g.groupId == trigger.groupId && !g.inverted)
                .Select(g => press.seconds + g.activeWindow - ElapsedSeconds).DefaultIfEmpty(0).Min();
            // Include settling and grip confirmation, not just cursor travel.
            if (path == null || EstimateTransferSeconds(from, landing, path) + .15f >= remaining) continue;
            if (!player.EditorTestBeginDrag(pad, path[0])) yield break;
            movingPad = pad; target = landing; stance = hold; dragPath = path; dragIndex = 0;
            triggerGoal = null; objective = "leave timed support";
            trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = pad, from = from,
                requested = landing, objective = objective });
            RememberTransferAttempt(); phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
            yield return true; yield break;
        }
    }
    private bool HasPermanentExitContinuation(Vector3 landing, string expiredGroup)
    {
        uint state = CurrentGroupMask();
        for (int i = 0; i < groups.Length; i++)
            if (groups[i].groupId == expiredGroup && !groups[i].inverted) state &= ~(1u << i);
        var routeTrigger = triggerGoal != null && triggerGoal.groupId != expiredGroup ? triggerGoal : mechanismIntent;
        int triggerIndex = routeTrigger != null ? Array.IndexOf(triggers, routeTrigger) : -1;
        int preferred = OrderedKey();
        string goalContext = preferred + "/" + collectKeys + "/" + string.Concat(keys.Select(k => k.IsCollected ? '1' : '0'));
        EnsureContinuationIndex();
        var cacheKey = Tuple.Create(state, triggerIndex, goalContext);
        if (!permanentExitFields.TryGetValue(cacheKey, out var reachable))
        {
            bool remaining = collectKeys && keys.Any(k => !k.IsCollected);
            var remainingKeys = Enumerable.Range(0, keys.Length).Where(k => !keys[k].IsCollected && (preferred < 0 || preferred == k)).ToArray();
            reachable = BuildPermanentExitField(state, triggerIndex, remaining, remainingKeys);
            if (permanentExitFields.Count >= 16) permanentExitFields.Clear();
            permanentExitFields[cacheKey] = reachable;
        }
        foreach (int i in NearbyNavigationPoints(landing, preparedPointCells))
            if (reachable[i] && Vector3.Distance(landing, preparedNodes[i].point) < .35f) return true;
        return false;
    }
    private bool IsPermanentHold(Vector3 point) => PermanentSupportAt(point);
    private bool TryRefreshTransferWindow(Vector3 landing, float reserveSeconds, int transferPad = -1)
    {
        refreshAnchorPad = transferPad >= 0 ? 1 - transferPad : -1;
        try { return RefreshTransferWindow(landing, reserveSeconds); }
        finally { refreshAnchorPad = -1; }
    }
    private bool RefreshTransferWindow(Vector3 landing, float reserveSeconds)
    {
        float transferSeconds = reserveSeconds;
        reserveSeconds = Mathf.Max(LastRefreshOpportunityBudget(landing, reserveSeconds), NextButtonPressBudget(landing, reserveSeconds));
        string departure = CollectedKeys + "/" + CurrentGroupMask() + "/" +
            (WindowAnchorPad >= 0 ? ProgressPointKey(player.padRb[WindowAnchorPad].position) : "none") + ">" + ProgressPointKey(landing);
        if (TryRenewSeparatingGate(landing, transferSeconds, departure)) return true;
        if (renewedDepartures.Contains(departure)) reserveSeconds = 2;
        var decisions = new List<WindowDecision>();
        if (WindowAnchorPad >= 0)
        for (int g = 0; g < groups.Length; g++)
        {
            var group = groups[g];
            var press = triggerPresses.LastOrDefault(t => t.group == group.groupId);
            if (group.inverted || press == null || !groupSurfaces[g].Any(s => s != null && s.enabled &&
                (s == player.EditorTestGripSurface(WindowAnchorPad) || s.WithinXBounds(landing.x, .015f) &&
                Mathf.Abs(landing.y - s.SurfaceY - player.EditorTestPadRadius - .04f) < .06f))) continue;
            var anchor = player.padRb[WindowAnchorPad].position;
            var decision = new WindowDecision { seconds = ElapsedSeconds, group = group.groupId,
                remaining = press.seconds + group.activeWindow - ElapsedSeconds, reserveSeconds = reserveSeconds,
                transferSeconds = transferSeconds, anchor = anchor, freeHand = player.padRb[1 - WindowAnchorPad].position,
                landing = landing, canPress = triggers.Any(t => t.groupId == group.groupId &&
                    CanReachContactFromAnchor(anchor, t.GetComponent<Collider>(), true)) };
            decisions.Add(decision); windowDecisions.Add(decision);
        }
        if (TryRefreshSupportWindow(reserveSeconds))
        {
            if (phase == "trigger")
            { resumeAfterRefresh = landing; if (reserveSeconds > 2) renewedDepartures.Add(departure);
                foreach (var decision in decisions) decision.renewed = true; }
            return true;
        }
        var previousGoal = triggerGoal;
        for (int i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            if (group.inverted || reserveSeconds > group.activeWindow - .5f || !groupSurfaces[i].Any(s =>
                s != null && s.enabled && s.WithinXBounds(landing.x, .015f) &&
                Mathf.Abs(landing.y - s.SurfaceY - player.EditorTestPadRadius - .04f) < .06f)) continue;
            var press = triggerPresses.LastOrDefault(t => t.group == group.groupId);
            if (press == null || press.seconds + group.activeWindow - ElapsedSeconds >= Mathf.Max(2, reserveSeconds)) continue;
            foreach (var trigger in triggers.Where(t => t.groupId == group.groupId).OrderBy(t =>
                Vector3.Distance(player.padRb[WindowAnchorPad].position, t.transform.position)))
            {
                triggerGoal = trigger;
                if (!TryBeginTriggerTouch(true, reserveSeconds, true)) continue;
                resumeAfterRefresh = landing;
                if (reserveSeconds > 2) renewedDepartures.Add(departure);
                objective = "renew destination group " + group.groupId;
                foreach (var decision in decisions) decision.renewed = true;
                return true;
            }
        }
        triggerGoal = previousGoal;
        return false;
    }
    private float LastRefreshOpportunityBudget(Vector3 landing, float transferSeconds)
    {
        if (WindowAnchorPad < 0 || plannedStanceRoute.Count == 0) return transferSeconds;
        int pad = 1 - WindowAnchorPad;
        int first = plannedStanceRoute.FindIndex(p => Vector3.Distance(Landing(p, pad), landing) < .12f);
        if (first < 0) return transferSeconds;
        var anchor = player.padRb[WindowAnchorPad].position;
        var actualSupport = player.EditorTestGripSurface(WindowAnchorPad);
        float budget = transferSeconds;
        for (int g = 0; g < groups.Length; g++)
        {
            var group = groups[g];
            if (group.inverted || group.activeWindow <= 2 || (!groupSurfaces[g].Contains(actualSupport) &&
                !groupSurfaces[g].Any(s => s != null && s.enabled && s.WithinXBounds(landing.x, .015f) &&
                    Mathf.Abs(landing.y - s.SurfaceY - player.EditorTestPadRadius - .04f) < .06f))) continue;
            bool lastChance = triggers.Where(t => t.groupId == group.groupId).Any(t =>
                CanReachContactFromAnchor(anchor, t.GetComponent<Collider>(), true) &&
                !CanReachContactFromAnchor(landing - Vector3.up * .04f, t.GetComponent<Collider>(), true));
            if (!lastChance) continue;
            var hands = new[] { player.padRb[0].position, player.padRb[1].position };
            hands[pad] = landing - Vector3.up * .04f;
            float duration = transferSeconds;
            bool safe = false;
            for (int step = first; step < plannedStanceRoute.Count && step < first + 8 && !safe; step++)
            {
                var center = plannedStanceRoute[step];
                for (int hand = 0; hand < 2; hand++)
                {
                    int nextPad = (pad + (step == first ? 1 : 0) + hand) % 2;
                    if (step == first && nextPad == pad) continue;
                    var next = Landing(center, nextPad);
                    duration += EstimateTransferSeconds(hands[nextPad], next, new List<Vector3> { next });
                    hands[nextPad] = next - Vector3.up * .04f;
                    if (IsPermanentHold(next) && HasPermanentExitContinuation(next, group.groupId))
                    { safe = true; break; }
                }
            }
            if (!safe) duration += 1.5f;
            budget = Mathf.Max(budget, Mathf.Min(group.activeWindow - .5f, duration + .35f));
        }
        return budget;
    }
    private float NextButtonPressBudget(Vector3 landing, float transferSeconds)
    {
        if (WindowAnchorPad < 0 || IsPermanentHold(landing)) return transferSeconds;
        var futureAnchor = landing - Vector3.up * .04f;
        var futureFreeHand = player.padRb[WindowAnchorPad].position;
        float reserve = transferSeconds;
        for (int g = 0; g < groups.Length; g++)
        {
            var group = groups[g];
            if (group.inverted || group.activeWindow <= 3.1f || !groupSurfaces[g].Any(s => s != null && s.enabled &&
                s.WithinXBounds(landing.x, .015f) && Mathf.Abs(landing.y - s.SurfaceY - player.EditorTestPadRadius - .04f) < .06f)) continue;
            float nextPress = float.PositiveInfinity;
            foreach (var trigger in triggers.Where(t => t.groupId == group.groupId))
            foreach (var point in TouchPoints(trigger.GetComponent<Collider>(), futureAnchor))
            {
                if (!Clear(point) || point.y - futureAnchor.y > 1.65f) continue;
                var path = FindTouchPath(futureFreeHand, point, futureAnchor);
                if (path == null) continue;
                nextPress = Mathf.Min(nextPress, EstimateTransferSeconds(futureFreeHand, point, path));
                break;
            }
            if (!float.IsPositiveInfinity(nextPress)) reserve = Mathf.Max(reserve,
                Mathf.Min(group.activeWindow - .5f, transferSeconds + nextPress + .35f));
        }
        return reserve;
    }
    private bool TryBeginReachableTriggerTouch()
    {
        var previousGoal = triggerGoal;
        foreach (var trigger in triggers.Where(NeedsTrigger).OrderBy(t =>
            Enumerable.Range(0, 2).Where(player.EditorTestGripped)
                .Select(p => Vector3.Distance(player.padRb[p].position, t.transform.position)).DefaultIfEmpty(float.PositiveInfinity).Min()))
        {
            triggerGoal = trigger;
            if (!TryBeginTriggerTouch()) continue;
            objective = "activate group " + trigger.groupId;
            return true;
        }
        triggerGoal = previousGoal;
        return false;
    }
    private void UpdateTriggerTouch()
    {
        if (triggerRearming)
        {
            var collider = triggerGoal.GetComponent<Collider>();
            var rearmFrom = player.padRb[movingPad].position;
            if (!Touches(collider, rearmFrom) && Vector3.Distance(rearmFrom, target) < .04f)
            {
                var path = FindTouchPath(rearmFrom, pendingTriggerContact, player.padRb[1 - movingPad].position);
                if (path != null)
                { dragPath = path; dragIndex = 0; target = pendingTriggerContact; triggerRearming = false; }
            }
        }
        bool completingApproach = triggerTouched && buttonSupportIntent != triggerGoal && preparedApproachTrigger == triggerGoal && preparedApproach != null &&
            Vector3.Distance(player.padRb[movingPad].position, pendingTriggerContact) > .08f &&
            ContactSide(triggerGoal.GetComponent<Collider>(), player.padRb[movingPad].position) !=
                ContactSide(triggerGoal.GetComponent<Collider>(), pendingTriggerContact);
        if (!triggerTouched || completingApproach)
        {
            if (Time.time - phaseStarted > triggerAttemptSeconds)
            {
                trace[trace.Count - 1].actual = player.padRb[movingPad].position;
                RejectTriggerAttempt(); player.EditorTestRelease(movingPad);
                triggerGoal = null; phase = "plan"; phaseStarted = Time.time;
            }
            return;
        }
        trace[trace.Count - 1].durationSeconds = Time.time - phaseStarted;
        triggerAttempt = null;
        RefreshBounds(); cachedLandings.Clear();
        var anchor = player.padRb[1 - movingPad].position;
        var from = player.padRb[movingPad].position;
        bool needsButtonSupport = (buttonSupportIntent == triggerGoal || preparedApproachTrigger == triggerGoal && preparedApproach == null) &&
            groups.Any(g => g.groupId == triggerGoal.groupId && !g.inverted && g.activeWindow > 0);
        if (needsButtonSupport && player.EditorTestCanGrip(movingPad) && player.EditorTestRelease(movingPad))
        {
            resumeAfterRefresh = null;
            trace[trace.Count - 1].actual = from;
            lastMovedPad = movingPad; successfulGrips++; RememberGripPose();
            objective = "climb from pressed button";
            if (buttonSupportIntent == triggerGoal) QueueButtonSupportTransfer();
            buttonSupportIntent = null;
            triggerGoal = null; phase = "plan"; phaseStarted = Time.time;
            return;
        }
        if (needsButtonSupport && TryGripPressedButton(anchor, from)) { resumeAfterRefresh = null; return; }
        if (BeginPostTriggerKeyApproach(from, anchor)) return;
        if (resumeAfterRefresh.HasValue && Clear(resumeAfterRefresh.Value) && InReach(anchor, resumeAfterRefresh.Value))
        {
            var resumePath = FindTouchPath(from, resumeAfterRefresh.Value, anchor);
            if (resumePath != null && BeginPostTriggerGrip(from, resumeAfterRefresh.Value, resumePath, "resume after trigger")) return;
        }
        if (preparedApproachTrigger == triggerGoal && preparedApproach != null &&
            PreferredApproachAnchor(triggerGoal, preparedApproach.anchorPad))
        {
            var landing = preparedApproach.exit;
            var path = FindTouchPath(from, landing, anchor);
            if (path != null && BeginPostTriggerGrip(from, landing, path, "grip after trigger")) return;
        }
        BeginPostTriggerExit();
    }
    private bool BeginPostTriggerGrip(Vector3 from, Vector3 landing, List<Vector3> path, string reason)
    {
        if (!AnchorWindowAllows(movingPad, EstimateTransferSeconds(from, landing, path) + .15f, landing)) return false;
        triggerAttempt = null;
        dynamicGripTarget = MovingGripSurface(landing);
        trace[trace.Count - 1].actual = from;
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = movingPad, from = from,
            requested = landing, objective = reason });
        target = landing; dragPath = path; dragIndex = 0; phase = "drag";
        resumeAfterRefresh = null; stance = landing; RememberTransferAttempt();
        phaseStarted = Time.time; reachedAt = -1; triggerGoal = null;
        return true;
    }
}
#endif
