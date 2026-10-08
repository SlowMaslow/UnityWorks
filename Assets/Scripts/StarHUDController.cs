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
    void LateUpdate()
    {
        var lm = LevelManager.Instance;
        if (lm == null || lm.CurrentLevelIndex < 1) return;
        int count = lm.Config != null && lm.Config.TaskCount > 0 ? lm.Config.TaskCount : 1;
        int saved = SaveSystem.GetLevelTaskMask(lm.CurrentLevelIndex);
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].SetActive(i < count);
            if (i >= count) continue;
            var task = lm.Config != null && lm.Config.TaskCount > 0 ? lm.Config.Tasks[i]
                : new LevelConfig.StarTask { type = LevelConfig.StarTaskType.Complete };
            var state = Evaluate(task, saved, lm.ArtifactsCollected, lm.ArtifactsTotal, lm.ElapsedTime);
            Color color = state == State.Earned ? earnedColor : state == State.Ready ? readyColor
                : state == State.Missed ? missedColor : pendingColor;
            if(starTexts[i] is Text legacy) legacy.text = state == State.Earned || state == State.Ready ? "★" : "☆";
            starTexts[i].color = state == State.Earned || state == State.Ready ? Color.white : new Color(.3f,.4f,.56f,.6f);
            statusTexts[i].color = color;
            taskTexts[i].text = task.type == LevelConfig.StarTaskType.Complete ? "ФИНИШ"
                : task.type == LevelConfig.StarTaskType.CollectAllArtifacts ? "ВСЕ КЛЮЧИ"
                : "ЗА " + Mathf.RoundToInt(task.timeThreshold) + " СЕК";
            statusTexts[i].text = state == State.Earned ? "✓ Заработана"
                : state == State.Ready ? "✓ На финише"
                : state == State.Missed ? "× Время вышло"
                : task.type == LevelConfig.StarTaskType.CollectAllArtifacts ? lm.ArtifactsCollected + " / " + lm.ArtifactsTotal
                : task.type == LevelConfig.StarTaskType.BeatTime ? "Осталось " + Mathf.CeilToInt(Mathf.Max(0, task.timeThreshold-lm.ElapsedTime)) + " с"
                : "Дойди до цели";
        }
    }
}
