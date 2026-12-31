// Nhựa ABS bóng: đèn chính + bóng đổ + phản chiếu phòng chụp tính bằng công thức (không cần cubemap) + mép vát bắt sáng.
// TEXCOORD0 = khoảng cách (LDU) tới 3 cạnh gắt của tam giác, 100 = cạnh không gắt.
// Màu đỉnh alpha=1: lấy _BaseColor; alpha=0: lấy màu đỉnh (mesh đã gộp).
Shader "BrickBuild/Brick"
{
    Properties
    {
        _BaseColor("Color", Color) = (1,1,1,1)
        _Hot("Giữ sáng khi cảnh tối lại", Float) = 0
        [HideInInspector]_Src("Src", Float) = 1
        [HideInInspector]_Dst("Dst", Float) = 0
        [HideInInspector]_ZW("ZWrite", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor; float _Src, _Dst, _ZW, _Hot;
        CBUFFER_END
        #include "Mood.hlsl"
        float _BrickDim; // 0..1: làm dịu mọi thứ trừ cụm đang khoe
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst] ZWrite [_ZW] Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct A { float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; float3 e:TEXCOORD0; };
            float4 _BrickSweep; float _BrickSweepAt; // vệt sáng quét khi xong chặng
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; float3 n:TEXCOORD1; float3 e:TEXCOORD2; half4 c:COLOR; };
            V vert(A i)
            {
                V o; o.e = i.e; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n);
                o.c.rgb = lerp(SRGBToLinear(i.c.rgb), _BaseColor.rgb, i.c.a); o.c.a = _BaseColor.a; return o;
            }
            half box(half3 r, half3 d, half2 size, half soft)
            {
                half3 x = normalize(cross(half3(0,1,0), d)), y = cross(d, x); half z = dot(r, d); half2 q = abs(half2(dot(r, x), dot(r, y))) / max(z, .01);
                half2 k = smoothstep(size + soft, size - soft, q); return k.x * k.y * step(.01, z);
            }
            // Phòng chụp: nền sáng, một hộp đèn lớn cùng phía đèn chính, một dải đèn phía sau làm bóng mặt trên.
            half3 studio(half3 r, half3 L)
            {
                half3 c = lerp(_MoodGround.rgb, _MoodHorizon.rgb, smoothstep(-.5, .15, r.y)); c = lerp(c, _MoodSky.rgb, smoothstep(.25, 1, r.y));
                half3 back = normalize(half3(-L.x, .62, -L.z));
                return c + box(r, L, half2(.46,.34), .05) * 17 * _MoodKey.a + box(r, back, half2(.75,.20), .20) * 4 * _MoodAmbTop.a;
            }
            half4 frag(V i, bool front:SV_IsFrontFace):SV_Target
            {
                half3 n = normalize(i.n); n = front ? n : -n;
                half3 v = GetWorldSpaceNormalizeViewDir(i.w);
                Light l = GetMainLight(TransformWorldToShadowCoord(i.w)); half3 L = l.direction;
                half sh = l.shadowAttenuation, nl = dot(n, L), nv = saturate(dot(n, v));
                half key = saturate(nl * .85 + .15) * lerp(.18, 1, sh);
                half3 amb = lerp(_MoodAmbBot.rgb, _MoodAmbTop.rgb, n.y * .5 + .5);
                half3 alb = i.c.rgb, col = alb * (amb + key * _MoodKey.rgb);
                col += alb * alb * (1 - key) * .10;                       // màu hắt trong lòng nhựa, vùng tối không bị xám
                half fr = pow(1 - nv, 5), F = .042 + .6 * fr;
                half3 env = studio(reflect(-v, n), L); col += env * F * lerp(.55, 1, sh);
                float e = min(i.e.x, min(i.e.y, i.e.z)), px = max(fwidth(e), .001); half vis = saturate(1.6 - px); // nhỏ quá thì bỏ mép, tránh nhiễu
                half seam = 1 - smoothstep(.12, .30 + px, e), rim = smoothstep(.25, .55 + px * .5, e) * (1 - smoothstep(.9, 1.5 + px, e));
                col = col * (1 - seam * .5 * vis) + rim * vis * (.05 + .13 * key) * (.35 + alb);
                float d = dot(i.w, _BrickSweep.xyz) - _BrickSweepAt; col += exp(-d * d * 22) * .55 * dot(_BrickSweep.xyz, _BrickSweep.xyz);
                half lum = dot(col, half3(.3,.59,.11)); col = max(0, lerp(lum.xxx, col, 1.16));
                col = lerp(col, 1 - exp(-(col - .75) / .25) * .25, step(.75, col)); // ghìm vùng chói, giữ khối của viên trắng
                col = lerp(col, lum * half3(.30,.40,.58) + .02, _BrickDim * (1 - _Hot) * .78);
                if (_MoodFog.x > 0) col = MoodFog(col, i.w);
                return half4(col, saturate(i.c.a + env.r * F * .6));
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float4 p:POSITION, float3 n:NORMAL):SV_POSITION
            {
                float4 c = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(p.xyz), TransformObjectToWorldNormal(n), _LightDirection));
                #if UNITY_REVERSED_Z
                c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 frag():SV_Target { return 0; }
            ENDHLSL
        }
    }
}
