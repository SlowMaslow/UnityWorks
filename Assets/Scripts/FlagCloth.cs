using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class FlagCloth : MonoBehaviour
{
    [SerializeField] bool finish;
    [SerializeField, Range(.2f, 2)] float frequency = .85f;
    [SerializeField, Range(0, .15f)] float amplitude = .067f;

    const int Columns = 24, Rows = 4;
    const int PoleQuads = 6 + 12 * 2;
    const int Capacity = PoleQuads + (Rows + 2) * Columns + 1 + 2;
    readonly Vector3[] points = new Vector3[Capacity * 4];
    readonly Color32[] colors = new Color32[Capacity * 4];
    readonly Vector3[] top = new Vector3[Columns + 1];
    readonly Vector3[] bottom = new Vector3[Columns + 1];
    readonly float[] light = new float[Columns];
    Mesh mesh;
    MeshRenderer output;
    SpriteRenderer preview;
    int count, poleVertices;
    float phase, activation;
    bool activated;
    static readonly Color Ink = new Color32(28, 29, 55, 255);

    void Awake()
    {
        preview = GetComponent<SpriteRenderer>();
        var visual = new GameObject("Wind", typeof(MeshFilter), typeof(MeshRenderer));
        visual.layer = gameObject.layer;
        visual.transform.SetParent(transform, false);
        output = visual.GetComponent<MeshRenderer>();
        output.sharedMaterial = preview.sharedMaterial;
        output.sortingLayerID = preview.sortingLayerID;
        output.sortingOrder = preview.sortingOrder;
        output.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        output.receiveShadows = false;
        mesh = new Mesh { name = "Flag cloth" };
        mesh.MarkDynamic();
        visual.GetComponent<MeshFilter>().sharedMesh = mesh;
        phase = transform.position.x * .73f + transform.position.y;
        Pole();
        poleVertices = count;
        Wave();
        int[] indices = new int[count / 4 * 6];
        for (int i = 0, v = 0; i < indices.Length; i += 6, v += 4)
        {
            indices[i] = v; indices[i+1] = v+1; indices[i+2] = v+2;
            indices[i+3] = v; indices[i+4] = v+2; indices[i+5] = v+3;
        }
        mesh.triangles = indices;
        mesh.bounds = new Bounds(new Vector3(.45f,.65f,0), new Vector3(1.2f,1.6f,.5f));
    }

    void OnEnable() { preview.enabled = false; output.enabled = true; }
    void OnDisable()
    {
        if (preview) preview.enabled = true;
        if (output) output.enabled = false;
    }
    void OnDestroy() { if (mesh) Destroy(mesh); }

    public void Activate() => activated = true;

    void Update()
    {
        if (Time.deltaTime <= 0) return;
        phase = Mathf.Repeat(phase + Time.deltaTime * frequency * 2 * Mathf.PI, 4 * Mathf.PI);
        if (activated) activation = Mathf.MoveTowards(activation, 1, Time.deltaTime / .45f);
        if (output.isVisible) Wave();
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        points[count] = a; points[count+1] = b; points[count+2] = c; points[count+3] = d;
        Color32 tint = color;
        for (int i = 0; i < 4; i++) colors[count++] = tint;
    }

    void Bar(float x, float y, float w, float h, Color color)
    {
        Quad(new Vector3(x,y), new Vector3(x,y+h), new Vector3(x+w,y+h), new Vector3(x+w,y), color);
    }

    void Pole()
    {
        Bar(-.017f,0,.068f,1.15f,Ink);
        Bar(-.004f,0,.04f,1.14f,new Color32(153,76,45,255));
        Bar(-.003f,0,.014f,1.14f,new Color32(250,176,88,255));
        Bar(-.049f,0,.132f,.067f,Ink);
        Bar(-.038f,.032f,.11f,.025f,new Color32(255,187,74,255));
        Bar(-.031f,1.1f,.097f,.039f,Ink);
        for (int i=0; i<12; i++)
        {
            float a = i * Mathf.PI / 6, b = (i+1) * Mathf.PI / 6;
            var center = new Vector3(.017f,1.17f);
            var u = new Vector3(Mathf.Cos(a),Mathf.Sin(a));
            var v = new Vector3(Mathf.Cos(b),Mathf.Sin(b));
            Quad(center,center+u*.061f,center+v*.061f,center,Ink);
            Quad(center,center+u*.046f,center+v*.046f,center,new Color32(255,193,68,255));
        }
    }

    void Wave()
    {
        count = poleVertices;
        float lift = Mathf.Sin(activation * Mathf.PI);
        Color fabric = Color.Lerp(new Color32(255,43,89,255), new Color32(34,226,169,255), activation);
        float x = .04f, z = 0;
        for (int i = 0; i <= Columns; i++)
        {
            float u = i / (float)Columns;
            float a = 7.4f*u-phase;
            float y = 1.105f + .09f*lift - .03f*u +
                amplitude*u*(Mathf.Sin(a) + .27f*Mathf.Sin(2*a + phase*.5f));
            top[i] = new Vector3(x,y,z);
            bottom[i] = new Vector3(x,y-.425f+.022f*u*Mathf.Sin(a+.9f),z);
            if (i == Columns) break;
            // Integrate the tangent along the fabric to keep its length as it folds in depth.
            float angle = .62f*Mathf.Sin(a+.4f) * (.55f+.45f*u);
            x += .92f/Columns*Mathf.Cos(angle);
            z += .92f/Columns*Mathf.Sin(angle);
            light[i] = .86f + .14f*Mathf.Cos(a+.65f);
        }
        for (int i = 0; i < Columns; i++)
        {
            var l = top[i]; var r = top[i+1]; var bl = bottom[i]; var br = bottom[i+1];
            Quad(l,l+Vector3.up*.016f,r+Vector3.up*.016f,r,Ink);
            Quad(bl,bl+Vector3.down*.018f,br+Vector3.down*.018f,br,Ink);
            for (int row = 0; row < Rows; row++)
            {
                Color c = finish ? ((i/4+row)%2==0 ? Color.white : Ink) : fabric;
                float shade = light[i] * (1-.038f*row);
                c *= new Color(shade,shade,shade,1);
                float v = row/(float)Rows, w = (row+1)/(float)Rows;
                Quad(Vector3.Lerp(l,bl,v),Vector3.Lerp(r,br,v),Vector3.Lerp(r,br,w),Vector3.Lerp(l,bl,w),c);
            }
        }
        Quad(top[Columns],top[Columns]+Vector3.right*.015f,bottom[Columns]+Vector3.right*.015f,bottom[Columns],Ink);
        if (!finish)
        {
            var o = (top[9]+bottom[9])*.5f;
            var up = Vector3.up*.132f; var right = Vector3.right*.12f;
            Quad(o+up,o+right,o-up,o-right,Color.white);
            Quad(o+up*.48f,o+right*.48f,o-up*.48f,o-right*.48f,fabric);
        }
        mesh.SetVertices(points,0,count,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
        mesh.SetColors(colors,0,count);
    }
}
