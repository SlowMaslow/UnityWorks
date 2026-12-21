using UnityEngine;

[CreateAssetMenu(menuName="ClimbUp/World catalog")]
public sealed class WorldCatalog : ScriptableObject
{
    [System.Serializable]
    public sealed class World
    {
        public string title;
        public string englishTitle;
        public string LocalizedTitle => GameLanguage.Text(englishTitle, title);
        public int firstLevel=1;
        public int levelCount=12;
        [UnityEngine.Serialization.FormerlySerializedAs("previewUnlocked")]
        public bool fullVersionOnly;
        public Sprite previewArt;
        public WorldTileSet tileSet;
    }
    public World[] worlds;
    [Header("Страницы без игровых уровней")]
    public Sprite volcanoArt;
    public Sprite secretArt;
    public Sprite mysteryCover;
    public Sprite SecretPreview(bool revealed) => revealed ? secretArt : mysteryCover;
    public static WorldCatalog Instance => Resources.Load<WorldCatalog>("WorldCatalog");
    // Only the contiguous, published part of the catalog participates in saves.
    public int CampaignLevels
    {
        get
        {
            int count = 0;
            foreach (var world in worlds)
            {
                if (world.fullVersionOnly || world.firstLevel != count + 1) break;
                count += world.levelCount;
            }
            return count;
        }
    }

    public int VisibleWorlds => worlds.Length + (volcanoArt ? 1 : 0) + 1;
    public int IndexFor(int level)
    {
        for(int i=0;i<worlds.Length;i++)
            if(level>=worlds[i].firstLevel && level<worlds[i].firstLevel+worlds[i].levelCount)return i;
        return 0;
    }
}
