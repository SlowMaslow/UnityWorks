using UnityEngine;

/// <summary>Keep screen controls clear of notches; layout stays editable in the prefab.</summary>
[RequireComponent(typeof(RectTransform))]
public sealed class SafeArea : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    static extern void ClimbInsets([System.Runtime.InteropServices.Out] float[] values);
    readonly float[] insets = new float[4];
#endif
    Rect Bounds()
    {
        var area = Screen.safeArea;
#if UNITY_WEBGL && !UNITY_EDITOR
        ClimbInsets(insets);
        area.xMin = Mathf.Max(area.xMin, insets[0] * Screen.width);
        area.yMin = Mathf.Max(area.yMin, insets[1] * Screen.height);
        area.xMax = Mathf.Min(area.xMax, (1 - insets[2]) * Screen.width);
        area.yMax = Mathf.Min(area.yMax, (1 - insets[3]) * Screen.height);
#endif
        return area;
    }
    Rect last;
    Vector2Int resolution;
    void OnEnable() => Apply();
    void Update()
    {
        if(last!=Bounds() || resolution.x!=Screen.width || resolution.y!=Screen.height) Apply();
    }
    void Apply()
    {
        if(Screen.width<=0 || Screen.height<=0) return;
        last=Bounds();resolution=new Vector2Int(Screen.width,Screen.height);
        var rect=(RectTransform)transform;
        rect.anchorMin=new Vector2(last.xMin/Screen.width,last.yMin/Screen.height);
        rect.anchorMax=new Vector2(last.xMax/Screen.width,last.yMax/Screen.height);
        rect.offsetMin=rect.offsetMax=Vector2.zero;
    }
}
