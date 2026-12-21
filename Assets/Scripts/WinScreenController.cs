using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>Prefab-authored reward window. Animation never writes collection progress.</summary>
public class WinScreenController : MonoBehaviour
{
    [SerializeField] private RectTransform panelRT;
    [SerializeField] private GameObject overlayRoot;
    [SerializeField] private Graphic[] starTexts;
    [SerializeField] private Text coinsText, timeText, _artifactText;
    [SerializeField] private Button nextLevelBtn, menuBtn, doubleCoinsBtn;
    [SerializeField] private Text doubleCoinsLabel, adStatus;
    [SerializeField] private CollectionRewardView collection;
    [SerializeField] private GameObject[] hideOnWin;
    [SerializeField] WorldFinale finalePrefab;
    bool showFinale;
    private CoinRewardClaim bonus;
    private bool shown, animating;
    private Coroutine countAnimation;

    void Awake()
    {
        overlayRoot.SetActive(false);
        LevelManager.OnLevelCompleted+=Show;
        nextLevelBtn.onClick.AddListener(Next);
        menuBtn.onClick.AddListener(()=>FindFirstObjectByType<SceneController>()?.LoadMainMenu());
        doubleCoinsBtn.onClick.AddListener(DoubleCoins);
    }
    void Next()
    {
        if (!showFinale) { FindFirstObjectByType<SceneController>()?.LoadNextScene(); return; }
        if (bonus.Pending || !overlayRoot.activeSelf) return;
        StopAllCoroutines();
        var finale = Instantiate(finalePrefab, overlayRoot.transform.parent, false);
        overlayRoot.SetActive(false);
        finale.Show();
    }
    void OnDestroy() => LevelManager.OnLevelCompleted-=Show;
    private void Show(LevelResult result)
    {
        if(shown) return;
        shown=true;animating=true;
        bonus=new CoinRewardClaim(result.CoinsEarned);
        foreach(var go in hideOnWin)if(go!=null)go.SetActive(false);
        StartCoroutine(AfterCelebration(result));
    }

    IEnumerator AfterCelebration(LevelResult result)
    {
        var player = FindFirstObjectByType<ClimbController>();
        if (player && player.isActiveAndEnabled && player.visualRig && !player.IsBroken)
            yield return new WaitForSeconds(ClimbController.VictorySeconds);
        overlayRoot.transform.SetAsLastSibling();overlayRoot.SetActive(true);
        timeText.text=System.TimeSpan.FromSeconds(Mathf.Max(0,result.time)).ToString(@"mm\:ss");
        string keys = result.artifactsCollected+" / "+result.artifactsTotal;
        _artifactText.SetLocalized("KEYS  "+keys, "КЛЮЧИ  "+keys);
        for(int i=0;i<starTexts.Length;i++)
        {
            starTexts[i].color=i<result.stars ? Color.white : new Color(.3f,.4f,.56f,.6f);
            starTexts[i].transform.localScale=Vector3.zero;
        }
        coinsText.text="+0";
        adStatus.SetLocalized(RewardDetails(result, false), RewardDetails(result, true));
        collection.Prepare(result);UpdateButtons();
        showFinale = finalePrefab && WorldFinale.Qualifies(result);
        if (showFinale)
            nextLevelBtn.GetComponentInChildren<Text>(true).SetLocalized("WORLD SUMMARY  ›", "ИТОГИ МИРА  ›");
        else ShowWorldResult(result.levelIndex);
        yield return Present(result);
    }
    private static string RewardDetails(LevelResult result, bool ru)
    {
        if (result.finishBonus == 0 && result.starBonus == 0) return "";
        string text = (ru ? "Собрано " : "Collected ") + result.coinsCollected;
        if (result.finishBonus > 0) text += (ru ? "  •  Первый финиш +" : "  •  First clear +") + result.finishBonus;
        if (result.starBonus > 0) text += (ru ? "  •  Звёзды +" : "  •  Stars +") + result.starBonus;
        return text;
    }

