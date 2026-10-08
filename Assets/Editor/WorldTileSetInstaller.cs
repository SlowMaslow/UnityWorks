using System.Linq;
using UnityEditor;
using UnityEngine;

public static class WorldTileSetInstaller
{
    [MenuItem("Tools/ClimbUp/Configure World Tile Sets")]
    public static void Install()
    {
        var catalog = WorldCatalog.Instance;
        if (catalog == null || catalog.worlds == null || catalog.worlds.Length < 2)
            throw new System.InvalidOperationException("WorldCatalog must contain the forest and desert worlds.");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Worlds")) AssetDatabase.CreateFolder("Assets/Resources", "Worlds");
        var forest = Enumerable.Range(1, 12).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Sprites/Tileset/Tile_{i}.png")).ToArray();
        // Resolve by sprite name so existing numbered assets may use leading zeroes or another extension.
        for (int i = 0; i < forest.Length; i++)
            if (forest[i] == null)
                forest[i] = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/Sprites/Tileset" })
                    .Select(AssetDatabase.GUIDToAssetPath).Where(p => !p.Contains("/DesertRuins/"))
                    .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<Sprite>()
                    .FirstOrDefault(s => Number(s.name) == i + 1);
        var desert = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Tileset/DesertRuins/DesertRuins.png").OfType<Sprite>().ToList();
        var bottom = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Tileset/DesertRuins/WallBottom.png").OfType<Sprite>().First();
        desert.Add(bottom);
        string[] names = { "GroundLeft", "GroundMiddle", "GroundMiddle", "GroundCracked", "GroundRight", "WallFill",
            "PlatformLeft", "PlatformMiddle", "PlatformMiddle", "PlatformMosaic", "PlatformRight", "WallBottom" };
        var desertAuto = names.Select(n => desert.First(s => s.name == n)).ToArray();
        if (forest.Any(s => s == null)) throw new System.InvalidOperationException("Forest tiles 1–12 were not found.");
        Assign(catalog, 0, "ForestTiles", forest, forest, false);
        Assign(catalog, 1, "DesertTiles", desert.ToArray(), desertAuto, true);
        AssetDatabase.SaveAssets();
    }

    private static int Number(string name)
    {
        int value;
        return int.TryParse(name.Substring(name.LastIndexOf('_') + 1), out value) ? value : -1;
    }

    private static void Assign(WorldCatalog catalog, int index, string name, Sprite[] palette, Sprite[] auto, bool desert)
    {
        if (catalog.worlds[index].tileSet != null) return;
        string path = $"Assets/Resources/Worlds/{name}.asset";
        var set = AssetDatabase.LoadAssetAtPath<WorldTileSet>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<WorldTileSet>();
            set.tiles = palette;
            set.autoTiles = auto;
            set.squareGroundSprites = desert;
            set.excludeFromCollection = desert;
            if (desert) set.backdropPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sprites/Parallax/DesertRuins/DesertRuinsParallax.prefab");
            AssetDatabase.CreateAsset(set, path);
        }
        Undo.RecordObject(catalog, "Assign world tile sets");
        catalog.worlds[index].tileSet = set;
        EditorUtility.SetDirty(catalog);
    }
}
