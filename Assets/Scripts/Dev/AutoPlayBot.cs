#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BrickBuild
{
    /// <summary>Bot chơi thử (chỉ trong Editor): bấm nút và kéo từng viên bằng sự kiện chuột thật, từ menu tới hết mẫu.</summary>
    public class AutoPlayBot : MonoBehaviour
    {
        public static string status = "chưa chạy";
        /// <summary>Dừng khi tới bước này (chỉ số trong level); -1 = chơi hết.</summary>
        public int stopAt = -1;
        public string shotDir; public int shotEvery = 0;
        Mouse mouse; Game g; int drags, retries; Vector2 last;

        public static void Launch(int stopAt, float speed, string shotDir, int shotEvery)
        {
            foreach (var b in FindObjectsByType<AutoPlayBot>(FindObjectsSortMode.None)) Destroy(b.gameObject);
            Time.timeScale = speed; var x = new GameObject("Bot").AddComponent<AutoPlayBot>(); x.stopAt = stopAt; x.shotDir = shotDir; x.shotEvery = shotEvery;
        }

        IEnumerator Start()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse = InputSystem.AddDevice<Mouse>("BotMouse"); mouse.MakeCurrent(); g = FindAnyObjectByType<Game>(); status = "đang chạy";
            if (g.Level == null) { yield return null; yield return Click(GameObject.Find("Start").GetComponent<RectTransform>()); yield return Wait(.5f); }
            if (g.Level == null) { status = "LỖI: bấm nút bắt đầu không vào level"; yield break; }
            var l = g.Level; int shotStep = -1; float idle = 0;
            while (g.Save.step < l.steps.Length && (stopAt < 0 || g.Save.step < stopAt))
            {
                if (g.Hud.DialogButton) { yield return Wait(1f); Shot($"stage_{g.Save.step:000}"); yield return Wait(.3f); yield return Click((RectTransform)g.Hud.DialogButton.transform); yield return Wait(1); idle = 0; continue; }
                var s = g.Slots.FirstOrDefault(x => x.left.Count > 0);
                if (g.Busy || s == null) { idle += Time.deltaTime; if (idle > 15) { status = $"LỖI: kẹt ở bước {g.Save.step}"; yield break; } yield return null; continue; }
                idle = 0;
                if (shotEvery > 0 && g.Save.step % shotEvery == 0 && shotStep != g.Save.step) { shotStep = g.Save.step; yield return Wait(1.2f); Shot($"step_{shotStep:000}"); yield return Wait(.2f); }
                int target = s.left[s.left.Count - 1], before = g.Save.PlacedCount(l); var from = s.center;
                yield return Send(from, false); yield return Send(from, true);
                for (int i = 1; i <= 5; i++) yield return Send(Vector2.Lerp(from, Camera.main.WorldToScreenPoint(l.pieces[target].pos), i / 5f), true);
                yield return Send(Camera.main.WorldToScreenPoint(l.pieces[target].pos), true);
                yield return Send(last, false); yield return null; drags++;
                if (g.Save.PlacedCount(l) != before + 1) { retries++; if (retries > 40) { status = $"LỖI: kéo không vào ở bước {g.Save.step} (PDF {l.steps[g.Save.step].number}), viên {l.partIds[s.part]}"; yield break; } yield return Wait(.4f); }
                status = $"bước {g.Save.step}/{l.steps.Length}, viên {g.Save.PlacedCount(l)}/{l.pieces.Length}, kéo {drags}, hụt {retries}";
            }
            for (float w = 0; w < 60 && g.Save.step >= l.steps.Length && !g.Hud.DialogButton; w += Time.deltaTime) yield return null; // xoay xe + cảnh cuối
            yield return Wait(2.5f); Shot("end"); yield return Wait(.2f);
            status = $"XONG: bước {g.Save.step}/{l.steps.Length}, viên {g.Save.PlacedCount(l)}/{l.pieces.Length}, kéo {drags}, hụt {retries}, viên rời trong scene {g.PiecesInScene}, bảng '{(g.Hud.DialogButton ? "có" : "không")}'";
            Time.timeScale = 1; InputSystem.RemoveDevice(mouse);
        }

        static WaitForSeconds Wait(float s) => new(s);
        void Shot(string n) { if (!string.IsNullOrEmpty(shotDir)) ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotDir, n + ".png")); }
        IEnumerator Send(Vector2 p, bool down) { last = p; InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); yield return null; }
        IEnumerator Click(RectTransform r)
        {
            var c = r.TransformPoint(r.rect.center); yield return Send(c, false); yield return Send(c, true); yield return Send(c, true); yield return Send(c, false); yield return null; yield return null;
        }
    }
}
#endif
