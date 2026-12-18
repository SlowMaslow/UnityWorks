using UnityEngine;

public sealed class MenuLandscape : MonoBehaviour
{
    public RectTransform mountains, branches;
    public RectTransform[] clouds;
    [Range(0, 2)] public float parallax = 1;
    [Range(0, .05f)] public float wind = .012f;

    float elapsed, travel;

    void Awake()
    {
        var frame = (RectTransform)transform;
        frame.anchorMin = Vector2.zero;
        frame.anchorMax = Vector2.one;
        frame.offsetMin = frame.offsetMax = Vector2.zero;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        elapsed += dt;
        travel = Mathf.Repeat(travel + dt * wind, 4);
        var drift = new Vector2(Mathf.Sin(elapsed * .22f), Mathf.Sin(elapsed * .17f)) * parallax;
        Move(mountains, drift, .007f, .005f);
        Move(branches, drift, .024f, .014f);

        for (int i = 0; i < clouds.Length; i++)
        {
            var cloud = clouds[i];
            float phase = Mathf.Repeat(i * .25f + .1f + travel * (i % 2 == 0 ? .75f : 1f), 1);
            // Wrap outside the visible frame, including the full width of the cloud.
            float span = branches.rect.width + cloud.rect.width;
            cloud.anchoredPosition = new Vector2((phase - .5f) * span,
                Mathf.Sin(elapsed * .19f + i) * branches.rect.height * .005f);
        }
    }

    static void Move(RectTransform layer, Vector2 drift, float x, float y)
    {
        layer.localScale = Vector3.one * (1 + x * 4 + .004f);
        layer.anchoredPosition = new Vector2(layer.rect.width * x * drift.x, layer.rect.height * y * drift.y);
    }
}
