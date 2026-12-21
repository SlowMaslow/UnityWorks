Shader "ClimbUp/Character Toon"
{
    Properties
    {
        _Color ("Base Color", Color) = (1,0.70,0.40,1)
        _ShadowTint ("Shadow Tint", Color) = (0.66,0.43,0.31,1)
        _MidTint ("Midtone Tint", Color) = (0.88,0.76,0.62,1)
        _Threshold ("Light Threshold", Range(-0.5,0.8)) = 0.1
        _Softness ("Band Softness", Range(0.01,0.4)) = 0.15
        _RimStrength ("Sky rim", Range(0,0.5)) = 0.21
        _FacetLight ("Continuous plane shading", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Toon fullforwardshadows addshadow noforwardadd noambient novertexlights
        #pragma target 3.0
        fixed4 _Color, _ShadowTint, _MidTint;
        half _Threshold, _Softness, _FacetLight, _RimStrength;
        struct Input { float3 worldPos; };
        half4 LightingToon(SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half3 normal = normalize(s.Normal);
            half3 eye = normalize(viewDir);
            half3 sun = normalize(lightDir);
            half key = dot(normal, sun);
            half facing = saturate(dot(normal, eye));
            half sky = saturate(normal.y * .5h + .5h);

            // Broader half-tones keep the small facial planes visible as the climber turns.
            half width = _Softness + .16h;
            half mid = smoothstep(_Threshold-width, _Threshold+width, key);
            half lit = smoothstep(.57h-width, .57h+width, key);
            half3 shadow = _ShadowTint.rgb * half3(.77h,.86h,1.12h);
            half3 tone = lerp(shadow, _MidTint.rgb, mid);
            half3 sunlight = half3(1.025h,1.025h,1.015h);
            tone = lerp(tone, sunlight, lit);
            half3 planes = lerp(shadow, sunlight, saturate(.53h + .64h*key));
            tone = lerp(tone, planes, .32h + .4h*_FacetLight);
            tone = lerp(shadow,tone,saturate(atten));
            half3 fill = half3(.05h,.08h,.135h) * (1-lit) * facing;
            half3 base = s.Albedo * (tone + fill) * lerp(half3(1,1,1),saturate(_LightColor0.rgb),.15h);

            // A narrow sky reflection on upward and side-facing facets.
            half edge = 1-facing;
            half rim = edge*edge * smoothstep(.12h,.84h,sky);
            half3 rimTint = lerp(half3(.52h,.76h,1),half3(1,.92h,.66h),lit);
            half3 halfway = sun + eye;
            half sheen = saturate(dot(normal,halfway)*rsqrt(max(.001h,dot(halfway,halfway))));
            sheen *= sheen;
            sheen *= sheen;
            sheen *= sheen;
            return half4(base + rimTint*(_RimStrength*rim + .035h*sheen*lit*saturate(atten)),s.Alpha);
        }

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo=_Color.rgb;
            o.Alpha=1;
            o.Specular=0;
            o.Gloss=0;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
