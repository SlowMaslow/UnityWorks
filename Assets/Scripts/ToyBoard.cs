using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ToyBoard : MonoBehaviour
{
    const string ThemeKey="crazy-theme";
    public bool Classic { get; private set; }
    Texture2D grain;

    public void SetTheme(bool classic)
    {
        Classic=classic;
        if(classic && !grain)
        {
            // Periodic noise sampled along the grain in the board shader.
            var bytes=new byte[256*256];
            new System.Random(149).NextBytes(bytes);
            grain=new Texture2D(256,256,TextureFormat.R8,false,true);
            grain.wrapMode=TextureWrapMode.Repeat;
            grain.SetPixelData(bytes,0);
            grain.Apply(false,true);
            finish.SetTexture("_Noise",grain);
        }
        finish.SetFloat("_Classic",classic?1:0);
        int value=classic?0:1;
        if(PlayerPrefs.GetInt(ThemeKey,0)!=value)
        {
            PlayerPrefs.SetInt(ThemeKey,value);
            PlayerPrefs.Save();
        }
    }

    static int pending;
    public static int Seed { get; private set; }
    public static bool Practice => Seed > 0;
    public static string RecordKey => "maze-v5-" + Seed;
    public static void Load(int seed)
    {
        pending = seed;
        Time.timeScale = 1;
        SceneManager.LoadScene("lvl1");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => pending = Seed = 0;

    RunMaze puzzle;
    Rigidbody marble;
    public CoinRun Run { get; private set; }
    IList<Vector2> pickups;
    readonly Vector4[] coinData=new Vector4[3];
    TimeManager timer;

    void Collect(Vector3 position)
    {
        var p=new Vector2(position.x,position.z);
        for(int i=0;i<3;i++)
        {
            if(Run.Taken(i) || (p-pickups[i]).sqrMagnitude>.81f) continue;
            if(Run.Pick(i))
            {
                coinData[i].z=Time.time;
                coinData[i].w=2;
                finish.SetVectorArray("_Coins",coinData);
            }
        }
    }

    public float BallX => view.WorldToViewportPoint(ball.position).x;
    public void Preview(int skin) => finish.SetFloat("_Skin",skin);

    public void Bank(int time)
    {
        Collect(marble.position);
        Run.Finish(time,Practice?null:FindFirstObjectByType<LevelLimits>());
    }
    BoxCollider[] doors;
    readonly float[] opened=new float[5];
    public bool Ready => puzzle!=null && puzzle.Ready;
    public int Stage => puzzle?.State ?? 0;

    public bool Large => puzzle!=null && puzzle.Large;
    public string Dimensions => puzzle.Width+" × "+puzzle.Height;
    public float BoardFraction { get; private set; }
    Vector2 half, focus;
    float extent;
    bool overview;
    Texture2D hint;
    int hintState;
    private Transform surface;
    private Mesh plane;
    private Camera view;
    private Transform ball;
    private Material finish;
    private Texture2D field;
    private Vector2 last;
    private Vector2 trace;
    private readonly List<Rect> walls = new List<Rect>();

    public static void Install()
    {
        if (SceneManager.GetActiveScene().name == "lvl1")
            new GameObject("Lacquer board",typeof(ToyBoard));
    }

    void Awake()
    {
        Seed = pending;
        pending = 0;
        var map = GameObject.Find("Map");
        var target = FindFirstObjectByType<WinCollider>().GetComponent<BoxCollider>();
        ball = FindFirstObjectByType<InputListener>().transform;
        marble=ball.GetComponent<Rigidbody>();
        timer=FindFirstObjectByType<TimeManager>();
        foreach (var renderer in map.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        foreach (var renderer in ball.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        GameObject.Find("TrailCamera").SetActive(false);
        GameObject.Find("TrailMaker").SetActive(false);
        view = GameObject.Find("Main Camera").GetComponent<Camera>();
        view.orthographic = true;
        view.transform.position = Vector3.up*20;
        view.clearFlags = CameraClearFlags.SolidColor;
        foreach (var c in map.GetComponentsInChildren<BoxCollider>())
        {
            if(c.isTrigger) continue;
            if(c.bounds.size.x>19 && c.bounds.size.z>19)
            {
                if(Practice) c.size=new Vector3(c.size.x*2,c.size.y,c.size.z*2);
                continue;
            }
            if (Practice) c.enabled = false;
            else walls.Add(new Rect(c.bounds.min.x,c.bounds.min.z,c.bounds.size.x,c.bounds.size.z));
        }
        if (Practice)
        {
            var maze = puzzle = RunMaze.Create(Seed);
            foreach (var r in maze.Walls)
            {
                var collider = gameObject.AddComponent<BoxCollider>();
                collider.center = new Vector3(r.center.x,1.08f,r.center.y);
                collider.size = new Vector3(r.width,1,r.height);
            }
            walls.AddRange(maze.Walls);

            marble.position = maze.Spawn;
            var end=maze.Center(maze.Goal);
            target.transform.position = new Vector3(end.x,1.23f,end.y);
            goalTrigger=target;
            doors=new BoxCollider[maze.DoorCount];
            for(int i=0;i<doors.Length;i++)
            {
                var r=maze.Gate(i);
                doors[i]=gameObject.AddComponent<BoxCollider>();
                doors[i].enabled=!puzzle.IsOpen(i,puzzle.State);
                opened[i]=doors[i].enabled?0:1;
                doors[i].center=new Vector3(r.center.x,1.08f,r.center.y);
                doors[i].size=new Vector3(r.width,1,r.height);
            }
            Physics.SyncTransforms();
        }
        last = new Vector2(ball.position.x,ball.position.z);
        var quad = new GameObject("Board surface",typeof(MeshFilter),typeof(MeshRenderer));
        surface = quad.transform;

        quad.transform.SetParent(transform,false);
        plane = new Mesh {
            vertices = new [] { new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),new Vector3(-.5f,.5f),new Vector3(.5f,.5f) },
            triangles = new [] {0,2,1,1,2,3}
        };
        quad.GetComponent<MeshFilter>().sharedMesh = plane;
        quad.transform.rotation = Quaternion.Euler(90,0,0);
        finish = new Material(Resources.Load<Shader>("Lacquer"));
        SetTheme(PlayerPrefs.GetInt(ThemeKey,0)==0);
        var mesh = quad.GetComponent<MeshRenderer>();
        mesh.sharedMaterial = finish;
        mesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        half=Practice?puzzle.Half:Vector2.one*10;
        focus=Practice?new Vector2(puzzle.Spawn.x,puzzle.Spawn.z):Vector2.zero;
        extent=Mathf.Max(half.x,half.y)+1;
        finish.SetVector("_HalfBoard",new Vector4(half.x,half.y,extent*2,0));
        field = DistanceField(walls);
        finish.mainTexture = field;
        if(puzzle!=null)
        {
            for(int i=0;i<doors.Length;i++)
            {
                var r=puzzle.Gate(i);
                Vector2 c=puzzle.Pad(puzzle.Owner(i));
                finish.SetVector("_Pair"+i,new Vector4(c.x,c.y,r.center.x,r.center.y));
                finish.SetVector("_Type"+i,new Vector4(r.width>r.height?1:0,puzzle.Owner(i),i<puzzle.PadCount?1:0,i+puzzle.PadCount<puzzle.DoorCount?2:1));
            }
            finish.SetFloat("_Puzzle",1);
        }
        var goal = target.bounds;
        if(puzzle!=null) target.enabled=false;
        finish.SetVector("_Goal",new Vector4(goal.center.x,goal.center.z,goal.extents.x,goal.extents.z));
        Preview(CoinRun.Equipped);
        Run=new CoinRun(Practice?RecordKey:"lvl1");
        pickups=Practice?(IList<Vector2>)puzzle.Coins:new[]{new Vector2(-1,-8.1f),new Vector2(3,-1.67f),new Vector2(-3,5.52f)};
        for(int i=0;i<3;i++)
            coinData[i]=new Vector4(pickups[i].x,pickups[i].y,0,Run.Taken(i)?0:1);
        finish.SetVectorArray("_Coins",coinData);
        gameObject.AddComponent<ToyHud>();
    }

    // One static signed distance texture per board. Only the marble and trail change per frame.
    static byte[] Rasterize(List<Rect> blocks,Vector2 half,float extent,int size)
    {
        float unit=extent*2/size;
        var pixels = new byte[size*size];
        System.Array.Fill(pixels,(byte)255);
        foreach (var block in blocks)
        {
            float cx=block.center.x, cy=block.center.y;
            float hx=block.width*.5f, hy=block.height*.5f;
            if (block.width>=2*half.x-.01f || block.height>=2*half.y-.01f) continue;
            const float radius=.24f;
            int x0=Mathf.Max(0,(int)((block.xMin+extent-1.6f)/unit));
            int x1=Mathf.Min(size,1+(int)((block.xMax+extent+1.6f)/unit));
            int y0=Mathf.Max(0,(int)((block.yMin+extent-1.6f)/unit));
            int y1=Mathf.Min(size,1+(int)((block.yMax+extent+1.6f)/unit));
            for(int y=y0;y<y1;y++)
            {
                float dy=Mathf.Abs((y+.5f)*unit-extent-cy)-hy+radius;
                for(int x=x0;x<x1;x++)
                {
                    float dx=Mathf.Abs((x+.5f)*unit-extent-cx)-hx+radius;
                    float a=Mathf.Max(dx,0), b=Mathf.Max(dy,0);
                    float d=Mathf.Sqrt(a*a+b*b)+Mathf.Min(Mathf.Max(dx,dy),0)-radius;
                    int at=y*size+x;
                    // Smooth unions expand coincident edges. Keep rounding local to each cap.
                    byte sample=(byte)Mathf.Clamp(Mathf.RoundToInt((d+1.5f)*85),0,255);
                    if(sample<pixels[at]) pixels[at]=sample;
                }
            }
        }
        return pixels;
    }

    Texture2D DistanceField(List<Rect> blocks)
    {
        const int size=768;
        var pixels=Rasterize(blocks,half,extent,size);
        var tex=new Texture2D(size,size,TextureFormat.R8,false,true);
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.SetPixelData(pixels,0);
        tex.Apply(false,true);
        return tex;
    }

    BoxCollider goalTrigger;
    void FixedUpdate()
    {
        if(timer.Running) Collect(marble.position);
        if(puzzle==null) return;
        puzzle.Guide(marble);
        if(!puzzle.Sample(marble.position)) return;
        for(int i=0;i<doors.Length;i++) doors[i].enabled=!puzzle.IsOpen(i,Stage);
        goalTrigger.enabled=puzzle.Ready;
    }

    public void SetOverview(bool value) => overview=Large && value;

    void FrameBoard()
    {
        float aspect=view.aspect;
        float usable=Mathf.Min(.70f,1-.56f/aspect);
        usable=Mathf.Max(.60f,usable);
        Vector2 frame=half+Vector2.one*1.25f;
        bool follow=Large && !overview;
        if(follow) frame=new Vector2(10.5f,9f);
        float zoom=Mathf.Max(frame.y,frame.x/(usable*aspect));
        if(follow) zoom=Mathf.Min(zoom,10.5f);
        view.orthographicSize=zoom;
        float span=Mathf.Min(frame.x,zoom*aspect*usable);
        BoardFraction=span/(zoom*aspect);
        Vector2 center=Vector2.zero;
        if(follow)
        {
            Vector2 max=Vector2.Max(Vector2.zero,half+Vector2.one*.84f-new Vector2(span,zoom));
            Vector2 p=new Vector2(ball.position.x,ball.position.z);
            Vector2 dead=new Vector2(span,zoom)*.38f;
            Vector2 desired=Vector2.Min(p+dead,Vector2.Max(p-dead,focus));
            focus=Vector2.Lerp(focus,desired,1-Mathf.Exp(-Time.deltaTime*9));
            focus=Vector2.Min(p+dead*1.65f,Vector2.Max(p-dead*1.65f,focus));
            focus=Vector2.Max(-max,Vector2.Min(max,focus));
            center=focus;
        }
        surface.position=new Vector3(center.x,0,center.y);
        view.transform.position=surface.position+Vector3.up*20;
        finish.SetVector("_Window",new Vector4(center.x,center.y,span,follow?1:0));
        if(hint && (hintState!=Stage || (!overview && (puzzle.Cell(ball.position)==puzzle.Goal))))
        {
            finish.SetFloat("_HintOn",0);
            Destroy(hint);
            hint=null;
        }
    }

    public bool HasHint => hint!=null;
    public bool ShowHint()
    {
        if(HasHint || !Practice) return false;
        var path=puzzle.Hint(marble.position);
        if(path==null || path.Count<2) return false;
        const int size=512;
        var pixels=new byte[size*size];
        float scale=size/(2*extent);
        for(int i=1;i<path.Count;i++)
        {
            Vector2 a=path[i-1], delta=path[i]-a;
            int steps=Mathf.RoundToInt(delta.magnitude*3);
            int radius=Mathf.Max(1,Mathf.RoundToInt(.095f*scale));
            for(int j=0;j<steps;j++)
            {
                Vector2 v=(a+delta*((float)j/steps))*scale+Vector2.one*size*.5f;
                int index=Mathf.RoundToInt(v.x)+size*Mathf.RoundToInt(v.y);
                for(int y=-radius;y<=radius;y++)
                    for(int x=-radius;x<=radius;x++)
                        if(x*x+y*y<=radius*radius) pixels[index+x+y*size]=255;
            }
        }
        hint=new Texture2D(size,size,TextureFormat.R8,false,true);
        hint.SetPixelData(pixels,0);
        hint.Apply(false,true);
        hintState=Stage;
        finish.SetTexture("_Hint",hint);
        finish.SetFloat("_HintOn",1);
        return true;
    }

    void LateUpdate()
    {
        if(puzzle!=null)
        {
            for(int i=0;i<doors.Length;i++)
                opened[i]=Mathf.MoveTowards(opened[i],doors[i].enabled?0:1,Time.deltaTime*4);
            finish.SetVector("_Opened",new Vector4(opened[0],opened[1],opened[2],opened[3]));
            finish.SetFloat("_Last",opened[4]);
        }
        FrameBoard();
        surface.localScale = new Vector3(2*view.orthographicSize*view.aspect,2*view.orthographicSize,1);
        Vector2 p=new Vector2(ball.position.x,ball.position.z);
        if (Time.deltaTime>0)
            trace=Vector2.Lerp(trace,Vector2.ClampMagnitude((last-p)*.14f/Time.deltaTime,2.4f),1-Mathf.Exp(-Time.deltaTime*20));
        last=p;
        finish.SetVector("_Ball",new Vector4(p.x,p.y,Practice?half.x-1.62f:9f,Practice?half.y-1.62f:9f));
        finish.SetVector("_Travel",new Vector4(trace.x,trace.y,Mathf.Clamp01(trace.magnitude),0));
    }

    void OnDestroy()
    {
        Seed=0;
        if(hint) Destroy(hint);
        if(grain) Destroy(grain);
        if(finish) Destroy(finish);
        if(plane) Destroy(plane);
        if(field) Destroy(field);
    }
}
