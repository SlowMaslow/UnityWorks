using UnityEngine;

[CreateAssetMenu(menuName="ClimbUp/World catalog")]
public sealed class WorldCatalog : ScriptableObject
{
    [System.Serializable]
    public sealed class World
    {
        public string title;
        public int firstLevel=1;
        public int levelCount=12;
        public bool previewUnlocked;
        public WorldTileSet tileSet;
    }
    public World[] worlds;
    public static WorldCatalog Instance => Resources.Load<WorldCatalog>("WorldCatalog");
    public int IndexFor(int level)
    {
        for(int i=0;i<worlds.Length;i++)
            if(level>=worlds[i].firstLevel && level<worlds[i].firstLevel+worlds[i].levelCount)return i;
        return 0;
    }
}
