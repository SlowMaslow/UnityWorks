using UnityEngine;
using UnityEngine.UI;

/// <summary>Task stars distinguish saved rewards from unsaved run progress.</summary>
public class StarHUDController : MonoBehaviour
{
    [SerializeField] private Graphic[] starTexts;
    [SerializeField] private Text[] taskTexts;
    [SerializeField] private Text[] statusTexts;
    [SerializeField] private GameObject[] cards;
    [SerializeField] private Color earnedColor = new Color(1f,.79f,.33f);
    [SerializeField] private Color readyColor = new Color(.33f,.84f,.76f);
    [SerializeField] private Color pendingColor = new Color(.65f,.75f,.88f);
    [SerializeField] private Color missedColor = new Color(1f,.48f,.47f);
    public enum State { Earned, Ready, Pending, Missed }
    public static State Evaluate(LevelConfig.StarTask task, int savedMask, int collected, int total, float elapsed)
    {
        if ((savedMask & (1 << (int)task.type)) != 0) return State.Earned;
        if (task.type == LevelConfig.StarTaskType.CollectAllArtifacts && total > 0 && collected >= total) return State.Ready;
        if (task.type == LevelConfig.StarTaskType.BeatTime && elapsed > task.timeThreshold) return State.Missed;
        return State.Pending;
    }
    public RectTransform KeyCard(LevelConfig config, out RectTransform star)
    {
        star = null;
        if (!config) return null;
        for (int i = 0; i < cards.Length && i < config.TaskCount; i++)
            if (config.Tasks[i].type == LevelConfig.StarTaskType.CollectAllArtifacts)
            {
                star = starTexts[i].rectTransform;
                return (RectTransform)cards[i].transform;
            }
        return null;
    }

    int previousSecond = -1, previousKeys = -1;
    bool[] expired;

    void OnEnable()
    {
        GameLanguage.Changed += Invalidate;
        Invalidate();
    }
    void OnDisable() => GameLanguage.Changed -= Invalidate;
    void Invalidate() => previousSecond = -1;

    void LateUpdate()
    {
        var lm = LevelManager.Instance;
        if (!lm || lm.CurrentLevelIndex < 1) return;
        var cfg = lm.Config;
        int count = cfg && cfg.TaskCount > 0 ? cfg.TaskCount : 1;
        int second = Mathf.FloorToInt(lm.ElapsedTime);
        bool dirty = previousSecond != second || previousKeys != lm.ArtifactsCollected;
        if (expired == null) expired = new bool[cards.Length];
        // Catch the precise threshold even between two whole-second HUD ticks.
        for (int i = 0; cfg && i < cards.Length && i < cfg.TaskCount; i++)
        {
            var task = cfg.Tasks[i];
            bool late = task.type == LevelConfig.StarTaskType.BeatTime && lm.ElapsedTime > task.timeThreshold;
            dirty |= expired[i] != late;
            expired[i] = late;
        }
        if (!dirty) return;
        previousSecond = second;
        previousKeys = lm.ArtifactsCollected;
        int saved = SaveSystem.GetLevelTaskMask(lm.CurrentLevelIndex);
        bool ru = GameLanguage.Russian;
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].SetActive(i < count);
            if (i >= count) continue;
            var task = cfg && cfg.TaskCount > 0 ? cfg.Tasks[i]
                : new LevelConfig.StarTask { type = LevelConfig.StarTaskType.Complete };
            var state = Evaluate(task, saved, lm.ArtifactsCollected, lm.ArtifactsTotal, lm.ElapsedTime);
            bool earned = state == State.Earned;
            bool keys = task.type == LevelConfig.StarTaskType.CollectAllArtifacts;
            bool timer = task.type == LevelConfig.StarTaskType.BeatTime;
            int left = Mathf.CeilToInt(Mathf.Max(0, task.timeThreshold - lm.ElapsedTime));
            bool urgent = timer && state == State.Pending && left <= 10;

            starTexts[i].color = earned ? Color.white : state == State.Ready ? readyColor
                : state == State.Missed ? missedColor : new Color(.42f,.52f,.68f,.65f);
            taskTexts[i].text = keys ? (ru ? "КЛЮЧИ" : "KEYS")
                : timer ? (ru ? "ЗА " : "IN ") + Mathf.RoundToInt(task.timeThreshold) + (ru ? " С" : " S")
                : (ru ? "ФИНИШ" : "FINISH");
            statusTexts[i].color = earned ? earnedColor : state == State.Ready ? readyColor
                : state == State.Missed || urgent ? missedColor : pendingColor;
            statusTexts[i].text = keys ? $"{lm.ArtifactsCollected} / {lm.ArtifactsTotal}"
                : earned ? (ru ? "Получена" : "Earned")
                : state == State.Missed ? (ru ? "Время вышло" : "Time’s up")
                : timer ? $"{left / 60:00}:{left % 60:00}"
                : (ru ? "К флагу" : "Reach flag");
        }
    }
}
