#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public sealed class DevBotPanel : MonoBehaviour
{
    public enum Command { Run, Compare, Batch, Stop, Reports }
    [Serializable] public sealed class LevelEntry
    {
        public int number, keys;
        public string label, note;
    }
    public sealed class Request
    {
        public Command command;
        public int level;
        public int lastLevel;
        public bool keys, fast;
    }
    public static event Action<Request> Requested;
    public static event Action<int, bool, bool, bool> SettingsChanged;
    public static Func<string> Status;
    public static Func<bool> Busy;

    [SerializeField] private GameObject panel;
    [SerializeField] private Button openButton, closeButton, runButton, compareButton, batchButton, stopButton, reportsButton;
    [SerializeField] private Dropdown levelDropdown, modeDropdown;
    [SerializeField] private Toggle fastToggle;
    [SerializeField] private Text noteText, statusText, performanceText;
    private readonly DevFrameMetrics frames = new DevFrameMetrics(false);
    private LevelEntry[] levels = Array.Empty<LevelEntry>();
    private ExistingLevelBot bot;
    private float refreshAt;
    private bool initialized;
    private static DevBotPanel instance;
    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        instance = this; frames.Reset();
        BindControls();
    }
    private void OnDisable() { if (Application.isPlaying) UnbindControls(); }
    private void OnDestroy() { if (instance == this) instance = null; }
    public static bool BlocksPointer(Vector2 point)
    {
        var system = UnityEngine.EventSystems.EventSystem.current;
        if (instance == null || system == null) return false;
        var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        instance.GetComponent<GraphicRaycaster>().Raycast(new UnityEngine.EventSystems.PointerEventData(system) { position = point }, hits);
        return hits.Count > 0;
    }

    public void Initialize(LevelEntry[] entries, int selectedLevel, bool collectKeys, bool fast, bool expanded)
    {
        levels = entries;
        levelDropdown.ClearOptions();
        levelDropdown.AddOptions(entries.Select(e => e.label).ToList());
        levelDropdown.SetValueWithoutNotify(Mathf.Max(0, Array.FindIndex(entries, e => e.number == selectedLevel)));
        modeDropdown.SetValueWithoutNotify(collectKeys ? 1 : 0);
        fastToggle.SetIsOnWithoutNotify(fast);
        panel.SetActive(expanded);
        openButton.gameObject.SetActive(!expanded);
        BindControls();
        initialized = true;
        Refresh();
    }

    private void BindControls()
    {
        UnbindControls();
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Close);
        runButton.onClick.AddListener(Run);
        compareButton.onClick.AddListener(Compare);
        batchButton.onClick.AddListener(Batch);
        stopButton.onClick.AddListener(Stop);
        reportsButton.onClick.AddListener(Reports);
        levelDropdown.onValueChanged.AddListener(SelectionChanged);
        modeDropdown.onValueChanged.AddListener(SelectionChanged);
        fastToggle.onValueChanged.AddListener(FastChanged);
    }
    private void UnbindControls()
    {
        openButton.onClick.RemoveListener(Open);
        closeButton.onClick.RemoveListener(Close);
        runButton.onClick.RemoveListener(Run);
        compareButton.onClick.RemoveListener(Compare);
        batchButton.onClick.RemoveListener(Batch);
        stopButton.onClick.RemoveListener(Stop);
        reportsButton.onClick.RemoveListener(Reports);
        levelDropdown.onValueChanged.RemoveListener(SelectionChanged);
        modeDropdown.onValueChanged.RemoveListener(SelectionChanged);
        fastToggle.onValueChanged.RemoveListener(FastChanged);
    }
    private void Open() => Expand(true);
    private void Close() => Expand(false);
    private void Run() => Send(Command.Run);
    private void Compare() => Send(Command.Compare);
    private void Batch() => Send(Command.Batch);
    private void Stop() => Send(Command.Stop);
    private void Reports() => Send(Command.Reports);
    private void SelectionChanged(int _) => SaveSettings();
    private void FastChanged(bool _) => SaveSettings();

    public void SelectTestSettings(int level, bool keys, bool fast)
    {
        int index = Array.FindIndex(levels, e => e.number == level);
        if (index >= 0) levelDropdown.SetValueWithoutNotify(index);
        modeDropdown.SetValueWithoutNotify(keys ? 1 : 0);
        fastToggle.SetIsOnWithoutNotify(fast);
        SaveSettings();
    }

    private void Update()
    {
        frames.Sample();
        if (Input.GetKeyDown(KeyCode.F8)) Expand(!panel.activeSelf);
        if (Time.unscaledTime < refreshAt) return;
        refreshAt = Time.unscaledTime + .25f;
        Refresh();
    }

    private void Refresh()
    {
        if (!initialized || levels.Length == 0) return;
        if (bot == null) bot = FindFirstObjectByType<ExistingLevelBot>();
        if (performanceText != null)
        {
            var position = performanceText.rectTransform.anchoredPosition;
            float y = panel.activeSelf ? -10 : -70;
            if (position.y != y) performanceText.rectTransform.anchoredPosition = new Vector2(position.x, y);
            var metrics = bot != null ? bot.FrameMetrics : frames;
            performanceText.text = GameLanguage.Russian
                ? $"FPS {metrics.Fps:F0} · {metrics.FrameMilliseconds:F1} мс\nПик {metrics.WindowWorstMilliseconds:F1} мс · макс. {metrics.WorstMilliseconds:F1}"
                : $"FPS {metrics.Fps:F0} · {metrics.FrameMilliseconds:F1} ms\nPeak {metrics.WindowWorstMilliseconds:F1} ms · max {metrics.WorstMilliseconds:F1}";
            performanceText.color = metrics.WindowWorstMilliseconds > 50 ? new Color32(255, 123, 119, 255) : new Color32(84, 214, 194, 255);
        }
        bool busy = Busy?.Invoke() ?? bot != null;
        var entry = levels[levelDropdown.value];
        runButton.interactable = batchButton.interactable = !busy;
        compareButton.interactable = !busy && entry.keys == 3;
        stopButton.interactable = busy;
        levelDropdown.interactable = modeDropdown.interactable = fastToggle.interactable = !busy;
        noteText.text = entry.note;
        if (entry.keys != 3) noteText.text += "\nСравнение порядков доступно для 3 ключей.";
        string context = Status?.Invoke() ?? "Выберите уровень и режим теста.";
        if (bot != null)
            context = $"Уровень {bot.levelNumber:00} · {bot.ElapsedSeconds:F1} с · ключи {bot.CollectedKeys}/{bot.TotalKeys}\n" +
                $"{PhaseLabel(bot.phase)} · захваты {bot.successfulGrips}\n" + context;
        statusText.text = context;
    }

    private static string PhaseLabel(string phase)
    {
        switch (phase)
        {
            case "prepare": return "Подготовка маршрута";
            case "start": return "Стартовый захват";
            case "plan": case "next": return "Поиск следующей опоры";
            case "touch": return "Сбор ключа";
            case "finish": return "Финишный отсчёт";
            case "trigger": return "Нажатие кнопки";
            case "approach": return "Выбор положения у механизма";
            case "mechanism-route": return "Поиск последовательности механизмов";
            case "transfer-recovery": return "Поиск перехода для обеих рук";
            case "button-route": return "Проверка кнопок как опор";
            case "key-approach": return "Выбор подхода к ключу";
            case "drop-wait": return "Спуск на нижнюю опору";
            case "fall": return "Падение · ожидание новой опоры";
            default: return "Движение";
        }
    }

    private void Expand(bool value)
    {
        panel.SetActive(value);
        openButton.gameObject.SetActive(!value);
        SaveSettings();
    }
    private void SaveSettings()
    {
        if (levels.Length > 0)
            SettingsChanged?.Invoke(levels[levelDropdown.value].number, modeDropdown.value == 1, fastToggle.isOn, panel.activeSelf);
        Refresh();
    }
    private void Send(Command command)
    {
        if (levels.Length == 0) return;
        Requested?.Invoke(new Request { command = command, level = levels[levelDropdown.value].number,
            keys = modeDropdown.value == 1, fast = fastToggle.isOn });
    }
}
#endif
