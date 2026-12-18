using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class DevBotPanelBuilder
{
    private static Sprite rounded;
    private static Font font;
    private static readonly Color Ink = new Color32(16, 31, 61, 255), Panel = new Color32(33, 59, 104, 255),
        Paper = new Color32(255, 243, 213, 255), Gold = new Color32(255, 202, 85, 255),
        Teal = new Color32(84, 214, 194, 255), Coral = new Color32(255, 123, 119, 255);

    public static void Build()
    {
        rounded = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/Rounded.png");
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var root = new GameObject("DevBotPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        try
        {
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540); scaler.matchWidthOrHeight = .5f;
            var view = root.AddComponent<DevBotPanel>();
            var panel = Image("Panel", root.transform, new Vector2(352, 460), Vector2.zero, Panel);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one; rect.anchoredPosition = new Vector2(-12, -60);
            var shadow = panel.gameObject.AddComponent<Shadow>(); shadow.effectDistance = new Vector2(0, -5); shadow.effectColor = Ink;
            var open = Button("Open", root.transform, "DEV", new Vector2(72, 34), Vector2.zero, Teal);
            var openRect = (RectTransform)open.transform;
            openRect.anchorMin = openRect.anchorMax = openRect.pivot = Vector2.one; openRect.anchoredPosition = new Vector2(-12, -72);
            var performance = Label("Performance", root.transform, "FPS —", new Vector2(245, 38), Vector2.zero, 14, Teal);
            var performanceRect = (RectTransform)performance.transform;
            performanceRect.anchorMin = performanceRect.anchorMax = performanceRect.pivot = Vector2.one;
            performanceRect.anchoredPosition = new Vector2(-98, -70);
            performance.alignment = TextAnchor.MiddleRight;
            performance.gameObject.AddComponent<Outline>().effectColor = Ink;
            Label("Title", panel.transform, "DEV · ТЕСТЫ БОТА", new Vector2(270, 30), new Vector2(-20, -25), 19, Paper);
            var close = Button("Close", panel.transform, "×", new Vector2(30, 28), new Vector2(148, -25), Coral);
            Label("LevelLabel", panel.transform, "УРОВЕНЬ", new Vector2(320, 20), new Vector2(0, -57), 12, Teal);
            var levels = Dropdown("Level", panel.transform, new Vector2(324, 32), new Vector2(0, -84));
            Label("ModeLabel", panel.transform, "ЦЕЛЬ ПРОХОЖДЕНИЯ", new Vector2(320, 20), new Vector2(0, -113), 12, Teal);
            var mode = Dropdown("Mode", panel.transform, new Vector2(324, 32), new Vector2(0, -139));
            mode.ClearOptions(); mode.AddOptions(new System.Collections.Generic.List<string> { "Финиш — ключи необязательны", "Все ключи + финиш" });
            var toggleRect = Rect("FastInput", panel.transform, new Vector2(320, 22), new Vector2(0, -174));
            var toggle = toggleRect.gameObject.AddComponent<Toggle>();
            var box = Image("Box", toggle.transform, new Vector2(20, 20), new Vector2(-150, -11), Ink);
            var check = Image("Check", box.transform, new Vector2(12, 12), new Vector2(0, -10), Teal);
            toggle.targetGraphic = box; toggle.graphic = check; toggle.isOn = true;
            Label("Label", toggle.transform, "Быстрый поочерёдный ввод", new Vector2(292, 22), new Vector2(14, -11), 14, Paper);
            var note = Label("Note", panel.transform, "", new Vector2(324, 48), new Vector2(0, -212), 13, Teal);
            var run = Button("Run", panel.transform, "ЗАПУСТИТЬ", new Vector2(158, 34), new Vector2(-83, -257), Gold);
            var compare = Button("Compare", panel.transform, "СРАВНИТЬ ПОРЯДКИ", new Vector2(158, 34), new Vector2(83, -257), Teal, 13);
            var batch = Button("Batch", panel.transform, "ВСЕ УРОВНИ", new Vector2(158, 34), new Vector2(-83, -299), Gold);
            var stop = Button("Stop", panel.transform, "ОСТАНОВИТЬ", new Vector2(158, 34), new Vector2(83, -299), Coral);
            Image("StatusBackground", panel.transform, new Vector2(324, 92), new Vector2(0, -367), Ink).raycastTarget = false;
            var status = Label("Status", panel.transform, "Выберите уровень и режим.", new Vector2(306, 84), new Vector2(0, -367), 14, Paper);
            status.alignment = TextAnchor.MiddleLeft;
            var reports = Button("Reports", panel.transform, "ОТКРЫТЬ ОТЧЁТЫ", new Vector2(324, 30), new Vector2(0, -436), Teal, 14);
            Set(view, "panel", panel.gameObject); Set(view, "openButton", open); Set(view, "closeButton", close);
            Set(view, "runButton", run); Set(view, "compareButton", compare); Set(view, "batchButton", batch);
            Set(view, "stopButton", stop); Set(view, "reportsButton", reports); Set(view, "levelDropdown", levels);
            Set(view, "modeDropdown", mode); Set(view, "fastToggle", toggle); Set(view, "noteText", note); Set(view, "statusText", status);
            Set(view, "performanceText", performance);
            panel.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root, ExistingLevelDevTools.PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 pos)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1); rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = size; rect.anchoredPosition = pos; return rect;
    }
    private static Image Image(string name, Transform parent, Vector2 size, Vector2 pos, Color color)
    {
        var image = Rect(name, parent, size, pos).gameObject.AddComponent<Image>();
        image.sprite = rounded; image.type = UnityEngine.UI.Image.Type.Sliced; image.color = color; return image;
    }
    private static Text Label(string name, Transform parent, string text, Vector2 size, Vector2 pos, int points, Color color)
    {
        var label = Rect(name, parent, size, pos).gameObject.AddComponent<Text>();
        label.font = font; label.fontSize = points; label.fontStyle = FontStyle.Bold; label.color = color;
        label.text = text; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false; return label;
    }
    private static Button Button(string name, Transform parent, string text, Vector2 size, Vector2 pos, Color color, int points = 15)
    {
        var image = Image(name, parent, size, pos, color);
        var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
        Label("Label", button.transform, text, size - new Vector2(8, 2), new Vector2(0, -size.y / 2), points, Ink);
        var colors = button.colors; colors.disabledColor = new Color(.48f, .55f, .65f); button.colors = colors; return button;
    }
    private static Dropdown Dropdown(string name, Transform parent, Vector2 size, Vector2 pos)
    {
        var go = DefaultControls.CreateDropdown(new DefaultControls.Resources { standard = rounded, background = rounded });
        go.name = name; go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1); rect.sizeDelta = size; rect.anchoredPosition = pos;
        go.GetComponent<Image>().color = Teal;
        var arrow = go.transform.Find("Arrow");
        if (arrow != null)
        {
            arrow.GetComponent<Image>().enabled = false;
            Label("ArrowLabel", arrow, "▾", new Vector2(18, 22), new Vector2(0, -10), 18, Ink);
        }
        foreach (var label in go.GetComponentsInChildren<Text>(true))
        { label.font = font; label.fontSize = 14; label.color = Ink; label.resizeTextForBestFit = true; label.resizeTextMinSize = 11; label.resizeTextMaxSize = 14; }
        return go.GetComponent<Dropdown>();
    }
    private static void Set(Object target, string name, Object value)
    {
        var serialized = new SerializedObject(target); serialized.FindProperty(name).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
