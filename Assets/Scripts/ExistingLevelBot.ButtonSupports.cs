#if UNITY_EDITOR
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private PlatformCollisionLogic[] ButtonSupportSurfaces(TriggerTile trigger)
    {
        var animator = trigger.GetComponentInParent<Animator>();
        return animator != null ? animator.GetComponentsInChildren<PlatformCollisionLogic>(true) :
            System.Array.Empty<PlatformCollisionLogic>();
    }

    private bool ButtonSupportMatchesGrip(int trigger, Vector3 point)
    {
        var surface = ActualGripSurface(point);
        return surface != null && ButtonSupportSurfaces(triggers[trigger]).Contains(surface);
    }

    private uint StateAfterButton(TriggerTile trigger, uint state)
    {
        for (int i = 0; i < groups.Length; i++)
            if (groups[i].groupId == trigger.groupId) state = groups[i].inverted ? state & ~(1u << i) : state | (1u << i);
        return state;
    }

    private bool ButtonSupportTransferClear(Vector3 anchor, Vector3 support, Vector3 exit, int supportPad, uint state)
    {
        var geometry = CaptureNavigationGeometry();
        bool previousMode = preparationMode;
        uint previousMask = preparationMask;
        try
        {
            UsePreparationGeometry(state);
            var resting = support - Vector3.up * .04f;
            var first = Landing(exit, 1 - supportPad);
            var second = Landing(exit, supportPad);
            var firstRest = first - Vector3.up * .04f;
            if (!HasSupport(anchor) || !CanMaintainGripPose(supportPad == 0 ? resting : firstRest,
                supportPad == 1 ? resting : firstRest) || !CanMaintainGripPose(first, second)) return false;
            return FindDragPath(anchor, first, resting) != null && FindDragPath(resting, second, firstRest) != null;
        }
        finally
        {
            RestoreNavigationGeometry(geometry);
            preparationMode = previousMode; preparationMask = previousMask;
        }
    }

    private void QueueButtonSupportTransfer()
    {
        preparedTransfers.Clear();
        preparedTransferState = CurrentGroupMask();
        string signature = CollectedKeys + "/" + preparedTransferState + "/button/" + CurrentGripPoseKey() +
            "/" + GripPointKey(buttonSupportIntentExit);
        preparedTransfers.Enqueue(new PreparedTransfer { pad = 1 - movingPad, hold = buttonSupportIntentExit, signature = signature });
        preparedTransfers.Enqueue(new PreparedTransfer { pad = movingPad, hold = buttonSupportIntentExit, signature = signature });
    }

    private int ButtonSupportTrigger(Vector3 point)
    {
        foreach (var surface in preparationButtonSupports)
            if (point.x >= surface.bounds.min.x + .015f &&
                point.x <= surface.bounds.max.x - .015f &&
                Mathf.Abs(point.y - surface.bounds.max.y - player.EditorTestPadRadius - .04f) < .06f)
                return surface.trigger;
        return -1;
    }

    private bool ButtonGripContact(TriggerTile trigger, Vector3 point)
    {
        int index = System.Array.IndexOf(triggers, trigger);
        var surfaces = preparationMode ? preparationButtonSupports.Where(s => s.trigger == index).Select(s => s.bounds) :
            ButtonSupportSurfaces(trigger)
                .Where(s => s.enabled && s.BodyCollider != null && s.BodyCollider.enabled).Select(s => s.BodyCollider.bounds);
        return surfaces.Any(b => point.x >= b.min.x && point.x <= b.max.x && point.y >= b.max.y - .05f &&
            point.y <= b.max.y + player.EditorTestPadRadius + player.grabTolerance);
    }

    private bool CanPressForButtonSupport(Vector3 anchor, TriggerTile trigger)
    {
        var collider = trigger.GetComponent<Collider>();
        foreach (var point in TouchPoints(collider, anchor))
            if (ButtonGripContact(trigger, point) && Clear(point) && Touches(collider, point) &&
                point.y - anchor.y <= 1.65f && ButtonSupportTouchPath(anchor, point, anchor, trigger) != null) return true;
        return false;
    }

    private List<Vector3> ButtonSupportTouchPath(Vector3 from, Vector3 contact, Vector3 anchor, TriggerTile trigger)
    {
        var bounds = ContactBounds(trigger.GetComponent<Collider>());
        var above = new Vector3(contact.x, bounds.max.y + player.EditorTestPadRadius + .02f, 0);
        bool previous = avoidButtonContacts;
        var previousBounds = buttonContactBounds;
        List<Vector3> path;
        try
        {
            avoidButtonContacts = true;
            buttonContactBounds = ChangingButtonContacts();
            path = FindDragPathCore(from, above, anchor, false, false);
        }
        finally { avoidButtonContacts = previous; buttonContactBounds = previousBounds; }
        if (path == null || !SegmentClear(above, contact)) return null;
        path.Add(contact);
        return path;
    }

    private bool ButtonSupportSegmentClear(Vector3 from, Vector3 to)
    {
        if (phase != "trigger" || buttonSupportIntent == null || buttonSupportIntent != triggerGoal || triggerTouched) return true;
        var bounds = ContactBounds(triggerGoal.GetComponent<Collider>());
        return !SegmentIntersectsInterior(from, to, bounds, player.EditorTestPadRadius + .005f) ||
            from.y >= bounds.max.y + player.EditorTestPadRadius + .005f && Mathf.Abs(from.x - pendingTriggerContact.x) < .06f;
    }
}
#endif
