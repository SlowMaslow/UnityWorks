using UnityEngine;
using UnityEngine.Rendering;

// Runs after camera follow and before the tiled layers position their children.
[DefaultExecutionOrder(80)]
public sealed partial class ForestAtmosphere : MonoBehaviour
{
    public Transform levelContainer;
    public ParallaxLayer clouds, ridge, firs;
    public Shader airShader;
    [Range(0, 1.5f)] public float breeze = 1;
    [Range(0, 1)] public float haze = .2f;
    [Range(0, 1.5f)] public float particles = 1;
    public bool birds = true;

    Camera view;
    Material material;
    Batch near, far;
    SpriteRenderer[] distant, close, cloudTiles;
    MaterialPropertyBlock block;
    static readonly int Wind = Shader.PropertyToID("_Breeze");
    float bottom, top, altitude, elapsed, travel;
    bool initialized;
    Vector2 origin;
    Color cloudColor;
    readonly Vector4[] seeds = new Vector4[48];

    void Start()
    {
        view = Camera.main;
        if (!view || !levelContainer || !airShader || !ridge || !firs || !clouds)
        {
            enabled = false;
            return;
        }
        bottom = float.PositiveInfinity;
        top = float.NegativeInfinity;
        foreach (var tile in levelContainer.GetComponentsInChildren<PlatformCollisionLogic>(true))
        {
            float y = tile.transform.position.y;
            bottom = Mathf.Min(bottom,y);
            top = Mathf.Max(top,y);
        }
        if (top <= bottom) { bottom = 0; top = 14; }
        distant = ridge.GetComponentsInChildren<SpriteRenderer>();
        close = firs.GetComponentsInChildren<SpriteRenderer>();
        cloudTiles = clouds.GetComponentsInChildren<SpriteRenderer>();
        cloudColor = clouds.GetComponent<SpriteRenderer>().color;
        block = new MaterialPropertyBlock();
        material = new Material(airShader);
        near = new Batch(transform, material, "Pollen and leaves", 6, 160);
        PrepareLighting();
        far = new Batch(transform, material, "Sun and distant flock", 1, 48);
        BuildMeadow();
        var random = new System.Random(7043 + LevelLoader.PendingLevel);
        for (int i=0;i<seeds.Length;i++)
            seeds[i] = new Vector4((float)random.NextDouble(),(float)random.NextDouble(),
                (float)random.NextDouble(),(float)random.NextDouble()*6.283f);
    }

    void LateUpdate()
    {
        if (!view || near == null) return;
        Vector3 eye = view.transform.position;
        float dt = Time.deltaTime;
        elapsed += dt;
        float progress = Mathf.InverseLerp(bottom, top, eye.y);
        float desired = Mathf.SmoothStep(0,1,progress);
        if (!initialized) { origin = eye; altitude = desired; initialized = true; }
        altitude = Mathf.Lerp(altitude,desired,1-Mathf.Exp(-dt*2.2f));
        float gust = Mathf.SmoothStep(0,1,Mathf.Sin(elapsed*.82f) * .6f + .27f + .16f*Mathf.Sin(elapsed*1.72f));
        float wind = breeze*(.48f + altitude*.58f + gust*.87f);
        travel += dt*wind;
        clouds.driftMultiplier = .65f + wind*.75f;
        Color cloud = cloudColor;
        cloud.a *= .72f + .86f*altitude;
        foreach (var tile in cloudTiles) tile.color = cloud;
        // Limit vertical travel on tall routes so the entire forest cannot slip below the screen.
        firs.verticalLimit = .62f;
        ridge.verticalLimit = .95f;
        firs.altitudeOffset = -2.52f*altitude;
        ridge.altitudeOffset = -2.26f*altitude;
        float sway = .00135f*wind*Mathf.Sin(elapsed*1.64f) + .0021f*gust*breeze;
        float ripple = Mathf.Sin(elapsed*2.35f)*wind*.0016f;
        Tint(close, new Vector4(sway,ripple,haze*.25f,altitude*.075f));
        Tint(distant, new Vector4(sway*.48f,ripple*.5f,haze*(.8f+.55f*altitude),altitude*.065f));

        float aspect = view.aspect;
        DrawMeadow(eye, wind);
        DrawContact();
        near.Begin(view, Mathf.Max(view.nearClipPlane+.1f, -eye.z-1.6f));
        if (particles > 0) DrawAir(aspect, (Vector2)eye-origin);
        near.End();
        far.Begin(view, Mathf.Max(view.nearClipPlane+.1f, 12-eye.z));
        if (sunbeams > 0) DrawSun(aspect, eye);
        if (birds) DrawBirds(aspect, (Vector2)eye-origin);
        far.End();
    }

