// Mặt đường chiều muộn: nhựa ẩm phản nắng, vạch kẻ, vũng sáng đèn pha chạy theo xe. Toạ độ thế giới, đường dọc trục Z.
Shader "BrickBuild/Road"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Mood.hlsl"
            float4 _CineCar; // x,z: tâm xe; y: đèn pha; w: đèn phanh
            struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; };
            V vert(float4 p:POSITION) { V o; o.w = TransformObjectToWorld(p.xyz); o.p = TransformWorldToHClip(o.w); return o; }
            float hash(float2 p) { p = frac(p * float2(.1031,.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f*f*(3-2*f); return lerp(lerp(hash(i), hash(i+float2(1,0)), f.x), lerp(hash(i+float2(0,1)), hash(i+1), f.x), f.y); }
            half4 frag(V i):SV_Target
            {
                float2 q = i.w.xz; float ax = abs(q.x), aa = max(fwidth(q.x), .004), dist = length(i.w - _WorldSpaceCameraPos);
                half road = smoothstep(3.5 + aa, 3.5 - aa, ax), fine = saturate(1 - dist / 14);
                half g = (noise(q * 95) * .6 + noise(q * 41) * .4) * fine, big = noise(q * float2(1.3,.5));
                half3 c = lerp(half3(.055,.060,.050) + big * half3(.05,.045,.02), half3(.050,.050,.062) + g * .022 + big * .018, road);
                half dash = step(frac(q.y / 4), .5) * smoothstep(.07 + aa, .07 - aa, ax), side = smoothstep(.06 + aa, .06 - aa, abs(ax - 3.2));
                c = lerp(c, half3(.72,.68,.58), saturate(dash + side) * (.8 - .25 * g) * saturate(1.3 - aa * 4));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.w)); half sh = lerp(.30, 1, l.shadowAttenuation);
                c *= (_MoodAmbTop.rgb * 1.6 + _MoodKey.rgb * 1.2 * saturate(l.direction.y + .25)) * sh;
                float3 v = normalize(i.w - _WorldSpaceCameraPos), r = normalize(float3(v.x, -v.y, v.z) + float3((g - .5) * .10, 0, (big - .5) * .05));
                half f = pow(1 - saturate(-v.y), 5) * road * (.35 + .5 * big), sun = saturate(dot(r, normalize(_SunDir.xyz)));
                c += (HorizonColor(r) * .75 + half3(1,.55,.25) * pow(sun, 40) * 2.2) * f * lerp(.35, 1, sh);
                float2 k = q - _CineCar.xz; // đèn pha: hai chùm toả ra phía trước
                float ahead = k.y - 1.9; float2 b = abs(float2(abs(k.x) - .62 - ahead * .05, 0)); half beam = exp(-pow(b.x / (.30 + max(ahead, 0) * .17), 2)) * smoothstep(.1, 1.0, ahead) * exp(-max(ahead, 0) * .22);
                c += half3(1,.88,.62) * beam * _CineCar.y * (.8 + .25 * g) * (.5 + road);
                float back = -k.y - 1.9; c += half3(1,.05,.02) * exp(-pow(k.x / 1.0, 2)) * smoothstep(-.1, .3, back) * exp(-max(back, 0) * 1.1) * _CineCar.w * .5;
                return half4(MoodFog(c, i.w), 1);
            }
            ENDHLSL
        }
    }
}
