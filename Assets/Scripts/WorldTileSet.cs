using System;
using System.Linq;
using UnityEngine;

[CreateAssetMenu(menuName = "ClimbUp/World tile set")]
public sealed class WorldTileSet : ScriptableObject
{
    public Sprite[] tiles = Array.Empty<Sprite>();
    [Tooltip("12 slots: ground left/decor/plain/decor/right, wall, platform left/decor/plain/decor/right, wall bottom.")]
    public Sprite[] autoTiles = new Sprite[12];
    public GameObject backdropPrefab;
    public Vector3 backdropScale = Vector3.one * 3f;
    public float cellSize = .5f;
    public bool excludeFromCollection;
    public bool squareGroundSprites;

    public Sprite[] Palette => tiles == null ? Array.Empty<Sprite>() : tiles.Where(s => s != null).Distinct().ToArray();

    public Sprite AutoTile(int number)
    {
        int index = number - 1;
        return autoTiles != null && index >= 0 && index < autoTiles.Length ? autoTiles[index] : null;
    }
}
