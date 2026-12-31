Shader "BrickBuild/Sky"
{
    Properties { _Top("Top", Color) = (.10,.52,.96,1) _Bottom("Bottom", Color) = (.52,.84,1,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Top, _Bottom;
            float4 vert(float4 p:POSITION):SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag(float4 p:SV_POSITION):SV_Target { float2 uv = GetNormalizedScreenSpaceUV(p); float2 q = (uv - float2(.5,.6)) * float2(1, 1.5); half3 c = lerp(_Bottom, _Top, uv.y).rgb; return half4(lerp(c, half3(.80,.95,1), exp(-dot(q, q) * 6) * .62), 1); }
            ENDHLSL
        }
    }
}
