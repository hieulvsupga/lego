using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;

namespace BrickBuild
{
    /// <summary>Điều khiển ván chơi: khay viên của bước hiện tại, kéo thả, hút khớp, chuyển bước và chặng.</summary>
    public class Game : MonoBehaviour
    {
        /// <summary>Một loại viên trong khay (các viên giống nhau dồn một ô).</summary>
        public class Slot { public int part, color; public List<int> left = new(); public Transform item; public Vector2 center; public float size; }

        const float TrayDepth = 1.3f;
        [Tooltip("Khoảng cách hút khớp, theo tỉ lệ bề ngang màn hình")] public float snapRadius = .11f;
        [Tooltip("Nâng viên lên trên ngón tay để không bị che, theo tỉ lệ chiều cao màn hình")] public float fingerLift = .07f;

        public LevelData Level { get; private set; }
        public SaveData Save { get; private set; }
        public Hud Hud { get; private set; }
        public OrbitCamera Orbit { get; private set; }
        public bool Busy { get; private set; }
        public IReadOnlyList<Slot> Slots => slots;
        public int PiecesInScene => pieceObjects.Count;

        readonly List<Slot> slots = new();
        readonly Dictionary<int, Transform> pieceObjects = new(); // viên đã đặt nhưng chưa gộp vào mesh chặng
        readonly Dictionary<int, MeshRenderer> ghosts = new();
        readonly List<MeshRenderer> stageMeshes = new();
        BrickMaterials mats; Sfx sfx; SnapFx fx; Cinematic cine; Transform root; Camera cam;

        Slot drag; Transform held; Vector2 dragPos; int snapTo = -1; bool lifted;
        bool orbiting; Vector2 lastPointer; float lastPinch;

        void Awake()
        {
            Application.targetFrameRate = 60; Screen.sleepTimeout = SleepTimeout.NeverSleep;
            mats = new BrickMaterials(); sfx = new Sfx(gameObject);
            var light = new GameObject("Key").AddComponent<Light>(); light.type = LightType.Directional; light.shadows = LightShadows.Soft; light.shadowStrength = 1; light.shadowBias = .02f; light.shadowNormalBias = .2f;
            cam = new GameObject("Camera", typeof(AudioListener)).AddComponent<Camera>(); cam.tag = "MainCamera"; cam.fieldOfView = 32; cam.nearClipPlane = .1f; cam.farClipPlane = 60; cam.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.skybox = mats.sky;
            Orbit = cam.gameObject.AddComponent<OrbitCamera>(); Orbit.cam = cam; Orbit.key = light; fx = gameObject.AddComponent<SnapFx>(); fx.cam = cam; cine = gameObject.AddComponent<Cinematic>(); Mood.Day();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(floor.GetComponent<Collider>()); floor.name = "Floor"; floor.transform.rotation = Quaternion.Euler(90, 0, 0); floor.transform.localScale = Vector3.one * 11;
            floor.transform.position = Vector3.down * .005f; var fr = floor.GetComponent<MeshRenderer>(); fr.sharedMaterial = mats.floor; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Hud = new GameObject("Hud").AddComponent<Hud>(); Hud.Init(cam);
            Hud.onMenu = OpenMenu; Hud.onHint = Hint; Hud.onRecenter = () => FrameStep(false);
            OpenMenu();
        }

        // ------------------------------------------------------------ menu / level

        public void OpenMenu()
        {
            StopAllCoroutines(); fx.Stop(); Clear(); Level = null; Busy = false; Orbit.autoSpin = 0;
            Hud.ShowMenu(Resources.LoadAll<LevelData>("Levels").OrderBy(l => l.name).ToArray(), StartLevel);
        }

        public void StartLevel(LevelData l, bool reset)
        {
            if (reset) SaveData.Clear(l);
            Clear(); Level = l; Save = SaveData.Load(l); Hud.HideMenu(); Orbit.autoSpin = 0;
            root = new GameObject("Model").transform;
            for (int i = 0; i < l.stages.Length; i++)
            {
                var m = Object("Stage" + i, l.stages[i].baked, mats.baked); m.gameObject.SetActive(false); stageMeshes.Add(m);
            }
            int stage = Save.step < l.steps.Length ? l.steps[Save.step].stage : l.stages.Length;
            ShowBaked(stage - 1);
            int first = stage < l.stages.Length ? l.steps[l.stages[stage].firstStep].firstPiece : l.pieces.Length;
            for (int i = 0; i < l.pieces.Length; i++)
            {
                var p = l.pieces[i]; bool placed = p.step < Save.step || p.step == Save.step && Save.placed[i - l.steps[p.step].firstPiece];
                if (placed && (i >= first || l.colors[p.color].transparent)) AddPiece(i);
            }
            if (Save.step >= l.steps.Length) Finished(false); else { Hud.ShowPlay(true); BeginStep(true); }
        }

