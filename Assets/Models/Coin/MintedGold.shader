Shader "ClimbUp/Minted Gold"
{
    Properties { _MainTex ("Reward artwork", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Varyings { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float shine:TEXCOORD1; };
            Varyings vert(float4 vertex:POSITION, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.uv = uv;
                float3 center = unity_ObjectToWorld._m03_m13_m23;
                float phase = frac(_Time.y*.44 + dot(center.xy,float2(.13,.21)));
                o.shine = uv.x + uv.y*.45 - (phase*6-.35);
                return o;
            }
            fixed4 frag(Varyings i):SV_Target
            {
                if (i.uv.y < 0)
                {
                    float y = saturate(-i.uv.y-1);
                    half3 edge = lerp(half3(.52,.14,.015),half3(1,.65,.06),y);
                    edge += half3(.44,.45,.32)*saturate(1-abs(y-.76)*9);
                    return half4(edge*i.uv.x,1);
                }
                half4 art = tex2D(_MainTex,i.uv);
                half3 gold = lerp(half3(.66,.27,.02), art.rgb, art.a);
                float glint = saturate(1-abs(i.shine)*12);
                return half4(gold+glint*glint*half3(.23,.32,.43),1);
            }
            ENDCG
        }
    }
}
