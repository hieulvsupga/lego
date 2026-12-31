// Ánh sáng chung, đặt từ Mood.cs: ban ngày (bàn lắp) hoặc hoàng hôn (cảnh cuối).
#ifndef BRICK_MOOD
#define BRICK_MOOD
half4 _MoodSky, _MoodHorizon, _MoodGround, _MoodKey, _MoodAmbTop, _MoodAmbBot;
float4 _SunDir;      // hướng tới mặt trời
half4 _MoodFog;      // x: độ dày sương; 0 = không sương
half3 HorizonColor(float3 d)
{
    half s = saturate(dot(normalize(float3(d.x, 0, d.z)), normalize(float3(_SunDir.x, 0, _SunDir.z))) * .5 + .5);
    return lerp(half3(.30,.16,.34), half3(1.0,.42,.14), s * s);
}
half3 MoodFog(half3 c, float3 w)
{
    float3 d = w - _WorldSpaceCameraPos; float l = length(d); return lerp(HorizonColor(d), c, exp(-l * l * _MoodFog.x * _MoodFog.x));
}
#endif