        void Clear()
        {
            CancelDrag(); ClearSlots(); pieceObjects.Clear(); ghosts.Clear(); stageMeshes.Clear(); if (root) Destroy(root.gameObject); root = null; Hud.CloseDialog();
        }

        MeshRenderer Object(string n, Mesh mesh, Material mat)
        {
            var g = new GameObject(n); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; return r;
        }

        Transform AddPiece(int i)
        {
            var p = Level.pieces[i]; var r = Object("Piece" + i, Level.partMeshes[p.part], mats.Get(Level.colors[p.color]));
            r.transform.SetLocalPositionAndRotation(p.pos, p.rot); pieceObjects[i] = r.transform; return r.transform;
        }

        // Hiện mesh gộp của các chặng 0..stage, chỉ vẽ tam giác còn nhìn thấy ở thời điểm đó.
        void ShowBaked(int stage)
        {
            for (int s = 0; s < stageMeshes.Count; s++)
            {
                bool on = s <= stage; stageMeshes[s].gameObject.SetActive(on); if (!on) continue;
                var mf = stageMeshes[s].GetComponent<MeshFilter>(); var m = mf.mesh; // bản sao riêng, không sửa asset
                m.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, Level.stages[s].indexCount[stage]) { bounds = Level.bounds },
                    UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
            }
        }

        // ------------------------------------------------------------ bước

        void BeginStep(bool instant)
        {
            Busy = false; var st = Level.steps[Save.step]; ClearSlots();
            foreach (var g in ghosts.Values) if (g) Destroy(g.gameObject); ghosts.Clear();
            for (int k = 0; k < st.count; k++)
            {
                if (Save.placed[k]) continue; int i = st.firstPiece + k; var p = Level.pieces[i];
                var gr = Object("Ghost" + i, Level.partMeshes[p.part], mats.ghost); gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                gr.transform.SetLocalPositionAndRotation(p.pos, p.rot); ghosts[i] = gr;
                var s = slots.Find(x => x.part == p.part && x.color == p.color);
                if (s == null)
                {
                    s = new Slot { part = p.part, color = p.color }; slots.Add(s);
                    var r = Object("Tray", Level.partMeshes[p.part], mats.Get(Level.colors[p.color], true)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; s.item = r.transform; s.item.SetParent(cam.transform, false);
                }
                s.left.Add(i);
            }
            FrameStep(instant); LayoutTray(); Hud.SetProgress(Level, Save.step, Save.PlacedCount(Level));
        }

        void ClearSlots() { foreach (var s in slots) if (s.item) Destroy(s.item.gameObject); slots.Clear(); if (Hud) Hud.ClearBadges(0); }

        void FrameStep(bool instant)
        {
            if (Level == null || Save.step >= Level.steps.Length) return;
            var s = Level.steps[Save.step]; var c = Vector3.Lerp(Level.bounds.center, s.center, .5f);
            Orbit.viewCenterY = .6f; Orbit.Frame(c, Mathf.Clamp(s.radius * 1.4f, 1.75f, 2.4f), s.yaw, s.pitch, instant);
        }

        // Xếp các ô khay: 1 hàng tối đa 4 ô, nhiều hơn thì 2 hàng.
        void LayoutTray()
        {
            var r = Hud.TrayRect; int n = slots.Count, rows = n > 4 ? 2 : 1, per = Mathf.CeilToInt(n / (float)rows);
            float h = r.height / rows, tan = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), unitsPerPx = 2 * tan * TrayDepth / Screen.height;
            for (int i = 0; i < n; i++)
            {
                var s = slots[i]; int row = i / per, inRow = Mathf.Min(per, n - row * per); float w = r.width / inRow;
                s.center = new Vector2(r.x + w * (i % per + .5f), r.yMax - h * (row + .5f)); s.size = Mathf.Min(w, h) * .86f;
                float full = Level.partMeshes[s.part].bounds.extents.magnitude * 2; bool any = s.left.Count > (drag == s && held ? 1 : 0);
                s.item.gameObject.SetActive(any);
                if (any)
                {
                    float k = s.size * unitsPerPx / full * Mathf.Lerp(.72f, 1f, Mathf.Clamp01(full / 1.2f)); // viên nhỏ trông nhỏ hơn viên lớn một chút
                    var o = new Vector3((s.center.x - Screen.width * .5f) * unitsPerPx, (s.center.y - Screen.height * .5f) * unitsPerPx, TrayDepth);
                    s.item.localPosition = o; s.item.localScale = Vector3.one * k;
                    s.item.localRotation = Quaternion.Inverse(Orbit.TargetRotation) * Level.pieces[s.left[0]].rot; // giống hướng bóng mờ
                }
                Hud.SetBadge(i, s.center + new Vector2(Mathf.Min(w * .5f - 50, s.size * .42f), -h * .5f + 34 * Screen.width / 1080f), s.left.Count - (drag == s && held ? 1 : 0));
            }
            Hud.ClearBadges(n);
        }

