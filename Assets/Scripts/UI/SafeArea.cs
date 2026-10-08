using UnityEngine;

/// <summary>Keep screen controls clear of notches; layout stays editable in the prefab.</summary>
[RequireComponent(typeof(RectTransform))]
public sealed class SafeArea : MonoBehaviour
{
    Rect last;
    Vector2Int resolution;
    void OnEnable() => Apply();
    void Update()
    {
        if(last!=Screen.safeArea || resolution.x!=Screen.width || resolution.y!=Screen.height) Apply();
    }
    void Apply()
    {
        if(Screen.width<=0 || Screen.height<=0) return;
        last=Screen.safeArea;resolution=new Vector2Int(Screen.width,Screen.height);
        var rect=(RectTransform)transform;
        rect.anchorMin=new Vector2(last.xMin/Screen.width,last.yMin/Screen.height);
        rect.anchorMax=new Vector2(last.xMax/Screen.width,last.yMax/Screen.height);
        rect.offsetMin=rect.offsetMax=Vector2.zero;
    }
}