    void Tint(SpriteRenderer[] layer, Vector4 data)
    {
        block.SetVector(Wind, data);
        foreach (var tile in layer) if (tile.enabled) tile.SetPropertyBlock(block);
    }

    static float Wrap(float v,float span) => Mathf.Repeat(v,span)-span*.5f;

    void DrawAir(float aspect, Vector2 delta)
    {
        for(int i=0;i<seeds.Length;i++)
        {
            Vector4 p = seeds[i];
            float phase = elapsed*(.85f+p.z)+p.w;
            float depth = .028f+.054f*p.z;
            bool leaf = i<6;
            bool firefly = i>=39;
            float x = Wrap(p.x*(aspect+.14f) + travel*(leaf ? .106f : .024f)*(1+p.z) +
                .022f*Mathf.Sin(phase)-delta.x*depth,aspect+.14f);
            float y = Wrap(p.y*1.14f + (leaf ? -.076f : .014f)*elapsed*(1+p.z) +
                .022f*Mathf.Cos(phase*1.4f)-delta.y*depth,1.14f);
            float fade = Mathf.Clamp01((.5f-Mathf.Abs(y))*14)*Mathf.Clamp01((aspect*.5f-Mathf.Abs(x))*14);
            // Keep the central grip area clear.
            fade *= particles*Mathf.SmoothStep(.1f,1,Mathf.Clamp01((Mathf.Abs(x)-.1f)*4));
            if(fade<.01f) continue;
            Vector2 pos = new Vector2(x,y);
            if(leaf)
            {
                float a = fade*(1-altitude)*.83f;
                if(a<.03f) continue;
                float angle = phase*1.64f;
                var tip = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(.009f+.006f*p.z);
                var edge = new Vector2(-tip.y,tip.x)*(.46f*Mathf.Cos(phase*2));
                Color tint = Color.Lerp(new Color(.45f,.73f,.12f,a),new Color(1,.73f,.12f,a),p.z);
                near.Triangle(pos-tip,pos+tip,pos+edge,tint);
                near.Triangle(pos-tip,pos+tip,pos-edge,new Color(tint.r*.6f,tint.g*.73f,.08f,a));
                continue;
            }
            float pulse = .5f+.5f*Mathf.Sin(phase*2.15f);
            float radius = .0036f+.0038f*p.z;
            Color color = new Color(1,.95f,.64f,fade*(.32f+.62f*pulse)*(1-.68f*altitude));
            if(firefly)
            {
                color = new Color(.86f,1,.34f,fade*pulse*(1-altitude)*Mathf.Clamp01(-y*5+.4f));
                if(color.a<.02f) continue;
                near.Glow(pos,radius*4,new Color(.66f,1,.16f,color.a*.29f));
            }
            near.Glow(pos,radius,color);
        }
    }

