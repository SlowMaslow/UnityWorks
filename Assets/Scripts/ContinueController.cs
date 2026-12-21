using System.Collections;
using UnityEngine;

public class ContinueController : MonoBehaviour
{
    [SerializeField] ContinueView view;
    bool used, busy;
    bool CanResume => !used && LevelManager.Instance != null && LevelManager.Instance.HasCheckpoint;

    void Awake()
    {
        view.gameObject.SetActive(false);
        view.continueButton.onClick.AddListener(Primary);
        view.retryButton.onClick.AddListener(() => Leave(false));
        view.menuButton.onClick.AddListener(() => Leave(true));
    }

    void OnEnable() => GameManager.OnGameStateChanged += OnState;
    void OnDisable()
    {
        GameManager.OnGameStateChanged -= OnState;
        StopAllCoroutines();
    }

    void OnState(GameState state)
    {
        StopAllCoroutines();
        busy = false;
        view.gameObject.SetActive(false);
        if (state == GameState.Fail) StartCoroutine(AfterImpact());
    }

    IEnumerator AfterImpact()
    {
        bool tutorial = ClimbUp.Tutorial.TutorialPlayer.Active;
        yield return new WaitForSecondsRealtime(.65f);
        if (tutorial) Leave(false);
        else view.Show(CanResume);
    }

    void Leave(bool menu)
    {
        if (busy) return;
        busy = true;
        var scenes = FindFirstObjectByType<SceneController>();
        if (menu) scenes.LoadMainMenu();
        else scenes.ReloadCurrentScene();
    }

    void Primary()
    {
        if (busy) return;
        if (!CanResume) { Leave(false); return; }
        busy = true;
        if (AdsManager.WebDemo || AdsManager.Instance == null) Reward(true);
        else AdsManager.Instance.ShowRewarded("continue", Reward);
    }

    void Reward(bool granted)
    {
        if (!this || !isActiveAndEnabled || !busy || used || GameManager.Instance.State != GameState.Fail) return;
        if (!granted) { busy = false; return; }
        var climb = FindFirstObjectByType<ClimbController>();
        if (!climb) { busy = false; return; }
        used = true;
        void Restore()
        {
            if (!this || !climb) return;
            climb.Revive(LevelManager.Instance.ReviveSpawnPosition);
            GameManager.Instance.SetState(GameState.Playing);
        }
        if (ScreenFader.Instance) ScreenFader.Instance.FadeThrough(Restore);
        else Restore();
    }
}
