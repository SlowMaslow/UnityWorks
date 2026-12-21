using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public class ToyHud : MonoBehaviour
{
    RectTransform root,left,right,overlay,dialog;
    TimeManager.Phase shown=TimeManager.Phase.Running;
    Sprite pill, dial;
    readonly Color dark=new Color(.20f,.086f,.027f);
    readonly Color cream=new Color(1,.943f,.784f);
    bool Wood => board.Classic;
    Font font;
    Text clock, instruction, balance, coinCount, wallet;
    int shownCoins=-1, shownBalance=-1;
    const string Wallet="crazy-gems-v1";
    int Gems => Mathf.Max(0,PlayerPrefs.GetInt(Wallet,5));
    enum Help { None, Map, Hint }
    Help pending;
    float mapUntil;
    Button hintButton;
    ToyBoard board;
    int previous=-1, secondsLeft;
    TimeManager timer;
    int tick=-1;
    readonly Color ink=new Color(.01f,.18f,.21f);
    readonly Color ivory=new Color(1,.95f,.8f);
    readonly Color gold=new Color(1,.74f,.17f);
    void Start() => Build();

    void Build()
    {
        board=GetComponent<ToyBoard>();
        timer=FindFirstObjectByType<TimeManager>();
        if(!root) root=(RectTransform)GameObject.Find("TimerText").GetComponentInParent<Canvas>().transform;
        font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if(!pill) pill=Pill();
        root.Find("TimerText").gameObject.SetActive(false);
        root.Find("LevelUIText").gameObject.SetActive(false);
        var panel=root.Find("Panel");
        root.Find("Pause").gameObject.SetActive(false);
        left=Rect("Race",root,0,0,160,590);
        right=Rect("Controls",root,0,0,160,590);
        left.SetAsFirstSibling();
        right.SetAsFirstSibling();
        Label(left,ToyBoard.Practice?"MAZE  "+ToyBoard.Seed.ToString("000"):"LEVEL  01",0,Wood?270:258,20,ink);
        var face=Wood?Watch():Plate(left,0,196,154,74);
        clock=Label(face,"00.00",0,0,Wood?33:39,Wood?dark:ivory);
        clock.rectTransform.sizeDelta=new Vector2(Wood?108:146,50);
        clock.resizeTextForBestFit=true;
        clock.resizeTextMinSize=17;
        clock.resizeTextMaxSize=Wood?33:39;
        if (!ToyBoard.Practice)
        {
            var names=new[]{"Image (2)","Image (1)","Image"};
            var limits=FindFirstObjectByType<LevelLimits>();
            var targets=new[]{limits.Gold,limits.Silver,limits.Bronze};
            for(int i=0;i<3;i++)
            {
                var row=Plate(left,0,(Wood?32:110)-60*i,Wood?134:124,45);
                var medal=Rect("Medal",row,-39,0,39,39).gameObject.AddComponent<Image>();
                medal.sprite=panel.Find(names[i]).GetComponent<Image>().sprite;
                medal.raycastTarget=false;
                Label(row,targets[i]+" s",15,0,22,ivory);
            }
        }
        else
        {
            Label(left,board.Dimensions,0,-253,18,ink);
            balance=Label(right,Gems+" GEMS",0,121,20,ink);
            hintButton=Action(right,"HINT  ·  1",64);
            hintButton.onClick.AddListener(()=>Ask(Help.Hint));
            if(board.Large) Action(right,"MAP  ·  2",8).onClick.AddListener(()=>Ask(Help.Map));
            Label(left,"ROUTE",0,Wood?-50:-14,17,ink);
            instruction=Label(Plate(left,0,Wood?-87:-58,124,44),"",0,0,20,gold);
            Label(left,"BEST",0,Wood?38:108,18,ink);
            Label(left,PlayerPrefs.HasKey(ToyBoard.RecordKey)?PlayerPrefs.GetFloat(ToyBoard.RecordKey).ToString("0.00")+" s":"--",0,Wood?8:72,24,ink);
        }
        shownCoins=shownBalance=-1;
        var counter=Plate(left,0,-169,135,46);
        var disc=Rect("Gold",counter,-39,0,31,31);
        Paint(disc,new Color(.66f,.29f,.015f));
        Paint(Rect("Rim",disc,0,1,28,28),new Color(1,.89f,.32f));
        Paint(Rect("Mint",disc,0,1,22,22),new Color(1,.63f,.025f));
        Label(disc,"+",0,2,20,Wood?dark:ivory);
        coinCount=Label(counter,"",15,0,21,ivory);
        wallet=Label(left,"",0,-211,17,ink);
        panel.gameObject.SetActive(false);
        var pauseFace=Plate(right,0,234,72,72);
        for(int i=-1;i<=1;i+=2)
            Paint(Rect("Bar",pauseFace,i*8,0,9,30),Wood?dark:ivory);
        var pause=pauseFace.gameObject.AddComponent<Button>();
        pause.targetGraphic=pauseFace.GetComponent<Image>();
        pause.targetGraphic.raycastTarget=true;
        pause.onClick.AddListener(()=>timer.SetPaused(true));
        var btn=Action(right,"NEW MAZE",-191);
        btn.onClick.AddListener(()=>ToyBoard.Load(ToyBoard.Seed%999+1));
        if(ToyBoard.Practice)
        {
            Action(right,"LEVEL 01",-247).onClick.AddListener(()=>ToyBoard.Load(0));
            Action(right,"RETRY",-135).onClick.AddListener(()=>ToyBoard.Load(ToyBoard.Seed));
        }
    }

    void SwitchTheme()
    {
        if(timer.State!=TimeManager.Phase.Paused) return;
        board.SetTheme(!Wood);
        Destroy(left.gameObject);
        Destroy(right.gameObject);
        if(dial) { Destroy(dial.texture); Destroy(dial); }
        tick=previous=-1;
        Build();
        ShowDialog(timer.State);
    }

    void Ask(Help choice)
    {
        if(!timer.Running || pending!=Help.None) return;
        pending=choice;
        timer.SetPaused(true);
    }

    void Resume()
    {
        pending=Help.None;
        board.SetOverview(false);
        mapUntil=0;
        secondsLeft=0;
        timer.SetPaused(false);
    }

    void Confirm()
    {
        if(pending==Help.None || timer.State!=TimeManager.Phase.Paused) return;
        bool map=pending==Help.Map;
        int cost=map?2:1;
        if(Gems<cost || (!map && !board.ShowHint()))
        {
            Resume();
            return;
        }
        PlayerPrefs.SetInt(Wallet,Gems-cost);
        PlayerPrefs.Save();
        balance.text=Gems+" GEMS";
        if(!map) { Resume(); return; }
        pending=Help.None;
        foreach(Transform child in overlay) child.gameObject.SetActive(false);
        overlay.GetComponent<Image>().color=Color.clear;
        board.SetOverview(true);
        mapUntil=Time.unscaledTime+8;
    }

    float previewSide;
    int preview=-1;
    void Shop(int index)
    {
        previewSide=board.BallX;
        preview=index;
        board.Preview(index<0?CoinRun.Equipped:index);
        ShowDialog(timer.State);
    }

    void ShopView()
    {
        int count=CoinRun.Names.Length;
        int cost=CoinRun.Price(preview);
        Label(dialog,CoinRun.Names[preview],0,92,25,ivory);
        Label(dialog,CoinRun.Balance+" COINS",0,59,18,gold);
        var l=Rect("Left",dialog,-78,9,140,44);
        var r=Rect("Right",dialog,78,9,140,44);
        Action(l,"<  PREV",0).onClick.AddListener(()=>Shop((preview+count-1)%count));
        Action(r,"NEXT  >",0).onClick.AddListener(()=>Shop((preview+1)%count));
        var back=Rect("Back",dialog,-78,-71,140,44);
        var buy=Rect("Buy",dialog,78,-71,140,44);
        Action(back,"BACK",0).onClick.AddListener(()=>Shop(-1));
        string caption=cost>0?"BUY  "+cost:CoinRun.Equipped==preview?"EQUIPPED":"EQUIP";
        var apply=Action(buy,caption,0);
        apply.interactable=CoinRun.Balance>=cost && CoinRun.Equipped!=preview;
        if(cost>CoinRun.Balance) Label(dialog,"Need "+(cost-CoinRun.Balance)+" more coins",0,-31,15,ivory);
        apply.onClick.AddListener(()=>{
            if(CoinRun.Equip(preview)) { shownBalance=-1; Shop(preview); }
        });
    }

    void ShowDialog(TimeManager.Phase phase)
    {
        shown=phase;
        if(overlay) Destroy(overlay.gameObject);
        if(phase==TimeManager.Phase.Running) return;
        overlay=Rect("Modal",root,0,0,0,0);
        overlay.anchorMin=Vector2.zero;
        overlay.anchorMax=Vector2.one;
        var shade=overlay.gameObject.AddComponent<Image>();
        shade.color=new Color(.01f,.09f,.13f,.54f);
        bool settings=phase==TimeManager.Phase.Paused && pending==Help.None;
        bool result=phase==TimeManager.Phase.Won || phase==TimeManager.Phase.Lost;
        if(settings && preview>=0)
        {
            shade.color=new Color(.01f,.09f,.13f,.13f);
            dialog=Rect("ShopRoot",overlay,0,0,372,272);
            Plate(dialog,0,0,372,272);
            ShopView();
            return;
        }
        dialog=Plate(overlay,0,0,372,result?286:settings?272:208);
        if(settings)
        {
            var theme=Rect("Style",dialog,-78,95,140,44);
            var shop=Rect("Shop",dialog,78,95,140,44);
            Action(theme,Wood?"TOY STYLE":"WOOD STYLE",0).onClick.AddListener(SwitchTheme);
            Action(shop,"BALL SHOP",0).onClick.AddListener(()=>Shop(CoinRun.Equipped));
        }
        if(pending!=Help.None)
        {
            bool map=pending==Help.Map;
            int price=map?2:1;
            Label(dialog,map?"FULL MAP":"HINT",0,53,28,ivory).rectTransform.sizeDelta=new Vector2(340,48);
            string prompt=Gems<price?"Not enough gems":map?"View the whole maze for 8 seconds":"Show the path to the next objective";
            Label(dialog,prompt,0,9,17,ivory).rectTransform.sizeDelta=new Vector2(348,34);
            var cancel=Rect("Cancel",dialog,Gems<price?0:-78,-54,140,44);
            Action(cancel,"CANCEL",0).onClick.AddListener(Resume);
            if(Gems>=price)
            {
                var confirm=Rect("Confirm",dialog,78,-54,140,44);
                Action(confirm,map?"USE 2 GEMS":"USE 1 GEM",0).onClick.AddListener(Confirm);
            }
            return;
        }
        var scenes=FindFirstObjectByType<SceneController>();
        bool intro=phase==TimeManager.Phase.Tutorial;
        bool paused=phase==TimeManager.Phase.Paused;
        bool win=phase==TimeManager.Phase.Won;
        string title=intro?"GET ROLLING":paused?"PAUSED":win?"FINISH!":"TIME UP";
        string info=intro?"Swipe or use the arrow keys to roll":(ToyBoard.Practice?"Maze "+ToyBoard.Seed.ToString("000"):"Level 01")+"   /   "+(timer.Centiseconds*.01f).ToString("0.00")+" s";
        Label(dialog,title,0,result?96:51,32,ivory).rectTransform.sizeDelta=new Vector2(350,48);
        Label(dialog,info,0,result?56:5,18,ivory).rectTransform.sizeDelta=new Vector2(350,32);
        if(result)
        {
            var run=board.Run;
            string reward=win?"+"+run.Earned+" COINS":"COINS NOT BANKED";
            Label(dialog,reward,0,12,24,gold).rectTransform.sizeDelta=new Vector2(335,36);
            string details=win?"Found +"+(run.Earned-run.First-run.Medal-run.Bonus):"Finish to keep your pickups";
            if(run.First>0) details+="   First +"+run.First;
            if(run.Bonus>0) details+="   Set +"+run.Bonus;
            if(run.Medal>0) details+="   Medal +"+run.Medal;
            Label(dialog,details,0,-26,16,ivory).rectTransform.sizeDelta=new Vector2(348,36);
        }
        if(intro)
        {
            Action(dialog,"START",-54).onClick.AddListener(timer.DismissTutorial);
            return;
        }
        var a=Rect("Primary",dialog,-78,result?-88:-54,140,44);
        var b=Rect("Secondary",dialog,78,-54,140,44);
        if(paused) Action(a,"RESUME",0).onClick.AddListener(()=>timer.SetPaused(false));
        else if(win && ToyBoard.Practice) Action(a,"NEW MAZE",0).onClick.AddListener(()=>ToyBoard.Load(ToyBoard.Seed%999+1));
        else if(win) Action(a,"NEXT LEVEL",0).onClick.AddListener(scenes.LoadNextScene);
        else Action(a,"RETRY",0).onClick.AddListener(scenes.LoadCurrentScene);
        if(win) Action(b,"RETRY",0).onClick.AddListener(scenes.LoadCurrentScene);
        else Action(b,"MAIN MENU",0).onClick.AddListener(scenes.LoadMainMenu);
    }

    void LateUpdate()
    {
        if (!root) return;
        float scale=Mathf.Min(root.rect.height/600f,root.rect.width/860f);
        if(mapUntil>0)
        {
            int remaining=Mathf.CeilToInt(mapUntil-Time.unscaledTime);
            if(remaining<=0) { Resume(); balance.text=Gems+" GEMS"; }
            else if(secondsLeft!=remaining) { secondsLeft=remaining; balance.text="MAP  "+remaining+" s"; }
        }
        if(hintButton) hintButton.interactable=!board.HasHint;
        if(shownCoins!=board.Run.Collected)
        {
            shownCoins=board.Run.Collected;
            coinCount.text=shownCoins+" / 3";
        }
        if(shownBalance<0 || timer.State!=shown)
        {
            shownBalance=CoinRun.Balance;
            wallet.text=shownBalance+" COINS";
        }
        if(timer.State!=shown) ShowDialog(timer.State);
        if(dialog)
        {
            dialog.localScale=Vector3.one*scale;
            if(preview>=0)
            {
                float side=previewSide<.5f?1:-1;
                dialog.anchoredPosition=new Vector2(side*root.rect.width*.25f,0);
            }
        }
        float x=root.rect.width*(1+board.BoardFraction)*.25f;
        scale=Mathf.Min(scale,root.rect.width*(1-board.BoardFraction)/340f);
        left.localScale=right.localScale=Vector3.one*scale;
        left.anchoredPosition=new Vector2(-x,0);
        right.anchoredPosition=new Vector2(x,0);
        if(instruction && previous!=board.Stage)
        {
            previous=board.Stage;
            instruction.text=board.Ready?"OPEN":"LOCKED";
            instruction.color=Wood?(board.Ready?new Color(.02f,.35f,.2f):dark):board.Ready?new Color(.24f,1,.65f):gold;
        }
        if (tick==timer.Centiseconds) return;
        tick=timer.Centiseconds;
        clock.text=(tick*.01f).ToString("00.00");
    }

    RectTransform Rect(string title,Transform parent,float x,float y,float w,float h)
    {
        var r=(RectTransform)new GameObject(title,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.sizeDelta=new Vector2(w,h);
        r.anchoredPosition=new Vector2(x,y);
        return r;
    }

    Image Paint(RectTransform rect,Color color)
    {
        var image=rect.gameObject.AddComponent<Image>();
        image.sprite=pill;
        image.type=Image.Type.Sliced;
        image.color=color;
        image.raycastTarget=false;
        return image;
    }

    RectTransform Plate(Transform parent,float x,float y,float w,float h)
    {
        if(Wood)
        {
            Paint(Rect("Shadow",parent,x+1,y-5,w+2,h+2),new Color(.12f,.044f,.01f,.74f));
            Paint(Rect("Bezel",parent,x,y,w,h),dark);
            Paint(Rect("Brass",parent,x,y+1,w-3,h-3),Metal(.62f));
            Paint(Rect("Highlight",parent,x,y+2,w-6,h-6),Metal(1));
            Paint(Rect("Inset",parent,x,y,w-9,h-9),Metal(.22f));
            var enamel=Rect("Ivory",parent,x,y,w-12,h-12);
            Paint(enamel,cream);
            return enamel;
        }
        Paint(Rect("Shadow",parent,x,y-4,w,h),new Color(.015f,.12f,.15f,.52f));
        var back=Rect("Border",parent,x,y,w,h);
        Paint(back,ivory);
        var face=Rect("Enamel",back,0,0,w-5,h-5);
        Paint(face,ink);
        return face;
    }

    Text Label(Transform parent,string s,float x,float y,int size,Color color)
    {
        var t=Rect(s,parent,x,y,156,size*1.35f).gameObject.AddComponent<Text>();
        t.font=font;
        t.fontStyle=FontStyle.Bold;
        t.fontSize=size;
        t.text=s;
        t.alignment=TextAnchor.MiddleCenter;
        t.color=Wood?(color==ink?cream:dark):color;
        if(Wood && color==ink)
        {
            var shadow=t.gameObject.AddComponent<Shadow>();
            shadow.effectColor=new Color(.1f,.04f,0,.92f);
            shadow.effectDistance=new Vector2(1,-2);
        }
        t.raycastTarget=false;
        return t;
    }

    Button Action(Transform parent,string caption,float y)
    {
        var face=Plate(parent,0,y,140,44);
        var button=face.gameObject.AddComponent<Button>();
        var image=face.GetComponent<Image>();
        image.raycastTarget=true;
        button.targetGraphic=image;
        Label(face,caption,0,0,17,gold);
        return button;
    }

    // Bake the dial once per HUD. Only its text changes during play.
    Sprite Dial()
    {
        const int size=320;
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,true);
        var pixels=new Color32[size*size];
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)
        {
            float u=(x-159.5f)/156, v=(y-159.5f)/156;
            float r=Mathf.Sqrt(u*u+v*v);
            if(r>1) continue;
            float a=Mathf.Atan2(v,u);
            float light=.48f+.31f*v-.22f*u+.19f*Mathf.Sin(6*a);
            var col=Metal(light+.34f*Mathf.Cos((r-.932f)*63));
            if(r>.983f || r<.86f) col=dark;
            if(r<.829f)
            {
                col=Color.Lerp(cream,new Color(.78f,.51f,.21f),.31f*r*r+.38f*Mathf.Pow(r,18));
                float mark=Mathf.Abs(Mathf.Sin(6*a));
                if(r<.78f && r>.65f && mark<.135f) col=dark;
                else if(r<.78f && r>.724f && Mathf.Abs(Mathf.Sin(30*a))<.32f) col=Color.Lerp(col,dark,.61f);
            }
            pixels[y*size+x]=col;
        }
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        return Sprite.Create(tex,new UnityEngine.Rect(0,0,size,size),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
    }

    static Color Metal(float t) => t<.58f
        ? Color.Lerp(new Color(.29f,.126f,.015f),new Color(.94f,.62f,.16f),t/.58f)
        : Color.Lerp(new Color(.94f,.62f,.16f),new Color(1,.968f,.702f),(t-.58f)/.42f);

    RectTransform Watch()
    {
        var watch=Rect("Stopwatch",left,0,153,154,154);
        Paint(Rect("Stem",watch,0,78,16,24),dark);
        Paint(Rect("Crown",watch,0,90,32,14),Metal(.67f));
        for(int i=-3;i<=3;i++)
            Paint(Rect("Ridge",watch,i*4,90,2,12),Metal(.28f));
        for(int i=-1;i<=1;i+=2)
            Paint(Rect("Pusher",watch,i*46,64,15,18),Metal(.73f)).rectTransform.localRotation=Quaternion.Euler(0,0,-i*34);
        dial=Dial();
        var shadow=Paint(Rect("Shadow",watch,1,-6,156,156),new Color(.1f,.04f,0,.7f));
        shadow.sprite=dial;
        shadow.type=Image.Type.Simple;
        var face=Paint(Rect("Dial",watch,0,0,154,154),Color.white);
        face.sprite=dial;
        face.type=Image.Type.Simple;
        return watch;
    }

    static Sprite Pill()
    {
        var tex=new Texture2D(48,48,TextureFormat.RGBA32,false);
        for(int x=0;x<48;x++)
            for(int y=0;y<48;y++)
                tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(24-Vector2.Distance(new Vector2(x,y),new Vector2(23.5f,23.5f)))));
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.Apply(false,true);
        return Sprite.Create(tex,new UnityEngine.Rect(0,0,48,48),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(23,23,23,23));
    }

    void OnDestroy()
    {
        if(dial) { Destroy(dial.texture); Destroy(dial); }
        if (!pill) return;
        Destroy(pill.texture);
        Destroy(pill);
    }
}