    void DrawBirds(float aspect,Vector2 delta)
    {
        float t = Mathf.Repeat(elapsed+2,24);
        if(t>12) return;
        for(int i=0;i<5;i++)
        {
            float side = i%2==0?1:-1;
            float rank = (i+1)/2;
            float x = Mathf.Lerp(-aspect*.5f-.25f,aspect*.5f+.45f,t/12)-rank*.081f;
            float y = .245f + rank*side*.035f + .033f*Mathf.Sin(t*.9f+i*.71f)
                - .055f*Mathf.Clamp(delta.y*.12f,-1,1);
            float size = .022f + .007f*seeds[i].z;
            float flap = .32f + .52f*Mathf.Sin(elapsed*7+i*2.31f);
            Color tint = new Color(.075f,.15f,.25f,(.52f+.34f*altitude)*Mathf.Clamp01(12-t));
            Vector2 center = new Vector2(x,y);
            for(int j=-1;j<=1;j+=2)
            {
                Vector2 elbow = center + new Vector2(j*.44f,.24f+flap*.35f)*size;
                Vector2 lower = elbow-Vector2.up*(size*.18f);
                far.Triangle(center,elbow,lower,tint);
                far.Triangle(elbow,lower,center+new Vector2(j,flap)*size,tint);
            }
        }
    }

    void OnDisable()
    {
        ClimbController.SurfaceGripped -= Disturb;
        if (near == null) return;
        contact?.Hide();
        meadow?.Hide();
        near.Hide();
        far.Hide();
        if (clouds) clouds.driftMultiplier = 1;
        if (firs) firs.verticalLimit = 0;
        if (ridge) ridge.verticalLimit = 0;
        foreach (var tile in cloudTiles) if (tile) tile.color = cloudColor;
        foreach (var tile in close) if (tile) tile.SetPropertyBlock(null);
        foreach (var tile in distant) if (tile) tile.SetPropertyBlock(null);
    }

    void OnDestroy()
    {
        contact?.Dispose();
        meadow?.Dispose();
        near?.Dispose();
        far?.Dispose();
        if (material) Destroy(material);
    }

    // Positions are in units of viewport height. One persistent mesh per depth plane.
    sealed partial class Batch
    {
        readonly Transform root;
        readonly Mesh mesh;
        readonly Vector3[] vertices;
        readonly Color32[] colors;
        readonly Vector2[] uv;
        readonly int[] indices;
        int count;

        public Batch(Transform parent,Material mat,string name,int order,int capacity)
        {
            var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            root = go.transform;
            root.SetParent(parent,false);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            mesh = new Mesh { name=name };
            mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            vertices = new Vector3[capacity*3];
            colors = new Color32[vertices.Length];
            uv = new Vector2[vertices.Length];
            indices = new int[vertices.Length];
            for(int i=0;i<indices.Length;i++) indices[i]=i;
        }

        public void Begin(Camera cam,float depth)
        {
            root.SetPositionAndRotation(cam.transform.position+cam.transform.forward*depth,cam.transform.rotation);
            root.localScale = Vector3.one*(2*depth*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f));
            count=0;
        }

        public void BeginWorld()
        {
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            count = 0;
        }

        public void Triangle(Vector2 a,Vector2 b,Vector2 c,Color tint)
        {
            if (count + 3 > vertices.Length) return;
            Point(a,tint,Vector2.zero);Point(b,tint,Vector2.zero);Point(c,tint,Vector2.zero);
        }

        void Point(Vector3 position,Color32 tint,Vector2 coord)
        {
            vertices[count]=position;colors[count]=tint;uv[count++]=coord;
        }

        public void Glow(Vector2 p,float r,Color color)
        {
            if (count + 6 > vertices.Length) return;
            Vector2 a=new Vector2(-1,-1), b=new Vector2(-1,1), c=Vector2.one, d=new Vector2(1,-1);
            Point(p+a*r,color,a);Point(p+b*r,color,b);Point(p+c*r,color,c);
            Point(p+a*r,color,a);Point(p+c*r,color,c);Point(p+d*r,color,d);
        }

        public void End()
        {
            mesh.Clear();
            if(count==0) return;
            mesh.SetVertices(vertices,0,count);
            mesh.SetColors(colors,0,count);
            mesh.SetUVs(0,uv,0,count);
            mesh.SetTriangles(indices,0,count,0);
        }

        public void Hide() => mesh.Clear();
        public void Dispose() => Destroy(mesh);
    }
}
