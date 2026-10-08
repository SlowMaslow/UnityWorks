using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using Object=UnityEngine.Object;

public static class RewardSpriteInstaller
{
    const string Folder="Assets/Art/UI/Rewards/";
    static Sprite star,coin,key;
    public static void InstallWardrobeCoin()
    {
        if(Application.isPlaying)throw new System.Exception("Stop Play Mode first");
        const string path="Assets/Prefabs/UI/MenuUI.prefab";
        var root=PrefabUtility.LoadPrefabContents(path);
        try
        {
            var shop=root.GetComponent<SkinShopController>();
            var label=(Text)new SerializedObject(shop).FindProperty("coinsLabel").objectReferenceValue;
            var existing=label.transform.parent.Find("CoinIcon");
            var go=existing!=null?existing.gameObject:new GameObject("CoinIcon",typeof(RectTransform),typeof(Image));
            go.transform.SetParent(label.transform.parent,false);
            var rect=(RectTransform)go.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.anchoredPosition=new Vector2(-382,260);rect.sizeDelta=new Vector2(38,38);
            var graphic=go.GetComponent<Graphic>();
            if(graphic==null)graphic=go.AddComponent<Image>();
            Replace(graphic,AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"Coin.png"));
            label.rectTransform.anchoredPosition=new Vector2(-307,260);
            label.rectTransform.sizeDelta=new Vector2(100,42);
            label.alignment=TextAnchor.MiddleLeft;
            PrefabUtility.SaveAsPrefabAsset(root,path);
        }
        finally {PrefabUtility.UnloadPrefabContents(root);}
    }
    static Image Replace(Graphic old,Sprite sprite)
    {
        if(old==null)return null;
        var go=old.gameObject;
        var image=old as Image;
        if(image==null){Object.DestroyImmediate(old);image=go.AddComponent<Image>();}
        image.sprite=sprite;image.type=Image.Type.Simple;image.preserveAspect=true;image.color=Color.white;image.raycastTarget=false;
        return image;
    }
    static void Stars(Component owner,string field)
    {
        var so=new SerializedObject(owner);var prop=so.FindProperty(field);
        var images=new Image[prop.arraySize];
        for(int i=0;i<images.Length;i++)images[i]=Replace((Graphic)prop.GetArrayElementAtIndex(i).objectReferenceValue,star);
        so.Update();prop=so.FindProperty(field);
        for(int i=0;i<images.Length;i++)prop.GetArrayElementAtIndex(i).objectReferenceValue=images[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    public static void Install()
    {
        if(Application.isPlaying)throw new System.Exception("Stop Play Mode first");
        foreach(var name in new[]{"Key","Coin","Star"})
        {
            string path=Folder+name+".png";
            var ti=(TextureImporter)AssetImporter.GetAtPath(path);ti.textureType=TextureImporterType.Sprite;ti.spriteImportMode=SpriteImportMode.Single;
            ti.alphaIsTransparency=true;ti.mipmapEnabled=false;ti.maxTextureSize=512;ti.textureCompression=TextureImporterCompression.Uncompressed;ti.SaveAndReimport();
        }
        star=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"Star.png");coin=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"Coin.png");key=AssetDatabase.LoadAssetAtPath<Sprite>(Folder+"Key.png");
        foreach(var name in new[]{"RewardKey","LevelCard","LevelDetail","RewardWindow","MenuUI","GameUI"})
        {
            string path="Assets/Prefabs/UI/"+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                if(name=="RewardKey")
                {
                    foreach(Transform child in root.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                    var im=root.GetComponent<Image>();if(im==null)im=root.AddComponent<Image>();Replace(im,key);
                    ((RectTransform)root.transform).sizeDelta=new Vector2(76,76);
                }
                else
                {
                    foreach(var view in root.GetComponentsInChildren<LevelCardView>(true))Stars(view,"stars");
                    foreach(var view in root.GetComponentsInChildren<LevelDetailView>(true))Stars(view,"stars");
                    foreach(var view in root.GetComponentsInChildren<StarHUDController>(true))Stars(view,"starTexts");
                    foreach(var text in root.GetComponentsInChildren<Text>(true).ToArray())
                    {
                        if(text.text=="★")Replace(text,star);
                        else if(text.text=="●" && (text.name=="Coin" || text.name=="CoinIcon" || text.name=="Icon"))Replace(text,coin);
                    }
                    if(name=="RewardWindow")
                    {
                        var p=root.transform.Find("Panel");
                        p.Find("CoinsCard/Coin").GetComponent<RectTransform>().sizeDelta=new Vector2(64,64);
                        for(int i=0;i<3;i++)p.Find("Star"+i).GetComponent<RectTransform>().sizeDelta=new Vector2(i==1?88:76,i==1?88:76);
                    }
                    if(name=="GameUI")
                    {
                        var w=root.GetComponent<WinScreenController>();var so=new SerializedObject(w);var array=so.FindProperty("starTexts");array.arraySize=3;
                        for(int i=0;i<3;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=root.transform.Find("SafeArea/RewardWindow/Panel/Star"+i).GetComponent<Image>();
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally {PrefabUtility.UnloadPrefabContents(root);}
        }
        InstallWardrobeCoin();
        AssetDatabase.SaveAssets();
    }
}
