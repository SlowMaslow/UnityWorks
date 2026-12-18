using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Independent module selection in six wardrobe slots.</summary>
public class SkinShopController : MonoBehaviour
{
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Transform cardContainer;
    [SerializeField] private SkinCardView cardTemplate;
    [SerializeField] private Text coinsLabel;
    private readonly List<(SkinAccessory item, SkinCardView card)> cards = new();
    [SerializeField] private Button[] tabs;
    private static readonly string[] labelsEn = { "HEAD", "FACE", "GLASSES", "TOPS", "BOTTOMS", "SHOES" };
    private static readonly string[] labels = { "ГОЛОВА", "ЛИЦО", "ОЧКИ", "ВЕРХ", "НИЗ", "ОБУВЬ" };
    private readonly SkinAccessorySlot[] slotOrder = { SkinAccessorySlot.Headwear, SkinAccessorySlot.Head, SkinAccessorySlot.Glasses, SkinAccessorySlot.Outerwear, SkinAccessorySlot.Pants, SkinAccessorySlot.Footwear };
    private SkinAccessorySlot activeSlot;
    [SerializeField] private Text statusLabel;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] WardrobePreview preview;
    [SerializeField] Button apply, reset;
    [SerializeField] Text applyLabel;
    [System.NonSerialized] private bool built;
    private long confirmedCost = -1;

    private void Awake() { if (panelRoot != null) panelRoot.SetActive(false); }
    private void OnEnable()
    {
        SaveSystem.AccessoriesChanged += Refresh;
        GameManager.OnCoinsChanged += OnCoinsChanged;
    }
    private void OnDisable()
    {
        if (panelRoot) panelRoot.SetActive(false);
        foreach (var entry in cards)
            if (entry.card) Destroy(entry.card.gameObject);
        cards.Clear();
        SaveSystem.AccessoriesChanged -= Refresh;
        GameManager.OnCoinsChanged -= OnCoinsChanged;
    }
    private void OnCoinsChanged(int _) => Refresh();
    public void Open()
    {
        panelRoot.SetActive(true);
        preview.Restore();
        confirmedCost = -1;
        if (!built)
        {
            apply.onClick.AddListener(Apply);
            reset.onClick.AddListener(() => { preview.Restore(); confirmedCost = -1; Refresh(); });
            int first = -1;
            for (int i = 0; i < tabs.Length; i++)
            {
                var slot = slotOrder[i];
                bool available = SkinAccessoryDatabase.Instance.GetSlot(slot).Length > 0;
                tabs[i].gameObject.SetActive(available);
                if (!available) continue;
                if (first < 0) first = i;
                tabs[i].onClick.AddListener(() => SelectSlot(slot));
            }
            built = true;
            activeSlot = slotOrder[Mathf.Max(0, first)];
        }
        SelectSlot(activeSlot);
    }
    public void Close() => ArcadeWindow.Close(panelRoot);
    public void SelectSlot(SkinAccessorySlot slot)
    {
        if (!built || (int)slot < 0 || (int)slot >= SkinWardrobe.SlotCount) return;
        confirmedCost = -1;
        activeSlot = slot;
        preview.Focus(slot);
        foreach (var entry in cards)
        {
            entry.card.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(entry.card.gameObject); else DestroyImmediate(entry.card.gameObject);
        }
        cards.Clear();
        AddCard(null);
        foreach (var item in SkinAccessoryDatabase.Instance.GetSlot(slot)) AddCard(item);

        if (scroll != null)
        {
            scroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.verticalNormalizedPosition = 1;
        }
        Refresh();
    }

    private void AddCard(SkinAccessory item)
    {
        var card = Instantiate(cardTemplate, cardContainer); card.gameObject.SetActive(true);
        card.name = item == null ? "EmptySlot" : item.accessoryId;
        card.GetComponent<ArcadeButtonMotion>()?.Reveal(cards.Count);
        if (card.preview != null)
        {
            card.preview.sprite = item != null ? item.previewSprite : SkinAccessoryDatabase.Instance.GetBasePreview(activeSlot);
            card.preview.preserveAspect = true; card.preview.raycastTarget = false;
        }
        if (card.nameLabel != null) card.nameLabel.SetLocalized(item ? item.englishName : activeSlot switch
        {
            SkinAccessorySlot.Head => "No accessory",
            SkinAccessorySlot.Glasses => "No glasses",
            SkinAccessorySlot.Headwear => "Bald",
            SkinAccessorySlot.Outerwear => "No shirt",
            SkinAccessorySlot.Pants => "Basic shorts",
            SkinAccessorySlot.Footwear => "Barefoot",
            _ => "None"
        }, item ? item.displayName : activeSlot switch
        {
            SkinAccessorySlot.Head => "Без аксессуара",
            SkinAccessorySlot.Glasses => "Без очков",
            SkinAccessorySlot.Headwear => "Без причёски",
            SkinAccessorySlot.Outerwear => "Без верха",
            SkinAccessorySlot.Pants => "Базовые шорты",
            SkinAccessorySlot.Footwear => "Босиком",
            _ => "Без предмета"
        });
        if (card.selectedFrame != null)
            foreach (var graphic in card.selectedFrame.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
        if (card.actionButton != null)
        {
            card.actionButton.onClick = new Button.ButtonClickedEvent();
            card.actionButton.onClick.AddListener(() => OnCardClicked(item));
        }
        card.GetComponent<Button>().onClick.AddListener(() => OnCardClicked(item));
        cards.Add((item, card));
    }

    private void OnCardClicked(SkinAccessory item)
    {
        confirmedCost = -1;
        if (!preview.TryOn(activeSlot, item))
        {
            Refresh();
            statusLabel.SetLocalized("This item doesn't fit this outfit", "Эта вещь не подходит к образу");
            return;
        }
        Refresh();
    }

    private long Cost(out bool changed)
    {
        changed = false;
        long cost = 0;
        foreach (var slot in slotOrder)
        {
            var item = preview.Actor.GetEquipped(slot);
            if (item != preview.Original(slot)) changed = true;
            if (item && !AccessoryShop.IsOwned(item)) cost += item.price;
        }
        return cost;
    }

    private void Apply()
    {
        long cost = Cost(out bool changed);
        if (!changed || cost > SaveSystem.Coins) { Refresh(); return; }
        if (cost > 0 && confirmedCost != cost) { confirmedCost = cost; Refresh(); return; }
        confirmedCost = -1;
        bool saved = SaveSystem.TrySaveOutfit(preview, cost);
        Refresh();
        if (saved) { preview.Restore(); Refresh(); }
        statusLabel.SetLocalized(saved ? "Outfit saved" : "Couldn't save outfit", saved ? "Образ сохранён" : "Не удалось сохранить образ");
    }

    private void Refresh()
    {
        coinsLabel.text = SaveSystem.Coins.ToString();
        if (!built || !panelRoot.activeInHierarchy) return;
        var selected = preview.Actor.GetEquipped(activeSlot);
        for (int i = 0; i < tabs.Length; i++)
        {
            bool current = slotOrder[i] == activeSlot;
            tabs[i].interactable = !current;
            var text = tabs[i].GetComponentInChildren<Text>(true);
            text.SetLocalized(labelsEn[i], labels[i]);
            text.color = current ? new Color(.07f,.13f,.24f) : Color.white;
        }
        foreach (var (item, card) in cards)
        {
            bool chosen = selected == item;
            card.selectedFrame.SetActive(chosen);
            bool forSale = item && !AccessoryShop.IsOwned(item);
            card.actionLabel.SetLocalized(chosen ? "EQUIPPED" : forSale ? item.price + " COINS" : "TRY ON",
                chosen ? "НА ГЕРОЕ" : forSale ? item.price + " МОНЕТ" : "ПРИМЕРИТЬ");
            card.actionButton.interactable = !chosen;
            card.GetComponent<Button>().interactable = !chosen;
        }
        long cost = Cost(out bool changed);
        reset.interactable = changed;
        apply.interactable = changed && cost <= SaveSystem.Coins;
        bool confirm = confirmedCost == cost;
        if (!changed || cost == 0) applyLabel.SetLocalized("SAVE", "СОХРАНИТЬ");
        else applyLabel.SetLocalized((confirm ? "CONFIRM · " : "BUY · ") + cost,
            (confirm ? "ПОДТВЕРДИТЬ · " : "КУПИТЬ · ") + cost);
        long missing = cost - SaveSystem.Coins;
        if (!changed) statusLabel.SetLocalized("", "");
        else if (missing > 0) statusLabel.SetLocalized($"Coins needed: {missing}", $"Не хватает монет: {missing}");
        else if (confirm) statusLabel.SetLocalized("Buy and equip these items?", "Купить и надеть выбранные вещи?");
        else if (cost > 0) statusLabel.SetLocalized($"Outfit cost: {cost}", $"Стоимость образа: {cost}");
        else statusLabel.SetLocalized("Trying on", "Примерка");
    }
}
