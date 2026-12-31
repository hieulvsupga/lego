// Tia lấp lánh 4 cánh. _T chạy 0..1.
Shader "BrickBuild/Star"
{
    Properties { _T("T", Float) = 0 _Seed("Seed", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+45" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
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
                float k = sin(_T * 3.14159), a = _T * .9 + _Seed * .1; float2 u = abs(mul(float2x2(cos(a), -sin(a), sin(a), cos(a)), i.u));
                float s = saturate(1 - (sqrt(u.x) + sqrt(u.y)) / max(.95 * sqrt(k), .01)), g = pow(saturate(1 - length(i.u)), 3) * .35;
                return half4(lerp(half3(1,.90,.55), 1, saturate(s * 5)), saturate(s * 5 + g) * k);
            }
            ENDHLSL
        }
    }
}
