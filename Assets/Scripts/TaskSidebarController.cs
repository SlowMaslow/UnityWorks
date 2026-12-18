using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class TaskSidebarController : MonoBehaviour
{
    [SerializeField] private Button toggleButton;
    [SerializeField] private Transform rowContainer;
    [SerializeField] private Text rowTemplate;
    [SerializeField] private Text title;
    private static readonly Color ColDone    = new Color(0.35f, 0.85f, 0.35f);
    private static readonly Color ColNeutral = new Color(1f, 1f, 1f, 0.85f);
    private static readonly Color ColFail    = new Color(0.95f, 0.35f, 0.30f);

    private const float AnimDur           = 0.3f;
    private const float AutoCollapseDelay = 3f;

    [SerializeField] private RectTransform _panelRT;
    [SerializeField] private Text _tabLabel;
    private bool          _expanded     = false;
    private bool          _rowsBuilt    = false;
    private float         _collapsedX;
    private Coroutine     _anim;
    private Coroutine     _autoHide;
    private readonly List<System.Action> _updaters = new List<System.Action>();

    // ─── Unity ───────────────────────────────────────────────────────────────
    private void Start() => BuildChrome();

    private void OnEnable()
    {
        GameLanguage.Changed += RefreshRows;
        RefreshRows();
    }

    private void OnDisable() => GameLanguage.Changed -= RefreshRows;

    private void RefreshRows()
    {
        for (int i = 0; i < _updaters.Count; i++) _updaters[i]?.Invoke();
    }

    private void Update()
    {
        if (!_rowsBuilt)
        {
            var lm = LevelManager.Instance;
            if (lm != null && lm.IsRunning) BuildRows(lm);
        }
        if (_expanded) RefreshRows();
    }

    // ─── Chrome (панель + таб) ───────────────────────────────────────────────
    private void BuildChrome()
    {
        if (title) title.SetLocalized("LEVEL GOALS", "ЦЕЛИ УРОВНЯ");
        _collapsedX=-_panelRT.rect.width;
        toggleButton.onClick.AddListener(Toggle);
        SetX(_collapsedX);
        UpdateTab();
    }
    // ─── Rows (задачи из LevelConfig) ────────────────────────────────────────
    private void BuildRows(LevelManager lm)
    {
        _rowsBuilt = true;
        var cfg   = lm.Config;
        var tasks = new List<LevelConfig.StarTask>();
        if (cfg != null && cfg.TaskCount > 0) foreach (var t in cfg.Tasks) tasks.Add(t);
        else tasks.Add(new LevelConfig.StarTask { type = LevelConfig.StarTaskType.Complete });


        foreach (var task in tasks)
        {
            var row=Instantiate(rowTemplate,rowContainer);
            row.gameObject.SetActive(true);
            UpdateRow(row, task, lm);
            var captured = task;
            _updaters.Add(() => UpdateRow(row, captured, lm));

        }

    }

    private void Toggle()
    {
        if (_expanded) Collapse(); else Expand();
    }

    private void Expand()
    {
        _expanded = true;
        UpdateTab();
        StartAnim(0f);
        RestartAutoHide(); // всегда авто-скрытие через 3с, если игрок не свернёт сам
    }

    private void Collapse()
    {
        _expanded = false;
        UpdateTab();
        StartAnim(_collapsedX);
        CancelAutoHide();
    }

    private void RestartAutoHide()
    {
        CancelAutoHide();
        _autoHide = StartCoroutine(AutoHideRoutine());
    }

    private void CancelAutoHide()
    {
        if (_autoHide != null) { StopCoroutine(_autoHide); _autoHide = null; }
    }

    private IEnumerator AutoHideRoutine()
    {
        yield return new WaitForSecondsRealtime(AutoCollapseDelay);
        _autoHide = null;
        Collapse();
    }

    private void UpdateTab() { if (_tabLabel != null) _tabLabel.text = _expanded ? "«" : "»"; }

    private void StartAnim(float targetX)
    {
        if (_anim != null) StopCoroutine(_anim);
        _anim = StartCoroutine(AnimateTo(targetX));
    }

    private IEnumerator AnimateTo(float targetX)
    {
        float startX = _panelRT.anchoredPosition.x;
        float el = 0f;
        while (el < AnimDur)
        {
            el += Time.unscaledDeltaTime;
            float t  = Mathf.Clamp01(el / AnimDur);
            float et = 1f - Mathf.Pow(1f - t, 3f); // ease-out cubic
            SetX(Mathf.Lerp(startX, targetX, et));
            yield return null;
        }
        SetX(targetX);
        _anim = null;
    }

    private void SetX(float x) => _panelRT.anchoredPosition = new Vector2(x, _panelRT.anchoredPosition.y);

    // ─── Live-обновление строк ───────────────────────────────────────────────
    private void UpdateRow(Text row, LevelConfig.StarTask task, LevelManager lm)
    {
        if (row == null || !lm) return;
        switch (task.type)
        {
            case LevelConfig.StarTaskType.CollectAllArtifacts:
            {
                int c = lm.ArtifactsCollected, n = lm.ArtifactsTotal;
                row.text  = GameLanguage.Text("Keys ", "Ключи ") + $"{c}/{n}";
                row.color = (n > 0 && c >= n) ? ColDone : ColNeutral;
                break;
            }
            case LevelConfig.StarTaskType.BeatTime:
            {
                bool ok = lm.ElapsedTime <= task.timeThreshold;
                row.text  = GameLanguage.Text("Time ", "Время ") + $"{Fmt(lm.ElapsedTime)} / {Fmt(task.timeThreshold)}";
                row.color = ok ? ColDone : ColFail;
                break;
            }
            default: // Complete
                row.text  = GameLanguage.Text("Reach the flag", "Дойти до финиша");
                row.color = ColNeutral;
                break;
        }
    }

    private static string Fmt(float s)
    {
        int m = (int)(s / 60f), sec = (int)(s % 60f);
        return $"{m:00}:{sec:00}";
    }

}
