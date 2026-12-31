using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BrickBuild
{
    /// <summary>
    /// Cảnh cuối cho mẫu xe: đèn sáng, nổ máy, lên ga, lướt đi trong hoàng hôn. Dùng chính chiếc xe vừa lắp.
    /// Mọi tư thế xe và camera tính theo thời gian t; mốc thời gian khớp cinema.wav (Tools/gen_sfx.py), đổi thì đổi cả hai.
    /// </summary>
    public class Cinematic : MonoBehaviour
    {
        public const float Length = 19.5f; const float Ignite = 1.7f, Lamp = 2.1f, Rev1 = 4.7f, Rev2 = 5.8f, Go = 8.3f, Pass = 15.2f, MaxSpeed = 22, Tau = 2.2f;
        static readonly Vector3 Sun = new Vector3(.20f, .115f, 1).normalized;

        /// <summary>Thời điểm hiện tại của cảnh (giây); -1 = không chạy.</summary>
        public float Now { get; private set; } = -1;
        bool skip; Transform set, body; Camera cam; Quaternion toRoad; float frontZ, height;
        readonly List<(Transform t, Vector3 pos, float radius, bool rear)> wheels = new();
        readonly List<(Transform t, Material m, bool head, float size)> lamps = new();
        ParticleSystem exhaust, tyre; readonly List<UnityEngine.Object> owned = new();
        Image black; Text title, sub; RectTransform ui;

        // ------------------------------------------------------------ chuyển động

        static float Dist(float t) { float x = Mathf.Max(0, t - Go); return MaxSpeed * (x - Tau * (1 - Mathf.Exp(-x / Tau))); }
        static float Bump(float t, float at, float up, float down) => t < at ? 0 : t < at + up ? (t - at) / up : Mathf.Exp(-(t - at - up) / down);
        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }

        void Pose(float t)
        {
            float z = Dist(t), rev = Bump(t, Rev1, .3f, .25f) + Bump(t, Rev2, .35f, .28f), run = t > Ignite ? 1 : 0, kick = Bump(t, Ignite, .1f, .2f), squat = Bump(t, Go, .25f, 1.1f);
            float shake = run * (.0022f + .003f * rev + .006f * kick + .002f * squat); var p = new Vector3(Mathf.Sin(t * 71), Mathf.Sin(t * 93 + 1)) * shake;
            float roll = (rev * 1.1f + kick * .9f) + run * Mathf.Sin(t * 57) * .06f, pitch = -squat * 1.5f + Mathf.Sin(t * 5.3f) * .12f * Mathf.Clamp01(z);
            var car = new Vector3(0, 0, z); body.SetPositionAndRotation(car + p, Quaternion.Euler(pitch, 0, roll) * toRoad);
            float burn = t < Go - .25f ? 0 : Mathf.Min(t - Go + .25f, 1.3f) * 900; // bánh sau quay trượt lúc xuất phát
            foreach (var w in wheels)
            {
                var o = toRoad * w.pos; float a = z / w.radius * Mathf.Rad2Deg + (w.rear ? burn : 0);
                w.t.SetPositionAndRotation(car + o, Quaternion.AngleAxis(a, Vector3.right) * toRoad);
            }
            float head = t < Lamp ? 0 : t < Lamp + .22f ? Mathf.Repeat((t - Lamp) * 14, 1) > .5f ? .8f : .1f : 1; float brake = t < Lamp ? 0 : t < Go - .1f ? 1 : .42f;
            foreach (var l in lamps)
            {
                float facing = Mathf.Clamp01(Vector3.Dot((cam.transform.position - l.t.position).normalized, l.head ? Vector3.forward : Vector3.back) * 1.6f), k = (l.head ? head * (1 + .12f * rev) : brake) * facing;
                l.t.rotation = cam.transform.rotation; float far = Mathf.Sqrt(Mathf.Max(1, Vector3.Distance(cam.transform.position, l.t.position) / 5)); l.t.localScale = Vector3.one * l.size * (.8f + .2f * k) * far;
                var c = l.head ? new Color(1, .90f, .68f, k) : new Color(1, .07f, .04f, k); l.m.SetColor("_Tint", c); l.m.SetFloat("_Core", l.head ? .9f : .35f);
            }
            Shader.SetGlobalVector("_CineCar", new Vector4(0, head * .75f, z, brake));
            var e = exhaust.emission; e.rateOverTime = t < Ignite || t > Go + 2 ? 0 : 7 + 60 * Mathf.Clamp01(rev + kick) + 30 * squat; exhaust.transform.position = car + new Vector3(0, .17f, -frontZ - .05f);
            e = tyre.emission; e.rateOverTime = t > Go - .15f && t < Go + 1.1f ? 85 : 0; tyre.transform.position = car + new Vector3(0, .06f, -frontZ * .62f);
        }

        // ------------------------------------------------------------ máy quay

        struct Shot { public float start; public Vector3 p0, p1, l0, l1; public float f0, f1; public bool world; public Vector3 key; }
        Shot[] shots;

        void BuildShots()
        {
            float zp = Dist(Pass); var left = new Vector3(-.55f, .55f, .62f); var warm = new Vector3(.75f, .42f, .55f);
            shots = new[]
            {
                new Shot { start = 0, p0 = new(1.9f, .42f, 5.6f), p1 = new(1.35f, .50f, 4.9f), l0 = new(.1f, .60f, 1.2f), l1 = new(0, .62f, 1.2f), f0 = 58, f1 = 54, key = warm },
                new Shot { start = 4.2f, p0 = new(-1.75f, .40f, -5.3f), p1 = new(-1.30f, .46f, -4.7f), l0 = new(0, .62f, -1.4f), l1 = new(0, .64f, -1.4f), f0 = 46, f1 = 42, key = new(-.7f, .45f, -.35f) },
                new Shot { start = 7.5f, p0 = new(2.75f, .30f, -2.5f), p1 = new(2.55f, .26f, -2.2f), l0 = new(.6f, .36f, -1.05f), l1 = new(.6f, .40f, -.75f), f0 = 40, f1 = 46, world = true, key = new(.8f, .40f, -.25f) },
                new Shot { start = 9.4f, p0 = new(-2.0f, .55f, 6.0f), p1 = new(-1.0f, .42f, 5.3f), l0 = new(0, .62f, 0), l1 = new(0, .60f, .4f), f0 = 56, f1 = 50, key = left },
                new Shot { start = 11.6f, p0 = new(2.7f, 1.75f, -6.6f), p1 = new(1.5f, 1.25f, -5.8f), l0 = new(0, .75f, 1.5f), l1 = new(0, .95f, 3f), f0 = 50, f1 = 50, key = new(.5f, .5f, -.1f) },
                new Shot { start = 13.6f, p0 = new(2.9f, .50f, zp), p1 = new(2.9f, .62f, zp + .8f), l0 = new(0, .6f, .3f), l1 = new(0, .9f, 0), f0 = 34, f1 = 24, world = true, key = warm },
            };
        }

        void Shoot(float t, Light key)
        {
            int i = shots.Length - 1; while (i > 0 && t < shots[i].start) i--; var s = shots[i]; float end = i + 1 < shots.Length ? shots[i + 1].start : Length, x = Ease((t - s.start) / (end - s.start));
            var car = new Vector3(0, 0, Dist(t)); var p = Vector3.Lerp(s.p0, s.p1, x) + (s.world ? Vector3.zero : car); var look = car + Vector3.Lerp(s.l0, s.l1, x);
            if (i == 2) look = Vector3.Lerp(s.l0, s.l1, x) + car * .55f; // cận bánh: xe vọt khỏi khung hình
            float fov = Mathf.Lerp(s.f0, s.f1, x); if (i == 5) fov = Mathf.Lerp(34, 60, Mathf.Exp(-Mathf.Pow((t - Pass) / .75f, 2)));
            float shake = i >= 3 ? .012f * Mathf.Clamp01(Dist(t) / 10) : .004f, near = i == 5 ? .05f * Mathf.Exp(-Mathf.Pow((t - Pass) / .3f, 2)) : 0;
            p += new Vector3(Mathf.PerlinNoise(t * 1.7f, 0) - .5f, Mathf.PerlinNoise(0, t * 1.9f) - .5f) * (shake * 3) + new Vector3(Mathf.Sin(t * 47), Mathf.Sin(t * 61)) * near;
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p) * Quaternion.Euler(0, 0, (Mathf.PerlinNoise(t * .6f, 5) - .5f) * 1.6f)); cam.fieldOfView = fov;
            key.transform.rotation = Quaternion.LookRotation(-s.key);
        }

        // ------------------------------------------------------------ dựng cảnh

        /// <summary>Hướng xoay để đầu xe quay về +Z (chiều chạy trên đường).</summary>
        public static Quaternion ToRoad(LevelData l) => Vector3.Dot(l.front, Vector3.forward) < -.99f ? Quaternion.Euler(0, 180, 0) : Quaternion.FromToRotation(l.front, Vector3.forward);

        /// <summary>Dựng đường, trời, bánh xe quay được, đèn, khói. root = thân xe (không gồm bánh).</summary>
        public void Prepare(LevelData level, Transform root, Camera camera, BrickMaterials mats)
        {
            cam = camera; body = root; toRoad = ToRoad(level);
            Mood.Dusk(); Shader.SetGlobalVector("_SunDir", Sun); RenderSettings.skybox = Own(new Material(Resources.Load<Shader>("Shaders/CineSky"))); cam.farClipPlane = 260;
            set = new GameObject("Cinematic").transform; var ext = Quaternion.Inverse(toRoad) * level.bounds.extents; frontZ = Mathf.Abs(ext.z); height = level.bounds.size.y;
            MakeWheels(level, mats); MakeLamps(level); MakeScenery(mats); BuildShots();
            exhaust = Smoke("Exhaust", .10f, .75f, 1.5f, new Color(.86f, .82f, .92f, .42f), new Vector3(0, .25f, -1.0f), .12f); tyre = Smoke("Tyre", .22f, 1.5f, 1.8f, new Color(1f, .88f, .82f, .62f), new Vector3(0, .5f, -1.3f), .85f);
        }

        /// <summary>Đặt xe, đèn và camera đúng thời điểm t của cảnh.</summary>
        public void Sample(float t, Light key) { Pose(t); Shoot(t, key); Pose(t); } // lần hai: đèn quay theo camera của khung hình này

        /// <summary>Tự đẩy khói thêm dt giây (khi quay phim từng khung hình, không theo đồng hồ game).</summary>
        public void StepSmoke(float dt) { exhaust.Simulate(dt, true, false); tyre.Simulate(dt, true, false); }

        /// <summary>Ẩn/hiện bánh xe quay được của cảnh.</summary>
        public void ShowWheels(bool on) { foreach (var w in wheels) w.t.gameObject.SetActive(on); }

        public IEnumerator Run(LevelData level, Transform root, OrbitCamera orbit, Hud hud, BrickMaterials mats, Sfx sfx, Action<bool> bakedWheels)
        {
            cam = orbit.cam; skip = false;
            MakeUi(hud); yield return Fade(0, 1, .7f);
            float fov = cam.fieldOfView, clip = cam.farClipPlane; var sky = RenderSettings.skybox; var floor = GameObject.Find("Floor"); orbit.enabled = false; if (floor) floor.SetActive(false);
            bakedWheels(false); Prepare(level, root, cam, mats);

            var bars = ui.Find("Bars").gameObject; bars.SetActive(true); var music = sfx.Cinema(true); float t0 = Time.time; black.color = Color.black;
            for (Now = 0; Now < Length && !skip; Now = Time.time - t0)
            {
                Sample(Now, orbit.key);
                float cut = 0; foreach (var s in shots) if (s.start > 0) cut = Mathf.Max(cut, 1 - Mathf.Abs(Now - s.start) / .07f); // nháy tối rất ngắn giữa hai cảnh
                black.color = new Color(0, 0, 0, Mathf.Clamp01(Mathf.Max(1 - Now / 1.2f, Mathf.Max(cut * .8f, (Now - Length + 1.1f) / 1f))));
                float a = Ease((Now - 16.4f) / .9f); title.color = new Color(1, .97f, .90f, a); sub.color = new Color(1, .97f, .90f, a); title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.08f, 1, a);
                yield return null;
            }
            float from = black.color.a; for (float x = 0; x < 1; x += Time.deltaTime / .35f) { black.color = new Color(0, 0, 0, Mathf.Lerp(from, 1, x)); music.volume = 1 - x; yield return null; }

            Now = -1; sfx.Cinema(false); Destroy(set.gameObject); wheels.Clear(); lamps.Clear(); foreach (var o in owned) Destroy(o); owned.Clear();
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity); bakedWheels(true); Mood.Day(); RenderSettings.skybox = sky; cam.fieldOfView = fov; cam.farClipPlane = clip; if (floor) floor.SetActive(true); orbit.enabled = true;
            bars.SetActive(false); title.text = sub.text = "";
        }

        /// <summary>Mở màn sáng lại sau cảnh, rồi dọn lớp phủ.</summary>
        public IEnumerator FadeOut() { yield return Fade(1, 0, .8f); if (ui) Destroy(ui.gameObject); }

        IEnumerator Fade(float a, float b, float time) { for (float x = 0; x < 1; x += Time.deltaTime / time) { black.color = new Color(0, 0, 0, Mathf.Lerp(a, b, x)); yield return null; } black.color = new Color(0, 0, 0, b); }

        T Own<T>(T o) where T : UnityEngine.Object { owned.Add(o); return o; }

        void MakeUi(Hud hud)
        {
            ui = UiKit.Rect("CineUi", hud.front.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            black = UiKit.Rect("Black", ui, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>(); black.color = Color.clear;
            var bars = UiKit.Rect("Bars", ui, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            foreach (var top in new[] { 0f, 1f }) { var r = UiKit.Rect("Bar", bars, new Vector2(0, top), new Vector2(1, top), new Vector2(0, top > 0 ? -190 : 0), new Vector2(0, top > 0 ? 0 : 190)); r.gameObject.AddComponent<Image>().color = Color.black; }
            title = UiKit.Label("Title", bars, "", 118, Color.clear); title.rectTransform.anchorMin = new Vector2(0, .66f); title.rectTransform.anchorMax = new Vector2(1, .80f);
            sub = UiKit.Label("Sub", bars, "", 50, Color.clear); sub.rectTransform.anchorMin = new Vector2(0, .62f); sub.rectTransform.anchorMax = new Vector2(1, .67f);
            foreach (var t in new[] { title, sub }) { var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(.22f, .04f, .14f, .8f); sh.effectDistance = new Vector2(0, -5); }
            var game = GetComponent<Game>(); title.text = game.Level.title; sub.text = $"{game.Level.pieces.Length} viên  ·  tự tay bạn lắp";
            UiKit.Button(UiKit.Box("Skip", bars, new Vector2(1, 0), new Vector2(-32, 44), new Vector2(230, 100)), "Bỏ qua", 40, new Color(1, 1, 1, .16f), new Color(1, 1, 1, .85f), () => skip = true);
            bars.gameObject.SetActive(false);
        }

        // Bánh xe = mọi viên của chặng cuối, gom theo 4 góc; mỗi cụm quay quanh tâm lốp.
        void MakeWheels(LevelData l, BrickMaterials mats)
        {
            int last = l.stages.Length - 1; var groups = new Dictionary<(bool, bool), List<int>>();
            for (int i = 0; i < l.pieces.Length; i++)
                if (l.steps[l.pieces[i].step].stage == last && !l.colors[l.pieces[i].color].transparent)
                { var q = toRoad * l.pieces[i].pos; var k = (q.x > 0, q.z > 0); if (!groups.TryGetValue(k, out var g)) groups[k] = g = new List<int>(); g.Add(i); }
            foreach (var kv in groups)
            {
                int tyreId = kv.Value.OrderByDescending(i => l.partMeshes[l.pieces[i].part].bounds.size.sqrMagnitude).First(); var c = l.pieces[tyreId].pos; var hub = new GameObject("Wheel").transform; hub.SetParent(set, false);
                foreach (var i in kv.Value)
                {
                    var p = l.pieces[i]; var g = new GameObject("Part"); g.transform.SetParent(hub, false); g.transform.SetLocalPositionAndRotation(p.pos - c, p.rot);
                    g.AddComponent<MeshFilter>().sharedMesh = l.partMeshes[p.part]; g.AddComponent<MeshRenderer>().sharedMaterial = mats.Get(l.colors[p.color]);
                }
                wheels.Add((hub, c, Mathf.Max(.05f, c.y), !kv.Key.Item2));
            }
        }

        // Đèn: viên trong suốt ở đầu xe = đèn pha, viên trong suốt đỏ ở đuôi = đèn hậu.
        void MakeLamps(LevelData l)
        {
            for (int side = -1; side <= 1; side += 2)
                foreach (bool head in new[] { true, false })
                {
                    var hit = l.pieces.Where(p => l.colors[p.color].transparent).Select(p => (q: toRoad * p.pos, c: (Color)l.colors[p.color].color))
                        .Where(x => x.q.x * side > .05f && (head ? x.q.z > frontZ * .6f : x.q.z < -frontZ * .6f && x.c.r > x.c.b * 2)).Select(x => x.q).ToList();
                    var at = hit.Count > 0 ? new Vector3(hit.Average(v => v.x), hit.Average(v => v.y), head ? hit.Max(v => v.z) + .12f : hit.Min(v => v.z) - .08f) : new Vector3(side * .6f, height * .45f, head ? frontZ : -frontZ);
                    var g = new GameObject(head ? "Head" : "Tail"); g.transform.SetParent(body, false); g.transform.localPosition = Quaternion.Inverse(toRoad) * at; owned.Add(g);
                    var m = Own(new Material(Resources.Load<Shader>("Shaders/Soft"))); m.SetFloat("_Dst", (float)BlendMode.One); g.AddComponent<MeshFilter>().sharedMesh = Quad(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
                    lamps.Add((g.transform, m, head, head ? .95f : .75f));
                }
        }

        Mesh quad;
        Mesh Quad() => quad ? quad : quad = new Mesh { vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, colors = new[] { Color.white, Color.white, Color.white, Color.white }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };

        ParticleSystem Smoke(string n, float s0, float s1, float life, Color c, Vector3 vel, float width)
        {
            var g = new GameObject(n); g.SetActive(false); g.transform.SetParent(set, false); var p = g.AddComponent<ParticleSystem>(); var m = p.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life * 1.2f); m.startSpeed = 0; m.startSize = s1;
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); m.maxParticles = 220; m.startColor = c;
            var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(width * 2, .04f, .08f);
            var v = p.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(vel.x - .3f, vel.x + .3f); v.y = new ParticleSystem.MinMaxCurve(vel.y * .4f, vel.y * 1.3f); v.z = new ParticleSystem.MinMaxCurve(vel.z * 1.3f, vel.z * .5f);
            var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, s0 / s1, 1, 1));
            var o = p.colorOverLifetime; o.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) }); o.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Own(new Material(Resources.Load<Shader>("Shaders/Soft"))); g.SetActive(true); return p;
        }

        // Cảnh ven đường xếp bằng khối gạch: cây, cột đèn, lan can. Gộp hết vào một mesh.
        void MakeScenery(BrickMaterials mats)
        {
            var road = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(road.GetComponent<Collider>()); road.transform.SetParent(set, false); road.transform.rotation = Quaternion.Euler(90, 0, 0); road.transform.localScale = new Vector3(240, 560, 1); road.transform.position = new Vector3(0, 0, 200);
            var rr = road.GetComponent<MeshRenderer>(); rr.sharedMaterial = Own(new Material(Resources.Load<Shader>("Shaders/Road"))); rr.shadowCastingMode = ShadowCastingMode.Off;
            var V = new List<Vector3>(); var N = new List<Vector3>(); var E = new List<Vector3>(); var C = new List<Color32>(); var I = new List<int>();
            void Box(Vector3 c, Vector3 s, Color32 col)
            {
                col.a = 0; for (int f = 0; f < 6; f++)
                {
                    var n = new Vector3(f == 0 ? 1 : f == 1 ? -1 : 0, f == 2 ? 1 : f == 3 ? -1 : 0, f == 4 ? 1 : f == 5 ? -1 : 0); var u = f < 2 ? Vector3.up : Vector3.right; var w = Vector3.Cross(n, u); u = Vector3.Scale(u, s) * .5f; w = Vector3.Scale(w, s) * .5f;
                    var o = c + Vector3.Scale(n, s) * .5f; int b = V.Count; float hu = u.magnitude * 200, hw = w.magnitude * 200; // LDU
                    V.AddRange(new[] { o - u - w, o + u - w, o + u + w, o - u - w, o + u + w, o - u + w }); for (int k = 0; k < 6; k++) { N.Add(n); C.Add(col); I.Add(b + k); }
                    E.AddRange(new[] { new Vector3(0, hu, 100), new Vector3(0, 0, 100), new Vector3(hw, 0, 100), new Vector3(0, hw, 100), new Vector3(hu, 0, 100), new Vector3(0, 0, 100) });
                }
            }
            var rnd = new System.Random(4); float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var greens = new Color32[] { new(40, 110, 62, 0), new(58, 134, 66, 0), new(28, 88, 70, 0), new(214, 120, 38, 0) };
            for (int i = 0; i < 110; i++)
            {
                float side = i % 2 == 0 ? 1 : -1, x = side * R(6.4f, 22), z = -14 + i * 2.35f + R(-1, 1), h = R(.8f, 1.5f); var g = greens[rnd.Next(greens.Length)]; Box(new Vector3(x, .4f * h, z), new Vector3(.3f, .8f * h, .3f), new Color32(96, 60, 36, 0));
                for (int k = 0; k < 4; k++) Box(new Vector3(x, (.95f + k * .5f) * h, z), new Vector3(1.7f - k * .42f, .5f, 1.7f - k * .42f) * h, g);
            }
            var steel = new Color32(120, 124, 136, 0); var glow = Own(new Material(Resources.Load<Shader>("Shaders/Soft"))); glow.SetFloat("_Dst", (float)BlendMode.One); glow.SetFloat("_Core", 1); glow.SetColor("_Tint", new Color(1, .74f, .36f, .9f));
            for (int i = 0; i < 17; i++)
            {
                float side = i % 2 == 0 ? -1 : 1, z = -10 + i * 13; Box(new Vector3(side * 4.9f, 1.8f, z), new Vector3(.12f, 3.6f, .12f), steel); Box(new Vector3(side * 4.35f, 3.6f, z), new Vector3(1.2f, .1f, .12f), steel); Box(new Vector3(side * 3.9f, 3.52f, z), new Vector3(.4f, .08f, .22f), new Color32(255, 226, 160, 0));
                var g = new GameObject("Glow"); g.transform.SetParent(set, false); g.transform.position = new Vector3(side * 3.9f, 3.4f, z); g.transform.localScale = Vector3.one * 1.5f; g.AddComponent<Billboard>().cam = cam.transform; g.AddComponent<MeshFilter>().sharedMesh = Quad(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = glow; r.shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 0; i < 110; i++) { float z = -16 + i * 2; Box(new Vector3(-4.3f, .2f, z), new Vector3(.12f, .4f, .12f), steel); if (i % 2 == 0) Box(new Vector3(-4.3f, .42f, z + 1), new Vector3(.08f, .18f, 3.96f), i % 4 == 0 ? new Color32(236, 236, 236, 0) : new Color32(206, 44, 34, 0)); }
            var m = Own(new Mesh { indexFormat = IndexFormat.UInt32 }); m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, E); m.SetColors(C); m.SetTriangles(I, 0); m.RecalculateBounds();
            var go = new GameObject("Scenery"); go.transform.SetParent(set, false); go.AddComponent<MeshFilter>().sharedMesh = m; var mat = Own(new Material(mats.baked)); mat.SetFloat("_Hot", 0); go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }
}
