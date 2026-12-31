#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace BrickBuild
{
    /// <summary>Chụp từng khung hình lúc một viên vào khớp (bấm Gợi ý) để soi hiệu ứng (chỉ trong Editor). Ghi đè tiến độ đang lưu.</summary>
    public class SnapShotBot : MonoBehaviour
    {
        public static string status = "";
        int step; string dir;
        public static void Launch(int step, string dir) { status = "đang chạy"; var b = new GameObject("SnapBot").AddComponent<SnapShotBot>(); b.step = step; b.dir = dir; }
        IEnumerator Start()
        {
            var g = FindAnyObjectByType<Game>(); var l = Resources.LoadAll<LevelData>("Levels")[0];
            new SaveData { step = step, placed = new bool[l.steps[step].count] }.Save(l); g.StartLevel(l, false); yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot($"{dir}/s{step:000}_00.png"); yield return null; yield return null;
            Time.captureFramerate = 30; g.Hint();
            for (int f = 1; f <= 24; f++) { if (f >= 11 && f <= 22 && f % 2 == 1) ScreenCapture.CaptureScreenshot($"{dir}/s{step:000}_{f:00}.png"); yield return null; }
            Time.captureFramerate = 0; status = "XONG"; Destroy(gameObject);
        }
    }
}
#endif
