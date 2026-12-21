using UnityEngine;

/// <summary>Fit a designed panel inside its parent without changing its authored layout.</summary>
[ExecuteAlways, RequireComponent(typeof(RectTransform))]
public sealed class UIFit : MonoBehaviour
{
    [Min(0)] public float margin = 20;
    [Tooltip("Stretch the parent shade across the canvas and center the panel inside symmetric safe bounds.")]
    public bool modal;

    void OnEnable() => Fit();
    void OnRectTransformDimensionsChange() { if (!modal) Fit(); }
    void LateUpdate() => Fit();

    void Fit()
    {
        var rect = (RectTransform)transform;
        var parent = rect.parent as RectTransform;
        if (!parent || rect.rect.width <= 0 || rect.rect.height <= 0) return;

        Vector2 available = parent.rect.size;
        if (modal && Application.isPlaying && parent.parent is RectTransform safe &&
            safe.TryGetComponent<SafeArea>(out _) && safe.parent is RectTransform canvas)
        {
            // The shade stretches inside SafeArea. Undo its insets only for this overlay.
            var size = canvas.rect.size;
            var lower = Vector2.Scale(size, safe.anchorMin);
            var upper = Vector2.Scale(size, Vector2.one - safe.anchorMax);
            if ((parent.offsetMin + lower).sqrMagnitude > .0001f) parent.offsetMin = -lower;
            if ((parent.offsetMax - upper).sqrMagnitude > .0001f) parent.offsetMax = upper;
            available = size - 2 * Vector2.Max(lower, upper);
        }

        float scale = Mathf.Min(1, Mathf.Min((available.x - margin * 2) / rect.rect.width,
                                             (available.y - margin * 2) / rect.rect.height));
        if (scale > 0 && Mathf.Abs(rect.localScale.x - scale) > .001f)
            rect.localScale = Vector3.one * scale;
    }
}
