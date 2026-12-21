using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System;

public static class CrazyRunChecks
{
    static void Check(bool valid,string what)
    {
        if(!valid) throw new Exception(what);
    }
    static void Call(MonoBehaviour obj,string method)
    {
        obj.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(obj,null);
    }
    public static void Run()
    {
        var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).ToArray();
        Check(scenes.Length==5,"Scene list");
        var backup=new Dictionary<string,float?>();
        int last=PlayerPrefs.GetInt("LastLevel",-1);
        bool hasLast=PlayerPrefs.HasKey("LastLevel");
        float scale=Time.timeScale;
        try
        {
            foreach(var d in new[]{Vector3.left,Vector3.right,Vector3.back,Vector3.forward})
            {
                var delta=new Vector2(d.x*235+95,d.z*235+95);
                Check(InputListener.Swipe(delta,600)==d,"Swipe "+d);
            }
            Check(InputListener.Swipe(Vector2.one*5,600)==Vector3.zero,"Dead zone");
            PlayerPrefs.SetInt("LastLevel",1);
            for(int i=1;i<=4;i++)
            {
                var scene=EditorSceneManager.OpenScene(scenes[i].path);
                var timer=UnityEngine.Object.FindFirstObjectByType<TimeManager>();
                var limits=UnityEngine.Object.FindFirstObjectByType<LevelLimits>();
                var records=UnityEngine.Object.FindFirstObjectByType<WinScript>();
                foreach(var suffix in new[]{" time"," bronze"," silver"," gold"}){
                    var key=scene.name+suffix;
                    backup[key]=PlayerPrefs.HasKey(key)?PlayerPrefs.GetFloat(key):(float?)null;
                    PlayerPrefs.DeleteKey(key);
                }
                Check(SceneController.HasNext==(i<4),"Final scene "+i);
                Call(UnityEngine.Object.FindFirstObjectByType<UIController>(),"Start");
                var next=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(b=>b.name=="Continue");
                Check(next.gameObject.activeSelf==(i<4),"Continue visibility "+i);
                Call(timer,"Awake");Call(limits,"Start");
                timer.SetPaused(true);timer.SetPaused(true);
                Check(!timer.TryWin() && Time.timeScale==0,"Paused finish");
                timer.SetPaused(false);
                var step=typeof(TimeManager).GetMethod("FixedUpdate",BindingFlags.NonPublic|BindingFlags.Instance);
                for(int n=0;n<Mathf.RoundToInt(limits.Bronze/Time.fixedDeltaTime);n++)step.Invoke(timer,null);
                Check(timer.Centiseconds==LevelLimits.Hundredths(limits.Bronze)&&timer.TryWin()&&!timer.TryWin(),"Bronze boundary");
                records.SaveResults(timer.Centiseconds);
                records.SaveResults(timer.Centiseconds+2);
                Check(PlayerPrefs.GetFloat(scene.name+" time")==limits.Bronze,"Record");
                Check(PlayerPrefs.GetInt("LastLevel")==Math.Min(i+1,4),"Progress");
            }
            EditorSceneManager.OpenScene(scenes[1].path);
            UnityEngine.Object.FindFirstObjectByType<WinScript>().SaveResults(2700);
            Check(PlayerPrefs.GetInt("LastLevel")==4,"Replay");
            EditorSceneManager.OpenScene(scenes[0].path);
            var results=UnityEngine.Object.FindObjectsByType<LoadRecords>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            Check(results.Length==4,"Results");
            foreach(var result in results)
            {
                var serialized=new SerializedObject(result);
                string name=serialized.FindProperty("level").stringValue;
                foreach(string medal in new[]{"Gold","Silver","Bronze"})
                {
                    float limit=PlayerPrefs.GetFloat(name+" "+medal.ToLowerInvariant());
                    foreach(int off in new[]{-1,0,1})
                    {
                        PlayerPrefs.SetFloat(name+" time",limit+off*.02f);
                        Call(result,"Start");
                        var icon=(Image)serialized.FindProperty(medal).objectReferenceValue;
                        var empty=serialized.FindProperty("images").GetArrayElementAtIndex(0).objectReferenceValue;
                        Check((icon.sprite!=empty)==(off<=0),name+medal+off);
                    }
                }
            }
            Debug.Log("CR_CHECKS_OK");
        }
        finally
        {
            foreach(var entry in backup)
                if(entry.Value.HasValue)PlayerPrefs.SetFloat(entry.Key,entry.Value.Value);else PlayerPrefs.DeleteKey(entry.Key);
            if(hasLast)PlayerPrefs.SetInt("LastLevel",last);else PlayerPrefs.DeleteKey("LastLevel");
            PlayerPrefs.Save();
            Time.timeScale=scale;
        }
    }
}
