using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class CoinMeshBuilder
{
    const string Folder = "Assets/Models/Coin/";
    const int Steps = 60;
    const float Radius = .17f / 12;
    readonly static Vector2 Center = new(.441f,.521f);
    readonly static Vector2 Extent = new(.384f,.411f);

    [MenuItem("Tools/Climb Up/Rebuild coin mesh")]
    public static void Build()
    {
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var indices = new List<int>();
        void Add(Vector2 p, float z, Vector2 uv)
        {
            vertices.Add(new Vector3(p.x,p.y,z)*Radius);
            uvs.Add(uv);
        }
        void Join(int first)
        {
            for (int i=0;i<Steps;i++)
            {
                int a=first+i, b=first+(i+1)%Steps;
                indices.AddRange(new[]{a,a+Steps,b, b,a+Steps,b+Steps});
            }
        }

        // Both faces sample just the illustrated face, excluding its painted side wall.
        foreach (int side in new[]{1,-1})
        {
            int start=vertices.Count;
            void Ring(float radius,float depth, bool star=false)
            {
                int first=vertices.Count;
                for (int i=0;i<Steps;i++)
                {
                    float a=i*2*Mathf.PI/Steps;
                    Vector2 dir=new(Mathf.Sin(a),Mathf.Cos(a));
                    float r=radius;
                    if (star)
                    {
                        float angle = Mathf.Abs(i%12-6)*Mathf.PI*2/Steps;
                        r *= .35f/Mathf.Cos(angle+.41f);
                    }
                    var p=dir*r;
                    Add(new Vector2(side*p.x,p.y),-side*depth,Center+Vector2.Scale(p,Extent));
                }
                if(first!=start) Join(first-Steps);
            }
            Ring(.001f,.255f);
            Ring(.88f,.245f,true);
            Ring(1,.185f,true);
            Ring(.74f,.185f);
            Ring(.79f,.224f);
            Ring(.94f,.224f);
            Ring(1,.17f);
        }
        for (int i=0;i<Steps;i++)
        {
            float a=i*2*Mathf.PI/Steps, b=(i+1)*2*Mathf.PI/Steps;
            var p=new Vector2(Mathf.Sin(a),Mathf.Cos(a));
            var q=new Vector2(Mathf.Sin(b),Mathf.Cos(b));
            int first=vertices.Count;
            float shade=i%2==0 ? .8f : 1;
            foreach (float z in new[]{-.17f,.17f})
            {
                Add(p,z,new Vector2(shade,-1.5f-p.y*.5f));
                Add(q,z,new Vector2(shade,-1.5f-q.y*.5f));
            }
            indices.AddRange(new[]{first,first+2,first+1,first+1,first+2,first+3});
        }
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"MintedCoin.asset");
        if(!mesh)
        {
            mesh=new Mesh {name="MintedCoin"};
            AssetDatabase.CreateAsset(mesh,Folder+"MintedCoin.asset");
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uvs);
        mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
    }
}

