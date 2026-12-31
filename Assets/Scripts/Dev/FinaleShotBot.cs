#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace BrickBuild
{
    /// <summary>Lắp nốt bước cuối của một chặng rồi chụp cảnh bóng loáng, xoay xe và cảnh cuối (chỉ trong Editor). Ghi đè tiến độ đang lưu.</summary>
    public class FinaleShotBot : MonoBehaviour
    {
        public static string status = "";
        int stage; string dir;
        public static void Launch(int stage, string dir) { status = "đang chạy"; var b = new GameObject("FinaleBot").AddComponent<FinaleShotBot>(); b.stage = stage; b.dir = dir; }
        IEnumerator Start()
        {
            var g = FindAnyObjectByType<Game>(); var c = FindAnyObjectByType<Cinematic>(); var l = Resources.LoadAll<LevelData>("Levels")[0]; int step = l.stages[stage].firstStep + l.stages[stage].stepCount - 1;
            var placed = new bool[l.steps[step].count]; for (int i = 1; i < placed.Length; i++) placed[i] = true; new SaveData { step = step, placed = placed }.Save(l); g.StartLevel(l, false); yield return new WaitForSeconds(1.2f); g.Hint();
            void Shot(string n) => ScreenCapture.CaptureScreenshot($"{dir}/{n}.png");
            float t0 = Time.time; for (int k = 0; k < 4; k++) { while (Time.time - t0 < 2.1f + k * 1.05f) yield return null; Shot($"a{stage}_{k}"); yield return null; }
            if (stage == l.stages.Length - 1)
            {
                while (Time.time - t0 < 9) yield return null; Shot("b_turn"); int frames = 0; float worst = 0;
                foreach (var at in new[] { 1.4f, 3.4f, 5.1f, 6.3f, 8.0f, 8.8f, 10.2f, 11.3f, 12.6f, 14.6f, 15.2f, 16.0f, 17.6f }) { while (c.Now < at && !(g.Hud.DialogButton)) { frames++; if (c.Now > 1) worst = Mathf.Max(worst, Time.unscaledDeltaTime); yield return null; } Shot($"c_{at * 10:000}"); yield return null; }
                while (!g.Hud.DialogButton) yield return null; yield return new WaitForSeconds(1.2f); Shot("d_end"); yield return null; status = $"XONG khung hình {frames}, chậm nhất {worst * 1000:0} ms"; Destroy(gameObject); yield break;
            }
            while (!g.Hud.DialogButton) yield return null; status = "XONG"; Destroy(gameObject);
        }
    }
}
#endif
