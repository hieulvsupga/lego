// Vòng sáng + tia bắn ra lúc viên vào khớp. _T chạy 0..1.
Shader "BrickBuild/Burst"
{
    Properties { _T("T", Float) = 0 _Seed("Seed", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _T, _Seed;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; float2 u:TEXCOORD0; };
            V vert(float4 p:POSITION, float2 u:TEXCOORD0) { V o; o.p = TransformObjectToHClip(p.xyz); o.u = u; return o; }
            half4 frag(V i):SV_Target
            {
                float r = length(i.u), e = 1 - pow(1 - _T, 3), fade = 1 - _T;
                float w = .13 * fade + .015, ring = smoothstep(w, 0, abs(r - e * .62)) * fade;
                float a = atan2(i.u.y, i.u.x) / 6.28318 * 11 + _Seed, id = floor(a), h = frac(sin(id * 12.99 + _Seed) * 437.5);
                float mid = e * lerp(.62, .95, h), len = .17 * fade + .02, side = abs(frac(a) - .5) * r * .57;
                float spark = smoothstep(len, 0, abs(r - mid)) * smoothstep(.050 * fade + .006, .012 * fade, side) * saturate(fade * 1.6);
                float core = smoothstep(.45, 0, r) * saturate(1 - _T * 4) * .75;
                half3 pal = h < .4 ? half3(1,.62,.02) : h < .7 ? half3(1,.22,.10) : half3(1,.85,.05);
                half3 c = lerp(lerp(half3(1,.70,.10), half3(1,1,.95), smoothstep(.35, .9, ring + core)), pal, saturate(spark * 2));
                return half4(c, saturate(ring * .85 + spark + core));
            }
            ENDHLSL
        }
    }
}
