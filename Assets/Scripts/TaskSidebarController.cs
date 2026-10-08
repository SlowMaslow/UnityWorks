using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Внутриигровой сайдбар прогресса задач (слева, сворачиваемый, анимированный).
/// На старте уровня выезжает, через 3 сек авто-сворачивается; таб « / » разворачивает/сворачивает.
/// Показывает живой прогресс: ключи X/N, время ≤ порога, дойти до финиша.
/// Разметка задаётся в GameUI; строки задач создаются из префаба TaskRow.
/// </summary>
public class TaskSidebarController : MonoBehaviour
{
    [SerializeField] private Button toggleButton;
    [SerializeField] private Transform rowContainer;
    [SerializeField] private Text rowTemplate;
    // ─── Стиль (черновой) ────────────────────────────────────────────────────
    private static Font UIFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    private static readonly Color ColPanel   = new Color(0.10f, 0.07f, 0.05f, 0.85f);
    private static readonly Color ColTab     = new Color(0.20f, 0.14f, 0.09f, 0.95f);
    private static readonly Color ColDone    = new Color(0.35f, 0.85f, 0.35f);
    private static readonly Color ColNeutral = new Color(1f, 1f, 1f, 0.85f);
    private static readonly Color ColFail    = new Color(0.95f, 0.35f, 0.30f);

    private const float PanelW            = 232f;
    private const float PanelH            = 190f;
    private const float PanelY            = 40f;
    private const float AnimDur           = 0.3f;
    private const float AutoCollapseDelay = 3f;
    private const float IntroDelay        = 0.2f; // короткая пауза перед выездом (после старта уровня)

    [SerializeField] private RectTransform _panelRT;
    [SerializeField] private Text _tabLabel;
    private bool          _expanded     = false;
    private bool          _rowsBuilt    = false;
    private bool          _introStarted = false;
    private float         _collapsedX;
    private Coroutine     _anim;
    private Coroutine     _introCo;
    private Coroutine     _autoHide;
    private readonly List<System.Action> _updaters = new List<System.Action>();

    // ─── Unity ───────────────────────────────────────────────────────────────
    private void Start() => BuildChrome();

    private void Update()
    {
        if (!_rowsBuilt)
        {
            var lm = LevelManager.Instance;
            if (lm != null && lm.IsRunning) BuildRows(lm);
        }
        for (int i = 0; i < _updaters.Count; i++) _updaters[i]?.Invoke();
    }

    // ─── Chrome (панель + таб) ───────────────────────────────────────────────
    private void BuildChrome()
    {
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
            var captured = task;
            _updaters.Add(() => UpdateRow(row, captured, lm));

        }

        // Интро: выехать → подержать 3с → свернуться (один раз)
        if (!_introStarted)
        {
            _introStarted = true;
            _introCo = StartCoroutine(IntroRoutine());
        }
    }

    // ─── Выезд/сворачивание с авто-скрытием ──────────────────────────────────
    private IEnumerator IntroRoutine()
    {
        // Ждём, пока уйдёт затемнение экрана (FadeIn), чтобы игрок УВИДЕЛ выезд
        yield return new WaitForSecondsRealtime(IntroDelay);
        _introCo = null;
        Expand();
    }

    private void Toggle()
    {
        if (_introCo != null) { StopCoroutine(_introCo); _introCo = null; } // прервать интро
        if (_expanded) Collapse(); else Expand();
    }

    /// <summary>Показать цели (напр. после continue-рекламы): выезд + авто-скрытие 3с.</summary>
    public void RevealTasks()
    {
        if (!_rowsBuilt) return; // строки ещё не готовы — интро само покажет
        if (_introCo != null) { StopCoroutine(_introCo); _introCo = null; }
        Expand();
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
        if (row == null) return;
        switch (task.type)
        {
            case LevelConfig.StarTaskType.CollectAllArtifacts:
            {
                int c = lm.ArtifactsCollected, n = lm.ArtifactsTotal;
                row.text  = $"Ключи: {c}/{n}";
                row.color = (n > 0 && c >= n) ? ColDone : ColNeutral;
                break;
            }
            case LevelConfig.StarTaskType.BeatTime:
            {
                bool ok = lm.ElapsedTime <= task.timeThreshold;
                row.text  = $"Время: {Fmt(lm.ElapsedTime)} / {Fmt(task.timeThreshold)}";
                row.color = ok ? ColDone : ColFail;
                break;
            }
            default: // Complete
                row.text  = "Дойти до финиша";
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
