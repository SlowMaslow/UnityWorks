using UnityEngine;
using UnityEngine.UI;

// One mesh for both thumbs. Coordinates are in the HUD canvas reference units.
public sealed class ThumbPads : MaskableGraphic
{
    const float Radius = 73f;
    const float Travel = 48f;
    int active = -1;
    Vector2 offset;

    Vector2 Center(int hand)
    {
        Rect r = rectTransform.rect;
        return new Vector2(hand == 0 ? r.xMin + 120 : r.xMax - 120, r.yMin + 111);
    }

    public int Hit(Vector2 screen)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screen, null, out var p))
            return -1;
        for (int i = 0; i < 2; i++)
            if (Vector2.Distance(p, Center(i)) < Radius + 24) return i;
        return -1;
    }

    public void ShowDrag(int index, Vector2 delta)
    {
        var next = Vector2.ClampMagnitude(delta / canvas.scaleFactor, Travel);
        if (index == active && next == offset) return;
        active = index;
        offset = next;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        for (int i = 0; i < 2; i++)
        {
            var c = Center(i);
            Color32 tint = i == 0 ? new Color32(57,163,255,255) : new Color32(255,87,84,255);
            bool pressed = active == i;
            tint.a = (byte)(pressed ? 225 : 125);
            var navy = new Color32(10,26,54,(byte)(pressed ? 125 : 66));
            var white = new Color32(255,255,255,(byte)(pressed ? 225 : 132));
            Disc(mesh, c, Radius, navy);
            Disc(mesh, c, Radius - 3, tint, Radius - 7);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI / 2;
                Disc(mesh, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 55, 3, white);
            }
            var knob = pressed ? c + offset : c;
            Disc(mesh, knob + Vector2.down * 4, 36, navy, 32);
            Disc(mesh, knob, 35, white, 31);
            Disc(mesh, knob, 31, tint);
            Disc(mesh, knob + new Vector2(-9,11), 9, new Color32(255,255,255,(byte)(pressed ? 115 : 60)));
        }
    }

    static void Disc(VertexHelper mesh, Vector2 center, float radius, Color32 tint, float inner = 0)
    {
        int count = radius < 10 ? 12 : 40;
        for (int k = 0; k <= count; k++)
        {
            float a = k * 2 * Mathf.PI / count;
            var axis = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            int n = mesh.currentVertCount;
            mesh.AddVert(center + axis * inner, tint, Vector2.zero);
            mesh.AddVert(center + axis * radius, tint, Vector2.zero);
            if (k == 0) continue;
            mesh.AddTriangle(n-2,n+1,n-1);
            if (inner > 0) mesh.AddTriangle(n-2,n,n+1);
        }
    }
}
