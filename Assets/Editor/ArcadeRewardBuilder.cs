using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using Object=UnityEngine.Object;

/// <summary>Authors the reward layout once; subsequent visual edits belong in its prefab.</summary>
public static class ArcadeRewardBuilder
{
    const string Folder="Assets/Prefabs/UI/";
    static Font font;
    static Sprite rounded;
    static Color Ink=new Color(.063f,.122f,.239f), Panel=new Color(.129f,.231f,.408f), Gold=new Color(1,.79f,.33f), Paper=new Color(1,.95f,.84f), Teal=new Color(.33f,.84f,.76f);
    static RectTransform Rect(string name,Transform parent,Vector2 size,Vector2 pos)
    {
        var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=Vector2.one*.5f;r.sizeDelta=size;r.anchoredPosition=pos;return r;
    }
    static void Stretch(RectTransform r) {r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
    static Image Image(string name,Transform parent,Vector2 size,Vector2 pos,Color color,bool shaped=true)
    {
        var r=Rect(name,parent,size,pos);var im=r.gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=false;
        if(shaped){im.sprite=rounded;im.type=UnityEngine.UI.Image.Type.Sliced;}return im;
    }
    static Text Text(string name,Transform parent,string value,Vector2 size,Vector2 pos,int points,Color color)
    {
        var t=Rect(name,parent,size,pos).gameObject.AddComponent<Text>();t.font=font;t.fontStyle=FontStyle.Bold;t.text=value;t.fontSize=points;t.color=color;
        t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;t.resizeTextForBestFit=true;t.resizeTextMinSize=12;t.resizeTextMaxSize=points;t.verticalOverflow=VerticalWrapMode.Overflow;return t;
    }
    static Button Button(string name,Transform parent,string label,Vector2 size,Vector2 pos,Color color)
    {
        var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"ActionButton.prefab"),parent);go.name=name;
        var r=(RectTransform)go.transform;r.sizeDelta=size;r.anchoredPosition=pos;go.GetComponent<Image>().color=color;
        var t=go.GetComponentInChildren<Text>();t.text=label;t.fontSize=20;t.resizeTextMaxSize=20;return go.GetComponent<Button>();
    }
    static void Set(Object obj,string field,Object value) {var so=new SerializedObject(obj);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    static void Array(Object obj,string field,Object[] values) {var so=new SerializedObject(obj);var a=so.FindProperty(field);a.arraySize=values.Length;for(int i=0;i<values.Length;i++)a.GetArrayElementAtIndex(i).objectReferenceValue=values[i];so.ApplyModifiedPropertiesWithoutUndo();}
    static GameObject Key()
    {
        var existing=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"RewardKey.prefab");if(existing!=null)return existing;
        var r=Rect("RewardKey",null,new Vector2(44,54),Vector2.zero);
        Text("Ring",r,"○",new Vector2(38,38),new Vector2(0,12),44,Gold);
        Image("Stem",r,new Vector2(7,25),new Vector2(0,-9),Gold);
        Image("Tooth",r,new Vector2(14,6),new Vector2(5,-16),Gold);
        var prefab=PrefabUtility.SaveAsPrefabAsset(r.gameObject,Folder+"RewardKey.prefab");Object.DestroyImmediate(r.gameObject);return prefab;
    }
    public static void Build()
    {
        if(Application.isPlaying)throw new System.Exception("Stop Play Mode before authoring");
        if(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"RewardWindow.prefab")!=null)throw new System.Exception("RewardWindow already authored; edit its prefab");
        font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");rounded=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Rounded.png");var key=Key();
        var overlay=Image("RewardWindow",null,Vector2.zero,Vector2.zero,new Color(.025f,.04f,.1f,.94f),false);Stretch((RectTransform)overlay.transform);overlay.raycastTarget=true;
        var canvas=overlay.gameObject.AddComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=200;overlay.gameObject.AddComponent<GraphicRaycaster>();
        var panel=Image("Panel",overlay.transform,new Vector2(840,550),Vector2.zero,Panel);panel.gameObject.AddComponent<UIFit>().margin=22;panel.gameObject.AddComponent<CanvasGroup>();
        var shadow=panel.gameObject.AddComponent<Shadow>();shadow.effectDistance=new Vector2(0,-9);shadow.effectColor=Ink;
        var banner=Image("Banner",panel.transform,new Vector2(754,67),new Vector2(0,214),Gold);
        Text("Title",banner.transform,"ОТЛИЧНОЕ ВОСХОЖДЕНИЕ!",new Vector2(706,57),Vector2.zero,32,Ink);
        Text("Subtitle",panel.transform,"ТВОИ НАГРАДЫ",new Vector2(320,30),new Vector2(-195,151),17,Teal);
        var stars=new Text[3];for(int i=0;i<3;i++)stars[i]=Text("Star"+i,panel.transform,"★",new Vector2(72,80),new Vector2(-195+(i-1)*82,93),64,Gold);
        var coin=Image("CoinsCard",panel.transform,new Vector2(338,86),new Vector2(-195,0),Ink);
        Text("Coin",coin.transform,"●",new Vector2(55,60),new Vector2(-109,0),43,Gold);
        var coins=Text("Coins",coin.transform,"+0",new Vector2(195,54),new Vector2(21,10),42,Gold);
        Text("Caption",coin.transform,"МОНЕТ ЗА УРОВЕНЬ",new Vector2(225,24),new Vector2(18,-24),13,Paper);
        var time=Text("Time",panel.transform,"00:00",new Vector2(320,30),new Vector2(-195,-67),23,Paper);
        var source=Rect("KeySource",panel.transform,new Vector2(44,54),new Vector2(-280,-114));
        PrefabUtility.InstantiatePrefab(key,source);
        var keys=Text("Keys",panel.transform,"КЛЮЧИ  0 / 3",new Vector2(256,36),new Vector2(-157,-114),21,Teal);
        var dbl=Button("DoubleCoins",panel.transform,"×2 МОНЕТЫ • РЕКЛАМА",new Vector2(338,51),new Vector2(-195,-175),Teal);
        var status=Text("AdStatus",panel.transform,"",new Vector2(350,33),new Vector2(-195,-222),13,Paper);
        var right=Image("Collection",panel.transform,new Vector2(360,352),new Vector2(197,-12),Ink);
        Text("Title",right.transform,"КОЛЛЕКЦИЯ МИРА",new Vector2(335,30),new Vector2(0,150),20,Gold);
        var message=Text("Message",right.transform,"НОВЫЕ КЛЮЧИ",new Vector2(338,29),new Vector2(0,120),13,Teal);
        var pic=Image("Picture",right.transform,new Vector2(268,222),new Vector2(0,-8),Color.white,false);
        var gridRT=Rect("Grid",pic.transform,new Vector2(268,222),Vector2.zero);var grid=gridRT.gameObject.AddComponent<GridLayoutGroup>();grid.spacing=Vector2.zero;
        var bar=Image("ProgressTrack",right.transform,new Vector2(294,12),new Vector2(0,-137),Panel);
        bar.pixelsPerUnitMultiplier=4;
        var fill=Image("Fill",bar.transform,new Vector2(294,12),Vector2.zero,Teal);
        fill.type=UnityEngine.UI.Image.Type.Sliced;fill.pixelsPerUnitMultiplier=4;
        fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;
        fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
        var progress=Text("Progress",right.transform,"0 / 36",new Vector2(300,24),new Vector2(0,-160),15,Paper);
        var next=Button("Next",panel.transform,"ДАЛЬШЕ  ›",new Vector2(210,48),new Vector2(253,-230),Gold);
        var home=Button("Home",panel.transform,"В МЕНЮ",new Vector2(122,48),new Vector2(76,-230),new Color(.65f,.75f,.87f));
        var flights=Rect("Flights",panel.transform,new Vector2(840,550),Vector2.zero);
        var view=right.gameObject.AddComponent<CollectionRewardView>();view.picture=pic;view.progressFill=fill;view.grid=grid;view.progress=progress;view.message=message;
        view.rewardTitle=banner.transform.Find("Title").GetComponent<Text>();
        view.rewardSubtitle=panel.transform.Find("Subtitle").GetComponent<Text>();
        view.tileTemplate=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"CollectionTile.prefab").GetComponent<Image>();view.flyingKeyTemplate=key.GetComponent<RectTransform>();view.keySource=source;view.flightLayer=flights;
        var reward=PrefabUtility.SaveAsPrefabAsset(overlay.gameObject,Folder+"RewardWindow.prefab");Object.DestroyImmediate(overlay.gameObject);
        var game=PrefabUtility.LoadPrefabContents(Folder+"GameUI.prefab");
        try
        {
            var safe=game.transform.Find("SafeArea");var old=safe.Find("WinScreen");if(old!=null)Object.DestroyImmediate(old.gameObject);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(reward,safe);Stretch((RectTransform)instance.transform);
            var p=instance.transform.Find("Panel");var controller=game.GetComponent<WinScreenController>();
            Set(controller,"panelRT",p);Set(controller,"overlayRoot",instance);
            Array(controller,"starTexts",new Object[]{p.Find("Star0").GetComponent<Text>(),p.Find("Star1").GetComponent<Text>(),p.Find("Star2").GetComponent<Text>()});
            Set(controller,"coinsText",p.Find("CoinsCard/Coins").GetComponent<Text>());Set(controller,"timeText",p.Find("Time").GetComponent<Text>());Set(controller,"_artifactText",p.Find("Keys").GetComponent<Text>());
            Set(controller,"nextLevelBtn",p.Find("Next").GetComponent<Button>());Set(controller,"menuBtn",p.Find("Home").GetComponent<Button>());
            Set(controller,"doubleCoinsBtn",p.Find("DoubleCoins").GetComponent<Button>());Set(controller,"doubleCoinsLabel",p.Find("DoubleCoins").GetComponentInChildren<Text>());
            Set(controller,"adStatus",p.Find("AdStatus").GetComponent<Text>());Set(controller,"collection",p.Find("Collection").GetComponent<CollectionRewardView>());
            Array(controller,"hideOnWin",new Object[]{safe.Find("HUD").gameObject,safe.Find("LiveStars").gameObject,safe.Find("Tasks").gameObject,safe.Find("DebugControls").gameObject});
            PrefabUtility.SaveAsPrefabAsset(game,Folder+"GameUI.prefab");
        }
        finally {PrefabUtility.UnloadPrefabContents(game);}
        AssetDatabase.SaveAssets();
    }
}
