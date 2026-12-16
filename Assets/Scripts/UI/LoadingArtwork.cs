using UnityEngine;

public sealed class LoadingArtwork : MonoBehaviour
{
    public CanvasGroup visibility;
    public RectTransform background, foreground;
    [Min(0)] public float motion = 1;
    public float foregroundScale = 1.075f;
    public bool fitForegroundHeight;
    public float phase;
    private float elapsed;

    private void OnEnable() => elapsed = 0;
    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float t = elapsed + phase;
        Vector2 drift = new Vector2(Mathf.Sin(elapsed * .2f - .7f), Mathf.Sin(elapsed * .13f - .4f));
        background.anchoredPosition = drift * (-8 * motion);
        foreground.anchoredPosition = Vector2.Scale(drift, new Vector2(30, 10)) * motion;
        background.localScale = Vector3.one * (1.07f + .008f * Mathf.Sin(t * .18f));
        float scale = foregroundScale;
        float frameHeight = ((RectTransform)foreground.parent).rect.height;
        if (fitForegroundHeight && frameHeight > .01f)
            scale = Mathf.Min(scale, ((RectTransform)transform).rect.height / frameHeight - .025f);
        foreground.localScale = Vector3.one * (scale + .005f * Mathf.Sin(t * .18f + .3f));
    }
}
