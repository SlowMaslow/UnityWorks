using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public sealed class WorldFinale : MonoBehaviour
{
    public Text title, subtitle, stars, keys, upcoming, hint;
    public Image[] art;
    public Text[] captions;
    public Button replay, levels, menu;
    public Image secretFrame, secretHero;
    public GameObject mysteryMark;
    public CanvasGroup content;
    int target;
    bool leaving;

    public static bool Qualifies(LevelResult result)
    {
        var c = WorldCatalog.Instance;
        if (!c || c.worlds.Length == 0) return false;
        var first = c.worlds[0];
        int last = first.firstLevel + first.levelCount - 1;
        if (first.fullVersionOnly || result.levelIndex < first.firstLevel || result.levelIndex > last) return false;
        if (result.levelIndex == last) return true;
        if (SaveSystem.GetLevelStars(last) == 0) return false;
        if (result.secretPackJustUnlocked) return true;
        if (result.newTasksMask == 0 || !ArtifactCatalog.PackComplete) return false;
        for (int i = first.firstLevel; i <= last; i++)
            if (SaveSystem.GetLevelStars(i) < StarCount(i)) return false;
        return true;
    }

    static int StarCount(int index)
    {
        var prefab = Resources.Load<GameObject>($"{LevelLoader.ResourcesPath}/{LevelLoader.PrefabName(index)}");
        var cfg = prefab ? prefab.GetComponentInChildren<LevelConfig>(true) : null;
        return cfg ? Mathf.Max(1, cfg.TaskCount) : 1;
    }

    public void Show()
    {
        var c = WorldCatalog.Instance;
        var world = c.worlds[0];
        target = 0;
        int earned = 0, possible = 0, bestScore = 0;
        bool prioritizeKeys = !SaveSystem.SecretPackUnlocked && !ArtifactCatalog.PackComplete;
        bool targetingKeys = false;
        for (int i = world.firstLevel; i < world.firstLevel + world.levelCount; i++)
        {
            int total = StarCount(i);
            int have = Mathf.Min(total, SaveSystem.GetLevelStars(i));
            earned += have;
            possible += total;
            int missingKeys = Mathf.Max(0, ArtifactCatalog.TotalOn(i) - SaveSystem.GetLevelArtifacts(i));
            int score = total - have + missingKeys;
            if (i > LevelLoader.LastCampaignLevel) continue;
            bool hasKeys = prioritizeKeys && missingKeys > 0;
            if (targetingKeys && !hasKeys) continue;
            if (targetingKeys == hasKeys && score <= bestScore) continue;
            targetingKeys = hasKeys;
            bestScore = score;
            target = i;
        }
        Present(c, earned, possible, ArtifactCatalog.PackCollected, ArtifactCatalog.PackTotal, target);
    }

    void Present(WorldCatalog c, int earned, int possible, int collected, int total, int suggested)
    {
        target = suggested;
        bool secret = SaveSystem.SecretPackUnlocked || (total > 0 && collected >= total);
        var first = c.worlds[0];
        bool perfect = total > 0 && collected >= total && earned == possible;
        if (perfect) title.SetLocalized("PERFECT CLIMB!", "ВСЕ ВЕРШИНЫ ВЗЯТЫ!");
        else title.SetLocalized(secret ? "COLLECTION COMPLETE!" : "WORLD 1 COMPLETE!",
                           secret ? "КОЛЛЕКЦИЯ СОБРАНА!" : "ПЕРВЫЙ МИР ПРОЙДЕН!");
        int cleared = 0, timed = 0;
        double seconds = 0;
        for (int i = first.firstLevel; i < first.firstLevel + first.levelCount; i++)
        {
            if (SaveSystem.GetLevelStars(i) == 0) continue;
            cleared++;
            float best = SaveSystem.GetLevelBestTime(i);
            if (!(best > 0 && best < float.MaxValue)) continue;
            seconds += best;
            timed++;
        }
        int sum = (int)System.Math.Floor(seconds);
        string time = $"{sum / 60:00}:{sum % 60:00}";
        string progress = $"{cleared}/{first.levelCount}";
        subtitle.SetLocalized($"{first.englishTitle}  •  {progress}" + (timed == first.levelCount ? $"  •  BEST TIMES COMBINED {time}" : ""),
                              $"{first.title}  •  {progress}" + (timed == first.levelCount ? $"  •  СУММА РЕКОРДОВ {time}" : ""));
        stars.text = $"{earned} / {possible}";
        keys.text = $"{collected} / {total}";
        upcoming.SetLocalized("IN THE FULL GAME", "В ПОЛНОЙ ВЕРСИИ ИГРЫ");
        var desert = c.worlds.Length > 1 ? c.worlds[1] : null;
        art[0].sprite = desert?.previewArt;
        captions[0].SetLocalized(desert?.englishTitle, desert?.title);
        art[1].sprite = c.volcanoArt;
        captions[1].SetLocalized("VOLCANO", "ВУЛКАН");
        art[2].sprite = c.SecretPreview(secret);
        art[2].preserveAspect = secret;
        mysteryMark.SetActive(!secret);
        secretHero.gameObject.SetActive(secret);
        secretHero.color = Color.clear;
        captions[2].SetLocalized("SECRET WORLD", "СЕКРЕТНЫЙ МИР");
        secretFrame.gameObject.SetActive(secret);
        if (secret) captions[2].color = new Color(1,.8f,.3f);
        if (perfect)
            hint.SetLocalized("Every star. Every key. Thanks for playing Climb Up!",
                              "Все звёзды и ключи собраны. Спасибо за игру!");
        else if (target > 0 && ArtifactCatalog.TotalOn(target) > SaveSystem.GetLevelArtifacts(target))
            hint.SetLocalized($"Level {target:00} · Collect all keys in one run to complete the picture.",
                              $"Уровень {target:00} · Собери все ключи за один заход для коллекции.");
        else if (target > 0 && (SaveSystem.GetLevelTaskMask(target) & (1 << (int)LevelConfig.StarTaskType.BeatTime)) == 0)
            hint.SetLocalized($"Level {target:00} · Beat the clock for the missing star.",
                              $"Уровень {target:00} · Уложись в лимит времени, чтобы получить звезду.");
        else
            hint.SetLocalized("Thanks for playing Climb Up!", "Спасибо за игру!");
        replay.gameObject.SetActive(target > 0);
        replay.GetComponentInChildren<Text>(true).SetLocalized($"REPLAY LEVEL {target:00}", $"ПЕРЕИГРАТЬ УРОВЕНЬ {target:00}");
        levels.GetComponentInChildren<Text>().SetLocalized("LEVELS","К УРОВНЯМ");
        menu.GetComponentInChildren<Text>().SetLocalized("MENU","В МЕНЮ");
        if (target == 0)
        {
            ((RectTransform)levels.transform).anchoredPosition = new Vector2(-110,-228);
            ((RectTransform)menu.transform).anchoredPosition = new Vector2(110,-228);
        }
        replay.onClick.AddListener(() => Return(true, target));
        levels.onClick.AddListener(() => Return(true, 0));
        menu.onClick.AddListener(() => Return(false, 0));
        StartCoroutine(Reveal(secret));
    }

    IEnumerator Reveal(bool secret)
    {

        VFXManager.Instance?.PlayWinVFX();
        for (float t=0; t<1.3f; t+=Time.unscaledDeltaTime)
        {
            content.alpha = Mathf.Clamp01(t*4);
            for (int i=0; i<art.Length; i++)
            {
                float u = Mathf.Clamp01((t-.12f-i*.14f)/.38f);
                art[i].transform.parent.localScale = Vector3.one * (Mathf.SmoothStep(0,1,u)+.09f*Mathf.Sin(u*Mathf.PI));
            }
            float reveal = secret ? Mathf.SmoothStep(0,1,(t-.68f)/.46f) : 0;
            if (secret)
            {
                art[2].color = Color.Lerp(new Color(.22f,.28f,.47f),Color.white,reveal);
                secretFrame.color = new Color(1,.78f,.24f,reveal);
                secretHero.color = new Color(1,1,1,reveal);
            }
            yield return null;
        }
        content.alpha = 1;
        foreach (var image in art) image.transform.parent.localScale = Vector3.one;
        if (secret) { secretHero.color = Color.white; art[2].color = Color.white; secretFrame.color = new Color(1,.78f,.24f); }
    }

    void Return(bool showLevels, int level)
    {
        if (leaving) return;
        leaving = true;
        LevelLoader.ShowLevelsOnReturn = showLevels;
        LevelLoader.DetailOnReturn = level;
        FindFirstObjectByType<SceneController>().LoadMainMenu();
    }
}
