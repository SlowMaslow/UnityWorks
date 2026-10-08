using System.Linq;
using UnityEditor;
using UnityEngine;

public static class DesertRuinsArtSetup
{
    const string Tiles="Assets/Sprites/Tileset/DesertRuins/DesertRuins.png";
    const string Background="Assets/Sprites/Parallax/DesertRuins/";
    [MenuItem("Tools/ClimbUp/Prepare Desert Ruins Art")]
    public static void Prepare()
    {
        if(Application.isPlaying)throw new System.InvalidOperationException("Stop Play Mode first.");
        AssetDatabase.Refresh();
        var ti=(TextureImporter)AssetImporter.GetAtPath(Tiles);
        Configure(ti,342);ti.spriteImportMode=SpriteImportMode.Multiple;
        string[] names={"GroundLeft","GroundMiddle","GroundCracked","GroundRight","WallLeft","WallFill","WallCarved","WallRight","PlatformLeft","PlatformMiddle","PlatformMosaic","PlatformRight"};
        var slices=new SpriteMetaData[12];
        for(int i=0;i<12;i++)
            slices[i]=new SpriteMetaData {name=names[i],rect=new Rect(40+(i%4)*342,34+(2-i/4)*342,342,i<4?298:342),alignment=0,pivot=new Vector2(.5f,.5f)};
        ti.spritesheet=slices;ti.SaveAndReimport();
        var root=new GameObject("DesertRuinsParallax");
        try
        {
            string[] layers={"01_Sky","02_Dunes","03_Ruins","04_Rubble"};
            Vector2[] factors={new Vector2(1,1),new Vector2(.96f,.98f),new Vector2(.88f,.94f),new Vector2(.76f,.88f)};
            for(int i=0;i<layers.Length;i++)
            {
                string path=Background+layers[i]+".png";
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                Configure(importer,130.625f);importer.spriteImportMode=SpriteImportMode.Single;importer.SaveAndReimport();
                var go=new GameObject(layers[i]);go.transform.SetParent(root.transform,false);
                var sr=go.AddComponent<SpriteRenderer>();sr.sprite=AssetDatabase.LoadAssetAtPath<Sprite>(path);sr.sortingOrder=-100+i;
                var motion=go.AddComponent<ParallaxLayer>();motion.parallaxFactor=factors[i];motion.tileHorizontal=false;
            }
            PrefabUtility.SaveAsPrefabAsset(root,Background+"DesertRuinsParallax.prefab");
        }
        finally {Object.DestroyImmediate(root);}
        AssetDatabase.SaveAssets();
    }
    static void Configure(TextureImporter ti,float ppu)
    {
        ti.textureType=TextureImporterType.Sprite;ti.spritePixelsPerUnit=ppu;
        ti.alphaIsTransparency=true;ti.mipmapEnabled=false;ti.maxTextureSize=2048;
        ti.textureCompression=TextureImporterCompression.Uncompressed;
        ti.wrapMode=TextureWrapMode.Clamp;ti.filterMode=FilterMode.Bilinear;
        ti.npotScale=TextureImporterNPOTScale.None;
        var settings=new TextureImporterSettings();ti.ReadTextureSettings(settings);
        settings.spriteMeshType=SpriteMeshType.FullRect;ti.SetTextureSettings(settings);
    }
}
