Shader "ClimbUp/Forest Air"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct V { float4 pos:SV_POSITION; fixed4 tint:COLOR; float2 uv:TEXCOORD0; };
            V vert(appdata_full v)
            {
                V o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.tint = v.color;
                o.uv = v.texcoord.xy;
                return o;
            }
            fixed4 frag(V i):SV_Target
            {
                fixed falloff = saturate(1-dot(i.uv,i.uv));
                return fixed4(i.tint.rgb,i.tint.a*falloff*falloff);
            }
            ENDCG
        }
    }
}
