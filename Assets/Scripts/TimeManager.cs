using UnityEngine;
using UnityEngine.UI;

public class TimeManager : MonoBehaviour
{
    [SerializeField] private Text UITimer;
    public enum Phase { Running, Tutorial, Paused, Won, Lost }
    public Phase State { get; private set; }
    public bool Running => State == Phase.Running;
    public int Centiseconds { get; private set; }
    private int ticks;
    private LevelLimits limits;

    private void Awake()
    {
        limits = FindFirstObjectByType<LevelLimits>();
        Time.timeScale = 1f;
        UITimer.text = "0.00 sec";
    }

    private void FixedUpdate()
    {
        if (!Running) return;
        Centiseconds = Mathf.RoundToInt(++ticks * Time.fixedDeltaTime * 100f);
        if (!ToyBoard.Practice && Centiseconds > LevelLimits.Hundredths(limits.Bronze))
        {
            Centiseconds = LevelLimits.Hundredths(limits.Bronze);
            State = Phase.Lost;
            limits.ShowFailure();
        }
    }

    private void LateUpdate()
    {
        if (ticks > 0 && ticks != displayedTicks)
        {
            displayedTicks = ticks;
            UITimer.text = $"{Centiseconds / 100f:0.00} sec";
        }
    }
    private int displayedTicks;

    public void ShowTutorial()
    {
        if (!Running) return;
        State = Phase.Tutorial;
        Time.timeScale = 0f;
    }

    public void DismissTutorial()
    {
        if (State != Phase.Tutorial) return;
        State = Phase.Running;
        Time.timeScale = 1f;
    }

    public void SetPaused(bool paused)
    {
        if (State != Phase.Running && State != Phase.Paused) return;
        State = paused ? Phase.Paused : Phase.Running;
        Time.timeScale = paused ? 0f : 1f;
    }

    public bool TryWin()
    {
        if (!Running) return false;
        State = Phase.Won;
        return true;
    }

    private void OnDestroy() => Time.timeScale = 1f;
}
