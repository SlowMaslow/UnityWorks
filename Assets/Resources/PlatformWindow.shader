Shader "ClimbUp/Platform Window"
{
    Properties
    {
        [PerRendererData] _MainTex ("Tile", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Edges, _Run, _TileUV, _Wave, _Window;
            half4 _Hue, _RendererColor;
            float2 _Flip;
            struct Varyings
            {
                float4 position:SV_POSITION;
                float2 uv:TEXCOORD0;
                float2 cell:TEXCOORD1;
                float2 world:TEXCOORD2;
                half4 color:COLOR;
            };

            Varyings vert(float4 vertex:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR)
            {
                Varyings o;
                vertex.xy *= _Flip;
                o.position = UnityObjectToClipPos(vertex);
                o.world = mul(unity_ObjectToWorld, vertex).xy;
                o.uv = uv;
                o.cell = (uv - _TileUV.xy) * _TileUV.zw;
                o.color = color * _RendererColor;
                return o;
            }

            half4 frag(Varyings i):SV_Target
            {
                float2 p = i.cell;
                half4 tile = tex2D(_MainTex,i.uv)*i.color;
                // x: solid, y: remaining fraction (-1 at rest), z: last second, w: elapsed transition
                float solid = _Window.x;
                float fill = _Window.y;
                float pulse = .5 + .5*sin(_Time.y*3);
                float warning = _Window.z * (.7 + .3*cos(_Time.y*18));
                half3 hue = lerp(_Hue.rgb,half3(1,.36,.025),_Window.z);
                half3 light = lerp(hue,half3(1,1,.92),.28 + warning*.36);
                half3 ink = half3(.035,.075,.16);
                float wave = saturate((_Window.w - saturate((distance(i.world,_Wave.xy)-_Wave.z)*_Wave.w)*.14)/.12);
                float flash = 4*wave*(1-wave);
                float noise = frac(dot(floor(i.world*48),float2(.754877,.56984)));
                float opacity = lerp(saturate(1.35*wave-.35*noise),wave,solid);
                float amount = lerp(1-solid,solid,opacity);
                // The collider changes immediately. Always distinguish a fresh grip from a lost one.
                amount = lerp(amount,solid,.42);
                half3 rgb = lerp(lerp(tile.rgb,hue,.32),tile.rgb,amount);
                rgb = lerp(rgb,light,flash*.68);
                float alpha = solid>.5 ? tile.a*lerp(.32,1,amount) : lerp(tile.a,1,amount)*step(.01,tile.a);

                // Only exposed sides contribute, so adjacent cells share one silhouette.
                float4 edge = float4(p.x,1-p.x,p.y,1-p.y) + (1-_Edges)*2;
                float dx = min(edge.x,edge.y), dy = min(edge.z,edge.w);
                float d = min(dx,dy);
                float along = dx<dy ? p.y : p.x;
                float dash = 1-smoothstep(.32,.39,abs(frac(along*4)-.5));
                float stripe = (1-smoothstep(.034,.058,d))*dash;
                float halo = saturate(1-d*6);
                float ghost = 1-solid;
                float outline = ghost * max(dash*(1-smoothstep(.066,.09,d)),halo*.52)*(.91+.09*pulse);
                half3 rim = lerp(hue,light,.42+.45*pulse);
                rgb = lerp(rgb,lerp(ink,rim,stripe),outline);
                rgb += ghost * hue * halo * .16;
                alpha = max(alpha,outline);

                // One continuous strip per exposed span, including multi-row groups.
                if (fill>=0 && edge.w<.18)
                {
                    float x = (_Run.x+p.x)*_Run.y;
                    float dist = abs(edge.w-.065);
                    float track = 1-smoothstep(.052,.073,dist);
                    float bar = (1-smoothstep(.022,.042,dist))*step(x,fill);
                    float tip = saturate(1-abs(x-fill)/(_Run.y*.08));
                    rgb = lerp(rgb,lerp(ink,half3(.82,.19,.015),warning*.68),track*.94);
                    rgb = lerp(rgb,lerp(hue,light,.55+warning*.45),bar);
                    rgb += light*(.25*bar + .46*tip*track + .18*saturate(1-dist*7)*step(x,fill));
                    alpha = max(alpha,track);
                }
                return half4(rgb,alpha);
            }
            ENDCG
        }
    }
}
