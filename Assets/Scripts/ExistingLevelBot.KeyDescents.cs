#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private sealed class KeyDescent { public int source; public Bounds floor; public Bounds[] catches; public Vector3 contact; }
    [System.Serializable] public sealed class KeyDescentRecord
    {
        public float seconds;
        public Vector3 contact, actual;
        public Bounds[] predictedCatches;
        public bool confirmed;
    }
    private readonly List<KeyDescentRecord> keyDescentPlans = new List<KeyDescentRecord>();
    private KeyDescent preparedKeyDescent, activeKeyDescent;
    private Bounds[] keyDescentFloors;
    private Collider[] keyDescentHazards;
    private int plannedKeyDescents, confirmedKeyDescents;

    private void PrepareKeyDescentFloors()
    {
        if (keyDescentFloors != null) return;
        var floors = new List<Bounds>();
        foreach (var row in preparationSurfaces.Where(s => s.group < 0 && !s.animated)
            .GroupBy(s => Mathf.RoundToInt(s.bounds.max.y * 100)))
        {
            Bounds current = default;
            bool first = true;
            foreach (var surface in row.OrderBy(s => s.bounds.min.x))
            {
                if (!first && surface.bounds.min.x > current.max.x + .02f) { floors.Add(current); first = true; }
                if (first) { current = surface.bounds; first = false; }
                else current.Encapsulate(surface.bounds);
            }
            if (!first) floors.Add(current);
        }
        keyDescentFloors = floors.OrderByDescending(f => f.max.y).ToArray();
        keyDescentHazards = Object.FindObjectsByType<FailCollider>(FindObjectsSortMode.None)
            .SelectMany(z => z.GetComponentsInChildren<Collider>()).ToArray();
    }
    private IEnumerable<Vector3> KeyDescentContacts(Collider key, Vector3 anchor)
    {
        if (!TimedAnchor(anchor)) yield break;
        PrepareKeyDescentFloors();
        var center = key.bounds.center;
        float margin = player.EditorTestPadRadius + .06f;
        foreach (var floor in keyDescentFloors)
        {
            if (center.y - floor.max.y < 1.5f || floor.size.x <= margin * 2) continue;
            float x = Mathf.Clamp(center.x, floor.min.x + margin, floor.max.x - margin);
            if (Mathf.Abs(x - center.x) > key.bounds.extents.x + player.EditorTestPadRadius) continue;
            yield return new Vector3(x, center.y, 0);
        }
    }
    private uint StateAfterWindows(float seconds)
    {
        uint state = CurrentGroupMask();
        for (int g = 0; g < groups.Length; g++)
            if (!float.IsNegativeInfinity(groupExpiresAt[g]) && GroupWindowRemaining(g) <= seconds)
                state = groups[g].inverted ? state | (1u << g) : state & ~(1u << g);
        return state;
    }
    private bool KeyDescentColumnClear(Vector3 from, Bounds floor, int source)
    {
        var landing = new Vector3(from.x, floor.max.y + player.EditorTestPadRadius + .04f, 0);
        return KeyDescentPathClear(new[] { from, landing }, source);
    }
    private bool KeyDescentPathClear(Vector3[] path, int source)
    {
        var from = path[0]; var landing = path[path.Length - 1];
        float fall = Mathf.Sqrt(2 * Mathf.Max(0, from.y - landing.y) / Mathf.Max(.1f, Mathf.Abs(Physics.gravity.y)));
        uint state = StateAfterWindows(Mathf.Max(0, GroupWindowRemaining(source)) + fall + .5f);
        foreach (var hazard in keyDescentHazards)
            if (hazard != null && hazard.enabled && hazard.gameObject.activeInHierarchy)
                for (int i = 1; i < path.Length; i++)
                    if (SegmentIntersectsInterior(path[i - 1], path[i], hazard.bounds, player.EditorTestPadRadius + .05f)) return false;
        var geometry = CaptureNavigationGeometry();
        bool oldMode = preparationMode; uint oldMask = preparationMask;
        try
        {
            UsePreparationGeometry(state);
            if (!HasSupport(landing)) return false;
            for (int i = 0; i < path.Length; i++)
                if (!Clear(path[i]) || i > 0 && !SegmentClear(path[i - 1], path[i])) return false;
            return true;
        }
        finally { RestoreNavigationGeometry(geometry); preparationMode = oldMode; preparationMask = oldMask; }
    }
    private Bounds[] PredictKeyDescentCatches(Vector3 contact, Bounds bottom, int source)
    {
        var result = new List<Bounds> { bottom };
        float margin = player.EditorTestPadRadius + .035f;
        foreach (var floor in keyDescentFloors)
        {
            if (floor.max.y < bottom.max.y + .1f || floor.max.y > contact.y - .5f || floor.size.x < margin * 2) continue;
            float x = Mathf.Clamp(contact.x, floor.min.x + margin, floor.max.x - margin);
            if (Mathf.Abs(x - contact.x) > player.armLength) continue;
            var landing = new Vector3(x, floor.max.y + player.EditorTestPadRadius + .04f, 0);
            float bend = landing.y + .25f;
            if (bend >= contact.y) continue;
            if (KeyDescentPathClear(new[] { contact, new Vector3(contact.x, bend, 0), new Vector3(x, bend, 0), landing }, source))
                result.Add(floor);
        }
        return result.ToArray();
    }
    private KeyDescent PlanKeyDescent(int pad, Vector3 contact, float outboundSeconds, Vector3? predictedAnchor = null, float beforeSeconds = 0)
    {
        var anchor = predictedAnchor ?? player.padRb[1 - pad].position;
        int source = TimedSupportGroup(anchor, predictedAnchor.HasValue ? -1 : 1 - pad);
        if (source < 0 || GroupWindowRemaining(source) <= beforeSeconds + outboundSeconds + .15f) return null;
        PrepareKeyDescentFloors();
        float margin = player.EditorTestPadRadius + .035f;
        foreach (var floor in keyDescentFloors)
        {
            if (contact.y - floor.max.y < 1.5f || contact.x < floor.min.x + margin || contact.x > floor.max.x - margin) continue;
            if (KeyDescentColumnClear(contact, floor, source))
                return new KeyDescent { source = source, floor = floor, contact = contact,
                    catches = PredictKeyDescentCatches(contact, floor, source) };
        }
        return null;
    }
    private bool BeginKeyDescent()
    {
        var descent = preparedKeyDescent; preparedKeyDescent = null;
        if (descent == null) return false;
        var from = player.padRb[movingPad].position;
        float margin = player.EditorTestPadRadius + .01f;
        if (from.x < descent.floor.min.x + margin || from.x > descent.floor.max.x - margin ||
            !KeyDescentColumnClear(from, descent.floor, descent.source)) return false;
        trace[trace.Count - 1].actual = from; trace[trace.Count - 1].keys = CollectedKeys;
        var landing = new Vector3(from.x, descent.floor.max.y + player.EditorTestPadRadius, 0);
        trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = movingPad, from = from, requested = landing,
            plannedPath = new[] { from, landing }, objective = "planned descent after key" });
        keyDescentPlans.Add(new KeyDescentRecord { seconds = ElapsedSeconds, contact = from, predictedCatches = descent.catches });
        player.EditorTestRelease(movingPad);
        preparedKeyReturn = null; preparedTransfers.Clear(); activeKeyDescent = descent;
        plannedDrops++; plannedKeyDescents++;
        objective = "wait for key descent"; phase = "drop-wait"; phaseStarted = Time.time;
        return true;
    }
    private void ConfirmKeyDescent(Vector3 grip)
    {
        if (activeKeyDescent == null) return;
        bool confirmed = activeKeyDescent.catches.Any(floor => grip.x >= floor.min.x - .05f && grip.x <= floor.max.x + .05f &&
            Mathf.Abs(grip.y - floor.max.y - player.EditorTestPadRadius) < .2f);
        if (confirmed) confirmedKeyDescents++;
        var plan = keyDescentPlans[keyDescentPlans.Count - 1]; plan.actual = grip; plan.confirmed = confirmed;
        var record = trace.LastOrDefault(r => r.objective == "planned descent after key");
        if (record != null) record.actual = grip;
        activeKeyDescent = null;
    }
    private bool RecoverKeyDescentGrip()
    {
        if (activeKeyDescent == null) return false;
        for (int pad = 0; pad < 2; pad++)
        {
            var point = player.padRb[pad].position;
            if (!player.EditorTestGripped(pad) || point.y >= activeKeyDescent.contact.y - .5f ||
                !IsPermanentHold(point + Vector3.up * .04f)) continue;
            ConfirmKeyDescent(point); lastMovedPad = pad; successfulGrips++; automaticGrips++; RememberGripPose();
            trace.Add(new GripRecord { seconds = ElapsedSeconds, pad = pad, from = point, requested = point, actual = point,
                keys = CollectedKeys, objective = "automatic grip during planned descent" });
            phase = "plan"; phaseStarted = Time.time;
            return true;
        }
        return false;
    }
}
#endif
