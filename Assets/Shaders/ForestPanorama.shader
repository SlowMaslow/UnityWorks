Shader "ClimbUp/Forest Panorama"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Overlap ("Overlap", Range(0.01, 0.3)) = 0.14
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Panorama
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct v2f { float4 vertex : SV_POSITION; float2 texcoord : TEXCOORD0; };
            v2f Vert(appdata_base input)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(input.vertex);
                o.texcoord = input.texcoord;
                return o;
            }
            float _Overlap;
            fixed4 Panorama(v2f input) : SV_Target
            {
                // Adjacent copies meet halfway through their shared strip.
                float2 uv = input.texcoord;
                float period = 1 - _Overlap;
                uv.x = (uv.x - .5) * period + .5;
                fixed4 c = tex2D(_MainTex, uv);
                c.rgb *= c.a;
                if (abs(uv.x - .5) > .5 - _Overlap)
                {
                    float side = sign(uv.x - .5);
                    float2 other = uv - float2(side * period, 0);
                    fixed4 b = tex2D(_MainTex, other);
                    b.rgb *= b.a;
                    // Composite the left edge over the right. The crown must stay
                    // opaque above the neighbouring, shorter tree.
                    float x = side > 0 ? other.x : uv.x;
                    fixed4 front = side > 0 ? b : c;
                    fixed4 back = side > 0 ? c : b;
                    front *= smoothstep(0, .32 * _Overlap, x);
                    back *= 1 - smoothstep(.72 * _Overlap, _Overlap, x);
                    c = front + back * (1 - front.a);
                }
                return c;
            }
            ENDCG
        }
    }
}