    private void ShowWorldResult(int level)
    {
        var catalog = WorldCatalog.Instance;
        if (level >= LevelLoader.CampaignLevels)
            nextLevelBtn.GetComponentInChildren<Text>(true).SetLocalized("LEVELS", "К УРОВНЯМ");
        if (catalog == null || catalog.worlds.Length == 0) return;
        var world = catalog.worlds[catalog.IndexFor(level)];
        if (world.fullVersionOnly || level != world.firstLevel + world.levelCount - 1) return;

        int earned = 0, possible = 0;
        for (int i = world.firstLevel; i <= level; i++)
        {
            earned += SaveSystem.GetLevelStars(i);
            var prefab = Resources.Load<GameObject>($"{LevelLoader.ResourcesPath}/{LevelLoader.PrefabName(i)}");
            var config = prefab != null ? prefab.GetComponentInChildren<LevelConfig>(true) : null;
            possible += config != null ? Mathf.Max(1, config.TaskCount) : 1;
        }
        collection.rewardTitle.SetLocalized($"WORLD COMPLETE!  ·  {world.englishTitle}", $"МИР ПРОЙДЕН!  ·  {world.title}");
        collection.rewardSubtitle.SetLocalized($"WORLD STARS  {earned} / {possible}", $"ЗВЁЗДЫ МИРА  {earned} / {possible}");
    }
    IEnumerator Present(LevelResult result)
    {
        Vector2 rest=Vector2.zero;panelRT.anchoredPosition=new Vector2(0,-80);
        var group=panelRT.GetComponent<CanvasGroup>();group.alpha=0;
        float elapsed=0;
        while(elapsed<.45f)
        {
            elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/.45f);
            panelRT.anchoredPosition=Vector2.Lerp(new Vector2(0,-80),rest,1-Mathf.Pow(1-t,3));group.alpha=t;
            yield return null;
        }
        panelRT.anchoredPosition=rest;group.alpha=1;
        VFXManager.Instance?.PlayWinVFX();
        for(int i=0;i<starTexts.Length;i++)
        {
            elapsed=0;while(elapsed<.22f)
            {
                elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/.22f);
                starTexts[i].transform.localScale=Vector3.one*(1-Mathf.Pow(1-t,3)+.22f*Mathf.Sin(t*Mathf.PI));yield return null;
            }
            starTexts[i].transform.localScale=Vector3.one;
        }
        yield return CountCoins(0,Mathf.Max(0,result.CoinsEarned));
        yield return collection.Reveal();
        animating=false;UpdateButtons();
    }
    IEnumerator CountCoins(int from,int to)
    {
        float elapsed=0;while(elapsed<.5f)
        {
            elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/.5f);
            coinsText.text="+"+Mathf.RoundToInt(Mathf.Lerp(from,to,1-Mathf.Pow(1-t,3)));yield return null;
        }
        coinsText.text="+"+to;
    }
    void UpdateButtons()
    {
        bool pending=bonus!=null && bonus.Pending;
        nextLevelBtn.interactable=menuBtn.interactable=!pending;
        doubleCoinsBtn.interactable=!animating && bonus!=null && bonus.Amount>0 && !bonus.Claimed && !pending;
        if (bonus == null || bonus.Amount == 0) doubleCoinsLabel.SetLocalized("NO COINS TO DOUBLE", "НЕТ МОНЕТ ДЛЯ УДВОЕНИЯ");
        else if (bonus.Claimed) doubleCoinsLabel.SetLocalized("✓ COINS DOUBLED", "✓ МОНЕТЫ УДВОЕНЫ");
        else if (pending) doubleCoinsLabel.SetLocalized("WATCHING AD…", "ПРОСМОТР РЕКЛАМЫ…");
        else if (AdsManager.WebDemo) doubleCoinsLabel.SetLocalized("DOUBLE COINS", "УДВОИТЬ МОНЕТЫ");
        else doubleCoinsLabel.SetLocalized("×2 COINS  •  WATCH AD", "×2 МОНЕТЫ  •  РЕКЛАМА");
    }
    private void DoubleCoins()
    {
        if(animating || bonus==null) return;
        int token=bonus.Begin();if(token==0)return;
        UpdateButtons();adStatus.SetLocalized("", "");
        var claim=bonus;
        System.Action<bool> completed=granted=>
        {
            if(this==null || claim!=bonus || !claim.Pending) return;
            int extra=claim.Complete(token,granted);
            if(extra>0)
            {
                SaveSystem.Coins+=extra;GameManager.Instance?.NotifyCoinsChanged();
                if(countAnimation!=null)StopCoroutine(countAnimation);
                countAnimation=StartCoroutine(CountCoins(claim.Amount,claim.Amount*2));
                adStatus.SetLocalized($"Bonus: +{extra} coins!", $"Бонус +{extra} монет получен!");
            }
            else if(!granted)adStatus.SetLocalized("No reward this time. Try again.", "Награда не получена. Можно попробовать ещё раз.");
            UpdateButtons();
        };
        if(AdsManager.Instance==null)completed(false);
        else AdsManager.Instance.ShowRewarded("win_double_coins",completed);
    }
}
