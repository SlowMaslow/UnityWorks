using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class GearIcon : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        float size = Mathf.Min(r.width, r.height) * .5f;
        const int steps = 64;
        for (int i = 0; i < steps; i++)
        {
            float angle = (i - 1.5f) * (2 * Mathf.PI / steps);
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size;
            float radius = i % 8 < 4 ? 1f : .76f;
            mesh.AddVert(r.center + dir * .33f, color, Vector2.zero);
            mesh.AddVert(r.center + dir * radius, color, Vector2.zero);
            int a = i * 2, b = (a + 2) % (steps * 2);
            mesh.AddTriangle(a, b, a + 1);
            mesh.AddTriangle(b, b + 1, a + 1);
        }
    }
}
