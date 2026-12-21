using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Level navigation and data binding. All layout lives in prefabs.</summary>
public class LevelSelectController : MonoBehaviour
{
    [SerializeField] GameObject levelSelectPanel;
    [SerializeField] Transform cardContainer;
    [SerializeField] LevelCardView cardTemplate;
    [SerializeField] LevelDetailView detailView;
    [SerializeField] Button closeButton;
    [SerializeField] Button previousWorld, nextWorld;
    [SerializeField] Text worldTitle, worldPage;
    [SerializeField] GameObject fullVersionPanel;
    [SerializeField] Image worldArtwork;
    [SerializeField] Image volcanoHero, secretHero;
    [SerializeField] GameObject mysteryMark;
    [SerializeField] Button testLevelButton;
    [SerializeField] GameObject secretPreview;
    [SerializeField] Text keyCount, secretHint;
    [SerializeField] Image keyFill;
    int worldIndex;
    WorldCatalog catalog;
    int selectedLevel;
    void OnEnable() => GameLanguage.Changed += RefreshLanguage;
    void OnDisable() => GameLanguage.Changed -= RefreshLanguage;

    void RefreshLanguage()
    {
        if (!levelSelectPanel.activeInHierarchy) return;
        RefreshWorldLabels();
        if (detailView.gameObject.activeSelf && selectedLevel > 0) ShowDetail(selectedLevel);
    }

    void Awake()
    {
        catalog=WorldCatalog.Instance;
        if(testLevelButton!=null)
        {
            testLevelButton.gameObject.SetActive(Application.isEditor || Debug.isDebugBuild);
            testLevelButton.onClick.AddListener(() =>
            {
                if ((Application.isEditor || Debug.isDebugBuild) && catalog && worldIndex < catalog.worlds.Length && catalog.worlds[worldIndex].fullVersionOnly)
                    LoadLevel(catalog.worlds[worldIndex].firstLevel);
            });
        }
        if(catalog!=null)worldIndex=Mathf.Clamp(catalog.IndexFor(LevelLoader.PendingLevel),0,Mathf.Max(0,catalog.VisibleWorlds-1));
        if(previousWorld!=null)previousWorld.onClick.AddListener(()=>ChangeWorld(-1));
        if(nextWorld!=null)nextWorld.onClick.AddListener(()=>ChangeWorld(1));
        levelSelectPanel.SetActive(false);
        detailView.gameObject.SetActive(false);
        closeButton.onClick.AddListener(Hide);
        detailView.closeButton.onClick.AddListener(()=>ArcadeWindow.Close(detailView.gameObject));
        detailView.playButton.onClick.AddListener(()=>
        {
            if(selectedLevel > 0 && selectedLevel <= LevelLoader.LastCampaignLevel) LoadLevel(selectedLevel);
        });
    }
    public void Show()
    {
        levelSelectPanel.SetActive(true);
        RefreshWorld();
    }
    public void ChangeWorld(int delta)
    {
        if(catalog==null || detailView.gameObject.activeSelf)return;
        int next=Mathf.Clamp(worldIndex+delta,0,Mathf.Max(0,catalog.VisibleWorlds-1));
        if(next==worldIndex)return;
        worldIndex=next;RefreshWorld();
    }
    void RefreshWorldLabels()
    {
        var world=catalog && worldIndex < catalog.worlds.Length ? catalog.worlds[worldIndex] : null;
        bool secret = catalog && worldIndex == catalog.VisibleWorlds - 1;
        bool volcano = catalog && world == null && !secret;
        if(worldTitle!=null)worldTitle.text=secret ? GameLanguage.Text("SECRET WORLD","СЕКРЕТНЫЙ МИР") : volcano ? GameLanguage.Text("VOLCANO","ВУЛКАН") : world!=null?world.LocalizedTitle:GameLanguage.Text("SELECT LEVEL","ВЫБЕРИ УРОВЕНЬ");
        if(worldPage!=null)worldPage.text=GameLanguage.Text("WORLD ", "МИР ")+$"{worldIndex+1} / {(catalog!=null?catalog.VisibleWorlds:1)}";
        if (secret && secretPreview)
            secretHint.text = SaveSystem.SecretPackUnlocked || ArtifactCatalog.PackComplete
                ? GameLanguage.Text("Collection complete!", "Коллекция собрана!")
                : GameLanguage.Text("Collect every key in World 1", "Собери все ключи первого мира");
    }

