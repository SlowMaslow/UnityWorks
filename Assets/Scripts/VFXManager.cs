using UnityEngine;

public sealed class VFXManager : MonoBehaviour
{
    public static VFXManager Instance { get; private set; }
    [SerializeField, Range(0, 12)] int gripSparks = 6;
    enum Shape { Ring, Spark, Dust, Chip }
    readonly Material[] materials = new Material[4];
    readonly System.Random random = new System.Random();
    ParticleSystem rings, sparks, dust, chips;
    FinishConfetti confetti;
    static readonly Color Gold = new Color(1,.76f,.12f);
    static readonly Color Mint = new Color(.32f,1,.86f);

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnEnable()
    {
        if (Instance == this) ClimbController.PadGripped += OnGrip;
    }

    void OnDisable() => ClimbController.PadGripped -= OnGrip;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (confetti) Destroy(confetti.transform.parent.gameObject);
        foreach (var m in materials)
            if (m) { Destroy(m.mainTexture); Destroy(m); }
    }

    void Prepare()
    {
        if (rings) return;
        rings = Create(Shape.Ring, 24);
        sparks = Create(Shape.Spark, 144);
        dust = Create(Shape.Dust, 64);
        chips = Create(Shape.Chip, 96);
    }

    ParticleSystem Create(Shape shape, int capacity)
    {
        var go = new GameObject(shape.ToString());
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = capacity;
        main.gravityModifier = shape == Shape.Chip ? .86f : 0;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.enabled = false;
        var source = ps.shape;
        source.enabled = false;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, shape == Shape.Ring ? 0 : .38f), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, shape == Shape.Ring || shape == Shape.Dust
            ? AnimationCurve.EaseInOut(0,.42f,1,1)
            : AnimationCurve.EaseInOut(0,1,1,.24f));
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = 25 + (shape == Shape.Spark ? 1 : 0);
        var material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Mask(shape) };
        materials[(int)shape] = material;
        renderer.sharedMaterial = material;
        ps.Play();
        return ps;
    }

    static Texture2D Mask(Shape shape)
    {
        const int n = 64;
        var texture = new Texture2D(n,n,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[n*n];
        for (int i=0; i<pixels.Length; i++)
        {
            float x = Mathf.Abs((i%n + .5f)*2/n-1), y = Mathf.Abs((i/n + .5f)*2/n-1);
            float r = Mathf.Sqrt(x*x+y*y);
            float alpha = shape switch
            {
                Shape.Ring => (.075f-Mathf.Abs(r-.87f))*18,
                Shape.Spark => (1-Mathf.Sqrt(x)-Mathf.Sqrt(y))*12,
                Shape.Chip => (.85f-Mathf.Max(y,x*1.35f+y*.4f))*16,
                _ => (.95f-r)*1.6f
            };
            pixels[i] = new Color(1,1,1,Mathf.Clamp01(alpha));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false,true);
        return texture;
    }

    float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());

    static void Emit(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color color, float angle=0)
    {
        ps.Emit(new ParticleSystem.EmitParams {
            position=p + Vector3.back*.38f, velocity=v, startSize=size, startLifetime=life,
            startColor=color, rotation=angle
        },1);
    }

    void Scatter(Vector3 p, int count, float power)
    {
        for (int i=0;i<count;i++)
        {
            float side = i%2==0 ? 1 : -1;
            var velocity = new Vector3(side*Range(.55f,1.9f),Range(.7f,1.9f),0)*power;
            Emit(chips,p,velocity,Range(.06f,.13f)*power,.42f,
                i%3==0 ? new Color(.45f,.34f,.26f) : new Color(.95f,.8f,.55f),Range(0,180));
            if (i%3 != 2)
                Emit(dust,p, new Vector3(velocity.x,.42f,0),Range(.31f,.54f)*power,
                    Range(.27f,.43f),new Color(1,.91f,.74f,.54f));
        }
    }

    void Flash(Vector3 p, Color tint, float scale, int count)
    {
        Prepare();
        Emit(rings,p,Vector3.zero,scale,.24f,tint);
        for (int i=0;i<count;i++)
        {
            float a = (i+Range(-.25f,.25f))*2*Mathf.PI/count;
            var dir = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
            Emit(sparks,p+dir*.12f,dir*Range(.9f,2.1f)*scale,Range(.19f,.38f)*scale,
                Range(.23f,.47f),i%3==0 ? Color.white : tint,Range(-18,18));
        }
    }

    void OnGrip(int pad, Vector3 p)
    {
        if (gripSparks==0 || (GameManager.Instance && GameManager.Instance.State!=GameState.Playing)) return;
        Flash(p,pad==0 ? new Color(.18f,.85f,1) : new Color(1,.32f,.22f),.82f,gripSparks);
        Scatter(p+Vector3.down*.17f,4,.86f);
    }

    public void PlayJointBreakVFX(Vector3 p) => Flash(p,new Color(1,.38f,.16f),1.16f,10);
    public void PlayCoinVFX(Vector3 p) => Flash(p,Gold,.92f,9);
    public void PlayStarVFX(Vector3 p) => Flash(p,Gold,1.32f,14);
    public void PlayKeyGlints(Vector3 p)
    {
        Prepare();
        float side = Range(0,1) < .5f ? -1 : 1;
        Emit(sparks,p+new Vector3(side*.24f,Range(-.21f,.31f),0),Vector3.up*.29f,.19f,.58f,Gold);
        Emit(sparks,p+new Vector3(-side*.2f,Range(-.26f,.27f),0),Vector3.up*.2f,.13f,.43f,Color.white);
    }

    public void PlayArtifactVFX(Vector3 p)
    {
        Flash(p,Gold,1.34f,14);
        Emit(sparks,p,Vector3.up*.56f,.92f,.38f,Color.white);
    }

    public void PlayLanding(Vector3 point)
    {
        Prepare();
        Scatter(point,12,1.52f);
    }

    public void PlayPlatform(SpriteRenderer[] tiles, bool active)
    {
        int remaining = 14;
        foreach (var tile in tiles)
        {
            if (!tile || !tile.isVisible) continue;
            Prepare();
            var b = tile.bounds;
            var p = new Vector3(b.center.x,b.max.y-.07f,b.center.z);
            if (!active) Scatter(p,3,.9f);
            for (int i=0;i<3;i++)
                Emit(sparks,p+Vector3.right*Range(-b.extents.x,b.extents.x),
                    Vector3.up*(active ? 1 : -1)*Range(.6f,1.45f),Range(.16f,.31f),.35f,active ? Mint : Color.white);
            if (--remaining==0) break;
        }
    }

    public void PlayWinVFX()
    {
        if (!confetti)
        {
            var go = new GameObject("FinishConfetti",typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;
            var layer = new GameObject("Paper", typeof(RectTransform), typeof(CanvasRenderer));
            layer.transform.SetParent(go.transform, false);
            confetti = layer.AddComponent<FinishConfetti>();
            confetti.rectTransform.anchorMin = Vector2.zero;
            confetti.rectTransform.anchorMax = Vector2.one;
            confetti.rectTransform.sizeDelta = Vector2.zero;
        }
        confetti.Fire();
    }
}
