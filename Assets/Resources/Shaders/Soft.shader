// Đốm mềm: quầng đèn (cộng sáng) và khói (trộn). Dùng cho hạt và billboard.
Shader "BrickBuild/Soft"
{
    Properties { _Tint("Tint", Color) = (1,1,1,1) _Core("Core", Float) = 0 [HideInInspector]_Dst("Dst", Float) = 10 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha [_Dst] ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint; float _Core, _Dst;
            CBUFFER_END
            struct A { float4 p:POSITION; half4 c:COLOR; float2 u:TEXCOORD0; };
            struct V { float4 p:SV_POSITION; half4 c:COLOR; float2 u:TEXCOORD0; };
            V vert(A i) { V o; o.p = TransformObjectToHClip(i.p.xyz); o.c = i.c * _Tint; o.u = i.u * 2 - 1; return o; }
            half4 frag(V i):SV_Target
            {
                half d = saturate(1 - length(i.u)), a = d * d * (3 - 2 * d); half core = pow(d, 5) * _Core;
                half star = _Core * .5 * saturate(1 - abs(i.u.x)) * exp(-abs(i.u.y) * 34); // vệt loé ngang của ống kính
                return half4(i.c.rgb + core, saturate(a * a * .55 * (_Core > 0 ? 1 : 1.8) + core + star) * i.c.a);
            }
            ENDHLSL
        }
    }
}