    void RefreshWorld()
    {
        RefreshWorldLabels();
        var world=catalog && worldIndex < catalog.worlds.Length ? catalog.worlds[worldIndex] : null;
        bool secret = catalog && worldIndex == catalog.VisibleWorlds - 1;
        bool volcano = catalog && world == null && !secret;
        int first=world!=null?world.firstLevel:1;
        int count=world!=null?world.levelCount:catalog?0:LevelLoader.TotalLevels;
        if(previousWorld!=null)previousWorld.interactable=worldIndex>0;
        if(nextWorld!=null)nextWorld.interactable=catalog!=null && worldIndex<catalog.VisibleWorlds-1;
        bool preview=secret || volcano || (world!=null && world.fullVersionOnly);
        if(testLevelButton) testLevelButton.gameObject.SetActive(world != null && preview && (Application.isEditor || Debug.isDebugBuild));
        selectedLevel=0;
        cardContainer.gameObject.SetActive(!preview);
        if(fullVersionPanel!=null)fullVersionPanel.SetActive(preview);
        bool revealed = secret && (SaveSystem.SecretPackUnlocked || ArtifactCatalog.PackComplete);
        if(worldArtwork!=null)
        {
            worldArtwork.sprite=secret ? catalog.SecretPreview(revealed) : volcano ? catalog.volcanoArt : preview && world!=null ? world.previewArt : null;
            worldArtwork.enabled=worldArtwork.sprite!=null;
        }
        if (mysteryMark) mysteryMark.SetActive(secret && !revealed);
        if (volcanoHero) volcanoHero.gameObject.SetActive(volcano);
        if (secretHero) secretHero.gameObject.SetActive(revealed);
        if (secretPreview) secretPreview.SetActive(secret);
        if (secret && secretPreview)
        {
            int collected = ArtifactCatalog.PackCollected;
            int goal = ArtifactCatalog.PackTotal;
            keyCount.text = $"{collected} / {goal}";
            float fraction = Mathf.Clamp01((float)collected / Mathf.Max(1,goal));
            keyFill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            keyFill.enabled = fraction > 0;
        }
        if(preview)return;
        foreach(Transform child in cardContainer){child.gameObject.SetActive(false);Destroy(child.gameObject);}
        for(int i=first;i<first+count;i++)
        {
            int level=i;
            var card=Instantiate(cardTemplate,cardContainer);
            card.gameObject.SetActive(true);
            card.Bind(level,level<=SaveSystem.LastLevel && (level==1 || SaveSystem.IsTutorialDone),SaveSystem.GetLevelStars(level),()=>ShowDetail(level));
            card.number.text=(level-first+1).ToString("00");
            card.GetComponent<ArcadeButtonMotion>()?.Reveal(level-first);
        }
    }
    public void Hide()
    {
        detailView.gameObject.SetActive(false);
        ArcadeWindow.Close(levelSelectPanel);
    }
    public void ShowDetail(int level)
    {
        selectedLevel=level;
        detailView.gameObject.SetActive(true);
        detailView.transform.SetAsLastSibling();
        var world=catalog!=null?catalog.worlds[worldIndex]:null;
        detailView.title.text=world!=null?$"{world.LocalizedTitle} · {level-world.firstLevel+1:00}":GameLanguage.Text("LEVEL ", "УРОВЕНЬ ")+level.ToString("00");
        int stars=SaveSystem.GetLevelStars(level);
        for(int i=0;i<detailView.stars.Length;i++)
            detailView.stars[i].color=i<stars ? Color.white : new Color(.3f,.4f,.56f,.6f);
        foreach(Transform child in detailView.taskContainer) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        int mask=SaveSystem.GetLevelTaskMask(level);
        var prefab=Resources.Load<GameObject>($"{LevelLoader.ResourcesPath}/{LevelLoader.PrefabName(level)}");
        var cfg=prefab!=null ? prefab.GetComponentInChildren<LevelConfig>(true) : null;
        var tasks=new List<LevelConfig.StarTask>();
        if(cfg!=null && cfg.TaskCount>0) tasks.AddRange(cfg.Tasks);
        else tasks.Add(new LevelConfig.StarTask {type=LevelConfig.StarTaskType.Complete});
        foreach(var task in tasks)
        {
            var row=Instantiate(detailView.taskTemplate,detailView.taskContainer);
            row.gameObject.SetActive(true);
            bool done=(mask & (1<<(int)task.type))!=0;
            row.text=(done ? "✓  " : "•  ")+LevelConfig.Describe(task);
            row.color=done ? new Color(.37f,.9f,.74f) : new Color(.9f,.93f,1);
        }
    }
    static void LoadLevel(int level) => SceneController.LoadGameScene(level);
}
