using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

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
    int worldIndex;
    WorldCatalog catalog;
    int selectedLevel;
    void Awake()
    {
        catalog=WorldCatalog.Instance;
        if(catalog!=null)worldIndex=catalog.IndexFor(LevelLoader.PendingLevel);
        if(previousWorld!=null)previousWorld.onClick.AddListener(()=>ChangeWorld(-1));
        if(nextWorld!=null)nextWorld.onClick.AddListener(()=>ChangeWorld(1));
        levelSelectPanel.SetActive(false);
        detailView.gameObject.SetActive(false);
        closeButton.onClick.AddListener(Hide);
        detailView.closeButton.onClick.AddListener(()=>detailView.gameObject.SetActive(false));
        detailView.playButton.onClick.AddListener(()=>LoadLevel(selectedLevel));
    }
    public void Show()
    {
        levelSelectPanel.SetActive(true);
        RefreshWorld();
    }
    public void ChangeWorld(int delta)
    {
        if(catalog==null || detailView.gameObject.activeSelf)return;
        int next=Mathf.Clamp(worldIndex+delta,0,catalog.worlds.Length-1);
        if(next==worldIndex)return;
        worldIndex=next;RefreshWorld();
    }
    void RefreshWorld()
    {
        var world=catalog!=null && catalog.worlds.Length>0 ? catalog.worlds[worldIndex] : null;
        int first=world!=null?world.firstLevel:1;
        int count=world!=null?world.levelCount:LevelLoader.TotalLevels;
        if(worldTitle!=null)worldTitle.text=world!=null?world.title:"ВЫБЕРИ УРОВЕНЬ";
        if(worldPage!=null)worldPage.text=$"МИР {worldIndex+1} / {(catalog!=null?catalog.worlds.Length:1)}"+(world!=null && world.previewUnlocked?"  •  ТЕСТОВЫЙ УРОВЕНЬ":"");
        if(previousWorld!=null)previousWorld.interactable=worldIndex>0;
        if(nextWorld!=null)nextWorld.interactable=catalog!=null && worldIndex<catalog.worlds.Length-1;
        foreach(Transform child in cardContainer){child.gameObject.SetActive(false);Destroy(child.gameObject);}
        for(int i=first;i<first+count;i++)
        {
            int level=i;
            var card=Instantiate(cardTemplate,cardContainer);
            card.gameObject.SetActive(true);
            card.Bind(level,level<=SaveSystem.LastLevel || (world!=null && world.previewUnlocked),SaveSystem.GetLevelStars(level),()=>ShowDetail(level));
            card.number.text=(level-first+1).ToString("00");
        }
    }
    public void Hide()
    {
        detailView.gameObject.SetActive(false);
        levelSelectPanel.SetActive(false);
    }
    void ShowDetail(int level)
    {
        selectedLevel=level;
        detailView.gameObject.SetActive(true);
        detailView.transform.SetAsLastSibling();
        var world=catalog!=null?catalog.worlds[worldIndex]:null;
        detailView.title.text=world!=null?$"{world.title} · {level-world.firstLevel+1:00}":$"УРОВЕНЬ {level:00}";
        int stars=SaveSystem.GetLevelStars(level);
        for(int i=0;i<detailView.stars.Length;i++)
            detailView.stars[i].color=i<stars ? Color.white : new Color(.3f,.4f,.56f,.6f);
        foreach(Transform child in detailView.taskContainer) Destroy(child.gameObject);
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
    static void LoadLevel(int level)
    {
        LevelLoader.PendingLevel=level;
        if(ScreenFader.Instance!=null) ScreenFader.Instance.FadeToScene(1);
        else {Time.timeScale=1;SceneManager.LoadScene(1);}
    }
}
