using System.Collections.Generic;
using UnityEngine;

// One material per group. Per-tile data stays fixed while the window runs.
internal sealed class PlatformWindowVisual
{
    readonly SpriteRenderer[] tiles;
    readonly Material[] original;
    readonly Material material;
    readonly Vector3[] centers;
    readonly Vector3 anchor;
    float changedAt;
    bool settled;
    static readonly int Window = Shader.PropertyToID("_Window");
    static readonly int Wave = Shader.PropertyToID("_Wave");

    public PlatformWindowVisual(DisappearingPlatform group, SpriteRenderer[] sprites)
    {
        anchor = group.transform.position;
        tiles = sprites;
        original = new Material[tiles.Length];
        centers = new Vector3[tiles.Length];
        material = new Material(Resources.Load<Shader>("PlatformWindow"));
        material.SetColor("_Hue", GroupPalette.For(group.groupId));

        var cells = new HashSet<Vector2Int>();
        Vector2Int Cell(Vector3 p) => Vector2Int.RoundToInt((Vector2)(p-anchor)*2);
        for (int i=0; i<tiles.Length; i++)
        {
            centers[i] = tiles[i].bounds.center;
            cells.Add(Cell(centers[i]));
        }

        var block = new MaterialPropertyBlock();
        bool Top(Vector2Int p) => cells.Contains(p) && !cells.Contains(p+Vector2Int.up);
        for (int i=0; i<tiles.Length; i++)
        {
            var tile = tiles[i];
            if (!tile.sprite) continue;
            original[i] = tile.sharedMaterial;
            var p = Cell(centers[i]);
            int left=0, right=0;
            if (Top(p))
            {
                while (Top(p+Vector2Int.left*(left+1))) left++;
                while (Top(p+Vector2Int.right*(right+1))) right++;
            }
            tile.GetPropertyBlock(block);
            block.SetVector("_Edges", new Vector4(
                cells.Contains(p+Vector2Int.left)?0:1, cells.Contains(p+Vector2Int.right)?0:1,
                cells.Contains(p+Vector2Int.down)?0:1, Top(p)?1:0));
            block.SetVector("_Run", new Vector4(left,1f/(left+right+1),0,0));
            var rect = tile.sprite.textureRect;
            var tex = tile.sprite.texture;
            block.SetVector("_TileUV",new Vector4(rect.x/tex.width,rect.y/tex.height,tex.width/rect.width,tex.height/rect.height));
            tile.sharedMaterial = material;
            tile.SetPropertyBlock(block);
        }
    }

    public void Transition(Vector2 origin, bool animate)
    {
        settled = false;
        changedAt = animate ? Time.time : -1;
        float near=float.MaxValue, far=0;
        foreach (var center in centers)
        {
            float distance = Vector2.Distance(center,origin);
            near=Mathf.Min(near,distance);
            far=Mathf.Max(far,distance);
        }
        material.SetVector(Wave,new Vector4(origin.x,origin.y,near-.25f,1f/(far-near+.5f)));
    }

    public void Tick(bool solid, float remaining, float length)
    {
        if (settled && remaining<=0) return;
        float age=Time.time-changedAt;
        settled = remaining<=0 && age>.3f;
        float fill=remaining>0 && length>0 ? Mathf.Clamp01(remaining/length) : -1;
        material.SetVector(Window,new Vector4(solid?1:0,fill,remaining>0 && remaining<=1?1:0,age));
    }

    public void Dispose()
    {
        for(int i=0;i<tiles.Length;i++)
        {
            if(!tiles[i] || !original[i]) continue;
            tiles[i].sharedMaterial=original[i];
        }
        Object.Destroy(material);
    }
}
