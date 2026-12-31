// Mặt bàn: đĩa sáng mềm + bóng đổ. Nhìn từ dưới lên thì trong suốt.
Shader "BrickBuild/Floor"
{
    Properties { _BaseColor("Color", Color) = (1,1,1,.42) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float2 u:TEXCOORD1; };
            V vert(float4 p:POSITION, float2 u:TEXCOORD0) { V o; o.w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(o.w); o.u = u*2-1; return o; }
            half4 frag(V i):SV_Target
            {
                half d = saturate(1 - length(i.u)); half disc = smoothstep(0, .7, d);
                half s = 1 - GetMainLight(TransformWorldToShadowCoord(i.w)).shadowAttenuation;
                half a = disc * _BaseColor.a; half sa = s * .45 * disc;
                half o = a + sa * (1 - a);
                return half4(lerp(_BaseColor.rgb, half3(.03,.14,.36), saturate(sa * 1.8)), max(o, .0001));
            }
            ENDHLSL
        }
    }
}
