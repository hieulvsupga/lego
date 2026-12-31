using UnityEngine;

namespace BrickBuild
{
    /// <summary>Đặt màu ánh sáng chung cho mọi shader (Mood.hlsl).</summary>
    public static class Mood
    {
        static void Set(Color sky, Color horizon, Color ground, Color key, Color ambTop, Color ambBot, float fog)
        {
            // số truyền vào đã ở không gian tuyến tính
            Shader.SetGlobalVector("_MoodSky", sky); Shader.SetGlobalVector("_MoodHorizon", horizon); Shader.SetGlobalVector("_MoodGround", ground); Shader.SetGlobalVector("_MoodKey", key);
            Shader.SetGlobalVector("_MoodAmbTop", ambTop); Shader.SetGlobalVector("_MoodAmbBot", ambBot); Shader.SetGlobalVector("_MoodFog", new Vector4(fog, 0, 0, 0)); Shader.SetGlobalFloat("_BrickDim", 0);
        }
        public static void Day() => Set(new(.14f, .34f, .75f), new(.62f, .76f, .95f), new(.16f, .24f, .40f), new(.66f, .62f, .54f, 1), new(.36f, .44f, .60f, 1), new(.22f, .27f, .38f), 0);
        public static void Dusk() => Set(new(.10f, .12f, .40f), new(1.0f, .46f, .24f), new(.09f, .06f, .12f), new(.92f, .50f, .26f, .8f), new(.26f, .22f, .40f, .7f), new(.13f, .09f, .16f), .0085f);
    }
}
