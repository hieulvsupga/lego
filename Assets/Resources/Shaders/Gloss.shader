// Lớp bóng loáng phủ lên cụm vừa xong: ánh ngọc trai + dải sáng trôi chậm như lau bóng. _K: độ hiện, _At: vị trí dải sáng.
Shader "BrickBuild/Gloss"
{
    Properties { _K("K", Float) = 0 _At("At", Float) = 0 _Dir("Dir", Vector) = (1,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _K, _At; float4 _Dir;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; };
            V vert(float4 p:POSITION, float3 n:NORMAL) { V o; o.w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i):SV_Target
            {
                half3 n = normalize(i.n), v = GetWorldSpaceNormalizeViewDir(i.w); half f = pow(1 - saturate(dot(n, v)), 2);
                float x = dot(i.w, _Dir.xyz) + dot(n, _Dir.xyz) * .10 - _At; // pháp tuyến làm dải sáng uốn theo khối như chất lỏng
                half wide = exp(-x * x * 7), thin = exp(-pow(x + .75, 2) * 90) * .7, band = saturate(wide * .85 + thin);
                half3 pearl = .5 + .5 * cos(6.283 * (dot(n, v) * .9 + dot(i.w, float3(.18,.25,.12)) + float3(.0,.33,.60)));
                half3 c = lerp(lerp(half3(.55,.75,1), pearl, .55), half3(1,.99,.94), band);
                half after = smoothstep(.2, -1.2, x); // phần dải sáng đã đi qua thì bóng hơn
                return half4(c, saturate(band * .92 + f * .55 * after + .16 * after) * _K);
            }
            ENDHLSL
        }
    }
}
