using UnityEngine;
using UnityEditor.SceneManagement;
using System.Collections.Generic;

public static class RunMazeChecks
{
    // Batch-only, disposable scene. Exercise the same rigidbody and gravity as InputListener.
    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.InvalidOperationException();
        EditorSceneManager.OpenScene("Assets/Scenes/lvl1.unity");
        var rb = Object.FindFirstObjectByType<InputListener>().GetComponent<Rigidbody>();
        var goal = Object.FindFirstObjectByType<WinCollider>().GetComponent<BoxCollider>();
        goal.transform.position = new Vector3(7.5f,1.23f,7.5f);
        foreach (var c in GameObject.Find("Map").GetComponentsInChildren<BoxCollider>())
            if (!c.isTrigger && (c.bounds.size.x <= 19 || c.bounds.size.z <= 19)) c.enabled=false;
        var floor=GameObject.Find("Map").GetComponentsInChildren<BoxCollider>();
        foreach(var c in floor) if(!c.isTrigger && c.enabled && c.bounds.size.x>19 && c.bounds.size.z>19)
            c.size=new Vector3(c.size.x*2,c.size.y,c.size.z*2);
        var walls = new GameObject("Test walls");
        var boxes = new List<BoxCollider>();
        var seen = new HashSet<string>();
        var mode=Physics.simulationMode;
        var gravity=Physics.gravity;
        int failed=0, detours=0, extra=0;
        var totals=new int[5];
        try
        {
            Physics.simulationMode=SimulationMode.Script;
            Vector3[] dirs={Vector3.right,Vector3.forward,Vector3.left,Vector3.back};
            for (int seed=1;seed<=999;seed++)
            {
                if(seed%100==0) Debug.Log("Checked up to "+seed);
                var maze=RunMaze.Create(seed);
                if(maze.Coins.Count!=3) throw new System.Exception("Not enough coins "+seed);
                if(maze.Detours>0) detours++;
                if(maze.CollectionMoves.Count>maze.Moves.Count) extra++;
                int collected=0;
                seen.Add(string.Join("|",maze.Walls));
                var end=maze.Center(maze.Goal);
                goal.transform.position=new Vector3(end.x,1.23f,end.y);
                if (maze.Hint(maze.Spawn)==null || !maze.ValidLocks()) throw new System.Exception("Gate bypass "+seed);
                if (maze.Walls.Count!=(maze.Width-1)*(maze.Height-1)+4 || maze.Moves.Count<12 || maze.Moves.Count>Mathf.Max(42,maze.Width*maze.Height)) throw new System.Exception("Invalid maze "+seed);
                totals[(int)maze.Mode]++;
                if(seed<=6) Debug.Log("Solution "+maze.Width+"x"+maze.Height+" "+seed+" "+maze.Mode+" "+string.Join(",",maze.CollectionMoves));
                int changes=0, move=0, count=maze.Walls.Count;
                for(int j=0;j<maze.DoorCount;j++) maze.Walls.Add(maze.Gate(j));
                for(int j=maze.Walls.Count;j<boxes.Count;j++) boxes[j].enabled=false;
                for (int i=0;i<maze.Walls.Count;i++)
                {
                    if (boxes.Count<=i) boxes.Add(walls.AddComponent<BoxCollider>());
                    var r=maze.Walls[i];
                    boxes[i].enabled=i<count || !maze.IsOpen(i-count,maze.State);
                    boxes[i].center=new Vector3(r.center.x,1.08f,r.center.y);
                    boxes[i].size=new Vector3(r.width,1,r.height);
                }
                rb.transform.position=rb.position=maze.Spawn;
                rb.angularVelocity=rb.linearVelocity=Vector3.zero;
                Physics.SyncTransforms();
                Physics.gravity=Vector3.down*10;
                rb.WakeUp();
                for(int i=0;i<12;i++) Physics.Simulate(Time.fixedDeltaTime);
                foreach(int d in maze.CollectionMoves)
                {
                    move++;
                    Physics.gravity=dirs[d]*10;
                    rb.linearVelocity=Vector3.zero;
                    rb.WakeUp();
                    for(int i=0;i<200;i++)
                    {
                        maze.Guide(rb);
                        Physics.Simulate(Time.fixedDeltaTime);
                        var p=new Vector2(rb.position.x,rb.position.z);
                        for(int k=0;k<3;k++) if((p-maze.Coins[k]).sqrMagnitude<=.81f) collected|=1<<k;
                        if(maze.Sample(rb.position))
                        {
                            changes++;
                            if(maze.Hint(rb.position)==null) throw new System.Exception("Missing hint "+seed);
                            if(seed<=5) Debug.Log("Seed "+seed+" move "+move+" state "+maze.State);
                            if(maze.Sample(rb.position)) throw new System.Exception("Repeated switch");
                            for(int j=0;j<maze.DoorCount;j++) boxes[count+j].enabled=!maze.IsOpen(j,maze.State);
                        }
                        if(i>15 && rb.linearVelocity.sqrMagnitude<.0001f) break;
                    }
                }
                if(seed==1) Debug.Log("Pads "+maze.Pad(0)+" "+maze.Pad(1)+" Goal "+end);
                if ((collected!=7 || !maze.Ready || changes<maze.DoorCount || !goal.bounds.Intersects(rb.GetComponent<Collider>().bounds)) && ++failed<=5)
                    Debug.Log("Unreached "+seed+" stage "+maze.State+" at "+rb.position+" goal "+goal.bounds);
            }
            Debug.Log("Coin routes: detours="+detours+" extra rolls="+extra);
            Debug.Log("Modes "+string.Join(",",totals));
            Debug.Log("RunMaze checks: unique="+seen.Count+" physics failures="+failed);
            if(failed!=0 || seen.Count!=999) throw new System.Exception("Unreachable mazes");
        }
        finally
        {
            Physics.gravity=gravity;
            Physics.simulationMode=mode;
        }
    }
}
