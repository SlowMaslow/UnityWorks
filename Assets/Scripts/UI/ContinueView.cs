using UnityEngine;
using UnityEngine.UI;

public sealed class ContinueView : MonoBehaviour
{
    public Text badge, stats, message;
    public RectTransform coins, keys;
    public Text coinCount, keyCount;
    public Button continueButton, retryButton, menuButton;

    public void Show(bool resume)
    {
        switch (Time.frameCount % 3)
        {
            case 0: badge.SetLocalized("GRAVITY WINS", "ГРАВИТАЦИЯ ПОБЕДИЛА"); break;
            case 1: badge.SetLocalized("LOST YOUR GRIP!", "СОРВАЛСЯ!"); break;
            default: badge.SetLocalized("BACK TO EARTH!", "С ВОЗВРАЩЕНИЕМ НА ЗЕМЛЮ!"); break;
        }
        var level = LevelManager.Instance;
        int t = Mathf.FloorToInt(level.ElapsedTime);
        var time = $"{t / 60:00}:{t % 60:00}";
        var run = $"{level.CurrentLevelIndex:00}   •   {time}";
        stats.SetLocalized($"LEVEL {run}", $"УРОВЕНЬ {run}");

        int gold = level.CoinsThisRun, found = level.ArtifactsCollected;
        bool loot = gold > 0 || found > 0;
        bool both = gold > 0 && found > 0;
        coins.gameObject.SetActive(gold > 0);
        keys.gameObject.SetActive(found > 0);
        coins.anchoredPosition = new Vector2(both ? -101 : 0, 3);
        keys.anchoredPosition = new Vector2(both ? 101 : 0, 3);
        coinCount.text = gold.ToString();
        keyCount.text = found.ToString();
        if (loot && resume)
            message.SetLocalized("QUIT OR RESTART AND LOSE", "ПРИ ВЫХОДЕ ИЛИ ПОВТОРЕ ВЫ ПОТЕРЯЕТЕ");
        else if (loot)
            message.SetLocalized("LOST THIS RUN", "ПОТЕРЯНО ЗА ПОПЫТКУ");
        else if (resume)
            message.SetLocalized("Checkpoint reached!", "Чекпоинт активирован!");
        else
            message.SetLocalized("Ready for another climb?", "Ещё одну попытку?");
        message.color = loot ? new Color(1f,.55f,.49f) : new Color(.33f,.84f,.76f);
        message.rectTransform.anchoredPosition = new Vector2(0, loot ? 64 : 15);
        var main = continueButton.GetComponentInChildren<Text>(true);
        if (!resume) main.SetLocalized("TRY AGAIN", "ЕЩЁ РАЗ");
        else if (loot && AdsManager.WebDemo) main.SetLocalized("KEEP LOOT & CONTINUE", "СОХРАНИТЬ И ПРОДОЛЖИТЬ");
        else if (loot) main.SetLocalized("KEEP LOOT & CONTINUE • AD", "СОХРАНИТЬ И ПРОДОЛЖИТЬ • РЕКЛАМА");
        else if (AdsManager.WebDemo) main.SetLocalized("FROM CHECKPOINT", "С ЧЕКПОИНТА");
        else main.SetLocalized("FROM CHECKPOINT • AD", "С ЧЕКПОИНТА • РЕКЛАМА");
        retryButton.gameObject.SetActive(resume);
        retryButton.GetComponentInChildren<Text>(true).SetLocalized("RESTART", "ЗАНОВО");
        menuButton.GetComponentInChildren<Text>(true).SetLocalized("MENU", "В МЕНЮ");
        var menu = (RectTransform)menuButton.transform;
        var retry = (RectTransform)retryButton.transform;
        menu.anchoredPosition = new Vector2(resume ? -retry.anchoredPosition.x : 0, retry.anchoredPosition.y);

        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        if (loot) StartCoroutine(Reveal(both));
    }

    System.Collections.IEnumerator Reveal(bool both)
    {
        for (float t = 0; t < .55f; t += Time.unscaledDeltaTime)
        {
            coins.localScale = Pop(t - .12f);
            keys.localScale = Pop(t - (both ? .21f : .12f));
            yield return null;
        }
        coins.localScale = keys.localScale = Vector3.one;
    }

    static Vector3 Pop(float t)
    {
        float u = Mathf.Clamp01(t / .3f) - 1;
        return Vector3.one * (1 + u * u * (2.5f * u + 1.5f));
    }
}
