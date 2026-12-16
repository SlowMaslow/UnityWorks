#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private struct TimedSupport { public int group; public Bounds bounds; }
    private Dictionary<PlatformCollisionLogic, int> supportOwners;
    private Dictionary<Vector2Int, List<TimedSupport>> timedSupportCells;
    private float[] groupExpiresAt;
    private int unsafeTransfersPrevented;
    private int supportWaitGroup = -1, supportWaitPad = -1;

    private void BuildTimedSupportIndex()
    {
        supportOwners = new Dictionary<PlatformCollisionLogic, int>();
        timedSupportCells = new Dictionary<Vector2Int, List<TimedSupport>>();
        for (int g = 0; g < groups.Length; g++)
        foreach (var surface in groupSurfaces[g])
        {
            supportOwners[surface] = g;
            if (groups[g].inverted || surface.BodyCollider == null) continue;
            var bounds = FullBounds(surface.BodyCollider);
            float y = bounds.max.y + player.EditorTestPadRadius;
            var min = CollisionCell(new Vector3(bounds.min.x, y - .1f, 0));
            var max = CollisionCell(new Vector3(bounds.max.x, y + .1f, 0));
            for (int x = min.x; x <= max.x; x++) for (int row = min.y; row <= max.y; row++)
            {
                var cell = new Vector2Int(x, row);
                if (!timedSupportCells.TryGetValue(cell, out var list)) timedSupportCells[cell] = list = new List<TimedSupport>();
                list.Add(new TimedSupport { group = g, bounds = bounds });
            }
        }
    }
    private float GroupWindowRemaining(int group) => groupExpiresAt[group] - ElapsedSeconds;
    private float GroupWindowDuration(int group) => Mathf.Max(groups[group].activeWindow, groups[group].warningTime);
    private int TimedSupportGroup(Vector3 point, int gripPad = -1)
    {
        if (supportOwners == null) BuildTimedSupportIndex();
        var actual = gripPad >= 0 ? player.EditorTestGripSurface(gripPad) : ActualGripSurface(point);
        if (actual != null)
            return supportOwners.TryGetValue(actual, out int owner) && !groups[owner].inverted ? owner : -1;
        if (PermanentSupportAt(point) || PermanentSupportAt(point + Vector3.up * .04f)) return -1;
        int found = -1;
        uint state = CurrentGroupMask();
        if (timedSupportCells.TryGetValue(CollisionCell(point), out var supports))
        foreach (var support in supports)
        {
            if (!GroupEnabled(support.group, state) || point.x < support.bounds.min.x + .015f ||
                point.x > support.bounds.max.x - .015f ||
                Mathf.Abs(point.y - support.bounds.max.y - player.EditorTestPadRadius) > .09f) continue;
            if (found < 0 || GroupWindowRemaining(support.group) < GroupWindowRemaining(found)) found = support.group;
        }
        return found;
    }
    private float SupportWindowRemaining(Vector3 point, int gripPad = -1)
    {
        int group = TimedSupportGroup(point, gripPad);
        return group < 0 ? float.PositiveInfinity : GroupWindowRemaining(group);
    }
    [System.Serializable] public sealed class SupportWindowDecision
    {
        public int pad;
        public float seconds, remaining, required;
        public Vector3 from, anchor, destination;
    }
    private readonly List<SupportWindowDecision> unsafeWindowDecisions = new List<SupportWindowDecision>();
    private bool AnchorWindowAllows(int moving, float seconds, Vector3? destination = null)
    {
        int anchor = 1 - moving;
        float remaining = SupportWindowRemaining(player.padRb[anchor].position, anchor);
        bool safe = player.EditorTestGripped(anchor) &&
            remaining > seconds;
        if (!safe)
        {
            unsafeTransfersPrevented++;
            if (unsafeWindowDecisions.Count < 128) unsafeWindowDecisions.Add(new SupportWindowDecision
                { pad = moving, seconds = ElapsedSeconds, remaining = remaining, required = seconds,
                  from = player.padRb[moving].position, anchor = player.padRb[anchor].position, destination = destination ?? target });
        }
        return safe;
    }
    private bool CanRenewAnchorFor(Vector3 anchor, float seconds)
    {
        int group = TimedSupportGroup(anchor);
        return group >= 0 && GroupWindowDuration(group) > seconds + .2f && triggers.Any(t =>
            t.groupId == groups[group].groupId && CanReachContactFromAnchor(anchor, t.GetComponent<Collider>(), true));
    }
    private bool TrySecureExpiringHand()
    {
        if (controlledDrop != null) return false;
        for (int pad = 0; pad < 2; pad++)
        {
            if (!player.EditorTestGripped(pad) || !player.EditorTestGripped(1 - pad)) continue;
            var from = player.padRb[pad].position;
            int group = TimedSupportGroup(from, pad);
            var anchor = player.padRb[1 - pad].position;
            if (group < 0 || GroupWindowRemaining(group) > 2.5f || !IsPermanentHold(anchor + Vector3.up * .04f)) continue;
            var destination = RouteDestination(anchor);
            foreach (var landing in NearbyPostTriggerLandings(anchor, pad).Where(p => IsPermanentHold(p) && !IsRejectedStance(p))
                .OrderBy(p => Vector3.Distance(p, destination) + Vector3.Distance(p, from) * .2f))
            {
                if (!IsPermanentHold(landing) || !InReach(anchor, landing) ||
                    !HasPermanentExitContinuation(landing, groups[group].groupId)) continue;
                var path = TransferPath(pad, landing);
                if (path != null && StartRecoveredTransfer(pad, landing, landing, path, "secure trailing hand before expiry"))
                { preparedTransfers.Clear(); return true; }
            }
            if (GroupWindowRemaining(group) < 1.25f)
            {
                supportWaitGroup = group; supportWaitPad = 1 - pad;
                lastMovedPad = supportWaitPad; preparedTransfers.Clear();
                phase = "support-wait"; objective = "hold permanent support until temporary grip expires";
                phaseStarted = Time.time;
                return true;
            }
        }
        return false;
    }
    private void UpdateSupportWait()
    {
        if (!player.EditorTestGripped(supportWaitPad))
        {
            if (!player.EditorTestGripped(1 - supportWaitPad)) EnterFall();
            else { phase = "plan"; phaseStarted = Time.time; }
        }
        else if (!player.EditorTestGripped(1 - supportWaitPad) || GroupWindowRemaining(supportWaitGroup) <= 0)
        { phase = "plan"; phaseStarted = Time.time; }
    }
}
#endif