        // ------------------------------------------------------------ nhập liệu

        void Update()
        {
            if (Level == null) return;
            if (cine.Now >= 0) return; if (root) root.localPosition = fx.Offset();
            bool playing = Save.step < Level.steps.Length && !Busy;
            var ts = Touchscreen.current; int touches = 0; Vector2 a = default, b = default;
            if (ts != null) foreach (var t in ts.touches) if (t.isInProgress) { if (touches == 0) a = t.position.ReadValue(); else if (touches == 1) b = t.position.ReadValue(); touches++; }

            if (touches >= 2)
            {
                CancelDrag(); orbiting = false; float d = Vector2.Distance(a, b); if (lastPinch > 0 && d > 1) Orbit.Zoom(lastPinch / d); lastPinch = d;
            }
            else
            {
                lastPinch = 0; var p = Pointer.current;
                if (p != null)
                {
                    var pos = p.position.ReadValue(); bool touch = p is Touchscreen;
                    if (p.press.wasPressedThisFrame) Press(pos, playing);
                    else if (p.press.isPressed) Move(pos, touch);
                    if (p.press.wasReleasedThisFrame) Release();
                }
                if (Mouse.current != null) { float w = Mouse.current.scroll.ReadValue().y; if (w != 0) Orbit.Zoom(w > 0 ? .9f : 1.1f); }
            }
            if (playing) LayoutTray();
        }

