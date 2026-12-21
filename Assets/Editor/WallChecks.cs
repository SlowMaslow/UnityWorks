using UnityEngine;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.Reflection;
using System.IO;

public static class WallChecks
{
    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    const BindingFlags Instance=BindingFlags.NonPublic|BindingFlags.Instance;
    static byte[] Raster(List<Rect> blocks,float extent)
    {
        return (byte[])typeof(ToyBoard).GetMethod("Rasterize",Static).Invoke(null,
            new object[]{blocks,Vector2.one*(extent-1),extent,768});
    }
    public static void Run()
    {
        if(!Application.isBatchMode) throw new System.InvalidOperationException();
        foreach(float extent in new[]{9.5f,11f,12.5f,14f,15.5f,17f})
        foreach(bool vertical in new[]{false,true})
        {
            Rect Rail(float x,float width) => vertical?new Rect(-.62f,x,1.24f,width):new Rect(x,-.62f,width,1.24f);
            var blocks=new List<Rect>{Rail(-5.12f,4.24f),Rail(-2.12f,4.24f),Rail(.88f,4.24f)};
            var expected=Raster(new List<Rect>{Rail(-5.12f,10.24f)},extent);
            var actual=Raster(blocks,extent);
            blocks.Add(vertical?new Rect(-.62f,.88f,4.24f,1.24f):new Rect(.88f,-.62f,1.24f,4.24f));
            var tee=Raster(blocks,extent);
            for(int i=0;i<actual.Length;i++)
            {
                if(System.Math.Abs(actual[i]-expected[i])>1) throw new System.Exception("Straight seam "+i);
                int axis=vertical?i%768:i/768;
                if(axis<384 && System.Math.Abs(tee[i]-expected[i])>1) throw new System.Exception("T seam "+i);
            }
        }
        Debug.Log("Wall checks OK: 6 scales, 2 axes, straight and T");
        EditorSceneManager.OpenScene("Assets/Scenes/lvl1.unity");
        typeof(ToyBoard).GetField("pending",Static).SetValue(null,3);
        var board=new GameObject("Test").AddComponent<ToyBoard>();
        typeof(ToyBoard).GetMethod("Awake",Instance).Invoke(board,null);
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
            File.WriteAllBytes("Logs/Walls"+classic+".png",img.EncodeToPNG());
            RenderTexture.active=null;
            Object.DestroyImmediate(img);
        }
        cam.targetTexture=null;
        rt.Release();
    }
}
