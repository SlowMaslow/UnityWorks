using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class KeyMeshBuilder
{
    const string Path = "Assets/Models/Key/GoldenKey.asset";
    const int Steps = 48;

    [MenuItem("Tools/Climb Up/Rebuild key mesh")]
    public static void Build()
    {
        // Coordinates in the 1280px reward artwork. Front and back share its highlights.
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();
        void Vertex(Vector2 p, float z, bool edge = false)
        {
            points.Add(new Vector3(p.x-625,624-p.y,z)*(.70f/1160));
            uv.Add(edge ? new Vector2(.98f,-2+p.y/1280) : new Vector2(p.x/1280,1-p.y/1280));
        }

        void Strip(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float z, float next, bool edge=false)
        {
            int n=points.Count;
            Vertex(a,z,edge); Vertex(b,z,edge); Vertex(c,next,edge); Vertex(d,next,edge);
            triangles.AddRange(new[]{n,n+1,n+2,n+2,n+1,n+3});
        }

        void Contour(Vector2 a, Vector2 b, Vector2 innerA, Vector2 innerB)
        {
            Strip(a,b,innerA,innerB,-42,-78);
            Strip(b,a,innerB,innerA,42,78);
            Strip(b,a,b,a,-42,42,true);
        }

        Vector2 Ring(int i,float radius)
        {
            float a = i * 2*Mathf.PI/Steps;
            return new Vector2(625 + radius*Mathf.Sin(a),342 - radius*.92f*Mathf.Cos(a));
        }
        for(int i=0;i<Steps;i++)
        {
            int j=i+1;
            Contour(Ring(i,317),Ring(j,317),Ring(i,274),Ring(j,274));
            Contour(Ring(j,133),Ring(i,133),Ring(j,161),Ring(i,161));
            Strip(Ring(i,274),Ring(j,274),Ring(i,161),Ring(j,161),-78,-78);
            Strip(Ring(j,274),Ring(i,274),Ring(j,161),Ring(i,161),78,78);
        }

        // Cross sections of the shaft, two teeth and rounded collars.
        var rows = new (int y,int left,int right)[] {
            (572,552,678),(586,518,707),(610,495,724),(659,495,724),(679,512,708),
            (692,527,691),(798,527,691),(807,527,837),(814,527,859),(837,527,869),
            (909,527,869),(929,527,856),(940,527,742),(1003,527,742),(1016,527,852),
            (1021,527,871),(1073,527,871),(1089,510,871),(1110,494,868),
            (1133,489,841),(1140,489,727),(1165,501,716),(1182,520,700),(1198,558,666)
        };
        for(int i=1;i<rows.Length;i++)
        {
            var a=rows[i-1]; var b=rows[i];
            Vector2 l=new(a.left,a.y), r=new(a.right,a.y), ll=new(b.left,b.y), rr=new(b.right,b.y);
            Vector2 bevel=Vector2.right*22;
            Contour(ll,l,ll+bevel,l+bevel);
            Contour(r,rr,r-bevel,rr-bevel);
            Strip(l+bevel,r-bevel,ll+bevel,rr-bevel,-78,-78);
            Strip(r-bevel,l+bevel,rr-bevel,ll+bevel,78,78);
        }
        foreach(int i in new[]{0,rows.Length-1})
        {
            var row=rows[i];
            Vector2 l=new(row.left,row.y), r=new(row.right,row.y);
            if(i==0) (l,r)=(r,l);
            Strip(l,r,l,r,-78,78,true);
        }

        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Path);
        if (!mesh)
        {
            mesh=new Mesh {name="GoldenKey"};
            AssetDatabase.CreateAsset(mesh,Path);
        }
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetUVs(0,uv);
        mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals();
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
    }
}
