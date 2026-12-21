Shader "CrazyRun/Lacquer"
{
 Properties { _MainTex ("Distance", 2D) = "white" {} }
 SubShader {
 Tags { "Queue"="Geometry" "RenderType"="Opaque" }
 Pass {
 Cull Off ZWrite Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.0
 #include "UnityCG.cginc"
 sampler2D _MainTex, _Hint;
 float4 _HalfBoard, _Window;
 float _HintOn, _Skin;
 float4 _Ball, _Goal, _Travel;
 struct V {float4 pos:SV_POSITION; float2 p:TEXCOORD0;};
 V vert(appdata_base v) {
    V o;
    o.pos=UnityObjectToClipPos(v.vertex);
    o.p=mul(unity_ObjectToWorld,v.vertex).xz;
    return o;
 }
 float box(float2 p,float2 b,float r) {
    float2 q=abs(p)-b+r;
    return length(max(q,0))+min(max(q.x,q.y),0)-r;
 }
 float edge(float x,float w){return 1-smoothstep(-w,w,x);}
 float dist(float2 p){float d=(tex2D(_MainTex,p/_HalfBoard.z+.5).r-.5)*3;
    float rim=-box(p,_Ball.zw,.38);
    return min(d,rim);}
 float3 lacquer(float3 col,float d,float2 grad,float width) {
    float a=saturate(1+d/width);
    float3 n=normalize(float3(grad*a,sqrt(max(.001,1-a*a))));
    float3 h=normalize(float3(-.32,.68,.78));
    float l=dot(n,h);
    float spec=pow(saturate(l),36)+.33*pow(saturate(dot(n,normalize(float3(.78,-.56,.54)))),44);
    float rim=pow(a,7);
    return col*(.70+.40*l-.18*rim)+.58*spec+.15*rim+.075*pow(saturate(n.y),3);
 }
 sampler2D _Noise;
 float _Classic;
 float rnd(float2 p){return tex2D(_Noise,p/256).r-.5;}
 float timber(float2 p){
    float warp=rnd(p*float2(.45,.86))*.38+rnd(p*float2(1.2,2.1))*.058;
    p.y+=warp;
    float g=rnd(p*float2(.64,5))*.44+rnd(p*float2(1.8,24))*.62;
    g+=rnd(p*float2(5,51))*.30;
    return g+.15*sin(40*p.y+8*g);
 }
 float3 brass(float t){
    return lerp(float3(.41,.19,.037),float3(1,.72,.24),saturate(t*1.25))+
           float3(.28,.29,.55)*pow(saturate(t),5);
 }
 float3 stud(float3 c,float2 q,float radius,float w){
    q/=radius;
    float r=length(q);
    float t=.54+.5*q.y-.38*q.x;
    float3 metal=brass(t)+.4*exp(-16*dot(q+float2(.38,-.4),q+float2(.38,-.4)));
    metal*=1-.78*edge(abs(q.y+.9*q.x)-.105,.075)*edge(r-.82,.05);
    c=lerp(c,float3(.21,.089,.012),edge(r-1.18,w/radius));
    return lerp(c,metal,edge(r-1,w/radius));
 }
 float3 oak(float2 p,float d,float2 g,float w){
    float2 side=abs(p)-_HalfBoard.xy;
    // Compare distances along both axes even on the centerline of a rail.
    float vertical=step(abs(g.y),abs(g.x));
    if(d<-.24 && max(side.x,side.y)<-1.5){
        float alongX=dist(p+float2(.37,0))+dist(p-float2(.37,0));
        float alongY=dist(p+float2(0,.37))+dist(p-float2(0,.37));
        vertical=step(alongY,alongX);
    }
    if(max(side.x,side.y)>-1.5) vertical=step(side.y,side.x);
    float2 uv=lerp(p,p.yx,vertical);
    float f=timber(uv*1.14);
    float3 wood=float3(.92,.675,.398)+float3(.23,.27,.25)*f;
    float bevel=saturate(1+d/.19);
    float light=dot(g,float2(-.52,.83));
    wood*=1+bevel*(light*.49-.22);
    wood+=float3(.19,.18,.13)*exp(-abs(d+.16)*31);
    wood-=float3(.12,.10,.045)*exp(-abs(d+.23)*38);
    return wood;
 }
 float4 _Pair0, _Pair1, _Pair2, _Pair3, _Pair4, _Opened;
 float4 _Type0, _Type1, _Type2, _Type3, _Type4;
 float _Last, _Puzzle;
 float3 mechanism(float3 col,float2 p,float4 pair,float4 config,float opened,float w){
    if(config.w<.5) return col;
    float turn=config.x, kind=config.y;
    bool pad=config.z>.5;
    float3 ink=float3(.012,.14,.18);
    float3 accent=kind>1.5 ? float3(.92,.33,1) : lerp(float3(1,.64,.025),float3(.025,.82,.98),kind);
    float2 q=p-pair.xy;
    float r=length(q);
    float press=smoothstep(0,.5,opened);
    if(pad && r<.84){
        if(_Classic>.5) ink=float3(.16,.072,.022);
        col=lerp(col,ink,edge(r-.73,w));
        if(_Classic>.5) col=lerp(col,brass(.5+q.y*.63-q.x*.28),edge(r-.675,w));
        col=lerp(col,accent*(.76+.2*q.y),edge(r-.62,w));
        col=lerp(col,lerp(accent*(1.04+.26*q.y),ink,press),edge(length(q-float2(0,.065*(1-press)))-.535,w));
        if(config.w>1.5){
            float2 arc=float2(q.x*sign(q.y),abs(q.y));
            float ring=max(abs(r-.425)-.032,.14-arc.y);
            float tip=max(abs(arc.x-.34)+abs(arc.y-.24)*.64-.114,.15-arc.y);
            col=lerp(col,lerp(ink,accent,press),edge(min(ring,tip),w));
        }
        float mark=kind>1.5 ? box(q,.185,.025) : lerp(length(q)-.2,abs(q.x)+abs(q.y)-.32,kind);
        col=lerp(col,lerp(ink,accent,press),edge(mark,w));
        col+=.48*edge(abs(r-.57)-.033,w)*saturate(q.y*3)*(1-press);
    }
    q=p-pair.zw;
    q=lerp(q,q.yx,turn);
    if(abs(q.x)<.78 && abs(q.y)<1.02){
        // Guide rails remain visible when the sliding panels retract.
        float2 rail=float2(q.x,abs(q.y)-.805);
        col=lerp(col,ink,edge(box(rail,float2(.59,.09),.05),w));
        col=lerp(col,accent,edge(box(rail,float2(.44,.05),.03),w));
        float slide=smoothstep(0,1,opened);
        float2 u=float2(q.x,abs(q.y)-2*slide);
        float frame=max(box(u,float2(.62,.92),.1),abs(q.y)-.9);
        col=lerp(col,ink,edge(frame,w));
        float stripe=step(.49,frac(2.7*(q.x+q.y)));
        float3 metal=lerp(accent,accent*.34,stripe)*(.94+.26*q.x);
        if(_Classic>.5){
            ink=float3(.17,.064,.012);
            metal=brass(.51+.37*cos(q.x*6-1.2)+.09*q.y);
            metal*=1-.4*edge(abs(q.y)-.025,w);
        }
        col=lerp(col,metal,edge(frame+.09,w));
        float badge=length(q)+slide;
        col=lerp(col,ink,edge(badge-.41,w));
        float insignia=kind>1.5 ? box(q,.17,.025) : lerp(length(q)-.19,abs(q.x)+abs(q.y)-.3,kind);
        col=lerp(col,accent,edge(insignia+slide,w));
        if(_Classic>.5 && slide<.95) col=stud(col,abs(q)-float2(.33,.6+slide),.094,w);
    }
    return col;
 }
 float4 _Coins[3];
 float3 token(float3 baseCol,float2 p,float4 item,float w){
    float2 q=p-item.xy;
    if(item.w<.5 || any(abs(q)>1.1)) return baseCol;
    float age=_Time.y-item.z;
    if(item.w>1.5){
        if(age>.38) return baseCol;
        float t=saturate(age/.38);
        float k=abs(length(q)-.36-.59*t);
        float rays=abs(frac(atan2(q.y,q.x)*1.27324+.5)-.5);
        return lerp(baseCol,float3(1,.89,.28),edge(k-.072,w)*edge(rays-.12,w)*(1-t));
    }
    float r=length(q);
    float shine=.52+.47*sin(3.4*q.x+4*q.y+_Time.y*2.7+item.x);
    float3 col=baseCol*(1-.64*edge(length(q-float2(.04,-.09))-.46,.08));
    col=lerp(col,float3(.35,.125,.01),edge(r-.449,w));
    col=lerp(col,brass(.47+shine*.62),edge(r-.406,w));
    col=lerp(col,float3(.67,.28,.013),edge(r-.32,w));
    col=lerp(col,float3(1,.54,.025)+float3(.11,.23,.06)*shine,edge(r-.272,w));
    float star=length(q)*(.98-.29*cos(5*atan2(q.x,q.y)))-.146;
    col=lerp(col,float3(.68,.27,.005),edge(star-.039,w));
    return lerp(col,float3(1,.973,.61),edge(star,w));
 }
 float4 frag(V i):SV_Target {
    float2 p=i.p;
    float w=max(.009,fwidth(p.x)*.58);
    float noise=frac(52.982*frac(dot(floor(i.pos.xy),float2(.06711,.00584))))-.5;
    float3 col=lerp(float3(.32,.68,.71),float3(.78,.93,.91),saturate(.58+p.y*.028-p.x*.014));
    if(_Classic>.5){
        float f=timber(p*.49)+.44*rnd(p*float2(.21,1.3));
        col=(float3(.54,.278,.14)+float3(.32,.23,.17)*f+noise*.055)*
            (1+.14*sin(.42*p.x+.19*p.y)+.08*cos(1.37*p.x+.68*p.y));
    }
    float3 table=col;
    float shadow=box(p+float2(-.18,.37),_HalfBoard.xy+.53,1.08);
    col*=1-lerp(.37,.71,_Classic)*exp(-max(0,shadow)*1.45);
    float rim=box(p,_HalfBoard.xy+.55,1.06);
    float2 ng=normalize(sign(p)*max(.0001,abs(p)-_HalfBoard.xy+.51));
    float3 shell=lacquer(float3(.012,.205,.226),rim,ng,.32)
        +.56*edge(abs(rim+.13)-.024,w)-.06*edge(rim+.41,w);
    if(_Classic>.5) shell=oak(p,rim,ng,w)*(.87+.16*ng.y);
    col=lerp(col,shell,edge(rim,w));
    float outer=box(p,_HalfBoard.xy-.02,.68);
    if(outer < w){
        float d=dist(p);
        float2 g=float2(dist(p+float2(.042,0))-dist(p-float2(.042,0)),dist(p+float2(0,.042))-dist(p-float2(0,.042)));
        g=normalize(g+float2(.00001,.00001));
        float3 floorCol=lerp(float3(.96,.865,.735),float3(1,.975,.884),saturate(.72+.013*p.y-.008*p.x));
        floorCol*=1-.18*exp(-max(d,0)*5)-.28*exp(-max(dist(p+float2(-.09,.22)),0)*6);
        float3 wall=lacquer(float3(.974,.062,.049),d,g,.32);
        wall+=float3(.085,.022,.024)*exp(-abs(d+.32)*10);
        if(_Classic>.5){
            float2 side=abs(p)-_HalfBoard.xy;
            float mitre=abs(side.x-side.y);
            float occlusion=dist(p+float2(-.15,.42));
            floorCol=(float3(.026,.34,.163)+noise*.092+rnd(p*19)*.064+rnd(p*3)*.035)
                     *(.48+.52*smoothstep(-.1,.64,occlusion))*(1-.46*exp(-max(0,d)*6));
            wall=oak(p,d,g,w);
            if(max(side.x,side.y)>-1.6) wall*=1-.29*edge(mitre-.019,w);
            wall*=1-.18*edge(abs(max(side.x,side.y)+.015)-.017,w);
        }
        float3 board=lerp(floorCol,wall,edge(d,w));
        if(_Puzzle>.5){
            board=mechanism(board,p,_Pair0,_Type0,_Opened.x,w);
            board=mechanism(board,p,_Pair1,_Type1,_Opened.y,w);
            board=mechanism(board,p,_Pair2,_Type2,_Opened.z,w);
            board=mechanism(board,p,_Pair3,_Type3,_Opened.w,w);
            board=mechanism(board,p,_Pair4,_Type4,_Last,w);
        }
        if(_HintOn>.5){
            float dots=tex2D(_Hint,p/_HalfBoard.z+.5).r;
            board=lerp(board,lerp(float3(.035,.22,.79),float3(1,.89,.43),_Classic),dots);
        }
        [unroll] for(int k=0;k<3;k++) board=token(board,p,_Coins[k],w);
        float2 q=p-_Goal.xy;
        float slot=box(q,_Goal.zw,.22);
        board=lerp(board,float3(.015,.32,.19),edge(slot,w));
        board=lerp(board,lerp(float3(.03,.85,.39),float3(.005,.51,.25),saturate(q.y*.66+.5)),edge(slot+.083,w));
        float pole=box(q+float2(.34,0),float2(.042,.51),.027);
        board=lerp(board,lerp(float3(1,.98,.85),brass(.87),_Classic),edge(pole,w));
        if(_Classic>.5) board=lerp(board,brass(.94),edge(length(q+float2(.34,-.53))-.09,w));
        q.y+=.055*sin(7*q.x);
        float flag=box(q-float2(.075,.195),float2(.397,.284),.015);
        float chk=frac((floor((q.x+.32)*6.25)+floor((q.y+.09)*5.25))*.5);
        board=lerp(board,chk<.25?float3(.035,.12,.15):float3(1,1,.95),edge(flag,w));
        col=lerp(col,board,edge(outer,w));
    }
    if(_Classic>.5){
        float2 corner=p-sign(p)*(_HalfBoard.xy-.24);
        if(length(corner)<.54) col=stud(col,corner,.34,w);
    }
    float2 b=p-_Ball.xy;
    float t=saturate(dot(b,_Travel.xy)/max(.001,dot(_Travel.xy,_Travel.xy)));
    float streak=length(b-_Travel.xy*t);
    col=lerp(col,lerp(float3(.08,.47,1),float3(1,.08,.019),_Classic),.64*(1-t)*exp(-streak*streak*8)*_Travel.z);
    col=lerp(col,lerp(float3(.55,.95,1),float3(1,.65,.29),_Classic),.63*(1-t)*exp(-streak*streak*60)*_Travel.z);
    col*=1-.62*exp(-pow(length(b-float2(.08,-.13))*1.91,2));
    float radius=length(b);
    if(radius < .5+w){
       float3 n=float3(b*2,sqrt(saturate(1-dot(b,b)*4)));
       float3 blue=lerp(float3(.006,.026,.29),float3(.025,.27,1),saturate(n.y+.68));
       blue+=float3(.03,.37,.8)*pow(saturate(-n.y),4);
       blue+=float3(.31,.60,1)*pow(1-n.z,3);
       if(_Classic>.5){
           blue=float3(.38,.008,.018)+float3(.57,.022,.03)*saturate(.6+n.y-.26*n.x);
           blue+=float3(.68,.09,.04)*pow(saturate(-n.y+.15*n.x),3);
           blue*=1-.46*pow(1-n.z,2);
           blue+=float3(.42,.12,.08)*pow(1-n.z,6);
       }
       if(_Skin>.5){
           float3 tint=_Skin<1.5?float3(1,.48,.015):_Skin<2.5?float3(.67,.14,1):float3(.87,.96,1);
           blue=tint*(.32+.68*saturate(.6+n.y-.26*n.x))+.23*pow(1-n.z,3);
           blue+=tint*.55*pow(saturate(-n.y+.15*n.x),3);
       }
       blue+=.9*exp(-28*dot(n.xy-float2(-.37,.46),n.xy-float2(-.37,.46)));
       blue+=lerp(.75,.3,_Classic)*edge(box(float2(n.x-.42,n.y-.52+.38*n.x),float2(.23,.075),.06),.045);
       blue+=.52*pow(saturate(dot(n,normalize(float3(-.75,-.56,.21)))),50);
       col=lerp(col,blue,edge(radius-.5,w));
    }
    if(_Window.w>.5) col=lerp(col,table,smoothstep(_Window.z-.35,_Window.z,abs(p.x-_Window.x)));
    return float4(col+noise*.013,1);
 }
 ENDCG
 }
 }
}
