// Hậu kỳ cho phim quảng bá (chỉ dùng trong Editor): cộng dồn mẫu, loá sáng, chỉnh màu.
Shader "Hidden/BrickBuild/PromoPost"
{
    Properties { _MainTex("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Bloom, _Bloom2; float4 _MainTex_TexelSize; float4 _Dir; float _W, _Seed, _Fade, _Aspect;
    float4 acc(v2f_img i):SV_Target { return float4(tex2D(_MainTex, i.uv).rgb * _W, 1); }
    float4 pre(v2f_img i):SV_Target
    {
        float2 e = _MainTex_TexelSize.xy; float3 c = 0; for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) c += tex2D(_MainTex, i.uv + e * float2(x, y)).rgb * .25;
        float l = max(c.r, max(c.g, c.b)); return float4(c * smoothstep(.72, 1.05, l), 1);
    }
    float4 blur(v2f_img i):SV_Target
    {
        float3 c = 0; float w = 0; for (int k = -8; k <= 8; k++) { float g = exp(-k * k / 26.0); c += tex2D(_MainTex, i.uv + _Dir.xy * _MainTex_TexelSize.xy * k).rgb * g; w += g; } return float4(c / w, 1);
    }
    float hash(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
    float4 fin(v2f_img i):SV_Target
    {
        float2 d = i.uv - .5; float3 c; float ca = dot(d, d) * .0035; // viền màu rất nhẹ ở rìa ống kính
        c.r = tex2D(_MainTex, i.uv + d * ca).r; c.g = tex2D(_MainTex, i.uv).g; c.b = tex2D(_MainTex, i.uv - d * ca).b;
        c += tex2D(_Bloom, i.uv).rgb * .32 + tex2D(_Bloom2, i.uv).rgb * float3(.42, .32, .30);
        c *= 1.12; float l = dot(c, float3(.25, .6, .15)); c = lerp(l.xxx, c, 1.10);
        c = lerp(c * float3(.90, .98, 1.14), c * float3(1.05, 1.0, .94), smoothstep(.02, .45, l));      // tối ngả xanh, sáng ngả ấm
        c = c * (1 + c * .16) / (1 + c * .30 * .72 + .0); c = max(0, c - .0025);
        c *= 1 - smoothstep(.18, .95, dot(d * float2(.9, 1.0), d * float2(.9, 1.0)) * 2.0) * .42;
        c = LinearToGammaSpace(saturate(c)); c = saturate(c * 1.03 - .035); c = lerp(c, c * c * (3 - 2 * c), .55); float y = dot(c, float3(.3, .55, .15)); c = lerp(y.xxx, c, 1.03); c += (hash(i.uv * 1917 + _Seed) - .5) * .022; return float4(saturate(c) * _Fade, 1);
    }
    ENDCG
    SubShader
    {
        ZTest Always ZWrite Off Cull Off
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment acc
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment pre
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment blur
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fin
            ENDCG }
    }
}
