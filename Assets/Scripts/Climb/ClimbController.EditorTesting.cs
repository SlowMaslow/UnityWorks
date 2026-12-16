#if UNITY_EDITOR
using UnityEngine;

public partial class ClimbController
{
    public bool EditorTestInput { get; set; }
    public Vector3 EditorTestTarget { get; set; }
    public bool EditorTestBroken => broken;
    public float EditorTestBreakTimer => breakTimer;
    public bool EditorTestGripped(int index) => state[index] == PadState.Gripped;
    public PlatformCollisionLogic EditorTestGripSurface(int index) => EditorTestGripped(index) ? _gripTop[index] : null;
    public float EditorTestPadRadius => _padRadius;
    public int EditorTestDraggingPad => draggingPad;
    public bool EditorTestCanGrip(int index)
    {
        var p = padRb[index].position;
        foreach (var top in PlatformCollisionLogic.All)
        {
            if (top == null) continue;
            if (top.Contains(padRb[index]) || (top.WithinXBounds(p.x, 0) &&
                p.y >= top.SurfaceY - .05f && p.y <= top.SurfaceY + _padRadius + grabTolerance)) return true;
        }
        return false;
    }
    public Vector3 EditorTestShoulder(int index) => ShoulderFor(index);

    public Vector3 EditorTestPredictDragPosition(int index, Vector3 target)
    {
        target.z = 0;
        var shoulder = ShoulderFor(index);
        var offset = target - shoulder;
        if (offset.magnitude > armLength) target = shoulder + offset.normalized * armLength;
        var from = padRb[index].position;
        var desired = Vector3.Lerp(from, target, padFollowSpeed * Time.fixedDeltaTime);
        return SlideAroundPlatforms(index, from, desired);
    }

    public bool EditorTestBeginDrag(int index, Vector3 target)
    {
        if (!EditorTestInput || broken || draggingPad >= 0 || !EditorTestGripped(1 - index)) return false;
        EditorTestTarget = target;
        draggingPad = index;
        SetState(index, PadState.Dragging);
        return true;
    }

    public bool EditorTestRelease(int index)
    {
        if (draggingPad != index) return false;
        ReleasePad(index);
        draggingPad = -1;
        return EditorTestGripped(index);
    }
}
#endif
