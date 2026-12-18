using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Continue-флоу: на Fail показывает панель «Продолжить?». Кнопка → rewarded-реклама
/// (сейчас стаб AdsManager — имитирует показ и ВСЕГДА выдаёт награду, т.е. проверяемо в Unity без SDK)
/// → оживление игрока с сохранением времени/ключей. 1 раз за попытку; второй Fail → полный сброс.
/// Представление и ссылки на кнопки задаются в префабе GameUI.
/// </summary>
public class ContinueController : MonoBehaviour
{
    [SerializeField] private ContinueView view;
    private void Awake()
    {
        if (AdsManager.WebDemo) view.continueButton.GetComponentInChildren<UnityEngine.UI.Text>(true).SetLocalized("CONTINUE", "ПРОДОЛЖИТЬ");
        view.gameObject.SetActive(false);
        view.continueButton.onClick.AddListener(OnContinue);
        view.retryButton.onClick.AddListener(Reload);
    }
    private bool       _used;   // continue уже потрачен в этой попытке
    // Panel is a persistent prefab instance.

    private void OnEnable()  => GameManager.OnGameStateChanged += OnState;
    private void OnDisable() => GameManager.OnGameStateChanged -= OnState;

    // Пороги «есть прогресс» — окно continue не суём со старта в лоб (тюнить при желании).
    private const int   MinArtifacts = 1;
    private const int   MinCoins     = 3;
    private const float MinSeconds   = 10f;

    private void OnState(GameState s)
    {
        if (s != GameState.Fail) { HidePanel(); return; }
        // continue уже потрачен ИЛИ прогресса по уровню нет (только начал) → сразу сброс, без окна
        if (ClimbUp.Tutorial.TutorialPlayer.Active || _used || !HasProgress()) { Reload(); return; }
        ShowPanel();
    }

    private bool HasProgress()
    {
        var lm = LevelManager.Instance;
        if (lm == null) return false;
        return lm.ArtifactsCollected >= MinArtifacts
            || lm.CoinsThisRun       >= MinCoins
            || lm.ElapsedTime        >= MinSeconds;
    }

    // ─── Панель ──────────────────────────────────────────────────────────────
    private void ShowPanel() { view.gameObject.SetActive(true); view.transform.SetAsLastSibling(); }
    private void HidePanel() { if(view!=null) view.gameObject.SetActive(false); }
    // ─── Действия ────────────────────────────────────────────────────────────
    private void OnContinue()
    {
        HidePanel();
        var ads = AdsManager.Instance;
        if (ads != null) ads.ShowRewarded("continue", granted => { if (granted) DoRevive(); else Reload(); });
        else DoRevive(); // подстраховка (в Unity стаб всегда есть)
    }

    private void DoRevive()
    {
        _used = true;
        var playerGO = GameObject.FindWithTag("Player");
        var climb = playerGO != null ? playerGO.GetComponent<ClimbController>() : null;
        var fader = ScreenFader.Instance;
        Vector3 pos = LevelManager.Instance != null ? LevelManager.Instance.ReviveSpawnPosition
                    : (climb != null ? climb.BodyPosition : Vector3.zero);

        if (fader != null)
        {
            // Телепорт к чекпоинту ПОД затемнение — без некрасивого прыжка.
            fader.FadeThrough(
                atBlack: () =>
                {
                    GameManager.Instance?.SetState(GameState.Playing); // таймер снова идёт
                    if (climb != null) climb.Revive(pos);
                });
        }
        else
        {
            GameManager.Instance?.SetState(GameState.Playing);
            if (climb != null) climb.Revive(pos);
        }
    }

    private void Reload()
    {
        HidePanel();
        FindFirstObjectByType<SceneController>()?.ReloadCurrentScene();
    }

}
