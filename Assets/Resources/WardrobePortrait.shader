Shader "Hidden/ClimbUp/WardrobePortrait"
{
    Properties
    {
        _Color ("Base Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Varyings
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
            };
            Varyings vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.normal = mul((float3x3)UNITY_MATRIX_V, UnityObjectToWorldNormal(input.normal));
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normal);
                half key = dot(n, normalize(half3(-0.60, 0.66, 0.74)));
                half fill = saturate(dot(n, normalize(half3(0.65, 0.2, 0.7))));
                half rim = pow(1 - saturate(n.z), 3) * saturate(n.y + 0.35);
                half3 light = half3(0.59,0.49,0.48)
                    + half3(0.49,0.52,0.51) * smoothstep(-0.46, 1, key)
                    + half3(0.09,0.13,0.19) * fill;
                return half4(_Color.rgb * light + half3(0.19,0.22,0.28) * rim, 1);
            }
            ENDCG
        }
    }
}
