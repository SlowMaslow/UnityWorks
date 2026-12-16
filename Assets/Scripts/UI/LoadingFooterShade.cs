using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class LoadingFooterShade : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var rect = rectTransform.rect;
        var clear = new Color(color.r, color.g, color.b, 0);
        vh.AddVert(new Vector2(rect.xMin, rect.yMin), color, Vector2.zero);
        vh.AddVert(new Vector2(rect.xMin, rect.yMax), clear, Vector2.zero);
        vh.AddVert(new Vector2(rect.xMax, rect.yMax), clear, Vector2.zero);
        vh.AddVert(new Vector2(rect.xMax, rect.yMin), color, Vector2.zero);
        vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
    }
}
