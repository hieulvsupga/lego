// Bóng mờ chỉ chỗ lắp: rõ ở phần nhìn thấy, mờ hơn ở phần bị viên khác che.
Shader "BrickBuild/Ghost"
{
    Properties { _BaseColor("Color", Color) = (0,.8,1,.4) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        CBUFFER_END
        struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; };
        V vert(float4 p:POSITION, float3 n:NORMAL)
        { V o; o.w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(n); return o; }
        half4 shade(V i)
        {
            half f = 1 - abs(dot(normalize(i.n), GetWorldSpaceNormalizeViewDir(i.w)));
            half pulse = .85 + .15 * sin(_Time.y * 4);
            return half4(_BaseColor.rgb * (.75 + .5 * f), saturate(_BaseColor.a * (.7 + f) * pulse));
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i):SV_Target { return shade(i); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off ZTest Greater Cull Back Offset -1,-1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i):SV_Target { half4 c = shade(i); c.a *= .3; return c; }
            ENDHLSL
        }
    }
}
