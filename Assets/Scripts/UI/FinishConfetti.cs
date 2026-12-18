using UnityEngine;
using UnityEngine.UI;

public sealed class FinishConfetti : Graphic
{
    struct Piece
    {
        public float delay, speed, rise, spin, size, side;
        public Color tint;
    }

    readonly Piece[] pieces = new Piece[128];
    static readonly Color32[] Palette = {
        new(255,201,60,255), new(78,245,206,255), new(255,103,103,255),
        new(101,188,255,255), new(255,246,209,255)
    };
    float age;

    public void Fire()
    {
        raycastTarget = false;
        age = 0;
        var rng = new System.Random();
        float Next() => (float)rng.NextDouble();
        for (int i=0;i<pieces.Length;i++)
            pieces[i] = new Piece {
                delay = Next()*.38f, speed = .05f+Next()*.24f, rise = 1.65f+Next()*.86f,
                spin = 4+Next()*10, size = .009f+Next()*.011f, side = i%2==0 ? 1 : -1,
                tint = Palette[rng.Next(Palette.Length)]
            };
        gameObject.SetActive(true);
        SetVerticesDirty();
    }

    void Update()
    {
        age += Time.unscaledDeltaTime;
        if (age > 2.95f) gameObject.SetActive(false);
        else SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        foreach (var piece in pieces)
        {
            float t = age-piece.delay;
            if (t<0) continue;
            float a = t*piece.spin;
            float x = .5f + piece.side*(.52f-piece.speed*t+.014f*Mathf.Sin(a));
            float y = .04f+t*(piece.rise-t);
            if (y<0 || y>1.03f) continue;
            Vector2 center = r.min + new Vector2(x*r.width,y*r.height);
            Vector2 u = new Vector2(Mathf.Sin(a),Mathf.Cos(a))*(piece.size*r.height*.5f);
            Vector2 v = new Vector2(-u.y,u.x)*(.5f*Mathf.Cos(1.7f*a));
            Color c = piece.tint;
            c.a = Mathf.Clamp01((2.55f-t)*2);
            int i = vh.currentVertCount;
            vh.AddVert(center-u-v,c,Vector2.zero);
            vh.AddVert(center-u+v,c,Vector2.zero);
            vh.AddVert(center+u+v,c,Vector2.zero);
            vh.AddVert(center+u-v,c,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2);
            vh.AddTriangle(i,i+2,i+3);
        }
    }
}
