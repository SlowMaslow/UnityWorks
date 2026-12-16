using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class LoadingAtmosphere : MaskableGraphic
{
    [Range(0, 60)] public int particleCount = 42;
    public Color particleTint = new Color(1, .92f, .7f, .3f);
    public Color sunlight = new Color(1, .83f, .55f, .12f);
    public Vector2 sunPosition = new Vector2(.07f, .96f);
    [Range(0, 1)] public float sunRadius = .26f;
    [Min(0)] public float riseSpeed = .01f;
    public int seed = 37;
    private struct Mote { public float x, y, speed, size, phase; }
    private Mote[] motes;
    private float elapsed;

    protected override void OnEnable()
    {
        base.OnEnable();
        raycastTarget = false;
        elapsed = 0;
        var random = new System.Random(seed);
        motes = new Mote[particleCount];
        for (int i = 0; i < motes.Length; i++)
            motes[i] = new Mote { x = (float)random.NextDouble(), y = (float)random.NextDouble(),
                speed = .4f + (float)random.NextDouble(), size = 3.5f + (float)random.NextDouble() * 3.5f,
                phase = (float)random.NextDouble() * 6.28f };
    }
    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var rect = rectTransform.rect;
        if (rect.width <= 0 || rect.height <= 0) return;
        var sun = new Vector2(rect.xMin + rect.width * sunPosition.x, rect.yMin + rect.height * sunPosition.y);
        Color glow = sunlight;
        glow.a *= .8f + .2f * Mathf.Sin(elapsed * .65f);
        Disk(vh, sun, rect.height * sunRadius * (1 + .025f * Mathf.Sin(elapsed * .41f)), glow, 48);
        if (motes == null) return;
        for (int i = 0; i < motes.Length; i++)
        {
            var mote = motes[i];
            float y = Mathf.Repeat(mote.y + elapsed * riseSpeed * mote.speed, 1);
            float x = Mathf.Repeat(mote.x + Mathf.Sin(elapsed * .28f + mote.phase) * .025f, 1);
            var point = new Vector2(rect.xMin + x * rect.width, rect.yMin + y * rect.height);
            Color tint = particleTint;
            tint.a *= Mathf.SmoothStep(0, 1, Mathf.Min(y, 1 - y) * 14) *
                (.7f + .3f * Mathf.Sin(elapsed * 1.1f + mote.phase));
            float size = mote.size * Mathf.Clamp(rect.height / 720, .6f, 2);
            Disk(vh, point, size * 2, new Color(tint.r, tint.g, tint.b, tint.a * .22f), 8);
            Disk(vh, point, size, tint, 8);
            Disk(vh, point, size * .4f, new Color(1, .98f, .88f, tint.a * .9f), 8);
            if (i % 8 == 0)
            {
                Color sparkle = new Color(1, .98f, .89f, tint.a * .65f);
                Disk(vh, point, size * .55f, sparkle, 4);
            }
        }
    }
    private static void Disk(VertexHelper vh, Vector2 center, float radius, Color tint, int sides)
    {
        int start = vh.currentVertCount;
        vh.AddVert(center, tint, Vector2.zero);
        Color edge = new Color(tint.r, tint.g, tint.b, 0);
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2 / sides;
            vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, edge, Vector2.zero);
        }
        for (int i = 0; i < sides; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % sides);
    }
}
