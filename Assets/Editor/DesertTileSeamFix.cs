using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class DesertTileSeamFix
{
    [MenuItem("Tools/ClimbUp/Fix Desert Tile Seams")]
    public static void Apply()
    {
        if(Application.isPlaying)throw new System.InvalidOperationException("Stop Play Mode first");
        AssetDatabase.Refresh();
        const string atlas="Assets/Sprites/Tileset/DesertRuins/DesertRuins.png";
        var importer=(TextureImporter)AssetImporter.GetAtPath(atlas);
        var factory=new SpriteDataProviderFactories();factory.Init();
        var provider=factory.GetSpriteEditorDataProviderFromObject(importer);provider.InitSpriteEditorDataProvider();
        var slices=provider.GetSpriteRects();
        for(int i=0;i<slices.Length;i++)
            if(slices[i].name.StartsWith("Ground"))
            {var rect=slices[i].rect;rect.y=718;rect.height=298;slices[i].rect=rect;}
        provider.SetSpriteRects(slices);provider.Apply();importer.SaveAndReimport();
        const string bottomPath="Assets/Sprites/Tileset/DesertRuins/WallBottom.png";
        var bottomImporter=(TextureImporter)AssetImporter.GetAtPath(bottomPath);
        bottomImporter.textureType=TextureImporterType.Sprite;bottomImporter.spriteImportMode=SpriteImportMode.Multiple;
        bottomImporter.spritePixelsPerUnit=1116;
        bottomImporter.alphaIsTransparency=true;bottomImporter.mipmapEnabled=false;
        bottomImporter.textureCompression=TextureImporterCompression.Uncompressed;bottomImporter.maxTextureSize=2048;
        bottomImporter.npotScale=TextureImporterNPOTScale.None;
        var settings=new TextureImporterSettings();bottomImporter.ReadTextureSettings(settings);
        settings.spriteMeshType=SpriteMeshType.FullRect;bottomImporter.SetTextureSettings(settings);bottomImporter.SaveAndReimport();
        var bottomProvider=factory.GetSpriteEditorDataProviderFromObject(bottomImporter);bottomProvider.InitSpriteEditorDataProvider();
        var bottomRects=bottomProvider.GetSpriteRects();
        foreach(var r in bottomRects){r.rect=new Rect(69,0,1116,1116);r.pivot=new Vector2(.5f,.5f);}
        bottomProvider.SetSpriteRects(bottomRects);bottomProvider.Apply();bottomImporter.SaveAndReimport();
        var bottom=AssetDatabase.LoadAllAssetsAtPath(bottomPath).OfType<Sprite>().Single();
        var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Levels/Level_02.prefab");
        const string levelPath="Assets/Resources/Levels/Level_13.prefab";
        var level=PrefabUtility.LoadPrefabContents(levelPath);
        try
        {
            foreach(var sr in level.GetComponentsInChildren<SpriteRenderer>(true))
                if(sr.sprite!=null && sr.sprite.name.StartsWith("Ground"))
                {
                    sr.drawMode=SpriteDrawMode.Sliced;
                    // Legacy terrain instances have a compressed Y transform. Keep physics
                    // intact while matching the square visual footprint of adjacent tiles.
                    var scale=sr.transform.lossyScale;
                    sr.size=new Vector2(1,Mathf.Abs(scale.x)/Mathf.Max(.0001f,Mathf.Abs(scale.y)));
                }
            foreach(var sr in source.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if(sr.sprite==null || AssetDatabase.GetAssetPath(sr.sprite)!="Assets/Sprites/Tileset/Tile_12.png")continue;
                string path=AnimationUtility.CalculateTransformPath(sr.transform,source.transform);
                var target=level.transform.Find(path);
                if(target!=null)target.GetComponent<SpriteRenderer>().sprite=bottom;
            }
            PrefabUtility.SaveAsPrefabAsset(level,levelPath);
        }
        finally {PrefabUtility.UnloadPrefabContents(level);}
        AssetDatabase.SaveAssets();
    }
}
