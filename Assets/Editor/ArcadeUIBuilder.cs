using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

/// <summary>One-time authoring tool. Generated prefabs are the source of truth after migration.
/// Never runs at startup; rebuilding is explicit and must not overwrite designer edits.</summary>
public static class ArcadeUIBuilder
{
    const string Root="Assets/Prefabs/UI";
    static readonly Color Ink=Hex("101F3D"), Panel=Hex("213B68"), Paper=Hex("FFF3D5"), Gold=Hex("FFCA55"), Teal=Hex("54D6C2"), Coral=Hex("FF7B77");
    static Font font, display;
    static Sprite rounded;
    static GameObject buttonAsset;
    static GameObject tutorialAsset,highlightAsset,highlightCanvasAsset;
    static Color Hex(string value) {ColorUtility.TryParseHtmlString("#"+value,out var c);return c;}
    static RectTransform Rect(string name,Transform parent,Vector2 size,Vector2 position)
    {
        var rt=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);
        rt.sizeDelta=size;rt.anchoredPosition=position;return rt;
    }
    static void Stretch(RectTransform rt,int pad=0)
    {
        rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
        rt.offsetMin=new Vector2(pad,pad);rt.offsetMax=new Vector2(-pad,-pad);
    }
    static Image Image(string name,Transform parent,Vector2 size,Vector2 position,Color color,bool shape=true)
    {
        var rt=Rect(name,parent,size,position);var image=rt.gameObject.AddComponent<Image>();
        image.color=color;image.raycastTarget=false;
        if(shape){image.sprite=rounded;image.type=UnityEngine.UI.Image.Type.Sliced;}
        return image;
    }
    static Text Label(string name,Transform parent,string content,Vector2 size,Vector2 position,int points,Color color, bool title=false)
    {
        var rt=Rect(name,parent,size,position);var text=rt.gameObject.AddComponent<Text>();
        text.font=title ? display : font;text.text=content;text.fontSize=points;
        text.fontStyle=title ? FontStyle.Normal : FontStyle.Bold;text.color=color;
        text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
        text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;
        return text;
    }
    static Button Button(string name,Transform parent,string text,Vector2 size,Vector2 position,Color color,int points=23)
    {
        GameObject go;
        if(buttonAsset!=null)
        {
            go=(GameObject)PrefabUtility.InstantiatePrefab(buttonAsset,parent);go.name=name;
            var rt=(RectTransform)go.transform;rt.sizeDelta=size;rt.anchoredPosition=position;
        }
        else
        {
            var face=Image(name,parent,size,position,color);go=face.gameObject;
            face.raycastTarget=true;
            var shadow=go.AddComponent<Shadow>();shadow.effectColor=Ink;shadow.effectDistance=new Vector2(0,-5);
            go.AddComponent<Button>().targetGraphic=face;
            go.AddComponent<ButtonSound>();
            var label=Label("Label",go.transform,text,size,Vector2.zero,points,Ink);
            Stretch((RectTransform)label.transform,6);
        }
        go.GetComponent<Image>().color=color;
        var button=go.GetComponent<Button>();var colors=button.colors;
        colors.normalColor=Color.white;colors.highlightedColor=new Color(1,1,.9f);
        colors.pressedColor=new Color(.78f,.85f,.93f);colors.disabledColor=new Color(.48f,.55f,.65f);colors.fadeDuration=.1f;button.colors=colors;
        var t=go.GetComponentInChildren<Text>();t.text=text;t.fontSize=points;
        t.resizeTextForBestFit=true;t.resizeTextMinSize=12;t.resizeTextMaxSize=points;
        return button;
    }
    static Image Card(string name,Transform parent,Vector2 size,Vector2 pos)
    {
        var card=Image(name,parent,size,pos,Panel);card.raycastTarget=true;
        var shadow=card.gameObject.AddComponent<Shadow>();shadow.effectDistance=new Vector2(0,-8);shadow.effectColor=Ink;
        return card;
    }
    static GameObject Save(GameObject go,string name)
    {
        var prefab=PrefabUtility.SaveAsPrefabAsset(go,Root+"/"+name+".prefab");Object.DestroyImmediate(go);return prefab;
    }
    static T Instance<T>(GameObject asset,Transform parent) where T:Component => ((GameObject)PrefabUtility.InstantiatePrefab(asset,parent)).GetComponent<T>();
    static void Set(Object target,string field,Object value)
    {
        var so=new SerializedObject(target);var p=so.FindProperty(field);
        if(p==null) throw new Exception(target.GetType().Name+" missing field "+field);
        p.objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();
    }
    static void SetArray(Object target,string field,Object[] values)
    {
        var so=new SerializedObject(target);var p=so.FindProperty(field);p.arraySize=values.Length;
        for(int i=0;i<values.Length;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    static GameObject Overlay(string name,Transform parent,out RectTransform panel,Vector2 size)
    {
        var dim=Image(name,parent,Vector2.zero,Vector2.zero,new Color(.025f,.05f,.12f,.91f),false);
        Stretch((RectTransform)dim.transform);dim.raycastTarget=true;
        panel=(RectTransform)Card("Panel",dim.transform,size,Vector2.zero).transform;
        panel.gameObject.AddComponent<UIFit>().modal=true;
        return dim.gameObject;
    }
    static Button Header(Transform panel,string title,float width)
    {
        Label("Title",panel,title,new Vector2(width-160,54),new Vector2(0,((RectTransform)panel).sizeDelta.y/2-48),30,Paper);
        return Button("Close",panel,"×",new Vector2(48,44),new Vector2(width/2-42,((RectTransform)panel).sizeDelta.y/2-44),Coral,30);
    }
    static Text[] Stars(Transform parent,Vector2 pos,int point=34)
    {
        var root=Rect("Stars",parent,new Vector2(150,50),pos);var list=new Text[3];
        for(int i=0;i<3;i++)list[i]=Label("Star"+i,root,"★",new Vector2(46,50),new Vector2((i-1)*48,0),point,Gold);
        foreach(var star in list)star.verticalOverflow=VerticalWrapMode.Overflow;
        return list;
    }
    static ScrollRect Scroll(Transform parent,Vector2 size,Vector2 pos,int cols,Vector2 cell)
    {
        var viewport=Image("Scroll",parent,size,pos,new Color(0,0,0,.04f));
        viewport.raycastTarget=true;viewport.gameObject.AddComponent<RectMask2D>();
        var scroll=viewport.gameObject.AddComponent<ScrollRect>();
        var content=Rect("Content",viewport.transform,Vector2.zero,Vector2.zero);
        content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);
        var grid=content.gameObject.AddComponent<GridLayoutGroup>();grid.cellSize=cell;grid.spacing=new Vector2(16,16);
        grid.padding=new RectOffset(8,8,10,10);grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=cols;grid.childAlignment=TextAnchor.UpperCenter;
        var fitter=content.gameObject.AddComponent<ContentSizeFitter>();fitter.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport=(RectTransform)viewport.transform;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;
        scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=35;return scroll;
    }
    static Transform Rows(Transform parent,Vector2 size,Vector2 pos)
    {
        var rt=Rect("Rows",parent,size,pos);var layout=rt.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing=8;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;
        return rt;
    }
    static GameObject TextTemplate()
    {
        var t=Label("TaskRow",null,"•  Пройти уровень",new Vector2(440,42),Vector2.zero,21,Paper);
        var layout=t.gameObject.AddComponent<LayoutElement>();layout.preferredHeight=42;
        t.alignment=TextAnchor.MiddleLeft;return Save(t.gameObject,"TaskRow");
    }
    static GameObject LevelCard()
    {
        var button=Button("LevelCard",null,"",new Vector2(188,130),Vector2.zero,Hex("365C90"));
        Object.DestroyImmediate(button.GetComponentInChildren<Text>().gameObject);
        var view=button.gameObject.AddComponent<LevelCardView>();view.button=button;
        view.number=Label("Number",button.transform,"01",new Vector2(130,66),new Vector2(0,22),46,Paper,true);
        view.state=Label("State",button.transform,"ВПЕРЁД!",new Vector2(130,22),new Vector2(0,-17),12,Teal);
        view.stars=Stars(button.transform,new Vector2(0,-42),23);
        for(int i=0;i<view.stars.Length;i++)
        {
            view.stars[i].rectTransform.sizeDelta=new Vector2(30,30);
            view.stars[i].rectTransform.anchoredPosition=new Vector2((i-1)*36,0);
        }
        return Save(button.gameObject,"LevelCard");
    }
    static GameObject SkinCard()
    {
        var bg=Card("WardrobeCard",null,new Vector2(236,330),Vector2.zero);
        bg.color=Hex("36527E");var v=bg.gameObject.AddComponent<SkinCardView>();
        v.preview=Image("Preview",bg.transform,new Vector2(216,212),new Vector2(0,47),Color.white,false);
        v.preview.preserveAspect=true;
        v.nameLabel=Label("Name",bg.transform,"Базовый",new Vector2(220,32),new Vector2(0,-77),20,Paper);
        v.actionButton=Button("Action",bg.transform,"ВЫБРАТЬ",new Vector2(206,48),new Vector2(0,-128),Gold,18);
        v.actionLabel=v.actionButton.GetComponentInChildren<Text>();
        var mark=Image("Selected",bg.transform,new Vector2(110,24),new Vector2(-52,141),Teal);
        Label("Label",mark.transform,"ВЫБРАНО",new Vector2(106,24),Vector2.zero,12,Ink);
        v.selectedFrame=mark.gameObject;return Save(bg.gameObject,"WardrobeCard");
    }
    static GameObject Detail(GameObject rowPrefab)
    {
        var go=Overlay("LevelDetail",null,out var panel,new Vector2(550,440));var v=go.AddComponent<LevelDetailView>();
        v.closeButton=Header(panel,"УРОВЕНЬ 01",550);v.title=panel.Find("Title").GetComponent<Text>();
        v.stars=Stars(panel,new Vector2(0,99));v.taskContainer=Rows(panel,new Vector2(452,150),new Vector2(0,-22));
        v.taskTemplate=rowPrefab.GetComponent<Text>();v.playButton=Button("Play",panel,"ИГРАТЬ",new Vector2(330,64),new Vector2(0,-158),Gold);
        return Save(go,"LevelDetail");
    }
    static GameObject Collection()
    {
        var go=Overlay("Collection",null,out var panel,new Vector2(650,620));var v=go.AddComponent<CollectionView>();
        v.closeButton=Header(panel,"СЕКРЕТНЫЙ МИР",650);
        v.picture=Image("Mosaic",panel,new Vector2(430,430),new Vector2(0,-2),Color.white,false);
        var grid=Rect("Locks",v.picture.transform,Vector2.zero,Vector2.zero);Stretch(grid);
        v.grid=grid.gameObject.AddComponent<GridLayoutGroup>();
        var tile=Image("CollectionTile",null,new Vector2(72,72),Vector2.zero,Ink,false);tile.raycastTarget=false;
        var plate=Image("Plate",tile.transform,new Vector2(64,64),Vector2.zero,Hex("38537C"));Stretch((RectTransform)plate.transform,3);
        Label("Lock",plate.transform,"?",new Vector2(40,50),Vector2.zero,28,Hex("8CA9CF"),true);
        v.lockedTile=Save(tile.gameObject,"CollectionTile").GetComponent<Image>();
        v.progress=Label("Progress",panel,"Ключей 0 из 36",new Vector2(600,52),new Vector2(0,-261),20,Teal);
        return Save(go,"Collection");
    }
    static GameObject Continue()
    {
        var go=Overlay("Continue",null,out var panel,new Vector2(510,346));var v=go.AddComponent<ContinueView>();
        go.GetComponent<Image>().color=new Color(.025f,.05f,.12f,.64f);
        v.badge=Label("Badge",panel,"СОРВАЛСЯ!",new Vector2(392,50),new Vector2(0,112),26,Paper);
        v.stats=Label("Stats",panel,"00:00   •   КЛЮЧИ 0/3",new Vector2(440,40),new Vector2(0,51),24,Teal);
        v.message=Label("Message",panel,"Время, монеты и ключи сохранятся.",new Vector2(460,36),new Vector2(0,14),19,Paper);
        v.continueButton=Button("ContinueAd",panel,"С ЧЕКПОИНТА",new Vector2(436,62),new Vector2(0,-46),Gold,20);
        v.retryButton=Button("Retry",panel,"ЗАНОВО",new Vector2(210,48),new Vector2(-113,-116),Hex("A7BEDF"),18);
        v.menuButton=Button("Menu",panel,"В МЕНЮ",new Vector2(210,48),new Vector2(113,-116),Hex("A7BEDF"),18);
        ConfigureLoss(v);
        return Save(go,"Continue");
    }
    public static void ConfigureLoss(ContinueView v)
    {
        rounded=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Rounded.png");
        font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/ClimbUI.ttf");
        var p=(RectTransform)v.badge.transform.parent;
        p.sizeDelta=new Vector2(510,422);
        v.badge.rectTransform.anchoredPosition=new Vector2(0,154);
        if(p.Find("TitlePlate") is RectTransform plate) plate.anchoredPosition=v.badge.rectTransform.anchoredPosition;
        v.stats.rectTransform.anchoredPosition=new Vector2(0,104);
        v.stats.fontSize=v.stats.resizeTextMaxSize=18;
        v.stats.SetLocalized("LEVEL 01   •   00:00","УРОВЕНЬ 01   •   00:00");
        v.message.rectTransform.anchoredPosition=new Vector2(0,64);
        v.message.SetLocalized("LOST THIS RUN","ПОТЕРЯНО ЗА ПОПЫТКУ");
        v.message.fontSize=v.message.resizeTextMaxSize=19;
        v.message.resizeTextForBestFit=true;
        v.message.resizeTextMinSize=14;
        ((RectTransform)v.continueButton.transform).anchoredPosition=new Vector2(0,-80);
        ((RectTransform)v.retryButton.transform).anchoredPosition=new Vector2(-113,-151);
        ((RectTransform)v.menuButton.transform).anchoredPosition=new Vector2(113,-151);
        if(!v.coins) v.coins=ResourceChip(p,"Coin",-101,Gold,out v.coinCount);
        if(!v.keys) v.keys=ResourceChip(p,"Key",101,Teal,out v.keyCount);
    }

    static RectTransform ResourceChip(Transform parent,string name,float x,Color tint,out Text count)
    {
        var chip=Image(name,parent,new Vector2(184,70),new Vector2(x,3),Ink).rectTransform;
        var icon=Image("Icon",chip,new Vector2(70,70),new Vector2(-46,2),Color.white,false);
        icon.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Rewards/"+name+".png");
        icon.preserveAspect=true;
        count=Label("Count",chip,"1",new Vector2(89,58),new Vector2(35,0),34,tint);
        count.resizeTextForBestFit=true;
        count.resizeTextMinSize=16;
        count.resizeTextMaxSize=34;
        return chip;
    }
    static void Tutorial()
    {
        var panel=Card("TutorialHint",null,new Vector2(340,116),new Vector2(-20,22));
        var rect=(RectTransform)panel.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,0);
        panel.raycastTarget=false;panel.gameObject.AddComponent<CanvasGroup>().blocksRaycasts=false;
        panel.gameObject.AddComponent<UIFit>();
        var view=panel.gameObject.AddComponent<TutorialView>();
        view.hint=Label("Hint",rect,"Зацепись за платформу",new Vector2(306,48),new Vector2(0,23),18,Gold);
        view.subtitle=Label("Subtitle",rect,"",new Vector2(306,30),new Vector2(0,-16),14,Paper);
        view.steps=Label("Steps",rect,"● ○ ○",new Vector2(306,18),new Vector2(0,-44),11,Teal);
        foreach(var text in new[]{view.hint,view.subtitle,view.steps}) {text.resizeTextForBestFit=true;text.resizeTextMinSize=11;text.resizeTextMaxSize=text.fontSize;}
        tutorialAsset=Save(panel.gameObject,"TutorialHint");
        var highlight=Rect("TutorialHighlight",null,new Vector2(110,110),Vector2.zero);
        var ring=Label("Ring",highlight,"○",new Vector2(110,110),Vector2.zero,94,Gold);ring.fontStyle=FontStyle.Bold;ring.verticalOverflow=VerticalWrapMode.Overflow;
        highlightAsset=Save(highlight.gameObject,"TutorialHighlight");
        var layer=new GameObject("TutorialRingCanvas",typeof(RectTransform),typeof(Canvas));
        var canvas=layer.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=50;
        highlightCanvasAsset=Save(layer,"TutorialOverlay");
    }
    static void ConfigureLandscape(RectTransform root)
    {
        Stretch(root);
        var motion=root.gameObject.AddComponent<MenuLandscape>();
        var hills=Image("Mountains",root,Vector2.zero,Vector2.zero,new Color32(210,222,245,255),false);
        hills.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Loading/ForestBackground.png");
        motion.mountains=hills.rectTransform;
        var fit=hills.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio=hills.sprite.rect.width/hills.sprite.rect.height;

        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/UI/MenuClouds.png");
        motion.clouds=new RectTransform[4];
        float[] heights={.81f,.94f,.85f,.97f};
        for(int i=0;i<4;i++)
        {
            var r=Rect("Cloud"+i,root,Vector2.zero,Vector2.zero);
            float w=i%2==0?.33f:.42f;
            r.anchorMin=new Vector2(.5f-w/2,heights[i]-.07f);
            r.anchorMax=new Vector2(.5f+w/2,heights[i]+.07f);
            var cloud=r.gameObject.AddComponent<RawImage>();
            cloud.texture=texture;
            cloud.uvRect=new UnityEngine.Rect(i>=2?1:0,i==0||i==3?.5f:0,i>=2?-1:1,.5f);
            cloud.color=new Color(1,1,1,i%2==0?.51f:.72f);
            cloud.raycastTarget=false;
            motion.clouds[i]=r;
        }
        var fir=Image("Fir",root,Vector2.zero,Vector2.zero,Color.white,false);
        fir.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/MenuFir.png");
        motion.branches=fir.rectTransform;
        Stretch(motion.branches);
        var dust=Rect("SunlitDust",root,Vector2.zero,Vector2.zero);
        Stretch(dust);
        var atmosphere=dust.gameObject.AddComponent<LoadingAtmosphere>();
        atmosphere.particleCount=24;
        atmosphere.particleTint=new Color(1,.89f,.52f,.62f);
        atmosphere.sunPosition=new Vector2(.04f,.85f);
        atmosphere.sunRadius=.45f;
        atmosphere.sunlight=new Color(1,.81f,.44f,.24f);
        atmosphere.riseSpeed=.018f;
        atmosphere.raycastTarget=false;
    }
    static GameObject CanvasRoot(string name,bool menu,out RectTransform safe)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(CanvasGroup));
        var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(960,720);scaler.matchWidthOrHeight=.5f;
        if(menu) ConfigureLandscape(Rect("Backdrop",go.transform,Vector2.zero,Vector2.zero));
        safe=Rect("SafeArea",go.transform,Vector2.zero,Vector2.zero);Stretch(safe);safe.gameObject.AddComponent<SafeArea>();
        go.AddComponent<SceneController>();return go;
    }
    static Image Fade(Transform parent)
    {
        var layer=Rect("FadeCanvas",parent,Vector2.zero,Vector2.zero);Stretch(layer);
        var canvas=layer.gameObject.AddComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=9999;
        var image=Image("Fade",layer,Vector2.zero,Vector2.zero,Color.black,false);Stretch((RectTransform)image.transform);
        image.raycastTarget=false;image.gameObject.SetActive(false);return image;
    }
    static GameObject Menu(GameObject levelCard,GameObject skinCard,GameObject detail,GameObject collection)
    {
        var go=CanvasRoot("MenuUI",true,out var safe);
        var ui=go.AddComponent<UIController>();
        var wallet=Image("Wallet",safe,new Vector2(156,48),new Vector2(-28,-30),Ink);
        var wr=(RectTransform)wallet.transform;wr.anchorMin=wr.anchorMax=wr.pivot=Vector2.one;
        Label("CoinIcon",wallet.transform,"●",new Vector2(40,40),new Vector2(-48,0),29,Gold);
        var coins=Label("Coins",wallet.transform,"0",new Vector2(90,40),new Vector2(20,0),23,Paper);Set(ui,"CoinsUI",coins);
        var main=Rect("MainMenu",safe,new Vector2(880,660),Vector2.zero);main.gameObject.AddComponent<UIFit>();
        var title=Label("Logo",safe,"CLIMB UP",new Vector2(680,130),new Vector2(0,112),100,Paper,true);
        title.transform.localEulerAngles=new Vector3(0,0,3);
        var shadow=title.gameObject.AddComponent<Shadow>();shadow.effectColor=Ink;shadow.effectDistance=new Vector2(0,-7);
        var outline=title.gameObject.AddComponent<Outline>();outline.effectColor=Ink;outline.effectDistance=new Vector2(3,-3);
        var menu=go.AddComponent<MenuView>();
        menu.play=Button("Play",safe,"ИГРАТЬ  ›",new Vector2(402,82),new Vector2(0,-27),Gold,32);
        menu.wardrobe=Button("Wardrobe",safe,"ГАРДЕРОБ",new Vector2(193,64),new Vector2(-105,-119),Teal,20);
        menu.collection=Button("Collection",safe,"КОЛЛЕКЦИЯ",new Vector2(193,64),new Vector2(105,-119),Coral,20);
        foreach(Transform child in safe.Cast<Transform>().ToArray())
            if(child!=main && child!=wallet.transform) child.SetParent(main,false);
        var detailView=Instance<LevelDetailView>(detail,safe);Stretch((RectTransform)detailView.transform);
        var levelOverlay=Overlay("LevelSelect",safe,out var levelPanel,new Vector2(870,610));
        var closeLevels=Header(levelPanel,"ВЫБЕРИ УРОВЕНЬ",870);
        Label("Subtitle",levelPanel,"Каждая звезда — новый вызов",new Vector2(680,32),new Vector2(0,212),18,Teal);
        var levelScroll=Scroll(levelPanel,new Vector2(824,458),new Vector2(0,-47),4,new Vector2(188,130));
        var levels=go.AddComponent<LevelSelectController>();menu.levels=levels;
        Set(levels,"levelSelectPanel",levelOverlay);Set(levels,"cardContainer",levelScroll.content);Set(levels,"cardTemplate",levelCard.GetComponent<LevelCardView>());
        Set(levels,"detailView",detailView);Set(levels,"closeButton",closeLevels);
        var wardrobe=Overlay("Wardrobe",safe,out var wardrobePanel,new Vector2(870,610));
        var closeWardrobe=Header(wardrobePanel,"ГАРДЕРОБ",870);
        Label("CoinIcon",wardrobePanel,"●",new Vector2(38,38),new Vector2(-382,260),29,Gold);
        var wardrobeCoins=Label("Coins",wardrobePanel,"0",new Vector2(100,42),new Vector2(-307,260),22,Gold);
        wardrobeCoins.alignment=TextAnchor.MiddleLeft;
        var tabs=new Button[6];string[] names={"ВОЛОСЫ","ГОЛОВА","ОЧКИ","ТОРС","НОГИ","СТУПНИ"};
        for(int i=0;i<6;i++)tabs[i]=Button("Tab"+i,wardrobePanel,names[i],new Vector2(122,44),new Vector2((i-2.5f)*133,191),Teal,17);
        var skinScroll=Scroll(wardrobePanel,new Vector2(808,374),new Vector2(0,-35),3,new Vector2(236,330));
        var status=Label("Status",wardrobePanel,"Собери свой образ",new Vector2(790,34),new Vector2(0,-262),16,Paper);
        var shop=go.AddComponent<SkinShopController>();menu.skins=shop;
        Set(shop,"panelRoot",wardrobe);Set(shop,"cardContainer",skinScroll.content);Set(shop,"cardTemplate",skinCard.GetComponent<SkinCardView>());
        Set(shop,"coinsLabel",wardrobeCoins);Set(shop,"statusLabel",status);Set(shop,"scroll",skinScroll);SetArray(shop,"tabs",tabs);
        UnityEventTools.AddPersistentListener(closeWardrobe.onClick,shop.Close);
        var collectionView=Instance<CollectionView>(collection,safe);Stretch((RectTransform)collectionView.transform);
        var collect=go.AddComponent<CollectionController>();menu.collectibles=collect;Set(collect,"view",collectionView);
        levelOverlay.SetActive(false);wardrobe.SetActive(false);detailView.gameObject.SetActive(false);collectionView.gameObject.SetActive(false);
        return Save(go,"MenuUI");
    }
    static GameObject Game(GameObject rowPrefab,GameObject continuePrefab)
    {
        var go=CanvasRoot("GameUI",false,out var safe);var nav=go.GetComponent<SceneController>();var ui=go.AddComponent<UIController>();
        var top=Rect("HUD",safe,new Vector2(900,64),new Vector2(0,-47));top.anchorMin=top.anchorMax=new Vector2(.5f,1);
        top.gameObject.AddComponent<UIFit>().margin=12;
        var level=Card("Level",top,new Vector2(174,54),new Vector2(-238,0));
        Set(ui,"LevelUI",Label("Value",level.transform,"УРОВЕНЬ 01",new Vector2(165,48),Vector2.zero,20,Paper));
        var timer=Card("Timer",top,new Vector2(134,54),new Vector2(0,0));
        Set(ui,"TimerUI",Label("Value",timer.transform,"00:00",new Vector2(125,48),Vector2.zero,25,Paper));
        var coins=Card("Coins",top,new Vector2(130,54),new Vector2(155,0));
        Label("Icon",coins.transform,"●",new Vector2(36,40),new Vector2(-41,0),25,Gold);
        Set(ui,"CoinsUI",Label("Value",coins.transform,"0",new Vector2(78,46),new Vector2(18,0),23,Paper));
        UnityEventTools.AddPersistentListener(Button("Home",top,"⌂",new Vector2(54,48),new Vector2(-371,0),Hex("A7BEDF"),30).onClick,nav.LoadMainMenu);
        UnityEventTools.AddPersistentListener(Button("Retry",top,"↻",new Vector2(54,48),new Vector2(300,0),Teal,30).onClick,nav.ReloadCurrentScene);
        AddLiveStarsAndDebug(go);
        var tasks=Rect("Tasks",safe,Vector2.zero,Vector2.zero);Stretch(tasks);tasks.gameObject.AddComponent<RectMask2D>();
        var taskPanel=Card("Panel",tasks,new Vector2(276,208),Vector2.zero);var tr=(RectTransform)taskPanel.transform;
        tr.anchorMin=tr.anchorMax=new Vector2(0,.5f);tr.pivot=new Vector2(0,.5f);taskPanel.raycastTarget=false;
        Label("Title",tr,"ЦЕЛИ УРОВНЯ",new Vector2(256,32),new Vector2(0,77),19,Gold);
        var rows=Rows(tr,new Vector2(248,142),new Vector2(0,-23));
        var toggle=Button("Toggle",tr,"«",new Vector2(34,64),Vector2.zero,Teal,24);var toggleRT=(RectTransform)toggle.transform;
        toggleRT.anchorMin=toggleRT.anchorMax=new Vector2(1,.5f);toggleRT.pivot=new Vector2(0,.5f);
        var sidebar=go.AddComponent<TaskSidebarController>();Set(sidebar,"_panelRT",tr);Set(sidebar,"_tabLabel",toggle.GetComponentInChildren<Text>());
        Set(sidebar,"toggleButton",toggle);Set(sidebar,"rowContainer",rows);Set(sidebar,"rowTemplate",rowPrefab.GetComponent<Text>());
        var countdown=Rect("FinishCountdown",safe,new Vector2(400,220),new Vector2(0,90));var counter=countdown.gameObject.AddComponent<WinCountdownUI>();
        Set(counter,"numberText",Label("Number",countdown,"3",new Vector2(210,140),new Vector2(0,25),110,Gold,true));
        Set(counter,"labelText",Label("Label",countdown,"ДЕРЖИСЬ!",new Vector2(360,60),new Vector2(0,-73),30,Paper));
        var winRoot=Rect("WinScreen",safe,Vector2.zero,Vector2.zero);Stretch(winRoot);
        var dimmer=winRoot.gameObject.AddComponent<Image>();dimmer.color=new Color(.025f,.05f,.12f,.85f);dimmer.raycastTarget=true;
        var winPanel=Card("Panel",winRoot,new Vector2(600,568),Vector2.zero);
        winPanel.gameObject.AddComponent<UIFit>().modal=true;
        Label("Title",winPanel.transform,"УРОВЕНЬ ПРОЙДЕН!",new Vector2(540,64),new Vector2(0,214),34,Paper);
        Label("Subtitle",winPanel.transform,"Ещё одна вершина — твоя",new Vector2(530,34),new Vector2(0,160),18,Teal);
        var winStars=Stars(winPanel.transform,new Vector2(0,92),46);
        var winCoins=Label("Coins",winPanel.transform,"+0",new Vector2(220,56),new Vector2(-130,0),34,Gold);
        var winTime=Label("Time",winPanel.transform,"00:00",new Vector2(220,56),new Vector2(130,0),34,Paper);
        Label("CoinsCaption",winPanel.transform,"МОНЕТЫ",new Vector2(200,28),new Vector2(-130,-43),14,Teal);
        Label("TimeCaption",winPanel.transform,"ВРЕМЯ",new Vector2(200,28),new Vector2(130,-43),14,Teal);
        var artifact=Label("Artifacts",winPanel.transform,"",new Vector2(536,66),new Vector2(0,-102),18,Paper);
        artifact.resizeTextForBestFit=true;artifact.resizeTextMinSize=13;artifact.resizeTextMaxSize=18;
        var next=Button("Next",winPanel.transform,"ДАЛЬШЕ  ›",new Vector2(426,62),new Vector2(0,-171),Gold,24);
        var home=Button("Home",winPanel.transform,"В МЕНЮ",new Vector2(260,42),new Vector2(0,-237),Hex("A7BEDF"),18);
        var win=go.AddComponent<WinScreenController>();Set(win,"panelRT",winPanel.transform);SetArray(win,"starTexts",winStars);
        Set(win,"overlayRoot",winRoot.gameObject);
        Set(win,"coinsText",winCoins);Set(win,"timeText",winTime);Set(win,"_artifactText",artifact);Set(win,"nextLevelBtn",next);Set(win,"menuBtn",home);
        var continueView=Instance<ContinueView>(continuePrefab,safe);Stretch((RectTransform)continueView.transform);
        var cont=go.AddComponent<ContinueController>();Set(cont,"view",continueView);continueView.gameObject.SetActive(false);
        ConfigureTutorialVisibility(go);
        return Save(go,"GameUI");
    }
    static void ConfigureTutorialVisibility(GameObject root)
    {
        var visibility=root.GetComponent<ClimbUp.Tutorial.TutorialUIVisibility>();
        if(visibility==null)visibility=root.AddComponent<ClimbUp.Tutorial.TutorialUIVisibility>();
        foreach(var entry in new[]{new[]{"hud","HUD"},new[]{"stars","LiveStars"},new[]{"tasks","Tasks"},new[]{"debugControls","DebugControls"}})
            Set(visibility,entry[0],root.transform.Find("SafeArea/"+entry[1]).gameObject);
    }
    public static void AddTutorialVisibility()
    {
        var path=Root+"/GameUI.prefab";var root=PrefabUtility.LoadPrefabContents(path);
        try {ConfigureTutorialVisibility(root);PrefabUtility.SaveAsPrefabAsset(root,path);}
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    static void AddLiveStarsAndDebug(GameObject root)
    {
        var safe=root.transform.Find("SafeArea");
        if(safe.Find("LiveStars")!=null) return;
        var row=Rect("LiveStars",safe,new Vector2(620,60),new Vector2(0,-120));
        row.anchorMin=row.anchorMax=new Vector2(.5f,1);row.gameObject.AddComponent<UIFit>().margin=12;
        var stars=new Text[3];var names=new Text[3];var statuses=new Text[3];var cards=new GameObject[3];
        for(int i=0;i<3;i++)
        {
            var card=Card("Task"+i,row,new Vector2(198,58),new Vector2((i-1)*208,0));card.raycastTarget=false;cards[i]=card.gameObject;
            stars[i]=Label("Star",card.transform,"☆",new Vector2(45,52),new Vector2(-70,0),36,Gold);stars[i].verticalOverflow=VerticalWrapMode.Overflow;
            names[i]=Label("Task",card.transform,"ЦЕЛЬ",new Vector2(140,23),new Vector2(24,13),14,Paper);
            statuses[i]=Label("Status",card.transform,"Доступна",new Vector2(140,23),new Vector2(24,-12),13,Teal);
        }
        var hud=row.gameObject.AddComponent<StarHUDController>();SetArray(hud,"starTexts",stars);SetArray(hud,"taskTexts",names);SetArray(hud,"statusTexts",statuses);SetArray(hud,"cards",cards);
        var debug=Rect("DebugControls",safe,new Vector2(290,70),new Vector2(20,16));
        debug.anchorMin=debug.anchorMax=debug.pivot=Vector2.zero;
        Label("Label",debug,"DEBUG",new Vector2(290,20),new Vector2(0,24),12,Paper);
        var controls=debug.gameObject.AddComponent<DebugGameControls>();
        Set(controls,"finishButton",Button("Finish",debug,"ФИНИШ",new Vector2(134,36),new Vector2(-74,-6),Coral,14));
        Set(controls,"tutorialButton",Button("Tutorial",debug,"ТУТОРИАЛ",new Vector2(134,36),new Vector2(74,-6),Teal,14));
    }
    public static void UpdateLiveHUD()
    {
        if(Application.isPlaying) throw new Exception("Stop Play Mode first");
        rounded=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Rounded.png");
        font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/ClimbUI.ttf");
        buttonAsset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/ActionButton.prefab");
        var menu=PrefabUtility.LoadPrefabContents(Root+"/MenuUI.prefab");
        try
        {
            var upgrade=menu.transform.Find("SafeArea/Upgrade");if(upgrade!=null)Object.DestroyImmediate(upgrade.gameObject);
            var component=menu.GetComponent<UpgradeController>();if(component!=null)Object.DestroyImmediate(component);
            Set(menu.GetComponent<UIController>(),"UpgradeUI",null);
            PrefabUtility.SaveAsPrefabAsset(menu,Root+"/MenuUI.prefab");
        }
        finally {PrefabUtility.UnloadPrefabContents(menu);}
        var game=PrefabUtility.LoadPrefabContents(Root+"/GameUI.prefab");
        try {AddLiveStarsAndDebug(game);PrefabUtility.SaveAsPrefabAsset(game,Root+"/GameUI.prefab");}
        finally {PrefabUtility.UnloadPrefabContents(game);}
        AssetDatabase.SaveAssets();
    }
    static void ImportArt()
    {
        Directory.CreateDirectory(Root);Directory.CreateDirectory("Assets/Art/UI");
        const string path="Assets/Art/UI/Rounded.png";
        if(!File.Exists(path))
        {
            var texture=new Texture2D(96,96,TextureFormat.RGBA32,false);
            for(int y=0;y<96;y++)for(int x=0;x<96;x++)
            {
                float dx=Mathf.Max(Mathf.Abs(x-47.5f)-27.5f,0),dy=Mathf.Max(Mathf.Abs(y-47.5f)-27.5f,0);
                texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(20-Mathf.Sqrt(dx*dx+dy*dy))));
            }
            texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());Object.DestroyImmediate(texture);
        }
        AssetDatabase.Refresh();
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;
        importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
        importer.textureCompression=TextureImporterCompression.Uncompressed;
        importer.spriteBorder=new Vector4(24,24,24,24);
        importer.SaveAndReimport();
        rounded=AssetDatabase.LoadAssetAtPath<Sprite>(path);
        font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/ClimbUI.ttf");display=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/FredokaOne-Regular.ttf");
    }
    [MenuItem("ClimbUp/UI/Create arcade prefab set (once)")]
    public static void Build()
    {
        if(Application.isPlaying) throw new Exception("Stop Play Mode before authoring prefabs");
        if(File.Exists(Root+"/MenuUI.prefab")) throw new Exception("UI already exists. Edit the prefabs; builder will not overwrite designer changes.");
        ImportArt();buttonAsset=null;
        buttonAsset=Save(Button("ActionButton",null,"ИГРАТЬ",new Vector2(240,60),Vector2.zero,Gold).gameObject,"ActionButton");
        var row=TextTemplate();var level=LevelCard();var skin=SkinCard();var detail=Detail(row);var collection=Collection();var cont=Continue();Tutorial();
        Menu(level,skin,detail,collection);Game(row,cont);
        ArcadeRewardBuilder.Build();
        AssetDatabase.SaveAssets();
        Debug.Log("Arcade UI prefabs created. Existing scenes have not been replaced.");
    }
    // Separate from asset authoring: invoke only after approval of the scene replacement.
    public static void InstallInScenes()
    {
        if(Application.isPlaying) throw new Exception("Stop Play Mode before installing UI");
        tutorialAsset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/TutorialHint.prefab");
        highlightAsset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/TutorialHighlight.prefab");
        highlightCanvasAsset=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/TutorialOverlay.prefab");
        Migrate("Assets/Scenes/Menu.unity",AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/MenuUI.prefab"));
        Migrate("Assets/Scenes/GameScene.unity",AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/GameUI.prefab"));
        AssetDatabase.SaveAssets();EditorSceneManager.OpenScene("Assets/Scenes/Menu.unity");
    }
    static void Migrate(string path,GameObject prefab)
    {
        var scene=EditorSceneManager.OpenScene(path);
        foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(canvas!=null && canvas.isRootCanvas && canvas.gameObject.scene==scene) Object.DestroyImmediate(canvas.gameObject);
        foreach(var component in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(component is UIController || component is SkinShopController || component is LevelSelectController || component is SceneController || component is UpgradeController)
                Object.DestroyImmediate(component);
        var root=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);root.name="Canvas";
        var fader=Object.FindFirstObjectByType<ScreenFader>();if(fader!=null)Set(fader,"fadeImage",Fade(root.transform));
        foreach(var tutorial in Object.FindObjectsByType<ClimbUp.Tutorial.TutorialPlayer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            Set(tutorial,"viewPrefab",tutorialAsset.GetComponent<TutorialView>());
            Set(tutorial,"highlightCanvasPrefab",highlightCanvasAsset.GetComponent<Canvas>());
            Set(tutorial,"highlightPrefab",highlightAsset.GetComponent<RectTransform>());
        }
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
    }
}
