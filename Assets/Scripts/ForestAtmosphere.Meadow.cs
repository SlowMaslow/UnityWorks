using System.Collections.Generic;
using UnityEngine;

public sealed partial class ForestAtmosphere
{
    [Header("Platform foliage")]
    [Range(0,1)] public float flowerDensity = .15f;
    [Range(0,1)] public float vineDensity = .12f;
    [Range(0,1)] public float mossDensity = .18f;
    public bool platformDecor = true;
    const int ChunkSize = 4;
    sealed class Patch
    {
        public PlatformCollisionLogic top;
        public SpriteRenderer tile;
        public float seed, offset, height, flower, vine, moss;
        public int blades;
        public bool hanging, timed;
        public float hitAt = -10;
        public float hitOffset;
    }
    readonly Dictionary<Vector2Int,List<Patch>> patches = new Dictionary<Vector2Int,List<Patch>>();
    readonly Dictionary<PlatformCollisionLogic,Patch> surfaces = new Dictionary<PlatformCollisionLogic,Patch>();
    Batch meadow;

    static Vector2Int Chunk(Vector2 pos) => Vector2Int.FloorToInt(pos/ChunkSize);
    void OnEnable() => ClimbController.SurfaceGripped += Disturb;

    void BuildMeadow()
    {
        var set = Resources.Load<WorldTileSet>("Worlds/ForestTiles");
        if (!set) return;
        meadow = new Batch(transform,material,"Platform foliage",11,4096);
        var slots = new Dictionary<Sprite,int>();
        for(int i=0;i<set.autoTiles.Length;i++)
            if(set.autoTiles[i]) slots[set.autoTiles[i]]=i+1;

        var tops = levelContainer.GetComponentsInChildren<PlatformCollisionLogic>(true);
        var occupied = new HashSet<Vector2Int>();
        Vector2Int Cell(Vector3 pos) => Vector2Int.RoundToInt((Vector2)pos/set.cellSize);
        foreach(var top in tops) occupied.Add(Cell(top.transform.position));
        var buttons = levelContainer.GetComponentsInChildren<TriggerTile>(true);
        foreach(var top in tops)
        {
            if(top.dynamicSurface || !top.transform.parent ||
                !top.transform.parent.TryGetComponent(out SpriteRenderer tile) ||
                !tile.sprite || !slots.TryGetValue(tile.sprite,out int slot) || slot==6 || slot==12) continue;
            Vector3 p = tile.transform.position;
            var cell = Cell(p);
            if(occupied.Contains(cell+Vector2Int.up)) continue;
            bool blocked = false;
            foreach(var button in buttons)
            {
                var d = button.transform.position-p;
                if(Mathf.Abs(d.x)<.47f && Mathf.Abs(d.y-.25f)<.36f) { blocked=true; break; }
            }
            if(blocked) continue;
            uint seed = unchecked((uint)(cell.x*73856093 ^ cell.y*19349663 ^ LevelLoader.PendingLevel*83492791));
            float Next()
            {
                seed = unchecked(seed*1664525u+1013904223u);
                return (seed>>8)*(1f/16777216);
            }
            bool timed = top.GetComponentInParent<DisappearingPlatform>() != null;
            var patch = new Patch {
                top=top,tile=tile,timed=timed,seed=Next()*6.28f,offset=(Next()-.5f)*.28f,
                height=(.055f+Next()*.092f)*(timed ? .74f : 1),flower=Next(),vine=Next(),
                moss=Next(),blades=timed ? 2 : Mathf.FloorToInt(Next()*4),
                hanging=!timed && slot>=7 && !occupied.Contains(cell+Vector2Int.down)
            };
            var key = Chunk(p);
            if(!patches.TryGetValue(key,out var list)) patches[key]=list=new List<Patch>();
            list.Add(patch);
            surfaces.Add(top,patch);
        }
    }

    void Disturb(PlatformCollisionLogic top, Vector3 contact)
    {
        if(!platformDecor || !surfaces.TryGetValue(top,out var patch) || !top.isActiveAndEnabled) return;
        patch.hitAt = Time.time;
        patch.hitOffset = contact.x - patch.tile.transform.position.x;
    }

    void DrawMeadow(Vector3 eye,float wind)
    {
        if(meadow==null) return;
        meadow.BeginWorld();
        if(!platformDecor) { DrawGripShadows(); meadow.End(); return; }
        float h = Mathf.Abs(eye.z)*Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
        Vector2 margin = new Vector2(h*view.aspect+.65f,h+.95f);
        var min = Chunk((Vector2)eye-margin);
        var max = Chunk((Vector2)eye+margin);
        for(int x=min.x;x<=max.x;x++)
        for(int y=min.y;y<=max.y;y++)
        {
            if(!patches.TryGetValue(new Vector2Int(x,y),out var list)) continue;
            foreach(var patch in list)
            {
                if(!patch.top || !patch.top.isActiveAndEnabled || !patch.tile.enabled)
                {
                    patch.hitAt=-10;
                    continue;
                }
                Vector2 pos = patch.tile.transform.position;
                if(Mathf.Abs(pos.x-eye.x)>margin.x || Mathf.Abs(pos.y-eye.y)>margin.y) continue;
                pos.y = patch.top.SurfaceY;
                DrawPatch(patch,pos,wind);
            }
        }
        DrawGripShadows();
        meadow.End();
    }

