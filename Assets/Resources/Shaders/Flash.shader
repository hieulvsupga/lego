// Viên vừa khớp loé sáng rồi tắt, sáng nhất ở viền. _T chạy 0..1.
Shader "BrickBuild/Flash"
{
    Properties { _T("T", Float) = 0 _Seed("Seed", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _T, _Seed;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; };
            V vert(float4 p:POSITION, float3 n:NORMAL) { V o; o.w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i):SV_Target
            {
                half f = 1 - abs(dot(normalize(i.n), GetWorldSpaceNormalizeViewDir(i.w))); half k = (1 - _T) * (1 - _T);
                return half4(lerp(half3(1,.82,.25), half3(1,1,.9), k), k * (.55 + .45 * f));
            }
            ENDHLSL
        }
    }
}
