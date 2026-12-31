#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BrickBuild
{
    /// <summary>Kiểm các nút, xoay/phóng, cảm ứng, lưu và lắp lại bằng sự kiện chuột/chạm thật (chỉ trong Editor). Ghi đè tiến độ đang lưu.</summary>
    public class UiTestBot : MonoBehaviour
    {
        public static string status = "chưa chạy";
        public int step; public string shotDir;
        Mouse mouse; Touchscreen touch; Game g; Vector2 at; string log = "";

        public static void Launch(int step, string shotDir) { status = "đang chạy"; var b = new GameObject("UiBot").AddComponent<UiTestBot>(); b.step = step; b.shotDir = shotDir; }

        IEnumerator Start()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            g = FindAnyObjectByType<Game>(); var l = Resources.LoadAll<LevelData>("Levels")[0];
            mouse = InputSystem.AddDevice<Mouse>("UiBotMouse"); mouse.MakeCurrent();
            new SaveData { step = step, placed = new bool[l.steps[step].count] }.Save(l); g.OpenMenu(); yield return Wait(.3f);
            yield return Click("Start"); yield return Wait(1.5f);
            Check("vào đúng bước đã lưu", g.Level != null && g.Save.step == step); if (g.Level == null) { Done(); yield break; }
            Shot("ui_tray"); yield return Wait(.3f); int Count() => g.Save.PlacedCount(l); int c = Count();
            yield return Click("Hint"); yield return Wait(.8f); Check("Gợi ý lắp 1 viên", Count() == c + 1); c = Count();

            var cam = Camera.main.transform; var p0 = cam.position; var mid = new Vector2(Screen.width * .5f, Screen.height * .8f);
            for (int i = 0; i <= 8; i++) yield return M(mid + Vector2.right * i * 30, true); yield return M(at, false); yield return Wait(.6f);
            Check("vuốt chuột xoay được", Vector3.Distance(cam.position, p0) > .3f); yield return Click("Recenter"); yield return Wait(2f);
            Check("Góc nhìn trả về góc gốc", Vector3.Distance(cam.position, p0) < .05f);

            var s = g.Slots.First(x => x.left.Count > 0); var from = s.center; yield return M(from, false);
            for (int i = 0; i <= 5; i++) yield return M(Vector2.Lerp(from, new Vector2(20, Screen.height * .92f), i / 5f), true); yield return M(at, false); yield return Wait(.3f);
            Check("thả sai chỗ thì viên về khay", Count() == c && s.left.Count > 0);

            touch = InputSystem.AddDevice<Touchscreen>("UiBotTouch"); s = g.Slots.First(x => x.left.Count > 0); from = s.center;
            Vector2 to = (Vector2)Camera.main.WorldToScreenPoint(l.pieces[s.left[0]].pos) - Vector2.up * g.fingerLift * Screen.height;
            yield return T(1, from, UnityEngine.InputSystem.TouchPhase.Began);
            for (int i = 1; i <= 8; i++) yield return T(1, Vector2.Lerp(from, to, i / 8f), UnityEngine.InputSystem.TouchPhase.Moved); yield return T(1, to, UnityEngine.InputSystem.TouchPhase.Moved);
            yield return T(1, to, UnityEngine.InputSystem.TouchPhase.Ended); yield return Wait(.6f); Check("kéo bằng ngón tay", Count() == c + 1); c = Count();

            p0 = cam.position; Vector2 a = mid + Vector2.left * 60, b = mid + Vector2.right * 60;
            yield return T(2, a, UnityEngine.InputSystem.TouchPhase.Began); yield return T(3, b, UnityEngine.InputSystem.TouchPhase.Began);
            for (int i = 1; i <= 8; i++) { yield return T(2, a + Vector2.left * i * 12, UnityEngine.InputSystem.TouchPhase.Moved); yield return T(3, b + Vector2.right * i * 12, UnityEngine.InputSystem.TouchPhase.Moved); }
            yield return T(2, a + Vector2.left * 96, UnityEngine.InputSystem.TouchPhase.Ended); yield return T(3, b + Vector2.right * 96, UnityEngine.InputSystem.TouchPhase.Ended); yield return Wait(.6f);
            Check("chụm hai ngón phóng to", Vector3.Distance(cam.position, p0) > .3f && Count() == c); InputSystem.RemoveDevice(touch); mouse.MakeCurrent();

            yield return Click("Home"); yield return Wait(.4f); Check("về Menu", g.Level == null); Shot("ui_menu"); yield return Wait(.3f);
            yield return Click("Start"); yield return Wait(.6f); Check("Lắp tiếp giữ tiến độ", g.Level != null && Count() == c);
            yield return Click("Home"); yield return Wait(.4f); yield return Click("Reset"); yield return Wait(.3f);
            Check("bấm Lắp lại 1 lần chưa xoá", g.Level == null && SaveData.Load(l).PlacedCount(l) == c); yield return Click("Reset"); yield return Wait(.6f);
            Check("bấm lần 2 thì lắp lại từ đầu", g.Level != null && Count() == 0); yield return Click("Hint"); yield return Wait(.6f);

            // mẫu đã xong: xem xe chạy -> bỏ qua -> xem lại -> bỏ qua -> menu
            yield return Click("Home"); new SaveData { step = l.steps.Length }.Save(l); g.OpenMenu(); yield return Wait(.3f); yield return Click("Start"); yield return Wait(.6f); var cine = FindAnyObjectByType<Cinematic>(); p0 = Vector3.zero;
            for (int k = 0; k < 2; k++)
            {
                yield return Click("Second"); yield return Wait(2.2f); Check(k == 0 ? "Xem xe chạy" : "Xem lại", cine.Now > 0 && GameObject.Find("Cinematic")); yield return Click("Skip"); yield return Wait(1.8f);
                Check("Bỏ qua thì dọn sạch và hiện bảng", cine.Now < 0 && !GameObject.Find("Cinematic") && g.Hud.DialogButton && Camera.main.GetComponent<OrbitCamera>().enabled && GameObject.Find("Floor") && !GameObject.Find("CineUi"));
            }
            yield return Click("Next"); yield return Wait(.4f); Check("về Menu sau cảnh cuối", g.Level == null); Done();
        }

        void Done() { status = "XONG\n" + log; InputSystem.RemoveDevice(mouse); }
        void Check(string n, bool ok) { log += (ok ? "ĐẠT  " : "HỎNG ") + n + "\n"; status = "đang chạy\n" + log; }
        static WaitForSeconds Wait(float s) => new(s);
        void Shot(string n) => ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotDir, n + ".png"));
        IEnumerator M(Vector2 p, bool down) { at = p; InputSystem.QueueStateEvent(mouse, new MouseState { position = p }.WithButton(MouseButton.Left, down)); yield return null; }
        IEnumerator T(int id, Vector2 p, UnityEngine.InputSystem.TouchPhase ph) { InputSystem.QueueStateEvent(touch, new TouchState { touchId = id, position = p, phase = ph }); yield return null; }
        IEnumerator Click(string n)
        {
            var o = GameObject.Find(n); if (!o) { Check("tìm nút " + n, false); yield break; }
            var r = (RectTransform)o.transform; Vector2 c = r.TransformPoint(r.rect.center); yield return M(c, false); yield return M(c, true); yield return M(c, true); yield return M(c, false); yield return null; yield return null;
        }
    }
}
#endif
