using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class ClimbHardwareBuilder
{
    const string Folder = "Assets/Models/ClimbHardware";

    // Profile from back to front along local Z. Each bevel gets a separate normal.
    static Mesh Turn(string name, float scale, (float r, float z, int band)[] profile)
    {
        const int steps = 48;
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var indices = new List<int>();
        for (int j = 1; j < profile.Length; j++)
        {
            var a = profile[j-1];
            var b = profile[j];
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                float theta = u * Mathf.PI * 2;
                var radial = new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), 0);
                var normal = (radial * (b.z-a.z) + Vector3.forward * (a.r-b.r)).normalized;
                int k = points.Count;
                points.Add((radial*a.r + Vector3.forward*a.z)*scale);
                points.Add((radial*b.r + Vector3.forward*b.z)*scale);
                normals.Add(normal); normals.Add(normal);
                uv.Add(new Vector2(b.band,u)); uv.Add(new Vector2(b.band,u));
                if (i == steps) continue;
                if (a.r > 0) indices.AddRange(new[]{k,k+2,k+1});
                if (b.r > 0) indices.AddRange(new[]{k+1,k+2,k+3});
            }
        }
        string path = Folder + "/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!mesh) { mesh = new Mesh { name=name }; AssetDatabase.CreateAsset(mesh,path); }
        mesh.Clear();
        mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0,uv); mesh.SetTriangles(indices,0);
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        return mesh;
    }

    [MenuItem("ClimbUp/Art/Rebuild pads and switches")]
    public static void Build()
    {
        if (Application.isPlaying) return;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Models","ClimbHardware");
        var shader = Shader.Find("ClimbUp/Hardware");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new System.Exception("Hardware shader missing or invalid");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Hardware.mat");
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material,Folder+"/Hardware.mat");
        }
        var pad = Turn("Grip",1,new (float,float,int)[]{
            (0,-.50f,0),(.115f,-.486f,0),(.21f,-.45f,0),(.30f,-.393f,0),
            (.35f,-.342f,0),(.364f,-.315f,0),(.381f,-.299f,1),(.45f,-.242f,3),
            (.478f,-.214f,1),(.487f,-.17f,2),(.50f,-.105f,1),(.50f,.08f,1),
            (.468f,.17f,2),(.41f,.25f,0),(.32f,.355f,0),(.19f,.43f,0),(0,.48f,0)});
        var housing = Turn("Socket",.001f,new (float,float,int)[]{
            (0,0,1),(1.6f,0,1),(1.81f,.12f,1),(1.81f,.20f,2),(1.79f,.24f,1),
            (1.79f,.53f,4),(1.81f,.57f,1),(1.75f,.655f,2),(1.58f,.696f,1),
            (1.42f,.696f,1),(1.38f,.62f,1),(0,.62f,1)});
        var cap = Turn("SwitchCap",.001f,new (float,float,int)[]{
            (0,.64f,1),(1.29f,.64f,1),(1.30f,.84f,1),(1.34f,.93f,2),
            (1.375f,1.04f,0),(1.375f,1.67f,0),(1.31f,1.82f,0),(1.17f,1.93f,0),
            (.94f,1.965f,0),(.88f,1.965f,1),(.82f,1.974f,0),(0,2,0)});
        foreach (var name in new[]{"Player","Button"})
        {
            var path = "Assets/Prefabs/"+name+".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (name=="Player")
                {
                    var so = new SerializedObject(root.GetComponentInChildren<ClimbController>(true));
                    so.FindProperty("gripMesh").objectReferenceValue = pad;
                    so.FindProperty("gripMaterial").objectReferenceValue = material;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    var so = new SerializedObject(root.GetComponent<TriggerTile>());
                    foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        bool top = filter.name=="Mesh_0.002";
                        if (!top && filter.name!="Mesh_0.001") continue;
                        var renderer = filter.GetComponent<MeshRenderer>();
                        filter.sharedMesh = top ? cap : housing;
                        renderer.sharedMaterial = material;
                        so.FindProperty(top ? "colorTarget" : "indicator").objectReferenceValue = renderer;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
