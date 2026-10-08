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
    private readonly string[] labels = { "ВОЛОСЫ", "ГОЛОВА", "ОЧКИ", "ТОРС", "НОГИ", "СТУПНИ" };
    private readonly SkinAccessorySlot[] slotOrder = { SkinAccessorySlot.Headwear, SkinAccessorySlot.Head, SkinAccessorySlot.Glasses, SkinAccessorySlot.Outerwear, SkinAccessorySlot.Pants, SkinAccessorySlot.Footwear };
    private SkinAccessorySlot activeSlot;
    [SerializeField] private Text statusLabel;
    [SerializeField] private ScrollRect scroll;
    private bool built;

    private void Awake() { if (panelRoot != null) panelRoot.SetActive(false); }
    private void OnEnable()
    {
        SaveSystem.AccessoriesChanged += Refresh;
        GameManager.OnCoinsChanged += OnCoinsChanged;
    }
    private void OnDisable()
    {
        SaveSystem.AccessoriesChanged -= Refresh;
        GameManager.OnCoinsChanged -= OnCoinsChanged;
    }
    private void OnCoinsChanged(int _) => Refresh();
    public void Open()
    {
        Build();
        Refresh();
        if (panelRoot != null) panelRoot.SetActive(true);
    }
    public void Close() { if (panelRoot != null) panelRoot.SetActive(false); }

    private void Build()
    {
        if (built) return;
        if (SkinAccessoryDatabase.Instance == null || panelRoot == null || cardTemplate == null || cardContainer == null)
        {
            Debug.LogWarning("[SkinShop] Missing accessory catalog or UI references.", this);
            return;
        }

        for(int i=0;i<tabs.Length;i++)
        {
            int index=i;
            tabs[i].onClick.AddListener(()=>SelectSlot(slotOrder[index]));
        }
        built = true;
        SelectSlot(SkinAccessorySlot.Headwear);
    }

    public void SelectSlot(SkinAccessorySlot slot)
    {
        if (!built || (int)slot < 0 || (int)slot >= SkinWardrobe.SlotCount) return;
        activeSlot = slot;
        foreach (var entry in cards)
        {
            entry.card.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(entry.card.gameObject); else DestroyImmediate(entry.card.gameObject);
        }
        cards.Clear();
        AddCard(null);
        foreach (var item in SkinAccessoryDatabase.Instance.GetSlot(slot)) AddCard(item);
        if (statusLabel != null) statusLabel.text = "Собери свой образ — каждый модуль меняется отдельно.";
        if (scroll != null) scroll.verticalNormalizedPosition = 1;
        Refresh();
    }

    private void AddCard(SkinAccessory item)
    {
        var card = Instantiate(cardTemplate, cardContainer); card.gameObject.SetActive(true);
        card.name = item == null ? "EmptySlot" : item.accessoryId;
        if (card.preview != null)
        {
            card.preview.sprite = item != null ? item.previewSprite : SkinAccessoryDatabase.Instance.GetBasePreview(activeSlot);
            card.preview.preserveAspect = true; card.preview.raycastTarget = false;
        }
        if (card.nameLabel != null) card.nameLabel.text = item != null ? item.displayName : SkinWardrobe.RegionForSlot(activeSlot)>=0 ? "Базовый" : "Без предмета";
        if (card.selectedFrame != null)
            foreach (var graphic in card.selectedFrame.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
        if (card.actionButton != null)
        {
            card.actionButton.onClick = new Button.ButtonClickedEvent();
            card.actionButton.onClick.AddListener(() => OnCardClicked(item));
        }
        cards.Add((item, card));
    }

    private void OnCardClicked(SkinAccessory item)
    {
        if (item == null)
        {
            AccessoryShop.Clear(activeSlot);
            statusLabel.text = SkinWardrobe.RegionForSlot(activeSlot)>=0 ? "Базовый модуль восстановлен." : "Предмет снят.";
        }
        else if (AccessoryShop.TrySelect(item, out var error)) statusLabel.text = item.displayName + " — надето.";
        else statusLabel.text = error;
        Refresh();
    }

    private void Refresh()
    {
        if (coinsLabel != null) coinsLabel.text = SaveSystem.Coins.ToString();
        if (!built) return;
        var selected = SkinAccessoryDatabase.Instance.Get(SaveSystem.GetSelectedAccessory(activeSlot));
        if (selected != null && (selected.slot != activeSlot || !AccessoryShop.IsOwned(selected))) selected = null;
        for (int i = 0; i < tabs.Length; i++)
        {
            tabs[i].interactable = slotOrder[i] != activeSlot;
            var text = tabs[i].GetComponentInChildren<Text>();
            bool hasItem = SkinAccessoryDatabase.Instance.Get(SaveSystem.GetSelectedAccessory(slotOrder[i])) != null;
            text.text = labels[i] + (hasItem ? " *" : "");
        }
        foreach (var (item, card) in cards)
        {
            bool isSelected = selected == item;
            bool owned = item == null || AccessoryShop.IsOwned(item);
            if (card.selectedFrame != null) card.selectedFrame.SetActive(isSelected);
            if (card.actionLabel != null) card.actionLabel.text = isSelected ? "ВЫБРАНО" : item == null ? (SkinWardrobe.RegionForSlot(activeSlot)>=0 ? "ВЕРНУТЬ" : "СНЯТЬ") : owned ? "НАДЕТЬ" : $"КУПИТЬ • {item.price}";
            if (card.actionButton != null) card.actionButton.interactable = !isSelected;
        }
    }
}
