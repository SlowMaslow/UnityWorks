#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    [Serializable] public sealed class KeyPickup
    {
        public int index;
        public float seconds;
        public Vector3 position;
    }
    private readonly List<KeyPickup> pickups = new List<KeyPickup>();
    private bool[] observedKeys;
    private int touchKey = -1;
    private int guardedKey = -1;
    private Vector3[] keyReturnSupports = Array.Empty<Vector3>();
    private Vector3? preparedKeyReturn;
    private static readonly float[] contactFactors = { .65f, .8f, .9f, .95f, .98f };
    private static readonly Vector3[] cardinalContacts = { Vector3.left, Vector3.right, Vector3.up, Vector3.down };
    private static readonly Vector3[] sphereContacts = { Vector3.left, Vector3.right, Vector3.up, Vector3.down,
        (Vector3.up + Vector3.left).normalized, (Vector3.up + Vector3.right).normalized,
        (Vector3.down + Vector3.left).normalized, (Vector3.down + Vector3.right).normalized };
    private IEnumerable<Vector3> SingleHandPermanentHolds()
    {
        if (!preparationMode && permanentHolds != null && permanentHoldsRevision == collisionRevision) return permanentHolds;
        var points = EnumerateSingleHandPermanentHolds().ToArray();
        if (!preparationMode) { permanentHolds = points; permanentHoldsRevision = collisionRevision; }
        return points;
    }
    private IEnumerable<Vector3> EnumerateSingleHandPermanentHolds()
    {
        foreach (var surface in PlatformCollisionLogic.All)
        {
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy || surface.dynamicSurface ||
                surface.BodyCollider == null || !surface.BodyCollider.enabled || groupSurfaces.Any(list => list.Contains(surface))) continue;
            var bounds = surface.BodyCollider.bounds;
            int samples = Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / .2f));
            for (int i = 0; i <= samples; i++)
            {
                var point = new Vector3(Mathf.Lerp(bounds.min.x + .03f, bounds.max.x - .03f, (float)i / samples),
                    surface.SurfaceY + player.EditorTestPadRadius + .04f, 0);
                if (Clear(point)) yield return point;
            }
        }
    }

    private bool KeyReturnAnchorAllowed(int key, Vector3 anchor) => guardedKey != key ||
        keyReturnSupports.Any(p => InReach(anchor, p));

    private bool TimedAnchor(Vector3 anchor) => TimedSupportGroup(anchor) >= 0;

    private IEnumerator PrepareKeyReturnAnchor(int pad, Vector3 anchor, Collider key, Vector3[] returns)
    {
        foreach (var hold in NearbyLiveHolds(anchor, GripSearchReach).Where(p => InReach(anchor, Landing(p, pad)) && !IsRejectedStance(p))
            .OrderBy(p => returns.Min(r => Vector3.Distance(p, r))))
        {
            yield return null;
            var landing = Landing(hold, pad);
            if (!InReach(anchor, landing) || !returns.Any(p => InReach(landing - Vector3.up * .04f, p)) ||
                !CanReachContactFromAnchor(landing - Vector3.up * .04f, key)) continue;
            var path = TransferPath(pad, landing);
            if (path == null) continue;
            if (StartRecoveredTransfer(pad, hold, landing, path, "prepare safe key return")) yield break;
        }
    }

    private int OrderedKey()
    {
        foreach (int index in keyOrder) if (!keys[index].IsCollected) return index;
        return -1;
    }

    private void ObservePickups()
    {
        for (int i = 0; i < keys.Length; i++)
        {
            if (observedKeys[i] || !keys[i].IsCollected) continue;
            observedKeys[i] = true;
            RecordKeyProgress();
            pickups.Add(new KeyPickup { index = i, seconds = Time.time - started, position = keys[i].transform.position });
            if (guardedKey == i) { guardedKey = -1; keyReturnSupports = Array.Empty<Vector3>(); }
        }
    }

    private IEnumerator EvaluateKeyTouch()
    {
        if (!collectKeys || !keys.Any(k => !k.IsCollected)) yield break;
        int preferred = OrderedKey();
        int preferredPad = lastMovedPad >= 0 ? 1 - lastMovedPad : 0;
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        List<Vector3> bestPath = null;
        float bestLength = float.PositiveInfinity;
        Vector3 bestTarget = Vector3.zero;
        int bestKey = -1, bestPad = -1;
        KeyFinishPlan bestFinish = null;
        KeyDescent bestDescent = null;
        var preparations = new List<Tuple<int, Vector3, Collider, Vector3[], int>>();
        foreach (int pad in new[] { preferredPad, 1 - preferredPad })
        {
            if (!player.EditorTestGripped(1 - pad)) continue;
            var anchor = player.padRb[1 - pad].position;
            for (int k = 0; k < keys.Length; k++)
            {
                if (keys[k].IsCollected) continue;
                bool opportunistic = keyOrder.Length > 0 && k != preferred;
                if (opportunistic && !estimatedCollectionOrder) continue;
                var collider = keys[k].GetComponent<Collider>();
                if (collider == null || Vector3.Distance(anchor, collider.bounds.center) > span + collider.bounds.extents.magnitude) continue;
                var checkedContacts = new HashSet<string>();
                foreach (var candidate in TouchPoints(collider, anchor).Concat(KeyDescentContacts(collider, anchor)).Distinct())
                {
                    yield return null;
                    if (Vector3.Distance(candidate, anchor) > span || Mathf.Abs(candidate.y - anchor.y) > 1.65f ||
                        !Clear(candidate) || !Touches(collider, candidate)) continue;
                    var path = FindDragPath(player.padRb[pad].position, candidate, anchor);
                    if (path == null || path.Any(p => Mathf.Abs(p.y - anchor.y) > 1.65f)) continue;
                    path = PathToFirstContact(player.padRb[pad].position, path, collider);
                    var contact = path[path.Count - 1];
                    if (!checkedContacts.Add(GripPointKey(contact))) continue;
                    float outbound = EstimateTransferSeconds(player.padRb[pad].position, contact, path);
                    KeyFinishPlan finish = null;
                    KeyDescent descent = null;
                    if (TimedAnchor(anchor))
                    {
                        var prepare = PreparePermanentHandHolds();
                        while (prepare.MoveNext()) yield return null;
                        foreach (var result in KeyFinishPlans(pad, anchor, contact, outbound + .15f))
                        { yield return null; if (result != null) { finish = result; break; } }
                        if (finish == null) descent = PlanKeyDescent(pad, contact, outbound);
                        if (finish == null && descent == null)
                        {
                            foreach (bool renewed in RenewForKeyCycle(pad, k, anchor, contact, outbound))
                            { yield return null; if (renewed) yield break; }
                            if (!preparations.Any(p => p.Item1 == pad && p.Item3 == collider))
                            {
                                var returns = SingleHandPermanentHolds().Where(p => Vector3.Distance(contact, p) <= span * 2).ToArray();
                                if (returns.Length > 0) preparations.Add(Tuple.Create(pad, anchor, collider, returns, k));
                            }
                            continue;
                        }
                    }
                    float length = PathLength(player.padRb[pad].position, path);
                    if (opportunistic && length > 1.8f) continue;
                    if (length >= bestLength) continue;
                    bestLength = length; bestPath = path; bestTarget = contact; bestKey = k; bestPad = pad;
                    bestFinish = finish; bestDescent = descent;
                    break;
                }
            }
        }
        if (bestPath == null)
        {
            foreach (var preparation in preparations)
            {
                guardedKey = preparation.Item5; keyReturnSupports = preparation.Item4;
                var prepare = PrepareKeyReturnAnchor(preparation.Item1, preparation.Item2, preparation.Item3, preparation.Item4);
                while (prepare.MoveNext()) yield return null;
                if (phase != "key-plan") yield break;
            }
            yield break;
        }
        float required = EstimateTransferSeconds(player.padRb[bestPad].position, bestTarget, bestPath) + .15f;
        if (bestFinish != null)
        {
            required += EstimateTransferSeconds(bestTarget, bestFinish.returning, bestFinish.path) + .2f;
            if (SupportWindowRemaining(bestFinish.returning - Vector3.up * .04f) <= required + bestFinish.afterReturnSeconds) yield break;
        }
        if (!AnchorWindowAllows(bestPad, required, bestTarget) || !player.EditorTestBeginDrag(bestPad, bestPath[0])) yield break;
        guardedKey = -1; keyReturnSupports = Array.Empty<Vector3>();
        preparedKeyReturn = bestFinish != null ? bestFinish.returning : (Vector3?)null;
        preparedKeyDescent = bestDescent; QueueKeyFinish(bestPad, bestFinish);
        movingPad = bestPad; touchKey = bestKey; dragPath = bestPath; dragIndex = 0; target = bestTarget;
        objective = "touch key " + bestKey;
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = bestPad, from = player.padRb[bestPad].position,
            requested = target, objective = objective });
        phase = "touch"; phaseStarted = Time.time; reachedAt = -1;
    }

    private IEnumerable<Vector3> TouchPoints(Collider collider, Vector3 anchor)
    {
        var b = ContactBounds(collider);
        var candidates = new List<Vector3> { b.center };
        foreach (float factor in contactFactors)
        foreach (var direction in collider is SphereCollider ? sphereContacts : cardinalContacts)
        {
            float extent = Mathf.Abs(direction.x) > 0 ? b.extents.x : b.extents.y;
            var p = b.center + direction * (extent + player.EditorTestPadRadius * factor);
            p.z = 0;
            candidates.Add(p);
        }
        return candidates.OrderBy(p => Vector3.Distance(p, anchor));
    }
    private List<Vector3> PathToFirstContact(Vector3 from, List<Vector3> path, Collider collider)
    {
        var result = new List<Vector3>();
        foreach (var to in path)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / .02f));
            for (int i = 1; i <= steps; i++)
            {
                var point = Vector3.Lerp(from, to, (float)i / steps);
                if (!Touches(collider, point)) continue;
                result.Add(point); return result;
            }
            result.Add(to); from = to;
        }
        return result;
    }

    private bool postTriggerKeyPlanAttempted;
    private bool BeginPostTriggerKeyApproach(Vector3 from, Vector3 oldAnchor)
    {
        int key = OrderedKey();
        if (postTriggerKeyPlanAttempted || !collectKeys || key < 0 || !TimedAnchor(oldAnchor) ||
            Vector3.Distance(oldAnchor, keys[key].transform.position) > 3.5f) return false;
        postTriggerKeyPlanAttempted = true; phase = "key-approach";
        StartCoroutine(SelectPostTriggerKeyApproach(from, oldAnchor, key));
        return true;
    }
    private IEnumerator SelectPostTriggerKeyApproach(Vector3 from, Vector3 oldAnchor, int key)
    {
        yield return null;
        Vector3 landing = Vector3.zero;
        List<Vector3> approach = null;
        PreparedKeyTouch bestTouch = null;
        var collider = keys[key].GetComponent<Collider>();
        float best = float.PositiveInfinity;
        var candidates = NearbyPostTriggerLandings(oldAnchor, movingPad).Distinct()
            .OrderBy(p => Vector3.Distance(p, keys[key].transform.position)).Take(16)
            .Concat(new[] { Landing(oldAnchor + Vector3.up * .04f, movingPad), oldAnchor + Vector3.up * .04f })
            .Distinct().ToArray();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var holds = PreparePermanentHandHolds();
        while (holds.MoveNext())
            if (watch.Elapsed.TotalMilliseconds >= 2) { yield return null; watch.Restart(); }
        foreach (var candidate in candidates)
        {
            if (watch.Elapsed.TotalMilliseconds >= 2) { yield return null; watch.Restart(); }
            if (!player.EditorTestGripped(1 - movingPad) || player.EditorTestDraggingPad != movingPad)
            { phase = "plan"; phaseStarted = Time.time; yield break; }
            if (collisionDirty) RefreshBounds();
            var futureAnchor = candidate - Vector3.up * .04f;
            if (!CanMaintainGripPose(movingPad == 0 ? futureAnchor : oldAnchor, movingPad == 1 ? futureAnchor : oldAnchor)) continue;
            var path = FindTouchPath(from, candidate, oldAnchor);
            if (path == null) continue;
            float positioning = EstimateTransferSeconds(from, candidate, path) + .1f;
            var checkedContacts = new HashSet<string>();
            foreach (var point in TouchPoints(collider, futureAnchor).Concat(KeyDescentContacts(collider, futureAnchor)).Distinct())
            {
                if (watch.Elapsed.TotalMilliseconds >= 2) { yield return null; watch.Restart(); }
                if (!Clear(point) || !Touches(collider, point) || Mathf.Abs(point.y - futureAnchor.y) > 1.65f) continue;
                var outbound = FindDragPath(oldAnchor, point, futureAnchor);
                if (outbound == null) continue;
                outbound = PathToFirstContact(oldAnchor, outbound, collider);
                var contact = outbound[outbound.Count - 1];
                if (!checkedContacts.Add(GripPointKey(contact))) continue;
                float outgoing = EstimateTransferSeconds(oldAnchor, contact, outbound);
                KeyFinishPlan finish = null;
                foreach (var offer in KeyFinishPlans(1 - movingPad, futureAnchor, contact, positioning + outgoing + .15f))
                {
                    if (watch.Elapsed.TotalMilliseconds >= 2) { yield return null; watch.Restart(); }
                    if (offer != null) { finish = offer; break; }
                }
                KeyDescent descent = finish == null ? PlanKeyDescent(1 - movingPad, contact, outgoing, futureAnchor, positioning) : null;
                if (finish == null && descent == null) continue;
                float cost = PathLength(from, path) + PathLength(oldAnchor, outbound) +
                    (finish == null ? .5f : PathLength(contact, finish.path) + finish.afterReturnSeconds * 2);
                if (cost < best)
                {
                    best = cost; landing = candidate; approach = path;
                    bestTouch = new PreparedKeyTouch { key = key, pad = 1 - movingPad, state = CurrentGroupMask(),
                        anchor = futureAnchor, from = oldAnchor, contact = contact,
                        returning = finish != null ? finish.returning : (Vector3?)null, finish = finish, descent = descent };
                }
                break;
            }
            if (bestTouch != null) break;
        }
        if (collisionDirty) RefreshBounds();
        var current = player.padRb[movingPad].position;
        if (approach != null && player.EditorTestGripped(1 - movingPad))
        {
            var path = FindTouchPath(current, landing, player.padRb[1 - movingPad].position);
            if (path != null && BeginPostTriggerGrip(current, landing, path, "position for key round trip"))
            { preparedTransfers.Clear(); postTriggerKeyTouch = bestTouch; yield break; }
        }
        phase = "trigger"; UpdateTriggerTouch();
    }

    private bool CanReachContactFromAnchor(Vector3 anchor, Collider collider, bool extendedDrop = false)
    {
        float span = player.armLength * 2 + player.shoulderOffsetX * 2 - .08f;
        var bounds = ContactBounds(collider);
        if (Vector3.Distance(anchor, bounds.center) > span + bounds.extents.magnitude) return false;
        foreach (var point in TouchPoints(collider, anchor))
        {
            float drop = extendedDrop ? span : 1.65f;
            if (Vector3.Distance(point, anchor) > span || point.y - anchor.y > 1.65f || anchor.y - point.y > drop || !Clear(point) || !Touches(collider, point)) continue;
            var path = extendedDrop ? FindTouchPath(anchor, point, anchor) : FindDragPath(anchor, point, anchor);
            if (path != null && !path.Any(p => p.y - anchor.y > 1.65f || anchor.y - p.y > drop)) return true;
        }
        return false;
    }

    private bool ContinueAfterKeyTouch()
    {
        ObservePickups();
        if (BeginKeyDescent()) return true;
        if (navigationDirty)
        {
            RefreshBounds(); ApplyPreparedNavigation(); navigationDirty = false;
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var from = player.padRb[movingPad].position;
        var anchor = player.padRb[1 - movingPad].position;
        List<Vector3> path = null;
        watch.Restart();
        if (preparedKeyReturn.HasValue)
        {
            target = preparedKeyReturn.Value;
            path = FindDragPath(from, target, anchor);
            if (path != null) stance = target;
            preparedKeyReturn = null;
            if (path == null) { preparedTransfers.Clear(); pendingKeyRenewal = null; }
        }
        // Secure a permanent return foothold when the key excursion outlives its bridge.
        // Following the finish route immediately can carry both hands onto an expiring span.
        if (path == null && ExpiringSupportPenalty(anchor) > 0)
        {
            foreach (var hold in NearbyPostTriggerLandings(anchor, movingPad).Where(IsPermanentHold)
                .OrderBy(p => Vector3.Distance(from, p)))
            {
                var safePath = FindDragPath(from, hold, anchor);
                if (safePath == null) continue;
                target = hold; stance = hold; path = safePath;
                break;
            }
        }
        if (path == null)
        {
            // A key contact is not a grip. Secure the free hand using the
            // actual supporting hand before advancing the climbing route.
            foreach (var landing in NearbyPostTriggerLandings(anchor, movingPad)
                .Where(p => InReach(anchor, p)).OrderBy(p => Vector3.Distance(from, p)))
            {
                path = FindDragPath(from, landing, anchor);
                if (path == null) continue;
                target = landing;
                break;
            }
        }
        maxDragPlanningMilliseconds = Mathf.Max(maxDragPlanningMilliseconds, (float)watch.Elapsed.TotalMilliseconds);
        if (path == null) return false;
        if (!AnchorWindowAllows(movingPad, EstimateTransferSeconds(from, target, path) + .1f, target)) return false;
        trace[trace.Count - 1].actual = player.padRb[movingPad].position;
        trace[trace.Count - 1].durationSeconds = Time.time - phaseStarted;
        trace[trace.Count - 1].keys = keys.Count(k => k.IsCollected);
        trace.Add(new GripRecord { seconds = Time.time - started, pad = movingPad, from = player.padRb[movingPad].position,
            requested = target, objective = "grip after key touch" });
        dragPath = path; dragIndex = 0; touchKey = -1;
        phase = "drag"; phaseStarted = Time.time; reachedAt = -1;
        return true;
    }
}
#endif
