#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ExistingLevelBot
{
    private readonly HashSet<string> visitedGripPoses = new HashSet<string>();
    private readonly HashSet<string> rejectedTransfers = new HashSet<string>();
    private int historyKeys = -1;
    public int repeatTransfersRejected;

    private static string GripPointKey(Vector3 point) => Mathf.RoundToInt(point.x * 20) + "," + Mathf.RoundToInt(point.y * 20);
    private static string GripPoseKey(Vector3 left, Vector3 right) => GripPointKey(left) + "/" + GripPointKey(right);
    private string CurrentGripPoseKey() => GripPoseKey(player.padRb[0].position, player.padRb[1].position);
    private void ResetTransferHistory()
    {
        visitedGripPoses.Clear(); rejectedTransfers.Clear(); historyKeys = CollectedKeys;
    }
    private void EnsureTransferContext()
    {
        if (historyKeys != CollectedKeys) ResetTransferHistory();
    }
    private void RememberGripPose()
    {
        EnsureTransferContext();
        visitedGripPoses.Add(CurrentGripPoseKey());
    }
    private bool IsRejectedStance(Vector3 destination)
    {
        EnsureTransferContext();
        return rejectedTransfers.Contains(CurrentGripPoseKey() + ">" + GripPointKey(destination));
    }
    private void RejectStance(Vector3 destination)
    {
        EnsureTransferContext();
        rejectedTransfers.Add(CurrentGripPoseKey() + ">" + GripPointKey(destination));
    }
    private List<Vector3> TransferPath(int pad, Vector3 landing)
    {
        EnsureTransferContext();
        var resting = landing - Vector3.up * .04f;
        var left = pad == 0 ? resting : player.padRb[0].position;
        var right = pad == 1 ? resting : player.padRb[1].position;
        if (Vector3.Distance(resting, player.padRb[pad].position) < .06f || visitedGripPoses.Contains(GripPoseKey(left, right)))
        { repeatTransfersRejected++; return null; }
        return FindDragPath(player.padRb[pad].position, landing, player.padRb[1 - pad].position);
    }
}
#endif