    static readonly Color Stem = new Color(.15f,.31f,.055f);
    static readonly Color Leaf = new Color(.47f,.71f,.055f);
    static readonly Color Sun = new Color(.83f,.94f,.18f);
    void DrawPatch(Patch patch, Vector2 center,float wind)
    {
        float age = Time.time-patch.hitAt;
        float hit = age<.4f ? Mathf.Sin(age*16)*Mathf.Exp(-age*6)*1.8f : 0;
        float sway = wind*(.11f+.15f*Mathf.Sin(elapsed*3+center.x*1.6f+patch.seed*.27f));
        Vector2 root = center + new Vector2(patch.offset,patch.timed?0:-.016f);
        float bend = sway + hit*(patch.offset<patch.hitOffset?-1:1);
        int blades = patch.blades;
        for(int i=-blades;i<=blades && blades>0;i++)
        {
            Vector2 basePoint = root+Vector2.right*(i*.024f);
            float height = patch.height*(1-.15f*Mathf.Abs(i))*(1+.19f*Mathf.Sin(patch.seed+i*4));
            Vector2 tip = basePoint + new Vector2(height*(bend+i*.27f),height*(1-.52f*hit));
            var width = new Vector2(.022f,0);
            meadow.Triangle(basePoint-width,basePoint+width,tip,Stem);
            meadow.Triangle(basePoint,basePoint+width*.77f,tip,i%2==0?Sun:Leaf);
        }
        if(!patch.timed && patch.flower<flowerDensity)
        {
            Vector2 head = root+new Vector2(.034f+bend*.09f,.16f-hit*.075f);
            meadow.Triangle(root,root+Vector2.right*.018f,head,Stem);
            var petals = patch.seed<3 ? new Color(1,.95f,.77f) : new Color(1,.45f,.24f);
            for(int i=0;i<5;i++)
            {
                float angle = 1.256637f*i + sway + patch.seed;
                var dir = new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
                var side = new Vector2(-dir.y,dir.x)*.023f;
                Vector2 mid = head+dir*.036f;
                meadow.Triangle(head,mid-side,mid+side,petals);
                meadow.Triangle(mid-side,mid+side,head+dir*.054f,petals);
            }
            meadow.Glow(head,.034f,new Color(1,.74f,.015f));
        }
        if(!patch.timed && patch.moss<mossDensity)
        {
            Vector2 lip = center-new Vector2(patch.offset,.082f);
            for(int j=-2;j<=2;j++)
            {
                var basePoint = lip+Vector2.right*(j*.038f);
                var tip = basePoint+new Vector2(.013f,-.06f-.037f*Mathf.Sin(j*2.7f+patch.seed));
                var side = Vector2.right*.037f;
                meadow.Triangle(basePoint-side,basePoint+side,tip,Stem);
                meadow.Triangle(basePoint-side,basePoint+side,Vector2.Lerp(basePoint,tip,.68f),new Color(.31f,.53f,.055f));
            }
        }
        if(patch.hanging && patch.vine<vineDensity)
        {
            Vector2 start = root+Vector2.down*.047f;
            for(int i=0;i<7;i++)
            {
                Vector2 end = start + new Vector2(.015f*Mathf.Sin(patch.seed+i)+sway*.03f,-.074f);
                var edge = Vector2.right*.012f;
                meadow.Triangle(start-edge,start+edge,end,Stem);
                meadow.Triangle(start+edge,end+edge,end,Stem);
                var tip = end+new Vector2((i%2==0?1:-1)*(.105f-.008f*i),-.052f);
                meadow.Triangle(start,end,tip,Stem);
                meadow.Triangle((start+end)*.5f,end,tip,Leaf);
                start=end;
            }
        }
        if(age>=.36f) return;
        for(int i=0;i<5;i++)
        {
            float side = i%2==0?1:-1;
            var p = center + new Vector2(patch.hitOffset+side*age*(.57f+.22f*i),age*(2.3f+.23f*i-8*age));
            float angle = patch.seed+i+age*side*15;
            var tip = new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*(.055f*(1-age/.36f));
            var edge = new Vector2(tip.y,-tip.x)*.47f;
            meadow.Triangle(p-tip,p+tip,p+edge,i%2==0?Sun:Leaf);
        }
    }
}
