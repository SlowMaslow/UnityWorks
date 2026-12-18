using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

public static class DesertWorldSetup
{
    [MenuItem("Tools/ClimbUp/Install Desert Test World")]
    public static void Install()
    {
        if(Application.isPlaying)throw new System.InvalidOperationException("Stop Play Mode first");
        const string catalogPath="Assets/Resources/WorldCatalog.asset";
        var catalog=AssetDatabase.LoadAssetAtPath<WorldCatalog>(catalogPath);
        if(catalog==null)
        {
            catalog=ScriptableObject.CreateInstance<WorldCatalog>();
            catalog.worlds=new[]{new WorldCatalog.World {title="ЛЕСНЫЕ ВЕРШИНЫ",firstLevel=1,levelCount=12},new WorldCatalog.World {title="ПУСТЫННЫЕ РУИНЫ",firstLevel=13,levelCount=1,fullVersionOnly=true,previewArt=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Loading/DesertArtwork.png")}};
            AssetDatabase.CreateAsset(catalog,catalogPath);
        }
        const string levelPath="Assets/Resources/Levels/Level_13.prefab";
        if(AssetDatabase.LoadAssetAtPath<GameObject>(levelPath)==null)
        {
            var level=PrefabUtility.LoadPrefabContents("Assets/Resources/Levels/Level_02.prefab");
            try
            {
                level.name="Level_13";
                var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Tileset/DesertRuins/DesertRuins.png").OfType<Sprite>().ToDictionary(s=>s.name);
                sprites["WallBottom"]=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Tileset/DesertRuins/WallBottom.png");
                string[] mapping={"GroundLeft","GroundMiddle","GroundMiddle","GroundCracked","GroundRight","WallFill","PlatformLeft","PlatformMiddle","PlatformMiddle","PlatformMosaic","PlatformRight","WallBottom"};
                foreach(var sr in level.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if(sr.sprite==null)continue;
                    string path=AssetDatabase.GetAssetPath(sr.sprite);
                    if(!path.StartsWith("Assets/Sprites/Tileset/Tile_"))continue;
                    int index;
                    if(int.TryParse(System.IO.Path.GetFileNameWithoutExtension(path).Substring(5),out index) && index>=1 && index<=12)
                    {
                        sr.sprite=sprites[mapping[index-1]];
                        if(sr.sprite.name.StartsWith("Ground"))
                        {
                            sr.drawMode=SpriteDrawMode.Sliced;var scale=sr.transform.lossyScale;
                            sr.size=new Vector2(1,Mathf.Abs(scale.x)/Mathf.Max(.0001f,Mathf.Abs(scale.y)));
                        }
                    }
                }
                var old=level.transform.Find("BackGroundWall");
                if(old!=null)foreach(var r in old.GetComponents<Renderer>())r.enabled=false;
                var cfg=level.GetComponent<LevelConfig>();if(cfg==null)cfg=level.AddComponent<LevelConfig>();cfg.excludeFromCollection=true;
                var bgAsset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sprites/Parallax/DesertRuins/DesertRuinsParallax.prefab");
                var bg=(GameObject)PrefabUtility.InstantiatePrefab(bgAsset,level.transform);
                bg.transform.localScale=Vector3.one*3;bg.transform.localPosition=new Vector3(3,5,8);
                level.AddComponent<LevelEnvironment>().backdrop=bg.transform;
                PrefabUtility.SaveAsPrefabAsset(level,levelPath);
            }
            finally {PrefabUtility.UnloadPrefabContents(level);}
        }
        InstallMenu();ArtifactCatalog.Invalidate();AssetDatabase.SaveAssets();
    }
    static void Set(Object owner,string field,Object value)
    {var so=new SerializedObject(owner);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    static void InstallMenu()
    {
        const string path="Assets/Prefabs/UI/MenuUI.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var controller=root.GetComponent<LevelSelectController>();var so=new SerializedObject(controller);
            var overlay=(GameObject)so.FindProperty("levelSelectPanel").objectReferenceValue;
            var panel=overlay.transform.Find("Panel");
            var title=panel.Find("Subtitle").GetComponent<Text>();title.text="ЛЕСНЫЕ ВЕРШИНЫ";
            title.rectTransform.anchoredPosition=new Vector2(0,204);title.rectTransform.sizeDelta=new Vector2(660,36);
            Set(controller,"worldTitle",title);
            var page=panel.Find("WorldPage");
            if(page==null){var copy=Object.Instantiate(title.gameObject,panel);copy.name="WorldPage";page=copy.transform;}
            var pageText=page.GetComponent<Text>();pageText.text="МИР 1 / 2";pageText.fontSize=14;pageText.rectTransform.anchoredPosition=new Vector2(0,-274);Set(controller,"worldPage",pageText);
            for(int i=0;i<2;i++)
            {
                string name=i==0?"PreviousWorld":"NextWorld";var existing=panel.Find(name);
                var go=existing!=null?existing.gameObject:(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/ActionButton.prefab"),panel);
                go.name=name;var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(46,38);rect.anchoredPosition=new Vector2(i==0?-379:379,204);
                var text=go.GetComponentInChildren<Text>();text.text=i==0?"‹":"›";text.fontSize=30;
                go.GetComponent<Image>().color=new Color(.33f,.84f,.76f);
                Set(controller,i==0?"previousWorld":"nextWorld",go.GetComponent<Button>());
            }
            var container=(Transform)so.FindProperty("cardContainer").objectReferenceValue;
            var grid=container.GetComponent<GridLayoutGroup>();grid.cellSize=new Vector2(188,120);grid.constraintCount=4;
            var scroll=container.GetComponentInParent<ScrollRect>(true);scroll.vertical=false;scroll.horizontal=false;
            var rectScroll=(RectTransform)scroll.transform;rectScroll.sizeDelta=new Vector2(824,420);rectScroll.anchoredPosition=new Vector2(0,-32);
            var swipe=scroll.GetComponent<WorldSwipe>();if(swipe==null)swipe=scroll.gameObject.AddComponent<WorldSwipe>();swipe.controller=controller;
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
}
