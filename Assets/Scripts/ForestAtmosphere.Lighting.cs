using UnityEngine;

public sealed partial class ForestAtmosphere
{
    [Header("Lighting")]
    [Range(0,1)] public float sunbeams = .48f;
    [Range(0,1)] public float shadowStrength = .62f;
    Batch contact;
    ClimbController climber;
    Collider ground;
    Transform[] joints;
    bool groundVisible;

    void PrepareLighting()
    {
        climber = FindFirstObjectByType<ClimbController>();
        if (!climber || !climber.visualRig) return;
        int layer = LayerMask.NameToLayer("FallArea");
        foreach (var zone in levelContainer.GetComponentsInChildren<FailCollider>())
            if (zone.gameObject.layer == layer && zone.TryGetComponent(out ground)) break;
        if (!ground) return;

        string[] names = { "Hips", "Spine1", "Head", "LeftArm", "LeftForeArm", "LeftHand",
            "RightArm", "RightForeArm", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot",
            "RightUpLeg", "RightLeg", "RightFoot" };
        joints = new Transform[names.Length];
        var rig = climber.visualRig.GetComponentsInChildren<Transform>(true);
        for (int i=0;i<names.Length;i++)
        {
            string name = "mixamorig:" + names[i];
            foreach (var bone in rig)
                if (bone.name == name) { joints[i]=bone; break; }
        }
        contact = new Batch(transform,material,"Ground contact",5,names.Length*2);
    }

    void DrawContact()
    {
        if (contact == null) return;
        if (shadowStrength<=0 || !ground || !ground.enabled || !climber ||
            climber.BodyPosition.y-ground.bounds.max.y>=4)
        {
            if (groundVisible) contact.Hide();
            groundVisible = false;
            return;
        }
        groundVisible = true;
        contact.BeginWorld();
        Bounds b = ground.bounds;
        float floor = b.max.y;
        for (int i=0;i<joints.Length;i++)
        {
            if (!joints[i]) continue;
            Vector3 p = joints[i].position;
            float height = Mathf.Max(0,p.y-floor);
            if (height>=1.55f) continue;
            float r = (i<3 ? .72f : .37f)+height*.19f;
            float alpha = shadowStrength * (i<3 ? .82f : .58f) * (1-Mathf.SmoothStep(0,1,height/1.55f));
            contact.Shadow(p,r,new Color(.035f,.055f,.14f,alpha),b);
        }
        contact.End();
    }

    void DrawGripShadows()
    {
        if(!climber || shadowStrength<=0) return;
        for(int i=0;i<2;i++)
        {
            var top = climber.HeldSurface(i);
            if(!top || !top.isActiveAndEnabled || !surfaces.TryGetValue(top,out var patch) ||
                patch.timed || !patch.tile.enabled) continue;
            var p = new Vector2(climber.padRb[i].position.x,top.SurfaceY-.028f);
            meadow.SoftBand(p, .19f,.048f,new Color(.045f,.058f,.105f,shadowStrength));
        }
    }

    void DrawSun(float aspect, Vector3 eye)
    {
        float drift = .036f*Mathf.Sin(elapsed*.21f) - .055f*Mathf.Sin((eye.x-origin.x)*.065f);
        float light = sunbeams*(.77f+.23f*altitude)*(.91f+.09f*Mathf.Sin(elapsed*.63f));
        float x = aspect*.28f + drift;
        var source = new Vector2(x,.51f);
        far.Glow(source,.43f,new Color(1,.88f,.58f,light*.74f));
        for (int i=0;i<5;i++)
        {
            float phase = seeds[i].w;
            float offset = (i-2)*.084f+.016f*Mathf.Sin(phase+elapsed*.32f);
            float strength = light*(.33f+.13f*Mathf.Sin(phase+elapsed*.45f));
            Vector2 start = source + new Vector2(offset,.02f);
            Vector2 end = start + new Vector2(-.54f+offset*.72f,-.79f+.105f*Mathf.Sin(phase));
            far.Ray(start,end,i%2==0 ? .042f : .013f,new Color(1,.91f,.65f,strength));
        }
    }

    sealed partial class Batch
    {
        public void Ray(Vector2 start,Vector2 end,float width,Color tint)
        {
            if(count+6>vertices.Length) return;
            Vector2 a=Vector2.right*width, b=a*2.7f;
            Point(start-a,tint,Vector2.left); Point(start+a,tint,Vector2.right); Point(end-b,tint,Vector2.left+Vector2.up);
            Point(start+a,tint,Vector2.right); Point(end+b,tint,Vector2.one); Point(end-b,tint,Vector2.left+Vector2.up);
        }

        public void SoftBand(Vector2 center,float rx,float ry,Color tint)
        {
            if(count+6>vertices.Length) return;
            Vector2 a=new Vector2(rx,ry), b=new Vector2(rx,-ry);
            Point(center-a,tint,-Vector2.one);Point(center+b,tint,new Vector2(1,-1));Point(center+a,tint,Vector2.one);
            Point(center-a,tint,-Vector2.one);Point(center+a,tint,Vector2.one);Point(center-b,tint,new Vector2(-1,1));
        }

        public void Shadow(Vector3 p,float r,Color tint,Bounds floor)
        {
            float x0=Mathf.Max(floor.min.x,p.x-r), x1=Mathf.Min(floor.max.x,p.x+r);
            float z0=Mathf.Max(floor.min.z,p.z-r), z1=Mathf.Min(floor.max.z,p.z+r);
            if(x1<=x0 || z1<=z0) return;
            float y=floor.max.y+.006f;
            void Corner(float x,float z) => Point(new Vector3(x,y,z),tint,new Vector2(x-p.x,z-p.z)/r);
            Corner(x0,z0); Corner(x1,z0); Corner(x1,z1);
            Corner(x0,z0); Corner(x1,z1); Corner(x0,z1);
        }
    }
}
