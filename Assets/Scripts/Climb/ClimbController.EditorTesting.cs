#if UNITY_EDITOR
using UnityEngine;

public partial class ClimbController
{
    public bool EditorTestInput { get; set; }
    public Vector3 EditorTestTarget { get; set; }
    public bool EditorTestBroken => broken;
    public bool EditorTestGripped(int index) => state[index] == PadState.Gripped;
    public float EditorTestPadRadius => _padRadius;
    public Vector3 EditorTestShoulder(int index) => ShoulderFor(index);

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
