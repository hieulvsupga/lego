// Trời hoàng hôn cho cảnh cuối: mặt trời, mây vệt, dãy đồi.
Shader "BrickBuild/CineSky"
{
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
            #include "Mood.hlsl"
            struct V { float4 p:SV_POSITION; float3 d:TEXCOORD0; };
            V vert(float4 p:POSITION) { V o; o.p = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            half4 frag(V i):SV_Target
            {
                float3 d = normalize(i.d), s = normalize(_SunDir.xyz); half sun = saturate(dot(d, s)); half3 h = HorizonColor(d);
                half3 c = lerp(h, half3(.42,.20,.44), smoothstep(.02, .32, d.y)); c = lerp(c, half3(.05,.08,.26), smoothstep(.22, .85, d.y));
                float a = atan2(d.x, d.z); float band = sin(d.y * 55 + sin(a * 3) * 2.2 + sin(a * 7.3) * .8) * sin(d.y * 23 + a * 2);
                c += smoothstep(.25, .95, band) * smoothstep(.03, .12, d.y) * smoothstep(.5, .2, d.y) * (half3(.55,.20,.16) * (.35 + sun));
                c += half3(1,.55,.22) * (pow(sun, 9) * .45 + pow(sun, 90) * .6) + half3(1,.9,.65) * smoothstep(.9972, .9980, sun) * 1.2;
                float hill = .045 + .022 * sin(a * 5 + 1) + .014 * sin(a * 13) + .005 * sin(a * 31);
                c = lerp(c, h * .42 + half3(.03,.01,.06), smoothstep(hill + .002, hill - .002, d.y)); c = lerp(c, h, smoothstep(.02, -.01, d.y));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
