using UnityEngine;

namespace BrickBuild
{
    /// <summary>Rung rất ngắn khi vào khớp (Android 8 trở lên; nền tảng khác bỏ qua).</summary>
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        static AndroidJavaObject vibrator; static AndroidJavaClass effect; static bool ready, ok;
        public static void Tick()
        {
            if (!ready)
            {
                ready = true;
                using var v = new AndroidJavaClass("android.os.Build$VERSION"); ok = v.GetStatic<int>("SDK_INT") >= 26; if (!ok) return;
                using var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var a = p.GetStatic<AndroidJavaObject>("currentActivity");
                vibrator = a.Call<AndroidJavaObject>("getSystemService", "vibrator"); effect = new AndroidJavaClass("android.os.VibrationEffect"); ok = vibrator != null && vibrator.Call<bool>("hasVibrator");
            }
            if (!ok) return;
            using var e = effect.CallStatic<AndroidJavaObject>("createOneShot", 14L, 120); vibrator.Call("vibrate", e);
        }
        // Có lời gọi này trong code thì Unity mới tự thêm quyền VIBRATE vào bản build.
        static void KeepPermission() => Handheld.Vibrate();
#else
        public static void Tick() { }
#endif
    }
}
