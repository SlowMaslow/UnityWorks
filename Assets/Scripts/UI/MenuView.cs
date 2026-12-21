using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-independent menu actions; presentation is authored in MenuUI.prefab.</summary>
public sealed class MenuView : MonoBehaviour
{
    public Button play, wardrobe, collection;
    public LevelSelectController levels;
    public SkinShopController skins;
    public CollectionController collectibles;
    void Awake()
    {
        play.onClick.AddListener(levels.Show);
        wardrobe.onClick.AddListener(skins.Open);
        collection.onClick.AddListener(collectibles.Open);
    }
    void OnEnable()
    {
        GameLanguage.Changed += RefreshLabels;
        RefreshLabels();
    }

    void OnDisable() => GameLanguage.Changed -= RefreshLabels;

    void RefreshLabels()
    {
        play.GetComponentInChildren<Text>(true).text = GameLanguage.Text("PLAY  ›", "ИГРАТЬ  ›");
        wardrobe.GetComponentInChildren<Text>(true).text = GameLanguage.Text("WARDROBE", "ГАРДЕРОБ");
        collection.GetComponentInChildren<Text>(true).text = GameLanguage.Text("COLLECTION", "КОЛЛЕКЦИЯ");
    }

    void Start()
    {
        if (!LevelLoader.ShowLevelsOnReturn) return;
        LevelLoader.ShowLevelsOnReturn = false;
        levels.Show();
        int detail = LevelLoader.DetailOnReturn;
        LevelLoader.DetailOnReturn = 0;
        if (detail > 0 && detail <= LevelLoader.LastCampaignLevel) levels.ShowDetail(detail);
    }
}
