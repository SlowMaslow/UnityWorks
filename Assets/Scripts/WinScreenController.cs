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
    private CoinRewardClaim bonus;
    private bool shown, animating;
    private Coroutine countAnimation;

    void Awake()
    {
        overlayRoot.SetActive(false);
        LevelManager.OnLevelCompleted+=Show;
        nextLevelBtn.onClick.AddListener(()=>FindFirstObjectByType<SceneController>()?.LoadNextScene());
        menuBtn.onClick.AddListener(()=>FindFirstObjectByType<SceneController>()?.LoadMainMenu());
        doubleCoinsBtn.onClick.AddListener(DoubleCoins);
    }
    void OnDestroy() => LevelManager.OnLevelCompleted-=Show;
    private void Show(LevelResult result)
    {
        if(shown) return;
        shown=true;animating=true;
        bonus=new CoinRewardClaim(result.coinsCollected);
        foreach(var go in hideOnWin)if(go!=null)go.SetActive(false);
        overlayRoot.transform.SetAsLastSibling();overlayRoot.SetActive(true);
        timeText.text=System.TimeSpan.FromSeconds(Mathf.Max(0,result.time)).ToString(@"mm\:ss");
        _artifactText.text="КЛЮЧИ  "+result.artifactsCollected+" / "+result.artifactsTotal;
        for(int i=0;i<starTexts.Length;i++)
        {
            starTexts[i].color=i<result.stars ? Color.white : new Color(.3f,.4f,.56f,.6f);
            starTexts[i].transform.localScale=Vector3.zero;
        }
        coinsText.text="+0";adStatus.text="";
        collection.Prepare(result);UpdateButtons();
        StartCoroutine(Present(result));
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
        yield return CountCoins(0,Mathf.Max(0,result.coinsCollected));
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
        doubleCoinsLabel.text=bonus==null || bonus.Amount==0 ? "НЕТ МОНЕТ ДЛЯ УДВОЕНИЯ" : bonus.Claimed ? "✓ МОНЕТЫ УДВОЕНЫ" : pending ? "ПРОСМОТР РЕКЛАМЫ…" : "×2 МОНЕТЫ  •  РЕКЛАМА";
    }
    private void DoubleCoins()
    {
        if(animating || bonus==null) return;
        int token=bonus.Begin();if(token==0)return;
        UpdateButtons();adStatus.text="";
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
                adStatus.text="Бонус +"+extra+" монет получен!";
            }
            else if(!granted)adStatus.text="Награда не получена. Можно попробовать ещё раз.";
            UpdateButtons();
        };
        if(AdsManager.Instance==null)completed(false);
        else AdsManager.Instance.ShowRewarded("win_double_coins",completed);
    }
}
