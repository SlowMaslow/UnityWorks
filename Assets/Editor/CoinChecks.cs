using UnityEngine;
using UnityEditor.SceneManagement;
using System.Reflection;
using System.IO;

public static class CoinChecks
{
    static void Check(bool ok,string message)
    {
        if(!ok) throw new System.Exception(message);
    }

    public static void Run()
    {
        if(!Application.isBatchMode) throw new System.InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/lvl1.unity");
        var limits=Object.FindFirstObjectByType<LevelLimits>();
        var id=System.Guid.NewGuid().ToString();
        const string wallet="cr-coins-v1";
        bool existed=PlayerPrefs.HasKey(wallet);
        int start=CoinRun.Balance;
        int owned=PlayerPrefs.GetInt(CoinRun.Inventory,-1), selected=PlayerPrefs.GetInt(CoinRun.Selected,-1);
        try
        {
            var lost=new CoinRun(id);
            Check(lost.Pick(0) && !lost.Pick(0),"double pickup");
            var first=new CoinRun(id);
            Check(first.Collected==0 && CoinRun.Balance==start,"loss");
            first.Pick(1);
            first.Finish(LevelLimits.Hundredths(limits.Bronze),limits);
            first.Finish(1,limits);
            Check(first.Earned==8 && CoinRun.Balance==start+8,"first");
            var second=new CoinRun(id);
            Check(second.Collected==1 && !second.Pick(1),"saved mask");
            second.Pick(0);
            second.Pick(2);
            second.Finish(LevelLimits.Hundredths(limits.Silver),limits);
            Check(second.Medal==3 && second.Bonus==5 && second.Earned==10,"upgrade");
            var gold=new CoinRun(id);
            gold.Finish(LevelLimits.Hundredths(limits.Gold),limits);
            var replay=new CoinRun(id);
            replay.Finish(1,limits);
            Check(replay.Earned==0 && CoinRun.Balance==start+23,"replay");
            var maze=new CoinRun(id+"-maze");
            for(int i=0;i<3;i++) maze.Pick(i);
            maze.Finish(10,null);
            Check(maze.Earned==13 && CoinRun.Balance==start+36,"maze");
            PlayerPrefs.SetInt(CoinRun.Inventory,0);
            PlayerPrefs.SetInt(wallet,49);
            Check(!CoinRun.Equip(1) && CoinRun.Balance==49,"insufficient");
            PlayerPrefs.SetInt(wallet,50);
            Check(CoinRun.Equip(1) && CoinRun.Balance==0 && CoinRun.Equipped==1,"buy");
            Check(CoinRun.Equip(0) && CoinRun.Equip(1) && CoinRun.Balance==0,"re-equip");
            Debug.Log("COINS_OK");
        }
        finally
        {
            if(owned<0) PlayerPrefs.DeleteKey(CoinRun.Inventory); else PlayerPrefs.SetInt(CoinRun.Inventory,owned);
            if(selected<0) PlayerPrefs.DeleteKey(CoinRun.Selected); else PlayerPrefs.SetInt(CoinRun.Selected,selected);
            if(existed) PlayerPrefs.SetInt(wallet,start); else PlayerPrefs.DeleteKey(wallet);
            PlayerPrefs.DeleteKey(wallet+"-"+id);
            PlayerPrefs.DeleteKey(wallet+"-"+id+"-maze");
            PlayerPrefs.Save();
        }
        const BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Instance;
        const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
        typeof(ToyBoard).GetField("pending",Static).SetValue(null,0);
        var board=new GameObject("Test").AddComponent<ToyBoard>();
        typeof(ToyBoard).GetMethod("Awake",Instance).Invoke(board,null);
        var pickups=(System.Collections.Generic.IList<Vector2>)typeof(ToyBoard).GetField("pickups",Instance).GetValue(board);
        Debug.Log("coins "+string.Join(",",pickups));
        var cam=GameObject.Find("Main Camera").GetComponent<Camera>();
        var rt=new RenderTexture(1200,1200,24);
        cam.targetTexture=rt;
        var mat=(Material)typeof(ToyBoard).GetField("finish",Instance).GetValue(board);
        var plane=(Transform)typeof(ToyBoard).GetField("surface",Instance).GetValue(board);
        cam.orthographicSize=11.2f;
        plane.localScale=new Vector3(22.4f,22.4f,1);
        mat.SetVector("_Ball",new Vector4(7.5f,-7.5f,8.38f,8.38f));
        mat.SetVector("_Opened",new Vector4(0,0,0,0));
        foreach(int classic in new[]{1,0})
        {
            mat.SetFloat("_Classic",classic);
            cam.Render();
            RenderTexture.active=rt;
            var img=new Texture2D(1200,1200,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,1200,1200),0,0);
            img.Apply();
            File.WriteAllBytes("Logs/Gold"+classic+".png",img.EncodeToPNG());
            RenderTexture.active=null;
            Object.DestroyImmediate(img);
        }
        var ui=board.GetComponent<ToyHud>();
        var timer=Object.FindFirstObjectByType<TimeManager>();
        typeof(ToyBoard).GetMethod("LateUpdate",Instance).Invoke(board,null);
        typeof(ToyHud).GetMethod("Build",Instance).Invoke(ui,null);
        timer.SetPaused(true);
        typeof(ToyHud).GetMethod("Shop",Instance).Invoke(ui,new object[]{2});
        typeof(ToyHud).GetField("shown",Instance).SetValue(ui,TimeManager.Phase.Paused);
        typeof(ToyHud).GetMethod("LateUpdate",Instance).Invoke(ui,null);
        var canvas=Object.FindFirstObjectByType<Canvas>().rootCanvas;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=cam;
        canvas.planeDistance=2;
        Canvas.ForceUpdateCanvases();
        mat.SetFloat("_Classic",1);
        cam.Render();
        RenderTexture.active=rt;
        var picture=new Texture2D(1200,1200,TextureFormat.RGB24,false);
        picture.ReadPixels(new Rect(0,0,1200,1200),0,0);
        picture.Apply();
        File.WriteAllBytes("Logs/Shop.png",picture.EncodeToPNG());
        RenderTexture.active=null;
        Object.DestroyImmediate(picture);
        cam.targetTexture=null;
        rt.Release();
    }
}
