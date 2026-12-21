using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class RunMaze
{
    public readonly int Width, Height;
    readonly int Start, Count;
    readonly int[] Step, open, parent;
    public Vector2 Half => new Vector2(Width,Height)*1.5f+Vector2.one;
    public Vector3 Spawn => new Vector3((Width-1)*1.5f,1.08f,(1-Height)*1.5f);
    public bool Large => Height>=8;
    RunMaze(int width,int height)
    {
        Width=width;
        Height=height;
        Start=width-1;
        Count=width*height;
        Step=new[]{1,width,-1,-width};
        coinBits=new int[Count];
        open=new int[Count];
        parent=new int[Count];
    }
    public enum Layout { Swap, Parallel, Relay, Detour, Nested }
    public Layout Mode { get; private set; }
    readonly int[] pads = new int[3], gates = new int[5];
    public int PadCount => Mode==Layout.Swap || Mode==Layout.Parallel ? 2 : 3;
    int Toggles => Mode==Layout.Nested ? 2 : Mode==Layout.Swap || Mode==Layout.Detour ? 1 : 0;
    public int DoorCount => PadCount+Toggles;
    public int Owner(int door) => door%PadCount;
    int FinishState => (1<<PadCount)-(1<<Toggles);
    public bool Ready => State==FinishState;
    public readonly List<int> Moves = new List<int>();
    public readonly List<Rect> Walls = new List<Rect>();
    public int Goal { get; private set; }
    public Vector2 Center(int cell) => new Vector2(2*(cell%Width)-Width+1,2*(cell/Width)-Height+1)*1.5f;
    public Vector2 Pad(int i) => Center(pads[i]);
    public Rect Gate(int i)
    {
        Vector2 a=Center(gates[i]), b=Center(parent[gates[i]]);
        var size=a.x==b.x ? new Vector2(1.74f,1.24f) : new Vector2(1.24f,1.74f);
        return new Rect((a+b-size)*.5f,size);
    }

    public static RunMaze Create(int seed)
    {
        var random = new System.Random(seed);
        // Shuffle in groups so consecutive sets cover all mechanics.
        int group=(seed-1)/5;
        int offset=(seed-1)%5;
        var mode=(Layout)((offset*(1+group%4)+group*2)%5);
        var maze = ((seed-1)%6) switch
        {
            0 => mode==Layout.Nested ? new RunMaze(6,6) : new RunMaze(5,5),
            1 => new RunMaze(8,5),
            2 => new RunMaze(6,6),
            3 => new RunMaze(10,5),
            4 => new RunMaze(9,9),
            _ => new RunMaze(7,6)
        };
        maze.Mode=mode;
        for (int attempt=0;attempt<8192;attempt++)
        {
            // Keep the board dimensions even if this switch layout is rare.
            if(attempt>0 && attempt%128==0) maze.Mode=(Layout)(((int)maze.Mode+1)%5);
            maze.Grow(random);
            if (!maze.PlaceLocks() || !maze.ValidLocks() || !maze.Solve()) continue;
            maze.PlaceCoins();
            maze.MakeWalls();
            return maze;
        }
        throw new InvalidOperationException("No playable maze for seed "+seed);
    }

    // A tree gives each gate a unique cut. Growing from different frontier
    // cells leaves enough branches for detours even on a small board.
    void Grow(System.Random rng)
    {
        Array.Clear(open,0,Count);
        var frontier = new List<int>{Start};
        parent[Start]=-1;
        while(frontier.Count>0)
        {
            int idx=rng.Next(3)==0 ? rng.Next(frontier.Count) : frontier.Count-1;
            int cell=frontier[idx], dir=-1, options=0;
            for(int d=0;d<4;d++)
            {
                int next=cell+Step[d];
                if(next<0 || next>=Count || Math.Abs(cell%Width-next%Width)>1 || open[next]!=0) continue;
                if(rng.Next(++options)==0) dir=d;
            }
            if(dir<0) { frontier.RemoveAt(idx); continue; }
            int child=cell+Step[dir];
            parent[child]=cell;
            open[cell]|=1<<dir;
            open[child]|=1<<((dir+2)%4);
            frontier.Add(child);
        }
    }

    bool Leaf(int c) => (open[c] & (open[c]-1))==0;
    bool PlaceLocks()
    {
        int best=0;
        var path=new List<int>();
        var fork=new int[Count];
        var depth=new int[Count];
        for(int end=0;end<Count;end++)
        {
            if(end==Start || !Leaf(end) || (Center(end)-Center(Start)).sqrMagnitude<9*Math.Max(3,Math.Min(Width,Height)-2)*Math.Max(3,Math.Min(Width,Height)-2)) continue;
            path.Clear();
            for(int c=end;c>=0;c=parent[c]) path.Add(c);
            if(path.Count<Math.Min(9,Width+Height-3)) continue;
            path.Reverse();
            for(int c=0;c<Count;c++)
            {
                depth[c]=0;
                if(c==Start || !Leaf(c) || c==end) continue;
                int p=c;
                while((fork[c]=path.IndexOf(p))<0) { p=parent[p]; depth[c]++; }
            }
            for(int a=0;a<Count;a++)
            {
                if(depth[a]<2 || fork[a]<1) continue;
                for(int b=0;b<Count;b++)
                {
                    if(depth[b]<2 || fork[b]<fork[a]+1 || fork[b]>path.Count-3) continue;
                    for(int c=0;c<(PadCount==2?1:Count);c++)
                    {
                        int split=-1;
                        if(Mode==Layout.Nested)
                        {
                            if(depth[c]<3 || c==b || fork[c]!=fork[b]) continue;
                            split=CommonParent(b,c);
                            if(split==path[fork[b]] || parent[split]==path[fork[b]]) continue;
                        }
                        else if(PadCount==3 && (depth[c]<1 || fork[c]<=fork[b] || fork[c]>path.Count-3)) continue;
                        int score=path.Count+2*(Math.Min(depth[a],4)+Math.Min(depth[b],4));
                        if(PadCount==3) score+=Math.Min(depth[c],4)*2;
                        if(score<=best) continue;
                        best=score;
                        Goal=end;
                        pads[0]=a;
                        pads[1]=b;
                        pads[2]=c;
                        gates[PadCount-1]=end;
                        switch(Mode)
                        {
                            case Layout.Parallel:
                                gates[0]=path[fork[b]+1];
                                break;
                            case Layout.Relay:
                                gates[0]=path[fork[a]+1];
                                gates[1]=path[fork[b]+1];
                                break;
                            case Layout.Swap:
                            case Layout.Detour:
                                gates[0]=Branch(b,path[fork[b]]);
                                gates[PadCount]=path[fork[b]+1];
                                if(Mode==Layout.Detour) gates[1]=Branch(c,path[fork[c]]);
                                break;
                            case Layout.Nested:
                                // B closes the way back to A until C is collected.
                                gates[0]=Branch(b,path[fork[b]]);
                                gates[1]=Branch(c,split);
                                gates[3]=path[fork[b]+1];
                                gates[4]=split;
                                break;
                        }
                    }
                }
            }
        }
        return best>0;
    }

    int CommonParent(int a,int b)
    {
        for(int p=parent[a];p>=0;p=parent[p])
            for(int q=parent[b];q>=0;q=parent[q]) if(p==q) return p;
        throw new InvalidOperationException();
    }

    int Branch(int cell,int junction)
    {
        while(parent[cell]!=junction) cell=parent[cell];
        return cell;
    }

    public bool IsOpen(int door,int state) =>
        ((state & (1<<Owner(door)))!=0) == (door<PadCount);

    int Press(int state,int pad) => pad<Toggles ? state^(1<<pad) : state|(1<<pad);

    // Even when steering mid-roll, reaching the flag must require every switch.
    public bool ValidLocks()
    {
        if(!Leaf(Goal)) return false;
        for(int i=0;i<DoorCount;i++)
            for(int j=0;j<i;j++) if(gates[i]==gates[j]) return false;
        var seen=new bool[Count*(1<<PadCount)];
        var todo=new Queue<int>();
        todo.Enqueue(Start);
        seen[Start]=true;
        while(todo.Count>0)
        {
            int key=todo.Dequeue(), cell=key%Count, state=key/Count;
            if(cell==Goal && state!=FinishState) return false;
            for(int d=0;d<4;d++)
            {
                if((open[cell] & (1<<d))==0) continue;
                int next=cell+Step[d];
                if(Blocked(cell,next,state)) continue;
                int after=state;
                for(int i=0;i<PadCount;i++) if(next==pads[i]) after=Press(state,i);
                int id=after*Count+next;
                if(seen[id]) continue;
                seen[id]=true;
                todo.Enqueue(id);
            }
        }
        return seen[FinishState*Count+Goal];
    }

    bool Blocked(int a,int b,int state)
    {
        int child=parent[a]==b?a:b;
        for(int i=0;i<DoorCount;i++)
            if(child==gates[i]) return !IsOpen(i,state);
        return false;
    }

    // All pads are dead ends. A roll into a pad fires it once.
    int Roll(int key,int d,bool[] route=null)
    {
        int pos=key%Count, state=key/Count;
        while((open[pos] & (1<<d))!=0)
        {
            int next=pos+Step[d];
            if(Blocked(pos,next,state)) break;
            pos=next;
            if(route!=null) route[pos]=true;
            for(int i=0;i<PadCount;i++) if(pos==pads[i]) state=Press(state,i);
        }
        return state*Count+pos;
    }

    public int Cell(Vector3 p) =>
        Mathf.Clamp(Mathf.RoundToInt((p.x+Spawn.x)/3),0,Width-1)+
        Width*Mathf.Clamp(Mathf.RoundToInt((p.z-Spawn.z)/3),0,Height-1);

    // Replan from the current configuration. Reveal only the first useful leg.
    public List<Vector2> Hint(Vector3 position)
    {
        int start=State*Count+Cell(position);
        int finish=FinishState*Count+Goal;
        if(start==finish) return null;
        int[] from=new int[Count*(1<<PadCount)];
        Array.Fill(from,-1);
        from[start]=start;
        var queue=new Queue<int>();
        queue.Enqueue(start);
        while(queue.Count>0 && from[finish]<0)
        {
            int key=queue.Dequeue();
            for(int d=0;d<4;d++)
            {
                int next=Roll(key,d);
                if(from[next]>=0) continue;
                from[next]=key;
                queue.Enqueue(next);
            }
        }
        if(from[finish]<0) return null;
        var path=new List<Vector2>();
        for(int key=finish;key!=start;key=from[key])
        {
            if(from[key]/Count!=key/Count) path.Clear();
            path.Add(Center(key%Count));
        }
        path.Add(Center(start%Count));
        path.Reverse();
        return path;
    }

    // Prefer dead ends away from the shortest solution. Accept a placement
    // only when a single sequence of complete rolls can collect it and finish.
    public readonly List<Vector2> Coins=new List<Vector2>(3);
    readonly int[] coinBits;
    public readonly List<int> CollectionMoves=new List<int>();
    public int Detours { get; private set; }

    void PlaceCoins()
    {
        var route=new bool[Count];
        int key=Start;
        foreach(int d in Moves) key=Roll(key,d,route);
        var candidates=new List<int>();
        for(int cell=0;cell<Count;cell++)
        {
            if(cell==Start || cell==Goal || Array.IndexOf(pads,cell,0,PadCount)>=0) continue;
            candidates.Add(cell);
        }
        int Rank(int c) => (route[c]?0:4)+(Leaf(c)?2:0);
        // Space coins apart within the same priority class.
        while(Coins.Count<3 && candidates.Count>0)
        {
            float best=-1;
            int pick=-1;
            foreach(int c in candidates)
            {
                float distance=Mathf.Min((Center(c)-Center(Start)).sqrMagnitude,(Center(c)-Center(Goal)).sqrMagnitude);
                foreach(var other in Coins) distance=Mathf.Min(distance,(Center(c)-other).sqrMagnitude);
                float score=Rank(c)*2048+distance;
                if(score>best) { best=score; pick=c; }
            }
            candidates.Remove(pick);
            coinBits[pick]=1<<Coins.Count;
            if(!CollectionRoute(Coins.Count+1)) { coinBits[pick]=0; continue; }
            if(!route[pick]) Detours++;
            Coins.Add(Center(pick));
        }
    }

    bool CollectionRoute(int n)
    {
        int stride=Count*(1<<PadCount);
        int target=((1<<n)-1)*stride+FinishState*Count+Goal;
        var from=new int[stride<<n];
        var via=new int[from.Length];
        Array.Fill(from,-1);
        from[Start]=Start;
        var q=new Queue<int>();
        q.Enqueue(Start);
        while(q.Count>0 && from[target]<0)
        {
            int id=q.Dequeue();
            int key=id%stride;
            if(key%Count==Goal) continue;
            for(int d=0;d<4;d++)
            {
                int next=Roll(key,d);
                if(next==key) continue;
                int mask=id/stride;
                for(int c=key%Count;c!=next%Count;)
                {
                    c+=Step[d];
                    mask|=coinBits[c];
                }
                next+=stride*mask;
                if(from[next]>=0) continue;
                from[next]=id;
                via[next]=d;
                q.Enqueue(next);
            }
        }
        if(from[target]<0) return false;
        CollectionMoves.Clear();
        for(int c=target;c!=Start;c=from[c]) CollectionMoves.Add(via[c]);
        CollectionMoves.Reverse();
        return true;
    }

    bool Solve()
    {
        Moves.Clear();
        int size=Count*(1<<PadCount);
        int[] from=new int[size], via=new int[size];
        var incoming=new List<int>[size];
        Array.Fill(from,-1);
        from[Start]=Start;
        var q=new Queue<int>();
        q.Enqueue(Start);
        while(q.Count>0)
        {
            int state=q.Dequeue();
            if(state%Count==Goal) continue;
            for(int d=0;d<4;d++)
            {
                int key=Roll(state,d);
                if(key==state) continue;
                (incoming[key] ??= new List<int>()).Add(state);
                if(from[key]!=-1) continue;
                from[key]=state;
                via[key]=d;
                q.Enqueue(key);
            }
        }
        int finish=FinishState*Count+Goal;
        if(from[finish]==-1) return false;
        if(Mode==Layout.Parallel && (from[Count+pads[0]]<0 || from[2*Count+pads[1]]<0)) return false;
        for(int c=finish;c!=Start;c=from[c]) Moves.Add(via[c]);
        Moves.Reverse();
        if(Moves.Count<12 || Moves.Count>Math.Max(42,Count)) return false;

        // Reject any reachable stopping state that cannot get back to a solution.
        var recoverable=new bool[size];
        q.Enqueue(finish);
        recoverable[finish]=true;
        while(q.Count>0)
        {
            int key=q.Dequeue();
            if(incoming[key]==null) continue;
            foreach(int prev in incoming[key])
            {
                if(recoverable[prev]) continue;
                recoverable[prev]=true;
                q.Enqueue(prev);
            }
        }
        for(int i=0;i<size;i++) if(from[i]!=-1 && !recoverable[i]) return false;
        return true;
    }

    // Ease away from the contact edge when entering a lane. Only inside the
    // corridor's free clearance, never pull across a wall or a junction.
    public void Guide(Rigidbody body)
    {
        if (body.IsSleeping() || body.isKinematic) return;
        bool alongX=Physics.gravity.x!=0;
        if(!alongX && Physics.gravity.z==0) return;
        float p=alongX?body.position.z:body.position.x;
        float origin=1.5f*((alongX?Height:Width)-1);
        float offset=3f*Mathf.Round((p+origin)/3f)-origin-p;
        if(Mathf.Abs(offset)>.43f) return;
        if(Mathf.Abs(offset)<.002f) offset=0;
        Vector3 velocity=body.linearVelocity;
        if(alongX) velocity.z=offset*10;
        else velocity.x=offset*10;
        body.linearVelocity=velocity;
    }

    int held=-1;
    public int State { get; private set; }
    public bool Sample(Vector3 position)
    {
        Vector2 p=new Vector2(position.x,position.z);
        for(int i=0;i<PadCount;i++)
        {
            var offset=Pad(i)-p;
            if(Mathf.Max(Mathf.Abs(offset.x),Mathf.Abs(offset.y))>(held==i?1.12f:.79f)) continue;
            if(held==i) return false;
            held=i;
            int before=State;
            State=Press(State,i);
            return State!=before;
        }
        held=-1;
        return false;
    }

    void MakeWalls()
    {
        const float width = 1.24f;
        for (int s = -1; s <= 1; s += 2)
        {
            Walls.Add(new Rect(-Half.x,s*(Half.y-.81f)-.81f,Half.x*2,1.62f));
            Walls.Add(new Rect(s*(Half.x-.81f)-.81f,-Half.y,1.62f,Half.y*2));
        }
        for (int i=0; i<open.Length; i++)
        {
            Vector2 c = Center(i);
            if (i%Width < Width-1 && (open[i]&1)==0)
                Walls.Add(new Rect(c.x+1.5f-width/2,c.y-1.5f-width/2,width,3+width));
            if (i/Width < Height-1 && (open[i]&2)==0)
                Walls.Add(new Rect(c.x-1.5f-width/2,c.y+1.5f-width/2,3+width,width));
        }
    }
}
