using UnityEngine;

/// <summary>Fit a designed panel inside its parent without changing its authored layout.</summary>
[ExecuteAlways,RequireComponent(typeof(RectTransform))]
public sealed class UIFit : MonoBehaviour
{
    [Min(0)] public float margin=20;
    void OnEnable() => Fit();
    void OnRectTransformDimensionsChange() => Fit();
    void LateUpdate() => Fit();
    void Fit()
    {
        var rect=(RectTransform)transform;var parent=rect.parent as RectTransform;
        if(parent==null || rect.rect.width<=0 || rect.rect.height<=0) return;
        float scale=Mathf.Min(1,(parent.rect.width-margin*2)/rect.rect.width,(parent.rect.height-margin*2)/rect.rect.height);
        if(scale>0 && Mathf.Abs(rect.localScale.x-scale)>.001f) rect.localScale=Vector3.one*scale;
    }
}