        static readonly List<RaycastResult> hits = new();
        static bool OverUi(Vector2 pos)
        {
            hits.Clear(); EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = pos }, hits); return hits.Count > 0;
        }

        void Press(Vector2 pos, bool playing)
        {
            lastPointer = pos; orbiting = false; if (OverUi(pos)) return;
            if (playing && Hud.TrayRect.Contains(pos))
            {
                var s = slots.Where(x => x.left.Count > 0 && Vector2.Distance(x.center, pos) < x.size * .75f).OrderBy(x => Vector2.Distance(x.center, pos)).FirstOrDefault();
                if (s != null) BeginDrag(s, pos);
            }
            else orbiting = true;
        }

        void BeginDrag(Slot s, Vector2 pos)
        {
            drag = s; dragPos = pos; snapTo = -1; lifted = false; var i = s.left[0]; var r = Object("Held", Level.partMeshes[s.part], mats.Get(Level.colors[s.color], true)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            held = r.transform; held.SetPositionAndRotation(s.item.position, s.item.rotation); held.localScale = s.item.localScale;
            foreach (var k in s.left) ghosts[k].sharedMaterial = mats.ghostHot; sfx.Pick();
        }

        void Move(Vector2 pos, bool touch)
        {
            var delta = pos - lastPointer; lastPointer = pos;
            if (orbiting) { Orbit.Orbit(delta); return; }
            if (!held) return;
            if (!lifted && pos.y > Hud.TrayRect.yMax * .8f) lifted = true;
            dragPos = pos + (touch && lifted ? Vector2.up * fingerLift * Screen.height : Vector2.zero);
        }

        void LateUpdate()
        {
            if (!held) return;
            int near = -1; float best = float.MaxValue;
            foreach (var i in drag.left)
            {
                float d = Vector2.Distance(cam.WorldToScreenPoint(Level.pieces[i].pos), dragPos); if (i == snapTo) d *= .7f; // giữ chỗ đang hút, đỡ nhảy qua lại
                if (d < best) { best = d; near = i; }
            }
            var p = Level.pieces[near]; bool snap = best < snapRadius * Screen.width;
            if ((snap ? near : -1) != snapTo) { snapTo = snap ? near : -1; if (snap) sfx.Hover(); }
            var target = p.pos; float depth = cam.WorldToScreenPoint(target).z, k = .7f; // kéo lại gần camera cho khỏi lẫn vào model, giữ nguyên cỡ trên màn hình
            var pos = snap ? target + PressAxis(near) * HoverGap : cam.ScreenToWorldPoint(new Vector3(dragPos.x, dragPos.y, depth * k));
            float t = 1 - Mathf.Exp(-22 * Time.deltaTime);
            held.position = Vector3.Lerp(held.position, pos, snap ? t : Mathf.Max(t, .5f)); held.rotation = Quaternion.Slerp(held.rotation, p.rot, t);
            held.localScale = Vector3.Lerp(held.localScale, Vector3.one * (snap ? 1 : k), t);
        }

        void Release()
        {
            orbiting = false; if (!held) return;
            if (snapTo >= 0) { int i = snapTo; var s = drag; var h = held; held = null; EndDrag(); Place(s, i, h); }
            else CancelDrag();
        }

        void EndDrag() { if (drag != null) foreach (var k in drag.left) if (ghosts.TryGetValue(k, out var g) && g) g.sharedMaterial = mats.ghost; drag = null; snapTo = -1; }
        void CancelDrag() { if (held) Destroy(held.gameObject); held = null; EndDrag(); }

        /// <summary>Tự lắp một viên của bước hiện tại.</summary>
        public void Hint()
        {
            if (Level == null || Busy || held || Save.step >= Level.steps.Length) return;
            var s = slots.FirstOrDefault(x => x.left.Count > 0); if (s == null) return;
            var r = Object("Held", Level.partMeshes[s.part], mats.Get(Level.colors[s.color], true)).transform; r.SetPositionAndRotation(s.item.position, s.item.rotation); r.localScale = s.item.localScale;
            Place(s, s.left[0], r, .3f);
        }

        void Place(Slot s, int i, Transform from, float travel = 0)
        {
            var st = Level.steps[Save.step]; int order = Save.placed.Count(x => x); float time = travel + LiftTime + PressTime;
            s.left.Remove(i); if (ghosts.Remove(i, out var g)) Destroy(g.gameObject);
            Destroy(from.gameObject); var t = AddPiece(i); StartCoroutine(Press(t, from.position, from.rotation, from.localScale.x, i, travel, order));
            Save.placed[i - st.firstPiece] = true; int placed = Save.PlacedCount(Level); bool done = Save.placed.All(x => x);
            Hud.SetProgress(Level, Save.step, placed);
            if (done) { Save.step++; Save.placed = new bool[Save.step < Level.steps.Length ? Level.steps[Save.step].count : 0]; Busy = true; StartCoroutine(NextStep(time)); }
            Save.Save(Level);
        }

        const float LiftTime = .11f, PressTime = .08f, HoverGap = .2f;

        // Trục ấn viên vào: trục núm của viên (bánh xe và đĩa tròn theo trục quay), chọn chiều hướng về người nhìn.
        Vector3 PressAxis(int i)
        {
            var p = Level.pieces[i]; var e = Level.partMeshes[p.part].bounds.extents; bool wheel = Mathf.Abs(e.x - e.y) < e.x * .03f && Mathf.Abs(e.z - e.x) > e.x * .1f;
            var a = p.rot * (wheel ? Vector3.forward : Vector3.up); float d = Vector3.Dot(a, cam.transform.forward); if (Mathf.Abs(d) < .1f) d = -a.y;
            return d > 0 ? -a : a;
        }

        // Bay tới (Gợi ý) -> nhấc lấy đà -> ấn nhanh dần -> chạm: tiếng, loé, nhún.
        IEnumerator Press(Transform t, Vector3 p0, Quaternion r0, float s0, int i, float travel, int order)
        {
            var p = Level.pieces[i]; var axis = PressAxis(i); var hover = p.pos + axis * (HoverGap + .05f); float size = Level.partMeshes[p.part].bounds.size.magnitude, up = travel + LiftTime;
            for (float x = 0; x < 1; x += Time.deltaTime / up)
            {
                float e = x * x * (3 - 2 * x); t.localPosition = Vector3.Lerp(p0, hover, e); t.localRotation = Quaternion.Slerp(r0, p.rot, Mathf.Min(1, e * 1.3f)); t.localScale = Vector3.one * Mathf.Lerp(s0, 1, e); yield return null;
            }
            t.localRotation = p.rot; t.localScale = Vector3.one;
            bool rang = false; // file tiếng có 14 ms chạm nhẹ trước cú khớp, phát sớm để trùng lúc chạm
            for (float x = 0; x < 1; x += Time.deltaTime / PressTime) { if (!rang && (1 - x) * PressTime < .03f) { rang = true; sfx.Snap(size, order); } t.localPosition = Vector3.Lerp(hover, p.pos, x * x); yield return null; }
            t.localPosition = p.pos; if (!rang) sfx.Snap(size, order); fx.Impact(t, axis, size);
        }

        IEnumerator NextStep(float wait)
        {
            ClearSlots(); yield return new WaitForSeconds(wait + .32f);
            int prev = Level.steps[Save.step - 1].stage; bool end = Save.step >= Level.steps.Length;
            if (!end && Level.steps[Save.step].stage == prev) { sfx.Step(); BeginStep(false); yield break; }
            // xong chặng: thay các viên rời bằng mesh gộp
            ShowBaked(prev);
            foreach (var i in pieceObjects.Keys.Where(i => !Level.colors[Level.pieces[i].color].transparent).ToList()) { Destroy(pieceObjects[i].gameObject); pieceObjects.Remove(i); }
            yield return PolishStage(prev);
            if (end) { yield return Finale(true); yield break; }
            Hud.ShowPlay(false); ShowOff(); var next = Level.stages[prev + 1];
            Hud.Dialog($"Xong: {Level.stages[prev].name}!", $"Còn {Level.stages.Length - prev - 1} chặng. Tiếp theo: {next.name}", "Lắp tiếp", () => { Orbit.autoSpin = 0; Hud.ShowPlay(true); BeginStep(false); });
        }

        // Camera lướt vào cụm vừa xong, cụm bóng loáng lên trong lúc xoay chậm.
        IEnumerator PolishStage(int stage)
        {
            Hud.ShowPlay(false); var pts = new List<Vector3>(); var b = new Bounds(); var last = Level.steps[Level.stages[stage].firstStep + Level.stages[stage].stepCount - 1];
            for (int i = 0; i < Level.pieces.Length; i++) if (Level.steps[Level.pieces[i].step].stage == stage) { var p = Level.pieces[i].pos; if (pts.Count == 0) b = new Bounds(p, Vector3.zero); else b.Encapsulate(p); pts.Add(p); }
            float rad = b.extents.magnitude + .3f; Orbit.viewCenterY = .52f; Orbit.Frame(b.center, Mathf.Clamp(rad * 1.12f, 1.35f, 2.3f), Mathf.Abs(last.pitch) > 40 ? last.yaw : last.yaw - 20, 30); Orbit.autoSpin = 13;
            yield return new WaitForSeconds(.45f); sfx.Polish(); yield return fx.Polish(stageMeshes[stage], mats.baked, mats.bakedHot, pts, b.center, rad, 4.4f);
        }

        void ShowOff() { Orbit.viewCenterY = .62f; Orbit.Frame(Level.bounds.center, Level.bounds.extents.magnitude * 1.02f, 35, 24); Orbit.autoSpin = 16; }

        // Xoay một vòng khoe cả mẫu -> cảnh xe chạy (nếu là mẫu xe) -> bảng hoàn thành.
        IEnumerator Finale(bool turn)
        {
            Busy = true; Hud.ShowPlay(false);
            if (turn)
            {
                Orbit.viewCenterY = .52f; Orbit.Frame(Level.bounds.center, Level.bounds.extents.magnitude * .98f, 35, 20); fx.Shine(Level.bounds);
                for (float t = 0; t < 6.5f; t += Time.deltaTime) { Orbit.autoSpin = 66 * Mathf.SmoothStep(0, 1, Mathf.Min(t / 1.2f, (6.5f - t) / 1.2f)); yield return null; }
            }
            if (Level.front != Vector3.zero)
            {
                yield return cine.Run(Level, root, Orbit, Hud, mats, sfx, on => { int n = Level.stages.Length - 1; ShowBaked(on ? n : n - 1); });
                Finished(true); yield return cine.FadeOut();
            }
            else Finished(true);
        }

        void Finished(bool fresh)
        {
            Busy = false; Hud.ShowPlay(false); ShowOff(); bool drive = Level.front != Vector3.zero;
            Hud.Dialog(fresh ? "Hoàn thành!" : Level.title, fresh ? $"Bạn đã lắp đủ {Level.pieces.Length} viên của {Level.title}." : "Vuốt để xoay, chụm hai ngón để phóng to.", "Về menu", OpenMenu,
                drive ? fresh ? "Xem lại" : "Xem xe chạy" : null, () => StartCoroutine(Finale(false)));
        }
    }
}
