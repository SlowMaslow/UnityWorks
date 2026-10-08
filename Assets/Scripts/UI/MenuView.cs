using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-independent menu actions; presentation is authored in MenuUI.prefab.</summary>
public sealed class MenuView : MonoBehaviour
{
    public Button play, wardrobe, collection;
    public Text progress;
    public LevelSelectController levels;
    public SkinShopController skins;
    public CollectionController collectibles;
    void Awake()
    {
        play.onClick.AddListener(levels.Show);
        wardrobe.onClick.AddListener(skins.Open);
        collection.onClick.AddListener(collectibles.Open);
    }
    void Start() => Refresh();
    void OnEnable() => Refresh();
    void Refresh()
    {
        if(progress!=null) progress.text=$"УРОВЕНЬ {SaveSystem.LastLevel:00}  /  {LevelLoader.TotalLevels:00}";
    }
}
