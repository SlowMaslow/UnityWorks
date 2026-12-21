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
                // Preserve parallax projection but depth-test the scenery behind all opaque surfaces.
                #if defined(UNITY_REVERSED_Z)
                    o.vertex.z = 0;
                #else
                    o.vertex.z = o.vertex.w;
                #endif
                o.texcoord = input.texcoord;
                return o;
            }
            float _Overlap;
            float4 _Breeze; // lateral drift, crown ripple, aerial perspective, warm light
            fixed4 Panorama(v2f input) : SV_Target
            {
                // Adjacent copies meet halfway through their shared strip.
                float2 uv = input.texcoord;
                // One full wave across a repeat keeps the sample offset equal on both seams.
                float crown = smoothstep(.18, .92, uv.y);
                float wave = 1 - abs(uv.x*2 - 1);
                uv.x += crown * (_Breeze.x + _Breeze.y * wave * wave);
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
                c.rgb = lerp(c.rgb, half3(.68,.87,1)*c.a, _Breeze.z*(1-.45*crown));
                c.rgb += half3(1,.76,.34)*_Breeze.w*crown*c.a;
                return c;
            }
            ENDCG
        }
    }
}
