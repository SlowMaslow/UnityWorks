using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class BotLoadingView : MonoBehaviour
{
    public Text tip, percentage;
    public RectTransform fill;
    public Button cancel;
    public LoadingArtwork[] artworks;
    [Min(1)] public float artworkHoldSeconds = 7;
    [Min(.1f)] public float artworkFadeSeconds = 1.2f;
    [Min(2)] public float tipHoldSeconds = 5;
    [TextArea] public string[] gameplayTips = {
        "Чередуй руки, чтобы двигаться быстрее.",
        "Собери все ключи, чтобы пополнить коллекцию.",
        "Для звезды за время собирать ключи необязательно.",
        "Следи за кнопками — они меняют доступный путь.",
        "Монеты пригодятся для новых предметов в гардеробе.",
        "Ищи короткий путь: у уровня может быть несколько маршрутов."
    };
    [TextArea] public string[] englishTips = {
        "Alternate hands to climb faster.",
        "Collect keys to reveal the hidden picture.",
        "You can earn the time star without collecting any keys.",
        "Watch for switches. They can open new paths.",
        "Spend coins on new outfits in the wardrobe.",
        "Look for shortcuts. There's more than one way up."
    };
    public event Action Canceled;
    private float progress;
    private int currentArtwork, incomingArtwork = -1;
    private float artworkClock;
    private float tipClock;
    private int firstTip, shownTip = -1;
    private void Awake() => cancel.onClick.AddListener(() => Canceled?.Invoke());
    public void Present(int level)
    {
        progress = 0;
        tipClock = 0; shownTip = -1;
        firstTip = Mathf.Max(0, level - 1);
        if (tip && gameplayTips.Length > 0) ShowTip(firstTip % gameplayTips.Length);
        var catalog = WorldCatalog.Instance;
        ShowArtwork(catalog != null ? catalog.IndexFor(level) : 0);
        SetProgress(0, "Изучаем уровень");
    }
    public void ShowArtwork(int index)
    {
        if (artworks == null || artworks.Length == 0) return;
        currentArtwork = Mathf.Clamp(index, 0, artworks.Length - 1);
        incomingArtwork = -1; artworkClock = 0;
        for (int i = 0; i < artworks.Length; i++)
        {
            artworks[i].gameObject.SetActive(i == currentArtwork);
            artworks[i].visibility.alpha = i == currentArtwork ? 1 : 0;
        }
        artworks[currentArtwork].transform.SetAsLastSibling();
    }
    public void SetProgress(float value, string message)
    {
        progress = Mathf.Max(progress, Mathf.Clamp01(value));
        percentage.text = Mathf.FloorToInt(progress * 100) + "%";
        fill.anchorMax = new Vector2(progress, 1);
        fill.gameObject.SetActive(progress > 0);
    }
    void ShowTip(int index)
    {
        tip.SetLocalized(index < englishTips.Length ? englishTips[index] : null, gameplayTips[index]);
        shownTip = index;
    }

    private void Update()
    {
        if (artworks != null && artworks.Length > 1)
        {
            artworkClock += Time.unscaledDeltaTime;
            if (incomingArtwork < 0 && artworkClock >= artworkHoldSeconds)
            {
                incomingArtwork = (currentArtwork + 1) % artworks.Length;
                var next = artworks[incomingArtwork];
                next.visibility.alpha = 0;
                next.gameObject.SetActive(true);
                next.transform.SetAsLastSibling();
                artworkClock = 0;
            }
            if (incomingArtwork >= 0)
            {
                // Fade the incoming opaque scene over the outgoing scene to avoid a dark dip.
                artworks[incomingArtwork].visibility.alpha = Mathf.SmoothStep(0, 1, artworkClock / artworkFadeSeconds);
                if (artworkClock >= artworkFadeSeconds)
                {
                    artworks[currentArtwork].visibility.alpha = 0;
                    artworks[currentArtwork].gameObject.SetActive(false);
                    currentArtwork = incomingArtwork; incomingArtwork = -1; artworkClock = 0;
                }
            }
        }
        if (tip != null && gameplayTips != null && gameplayTips.Length > 0)
        {
            tipClock += Time.unscaledDeltaTime;
            float hold = Mathf.Max(2, tipHoldSeconds);
            int index = (firstTip + Mathf.FloorToInt(tipClock / hold)) % gameplayTips.Length;
            if (index != shownTip) ShowTip(index);
            float phase = tipClock % hold;
            var color = tip.color;
            color.a = Mathf.Clamp01(Mathf.Min(phase, hold - phase) / .35f);
            tip.color = color;
        }
    }
}
