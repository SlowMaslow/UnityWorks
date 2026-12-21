Shader "ClimbUp/RuinFloor"
{
    Properties
    {
        _Stone ("Slate", Color) = (.24,.26,.30,1)
        _Moss ("Moss", Color) = (.21,.29,.12,1)
        _Size ("Slab size", Float) = 1.4
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows
        #pragma target 3.0
        struct Input { float3 worldPos; float3 worldNormal; };
        half3 _Stone, _Moss;
        float _Size;

        float hash(float2 p)
        {
            float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
            q += dot(q,q.yzx + 33.33);
            return frac((q.x + q.y) * q.z);
        }

        float noise(float2 p)
        {
            float2 cell = floor(p);
            float2 f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                        lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y);
        }

        void surf(Input i, inout SurfaceOutput o)
        {
            float top = abs(i.worldNormal.y);
            float2 uv = top > .5 ? i.worldPos.xz :
                float2(abs(i.worldNormal.x) > .5 ? i.worldPos.z : i.worldPos.x, i.worldPos.y);
            uv /= max(.1,_Size) * float2(1,.66);
            float footprint = max(fwidth(uv.x),fwidth(uv.y));
            uv.x += hash(floor(uv.y).xx) * .68;
            float2 id = floor(uv);
            float seed = hash(id);
            float2 p = frac(uv) - .5;
            float2 gap = (.5 - abs(p)) * float2(1,.66);
            float edge = min(min(gap.x,gap.y), (gap.x + gap.y - .035 - seed*.04)*.707);
            float grit = noise(uv * float2(28,18));
            edge += .012*(grit-.5);
            float aa = clamp(fwidth(edge),.002,.03);
            float slab = smoothstep(.01-aa,.01+aa,edge);
            float bevel = 1-smoothstep(.031-aa,.031+aa,edge);
            float light = gap.x < gap.y ? -sign(p.x) : sign(p.y);
            float tone = .86 + seed*.32 + .065*step(.16,p.x*.55+p.y) + .05*grit;
            half3 stone = _Stone * (tone + bevel * light * .38);
            float patch = noise(uv*float2(6,4)) + .44*grit;
            float moss = smoothstep(.79,1.02,patch) * (1-smoothstep(.01,.085,edge));
            half3 color = lerp(_Stone*.32,stone,slab);
            color = lerp(color,_Moss*(.65 + grit*.48),moss);
            color = lerp(color,_Stone*.94,smoothstep(.04,.31,footprint));
            color *= .68 + .32*top;
            o.Albedo = color*.78;
            o.Emission = color*.22;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
