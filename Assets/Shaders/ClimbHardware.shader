Shader "ClimbUp/Hardware"
{
    Properties
    {
        _Color ("Team", Color) = (1,1,1,1)
        _Charge ("Charge", Float) = -1
        _Flash ("Flash", Range(0,1)) = 0
        _Release ("Release", Float) = 0
        [HideInInspector] _SrcBlend ("Source", Float) = 1
        [HideInInspector] _DstBlend ("Destination", Float) = 0
        [HideInInspector] _ZWrite ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            half _Charge, _Flash, _Release;
            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 normal : TEXCOORD0;
                float2 band : TEXCOORD1;
                float glint : TEXCOORD2;
            };
            v2f vert(appdata_base input)
            {
                v2f o;
                input.vertex.z *= 1 + _Release;
                o.pos = UnityObjectToClipPos(input.vertex);
                o.normal = UnityObjectToWorldNormal(input.normal);
                o.band = input.texcoord.xy;
                float3 center = unity_ObjectToWorld._m03_m13_m23;
                float phase = frac(_Time.y*.16 + (_Charge < 0 ? dot(center.xy,float2(.041,.077)) : .29*_Color.b));
                o.glint = dot(o.normal,half3(.85,.38,-.1)) - (phase*22 - 1.4);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half light = saturate(dot(n, half3(-.44,.76,-.48)));
                half spec = saturate(dot(n, normalize(half3(-.32,.56,-.78))));
                half3 ink = half3(.055,.085,.17);
                half3 team = _Color.rgb;
                half3 color = team * (.68 + .46*light) + .13*light;
                color += .54*smoothstep(.954,.988,spec) + .12*pow(spec,10);
                // Each bevel has a constant band id. The second coordinate runs around the rim.
                if (i.band.x > 3.5)
                {
                    float cell = frac(i.band.y * 2) * 6;
                    half on = step(floor(cell)+.001, _Charge*6);
                    half mask = step(.09,frac(cell))*step(frac(cell),.91);
                    half3 led = lerp(saturate(team*1.35+.18),half3(1,.95,.66),_Flash);
                    color = lerp(ink,led,mask*(_Charge<0 ? .4 : on));
                }
                else if (i.band.x > 2.5)
                    color = lerp(team*.45, saturate(team*1.25+.5), saturate(_Charge+_Flash));
                else if (i.band.x > 1.5)
                {
                    color = half3(.41,.57,.76) * (.65+.6*light) + .18*spec;
                    half shine = saturate(1-abs(i.glint)*4);
                    color += half3(.72,.79,.84)*shine*shine*saturate(_Color.a);
                }
                else if (i.band.x > .5)
                    color = ink + half3(.09,.13,.18)*light;
                else
                    color += _Flash * .18;
                return fixed4(color,_Color.a);
            }
            ENDCG
        }
    }
}
