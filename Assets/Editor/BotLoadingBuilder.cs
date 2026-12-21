using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class BotLoadingBuilder
{
    public const string Path = "Assets/Prefabs/UI/BotLoading.prefab";
    public const string ArtworkPath = "Assets/Art/UI/BotLoadingLandscape.png";
    private static Sprite rounded;
    private static Font font, display;
    private static Color Ink = new Color32(16,31,61,255), Paper = new Color32(255,243,213,255),
        Teal = new Color32(84,214,194,255), Gold = new Color32(255,202,85,255);
    private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false); rt.sizeDelta = size; rt.anchoredPosition = position;
        return rt;
    }
    private static Image Image(string name, Transform parent, Vector2 size, Vector2 position, Color color, bool shape = true)
    {
        var image = Rect(name, parent, size, position).gameObject.AddComponent<Image>();
        image.color = color; image.raycastTarget = false;
        if (shape) { image.sprite = rounded; image.type = UnityEngine.UI.Image.Type.Sliced; image.pixelsPerUnitMultiplier = 3; }
        return image;
    }
    private static Text Label(string name, Transform parent, string content, Vector2 size, Vector2 position, int points, Color color, bool headline = false)
    {
        var text = Rect(name, parent, size, position).gameObject.AddComponent<Text>();
        text.font = headline ? display : font; text.fontSize = points; text.fontStyle = headline ? FontStyle.Normal : FontStyle.Bold;
        text.color = color; text.text = content; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
        return text;
    }
    private static void Stretch(RectTransform rt)
    { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
    private static LoadingArtwork Artwork(Transform parent, string biome, Vector2 sun, Color tint, bool embers)
    {
        var scene = Rect(biome, parent, Vector2.zero, Vector2.zero); Stretch(scene);
        scene.gameObject.AddComponent<Canvas>();
        var art = scene.gameObject.AddComponent<LoadingArtwork>();
        art.visibility = scene.gameObject.AddComponent<CanvasGroup>();
        art.visibility.interactable = false; art.visibility.blocksRaycasts = false;
        var frame = Rect("ArtFrame", scene, Vector2.zero, Vector2.zero); Stretch(frame);
        var far = Image("Landscape", frame, Vector2.zero, Vector2.zero, Color.white, false);
        far.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/UI/Loading/{biome}Background.png");
        Stretch(far.rectTransform); art.background = far.rectTransform;
        var near = Image("HeroAndLedge", frame, Vector2.zero, Vector2.zero, Color.white, false);
        near.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/UI/Loading/{biome}Foreground.png");
        Stretch(near.rectTransform); art.foreground = near.rectTransform;
        var aspect = frame.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        aspect.aspectRatio = far.sprite.rect.width / far.sprite.rect.height;
        art.foregroundScale = embers || biome == "Desert" ? .975f : 1.075f;
        art.fitForegroundHeight = embers || biome == "Desert";
        art.phase = embers ? 2 : sun.x * 4;
        var atmosphereRect = Rect("LightAndParticles", frame, Vector2.zero, Vector2.zero); Stretch(atmosphereRect);
        var atmosphere = atmosphereRect.gameObject.AddComponent<LoadingAtmosphere>();
        atmosphere.sunPosition = sun; atmosphere.particleTint = tint;
        atmosphere.sunlight = new Color(tint.r, tint.g, tint.b, embers ? .12f : .2f);
        atmosphere.sunRadius = embers ? .15f : .28f;
        atmosphere.riseSpeed = embers ? .028f : .014f;
        atmosphere.seed = embers ? 83 : 37;
        art.visibility.alpha = 0; scene.gameObject.SetActive(false);
        return art;
    }
    [MenuItem("Tools/ClimbUp/UI/Build bot loading screen")]
    public static void Build()
    {
        rounded = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Rounded.png");
        font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/ClimbUI.ttf");
        display = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/FredokaOne-Regular.ttf");
        var root = new GameObject("BotLoading", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        try
        {
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 2000;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720); scaler.matchWidthOrHeight = .5f;
            var backdrop = Image("Backdrop", root.transform, Vector2.zero, Vector2.zero, Color.white, false);
            backdrop.color = Ink;
            Stretch(backdrop.rectTransform); backdrop.raycastTarget = true;
            var scenes = Rect("ArtworkScenes", root.transform, Vector2.zero, Vector2.zero); Stretch(scenes);
            var view = root.AddComponent<BotLoadingView>();
            view.artworks = new[] {
                Artwork(scenes, "Forest", new Vector2(.06f,.94f), new Color(1,.96f,.78f,.68f), false),
                Artwork(scenes, "Desert", new Vector2(.96f,.91f), new Color(1,.92f,.68f,.62f), false),
                Artwork(scenes, "Volcano", new Vector2(.13f,.75f), new Color(1,.65f,.27f,.85f), true)
            };
            view.ShowArtwork(0);
            var footer = Rect("BottomShade", root.transform, Vector2.zero, Vector2.zero);
            footer.anchorMin = Vector2.zero; footer.anchorMax = new Vector2(1,0);
            footer.pivot = new Vector2(.5f,0); footer.sizeDelta = new Vector2(0,150);
            var shade = footer.gameObject.AddComponent<LoadingFooterShade>();
            shade.color = new Color32(16,31,61,210); shade.raycastTarget = false;
            var panel = Rect("LoadingControls", root.transform, new Vector2(1040,80), new Vector2(0,14));
            panel.anchorMin = panel.anchorMax = new Vector2(.5f,0); panel.pivot = new Vector2(.5f,0);
            panel.gameObject.AddComponent<UIFit>().margin = 24;
            view.tip = Label("GameplayTip", panel, view.gameplayTips[0], new Vector2(1040,34), new Vector2(0,17), 20, Paper);
            var textShadow = view.tip.gameObject.AddComponent<Shadow>();
            textShadow.effectColor = Ink; textShadow.effectDistance = new Vector2(0,-2);
            var track = Image("ProgressTrack", panel, new Vector2(910,18), new Vector2(-50,-17), Ink);
            var mask = Rect("ProgressClip", track.transform, new Vector2(902,10), Vector2.zero);
            mask.gameObject.AddComponent<RectMask2D>();
            var fill = Image("Fill", mask, new Vector2(902,10), Vector2.zero, Teal); Stretch(fill.rectTransform);
            view.fill = fill.rectTransform;
            view.percentage = Label("Percentage", panel, "0%", new Vector2(100,34), new Vector2(470,-17), 26, Gold, true);
            var button = Image("Cancel", root.transform, new Vector2(44,44), new Vector2(-22,-22), new Color32(16,31,61,150));
            button.rectTransform.anchorMin = button.rectTransform.anchorMax = Vector2.one;
            button.rectTransform.pivot = Vector2.one;
            button.raycastTarget = true; view.cancel = button.gameObject.AddComponent<Button>(); view.cancel.targetGraphic = button;
            Label("Label", button.transform, "×", new Vector2(40,40), Vector2.zero, 28, Paper);
            PrefabUtility.SaveAsPrefabAsset(root, Path);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
