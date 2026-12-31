#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BrickBuild
{
    /// <summary>
    /// Phim quảng bá (chỉ trong Editor): đống gạch bung lên, tự lắp thành xe kiểu robot biến hình rồi nối vào cảnh cuối của Cinematic.
    /// Mọi thứ là hàm của thời gian phim t nên quay lại lúc nào cũng y hệt. Mỗi khung hình cộng nhiều mẫu lệch nhau về thời gian và
    /// vị trí trên ống kính: nhoè chuyển động, xoá phông và khử răng cưa thật. Tiếng: events.txt + Tools/promo_audio.py.
    /// </summary>
    public class PromoFilm : MonoBehaviour
    {
        public static string status = "";
        public const float Fps = 30, HeroEnd = 26f, FinaleFrom = .7f, Length = HeroEnd + Cinematic.Length - FinaleFrom;
        const float Erupt = 3.2f, Land = 23.25f, Push = .15f;

        class Piece { public Transform t; public int mod; public Vector3 p0, pos, axis; public Quaternion r0, rot; public float launch, arrive, home, ang, w, rx, rz, h, ph, spin, size; public Vector3 spinAxis; public bool wheel; }
        class Module { public Vector3 center, offset, axis; public Quaternion q; public float dock = -99; public bool wheel; }
        struct Event { public float t; public string kind; public Vector3 p; public float size; public Transform on; public int seed; }

        Camera cam; Light key; Cinematic cine; LevelData level; Transform car; Quaternion toRoad; int hero = -1; float smokeT = -1; bool finaleOn;
        readonly List<Piece> pieces = new(); readonly List<Module> mods = new(); readonly List<Event> events = new();
        Transform[] boards; Mesh glowMesh, dustMesh; readonly List<Vector3> V = new(); readonly List<Color> C = new(); readonly List<Vector2> U = new(); readonly List<int> I = new();

        // ------------------------------------------------------------ công việc quay

        int w, h, samples; string outFile, dir; float[] stills; int frame, last; Process ff; RenderTexture shot, acc, fin; Material post; Texture2D read; bool ready; float startReal;

        /// <summary>Chụp thử vài thời điểm ra PNG.</summary>
        public static void Stills(string dir, int w, int h, int samples, params float[] times) => Make(w, h, samples, f => { f.dir = dir; f.stills = times; });
        /// <summary>Quay đoạn from..to (giây phim) ra file mp4 không tiếng.</summary>
        public static void Record(string ffmpeg, string file, int w, int h, int samples, float from, float to) => Make(w, h, samples, f =>
        {
            f.outFile = file; f.frame = Mathf.RoundToInt(from * Fps); f.last = Mathf.RoundToInt(to * Fps);
            f.ff = Process.Start(new ProcessStartInfo(ffmpeg, $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {w}x{h} -r {Fps} -i - -vf vflip -c:v libx264 -preset veryfast -crf 12 -pix_fmt yuv420p \"{file}\"") { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
        });
        static void Make(int w, int h, int samples, Action<PromoFilm> init)
        {
            var old = FindAnyObjectByType<PromoFilm>(); var f = old ? old : new GameObject("PromoFilm").AddComponent<PromoFilm>(); f.stills = null; f.w = w; f.h = h; f.samples = samples; init(f); f.Targets(); f.startReal = Time.realtimeSinceStartup; status = "đang chạy"; f.enabled = true;
        }

        void Targets()
        {
            foreach (var r in new[] { shot, acc, fin }) if (r) r.Release();
            shot = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 }; acc = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); fin = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            read = new Texture2D(w, h, TextureFormat.RGBA32, false, true); if (!post) post = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/Promo/PromoPost.shader"));
        }

        void Update()
        {
            try
            {
                if (!ready) { Setup(); ready = true; return; }
                float until = Time.realtimeSinceStartup + .4f;
                do
                {
                    if (stills != null)
                    {
                        if (stills.Length == 0) { Done(); return; }
                        float t = stills[0]; stills = stills.Skip(1).ToArray(); Frame(t); File.WriteAllBytes($"{dir}/p_{Mathf.RoundToInt(t * 100):0000}.png", ImageConversion.EncodeToPNG(read));
                    }
                    else
                    {
                        if (frame >= last) { ff.StandardInput.Close(); ff.WaitForExit(20000); Done(); return; }
                        Frame(frame / Fps); var b = read.GetRawTextureData(); ff.StandardInput.BaseStream.Write(b, 0, b.Length); frame++; status = $"{frame}/{last} sau {Time.realtimeSinceStartup - startReal:0}s";
                    }
                } while (Time.realtimeSinceStartup < until);
            }
            catch (Exception e) { status = "LỖI " + e; enabled = false; UnityEngine.Debug.LogException(e); if (ff != null && !ff.HasExited) ff.StandardInput.Close(); }
        }
        void Done() { status = $"XONG sau {Time.realtimeSinceStartup - startReal:0}s"; enabled = false; }

        static float Halton(int i, int b) { float f = 1, r = 0; while (i > 0) { f /= b; r += f * (i % b); i /= b; } return r; }

        void Frame(float t)
        {
            RenderTexture.active = acc; GL.Clear(false, true, Color.clear); StepSmoke(t); int n = samples; var s = At(t); if (s.aperture > .0115f) n = samples * 2; if (s.aperture > .025f) n = samples * 3;
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; urp.shadowDistance = s.shadow;
            for (int k = 0; k < n; k++)
            {
                World(t + (k + .5f) / n * .5f / Fps); s = At(t + (k + .5f) / n * .5f / Fps);
                // điểm trên ống kính (xáo thứ tự để không dính với thời gian), mặt phẳng nét giữ nguyên
                int j = (k * 7 + 3) % n; float a = j * 2.39996f, r = Mathf.Sqrt((j + .5f) / n) * s.aperture, dx = Mathf.Cos(a) * r, dy = Mathf.Sin(a) * r;
                cam.ResetProjectionMatrix(); cam.fieldOfView = s.fov; cam.aspect = w / (float)h; var P = cam.projectionMatrix;
                P[0, 2] += -P[0, 0] * dx / s.focus + (Halton(k + 1, 2) - .5f) * 2 / w; P[1, 2] += -P[1, 1] * dy / s.focus + (Halton(k + 1, 3) - .5f) * 2 / h; cam.projectionMatrix = P;
                cam.transform.SetPositionAndRotation(s.p + s.r * new Vector3(dx, dy, 0), s.r); Glows(t + (k + .5f) / n * .5f / Fps);
                foreach (var b in boards) b.rotation = cam.transform.rotation; cam.targetTexture = shot; cam.Render(); post.SetFloat("_W", 1f / n); Graphics.Blit(shot, acc, post, 0);
            }
            urp.shadowDistance = 19;
            RenderTexture T(int d) => RenderTexture.GetTemporary(w / d, h / d, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            void Blur(RenderTexture x, float step) { var y = RenderTexture.GetTemporary(x.descriptor); post.SetVector("_Dir", new Vector4(step, 0)); Graphics.Blit(x, y, post, 2); post.SetVector("_Dir", new Vector4(0, step)); Graphics.Blit(y, x, post, 2); RenderTexture.ReleaseTemporary(y); }
            var b1 = T(4); var b2 = T(12); Graphics.Blit(acc, b1, post, 1); Blur(b1, 1); Graphics.Blit(b1, b2); Blur(b2, 1.4f);
            post.SetTexture("_Bloom", b1); post.SetTexture("_Bloom2", b2); post.SetFloat("_Seed", t % 7.31f); post.SetFloat("_Fade", Mathf.Clamp01(t / .5f) * Mathf.Clamp01((Length - t) / 1f)); Graphics.Blit(acc, fin, post, 3);
            RenderTexture.ReleaseTemporary(b1); RenderTexture.ReleaseTemporary(b2); RenderTexture.active = fin; read.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); read.Apply(false); RenderTexture.active = null; cam.targetTexture = null;
        }

        // ------------------------------------------------------------ thời gian

        const float Slow0 = 6.4f, Slow1 = 7.75f, SlowBy = .94f;
        static float S(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float SInt(float a, float b, float x) { if (x <= a) return 0; if (x >= b) return x - (a + b) / 2; float u = (x - a) / (b - a); return (b - a) * (u * u * u - u * u * u * u / 2); }
        /// <summary>Đồng hồ của gạch: gần như đứng yên trong đoạn "đóng băng".</summary>
        static float Clock(float t) => t - SlowBy * (SInt(Slow0, Slow0 + .2f, t) - SInt(Slow1 - .1f, Slow1 + .1f, t));
        static float Unclock(float c) { float a = 0, b = 60; for (int i = 0; i < 40; i++) { float m = (a + b) / 2; if (Clock(m) < c) a = m; else b = m; } return a; }
        static float Back(float x) { x = Mathf.Clamp01(x); float k = x - 1; return 1 + 2.4f * k * k * k + 1.4f * k * k; } // tới nơi hơi quá đà rồi về

        // ------------------------------------------------------------ dựng

        void Setup()
        {
            Physics.simulationMode = SimulationMode.Script; AudioListener.volume = 0; level = Resources.LoadAll<LevelData>("Levels")[0]; toRoad = Cinematic.ToRoad(level);
            var game = FindAnyObjectByType<Game>(); game.StopAllCoroutines(); game.enabled = false; cam = Camera.main; key = game.Orbit.key; game.Orbit.enabled = false; game.Hud.gameObject.SetActive(false); foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            var floor = GameObject.Find("Floor"); if (floor) floor.SetActive(false); cam.enabled = false; cam.nearClipPlane = .03f; cam.allowMSAA = true;
            var mats = new BrickMaterials(); car = new GameObject("Car").transform; cine = gameObject.AddComponent<Cinematic>(); cine.Prepare(level, car, cam, mats); cine.ShowWheels(false); cine.Sample(0, key); cine.StepSmoke(.01f);
            UnityEngine.Random.InitState(11); MakeModules(); MakePieces(mats); Pile(); Schedule();
            boards = FindObjectsByType<Billboard>(FindObjectsSortMode.None).Select(b => { b.enabled = false; return b.transform; }).ToArray();
            glowMesh = Layer("Glow", BlendMode.One, 1); dustMesh = Layer("Dust", BlendMode.OneMinusSrcAlpha, 0);
            var sb = new StringBuilder(); foreach (var e in events.OrderBy(e => e.t)) sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.0000} {1} {2:0.00} {3:0.000}", e.t, e.kind, e.p.x, e.size)); File.WriteAllText(".cache/promo_events.txt", sb.ToString());
        }

        Mesh Layer(string n, BlendMode dst, float core)
        {
            var m = new Material(Resources.Load<Shader>("Shaders/Soft")); m.SetFloat("_Dst", (float)dst); m.SetFloat("_Core", core); var g = new GameObject(n); var me = new Mesh(); me.MarkDynamic(); g.AddComponent<MeshFilter>().sharedMesh = me; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return me;
        }

        void MakeModules()
        {
            void M(float x, float y, float z, float ex, float ey, float ez, float dock, Vector3 axis, bool wheel = false) => mods.Add(new Module { offset = new Vector3(x, y, z), q = Quaternion.Euler(ex, ey, ez), dock = dock < 0 ? -99 : Clock(dock), axis = axis, wheel = wheel });
            M(0, 0, 0, 0, 0, 0, -1, Vector3.up);                                   // 0 khung gầm: ráp tại chỗ
            M(0, 0, 0, 0, 0, 0, -1, Vector3.up);                                   // 1 khung thân
            // các cụm mọc lên ngay cạnh chỗ sẽ lắp (như bản vẽ tách rời), xoay nhẹ, rồi khép lại quãng ngắn
            M(0, .20f, 1.35f, -16, 0, 0, 17.5f, Vector3.forward);                  // 2 đầu xe
            M(0, .90f, 0, 0, 24, 0, 17.0f, Vector3.up);                            // 3 nội thất
            M(-1.15f, .12f, 0, 0, 0, 24, 18.5f, Vector3.left);                     // 4 cửa
            M(1.15f, .12f, 0, 0, 0, -24, 18.75f, Vector3.right);                   // 5 cửa
            M(0, 1.80f, .1f, 14, -20, 0, 20.0f, Vector3.up);                       // 6 mui
            M(0, -.02f, -1.35f, 18, 0, 0, 18.0f, Vector3.back);                    // 7 cản sau
            M(0, .62f, -1.25f, 20, 0, 0, 19.5f, new Vector3(0, .8f, -.6f));        // 8 kính sau và đuôi
            for (int i = 0; i < 4; i++) { float s = i % 2 == 0 ? 1 : -1; M(s * .95f, 0, 0, 0, s * 35, 0, 21.5f + i * .25f, new Vector3(s, 0, 0), true); } // 9..12 bánh: trước gần, trước xa, sau gần, sau xa
        }

        int ModuleOf(int stage, Vector3 q) => stage switch { 0 => 0, 1 => 1, 2 => 2, 3 => 3, 4 => q.x < 0 ? 4 : 5, 5 => q.z < -1.25f && q.y < .8f ? 7 : 6, 6 => 8, _ => 9 + (q.z > 0 ? 0 : 2) + (q.x > 0 ? 0 : 1) };

        void MakePieces(BrickMaterials mats)
        {
            for (int i = 0; i < level.pieces.Length; i++)
            {
                var p = level.pieces[i]; var g = new GameObject("P" + i); g.transform.SetParent(car, false); var mesh = level.partMeshes[p.part]; g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = mats.Get(level.colors[p.color]);
                var q = toRoad * p.pos; int m = ModuleOf(level.steps[p.step].stage, q); pieces.Add(new Piece { t = g.transform, mod = m, pos = q, rot = toRoad * p.rot, size = mesh.bounds.size.magnitude, wheel = mods[m].wheel });
            }
            mods.Add(new Module { axis = Vector3.up, q = Quaternion.identity }); // 13: viên không dính vào cụm mui, bay thẳng vào xe từng viên
            var roof = pieces.Where(p => p.mod == 6).ToList(); Bounds Box(Piece p) { var mb = p.t.GetComponent<MeshFilter>().sharedMesh.bounds; var b = new Bounds(p.pos + p.rot * mb.center, Vector3.zero); for (int k = 0; k < 8; k++) b.Encapsulate(p.pos + p.rot * (mb.center + Vector3.Scale(mb.extents, new Vector3(k % 2 * 2 - 1, k / 2 % 2 * 2 - 1, k / 4 * 2 - 1)))); b.Expand(-.012f); return b; }
            var joined = new HashSet<Piece> { roof.OrderByDescending(p => p.size).First() }; for (bool grew = true; grew;) { grew = false; foreach (var p in roof) if (!joined.Contains(p) && joined.Any(q => Box(q).Intersects(Box(p)))) { joined.Add(p); grew = true; } }
            foreach (var p in roof) if (!joined.Contains(p)) p.mod = 13;
            for (int m = 0; m < mods.Count; m++)
            {
                var own = pieces.Where(p => p.mod == m).ToList(); if (own.Count == 0) continue; var b = new Bounds(own[0].pos, Vector3.zero); foreach (var p in own) b.Encapsulate(p.pos);
                if (mods[m].wheel) b.center = own.OrderByDescending(p => p.size).First().pos; mods[m].center = b.center; var e = b.extents + Vector3.one * .05f;
                foreach (var p in own) // viên đi vào từ phía ngoài gần nhất
                {
                    var d = p.pos - b.center; d = new Vector3(d.x / e.x, d.y / e.y + .35f, d.z / e.z); float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z) * .9f;
                    p.axis = mods[m].wheel ? mods[m].axis : ay >= ax && ay >= az ? Vector3.up * Mathf.Sign(d.y) : ax > az ? Vector3.right * Mathf.Sign(d.x) : Vector3.forward * Mathf.Sign(d.z);
                }
            }
        }

        // Đổ gạch bằng vật lý thật: rơi trong một ống, rút ống ra cho đống gạch tự sụt.
        void Pile()
        {
            var tmp = new GameObject("PilePhysics"); var ground = tmp.AddComponent<BoxCollider>(); ground.center = Vector3.down * .5f; ground.size = new Vector3(40, 1, 40);
            var rough = new PhysicsMaterial { dynamicFriction = .55f, staticFriction = .65f, bounciness = .08f }; ground.sharedMaterial = rough; var walls = new GameObject("Walls"); walls.transform.SetParent(tmp.transform);
            for (int k = 0; k < 16; k++) { var a = Quaternion.Euler(0, k * 22.5f, 0); var c = new GameObject("W").AddComponent<BoxCollider>(); c.transform.SetParent(walls.transform); c.transform.SetPositionAndRotation(a * Vector3.forward * 1.35f + Vector3.up * 5, a); c.size = new Vector3(.8f, 10, .3f); }
            var order = Enumerable.Range(0, pieces.Count).OrderBy(_ => UnityEngine.Random.value).ToArray(); var bodies = new Rigidbody[pieces.Count];
            for (int k = 0; k < order.Length; k++)
            {
                var p = pieces[order[k]]; var g = new GameObject("B"); g.transform.SetParent(tmp.transform); var b = p.t.GetComponent<MeshFilter>().sharedMesh.bounds; var c = g.AddComponent<BoxCollider>(); c.center = b.center; c.size = b.size * .97f; c.sharedMaterial = rough;
                var r = g.AddComponent<Rigidbody>(); r.mass = .2f + b.size.x * b.size.y * b.size.z * 8; r.angularDamping = .3f; var o = UnityEngine.Random.insideUnitCircle * .55f; r.position = new Vector3(o.x, .4f + k * .022f, o.y); r.rotation = UnityEngine.Random.rotation; r.maxDepenetrationVelocity = 1.5f; bodies[order[k]] = r;
            }
            Physics.SyncTransforms(); for (int s = 0; s < 240; s++) Physics.Simulate(.0125f); walls.SetActive(false); for (int s = 0; s < 280; s++) Physics.Simulate(.0125f);
            for (int i = 0; i < pieces.Count; i++) { pieces[i].p0 = bodies[i].position; pieces[i].r0 = bodies[i].rotation; }
            DestroyImmediate(tmp);
        }

        void Schedule()
        {
            float R(float a, float b) => UnityEngine.Random.Range(a, b);
            // [từ, tới] lúc các viên của từng cụm vào khớp, tính theo giây phim
            var win = new (float a, float b)[] { (4.9f, 9.7f), (8.8f, 10.9f), (9.9f, 12.7f), (11.5f, 14.1f), (12.3f, 14.4f), (12.2f, 14.2f), (14.3f, 16.4f), (13.7f, 15.3f), (13.2f, 15.9f), (19.9f, 20.45f), (20.0f, 20.7f), (20.2f, 20.95f), (20.3f, 21.2f), (19.55f, 19.9f) };
            for (int m = 0; m < mods.Count; m++)
            {
                var own = pieces.Where(p => p.mod == m).ToList() /* đúng thứ tự lắp trong hướng dẫn: viên sau luôn tựa vào viên trước */; float a = Clock(win[m].a), b = Clock(win[m].b); if (mods[m].dock > 0) b = Mathf.Min(b, mods[m].dock - 1.02f);
                for (int k = 0; k < own.Count; k++) own[k].arrive = Mathf.Lerp(a, b, own.Count < 2 ? 1 : k / (own.Count - 1f));
            }
            foreach (var p in pieces)
            {
                float far = new Vector2(p.p0.x, p.p0.z).magnitude; p.launch = Mathf.Min(Clock(Erupt) + far * .16f + R(0, .30f) + (1 - Mathf.Clamp01(p.p0.y / .6f)) * .35f, p.arrive - 1.05f); p.home = Mathf.Min(R(.95f, 1.4f), p.arrive - p.launch - .1f);
                p.ang = Mathf.Atan2(p.p0.z, p.p0.x) + R(-.5f, .5f); p.w = R(.75f, 1.35f); float k = R(0, 1f); p.rx = Mathf.Lerp(1.7f, 2.9f, k); p.rz = Mathf.Lerp(2.5f, 3.5f, k); p.h = R(.35f, 3.3f); p.ph = R(0, 6.28f); p.spin = R(110, 330) * (R(0, 1f) < .5f ? -1 : 1); p.spinAxis = UnityEngine.Random.onUnitSphere;
                Add(Unclock(p.arrive), "snap", p.pos, p.size, p.t);
            }
            hero = Enumerable.Range(0, pieces.Count).Where(i => pieces[i].size > .25f && pieces[i].size < .75f && pieces[i].t.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_BaseColor").g > .8f).OrderByDescending(i => pieces[i].p0.y + pieces[i].p0.z * .35f - Mathf.Abs(pieces[i].p0.x - .1f) * .8f).First();
            for (int m = 0; m < mods.Count; m++) if (mods[m].dock > 0) { float t = Unclock(mods[m].dock); Add(t - 1.0f, "servo", mods[m].center + mods[m].offset, .4f, null); Add(t - .58f, "servo", mods[m].center + mods[m].offset * .6f, .3f, null); Add(t, mods[m].wheel ? "wheel" : "lock", mods[m].center + mods[m].axis * .1f, 1, car); }
            Add(1.75f, "lift", pieces[hero].p0, 1, null); Add(Erupt, "erupt", Vector3.zero, 1, null); Add(Slow0, "freeze", Vector3.zero, 1, null); Add(Slow1, "resume", Vector3.zero, 1, null); Add(Land, "land", Vector3.zero, 1, null); Add(24.0f, "shine", Vector3.zero, 1, null); Add(HeroEnd - FinaleFrom, "finale", Vector3.zero, 1, null);
        }
        void Add(float t, string kind, Vector3 p, float size, Transform on) => events.Add(new Event { t = t, kind = kind, p = p, size = size, on = on, seed = events.Count });

        // ------------------------------------------------------------ gạch bay và cụm biến hình

        static float Hover(float t) => t < Land - .3f ? .85f + .12f * S(Land - .75f, Land - .32f, t) + .03f * Mathf.Sin(t * 1.7f) * (1 - S(Land - 1.25f, Land - .75f, t)) : .97f * (1 - Mathf.Pow(Mathf.Clamp01((t - Land + .3f) / .3f), 2));
        static float Dent(float t) => t < Land ? 0 : -.075f * Mathf.Exp(-6.5f * (t - Land)) * Mathf.Cos((t - Land) * 21) * S(Land, Land + .03f, t); // giảm xóc nhún
        static float Yaw(float t) => Mathf.Lerp(-70, 0, S(5, 22, t));

        void World(float t)
        {
            if (t >= HeroEnd) { Finale(t); return; }
            if (finaleOn) { finaleOn = false; cine.ShowWheels(false); foreach (var p in pieces) p.t.gameObject.SetActive(true); }
            float c = Clock(t), jolt = 0; foreach (var e in events) if ((e.kind == "lock" || e.kind == "wheel") && t > e.t) jolt += Mathf.Exp(-(t - e.t) * 11) * Mathf.Sin((t - e.t) * 48) * (e.seed % 2 == 0 ? 1 : -1);
            car.SetPositionAndRotation(new Vector3(0, Hover(t) + jolt * .018f, 0), Quaternion.Euler(-5 * S(20.6f, 21.3f, t) * (1 - S(22.3f, 22.9f, t)), Yaw(t), jolt * .9f)); float dent = Dent(t);
            var mp = new Vector3[mods.Count]; var mr = new Quaternion[mods.Count];
            for (int m = 0; m < mods.Count; m++) { ModulePose(mods[m], c, out mp[m], out mr[m]); if (!mods[m].wheel) mp[m] += Vector3.up * dent; }
            var eye = At(t); var lens = eye.p; var look = eye.r * Vector3.forward; float clear = S(8.3f, 8.35f, t); float widen = 1 + .35f * S(9, 11, t);
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i]; var m = mods[p.mod]; Vector3 lp = m.center + mp[p.mod] + mr[p.mod] * (p.pos - m.center); var lr = mr[p.mod] * p.rot;
                if (c >= p.arrive) { p.t.SetLocalPositionAndRotation(lp, lr); continue; }
                Vector3 baseP = p.p0; var baseR = p.r0; float quake = S(2.3f, Erupt, t) * .010f;
                if (i == hero) { float u = S(1.75f, 3.3f, t); baseP += new Vector3(0, .42f * u, .10f * u); baseR = Quaternion.AngleAxis(80 * u, new Vector3(.3f, 1, .1f)) * baseR; }
                else baseP += new Vector3(Mathf.Sin(t * 83 + p.ph * 9), Mathf.Abs(Mathf.Sin(t * 71 + p.ph * 5)) * 1.6f, Mathf.Cos(t * 77 + p.ph * 7)) * quake;
                Vector3 pos = baseP; var rot = baseR; float f = c - p.launch;
                if (f > 0)
                {
                    float a = p.ang + p.w * f, up = 1 - Mathf.Pow(1 - Mathf.Clamp01(f / 1.0f), 3), side = S(0, 1.15f, f); var v = new Vector3(Mathf.Cos(a) * p.rx * widen, p.h + .18f * Mathf.Sin(c * 1.4f + p.ph), Mathf.Sin(a) * p.rz * widen);
                    pos = new Vector3(Mathf.Lerp(baseP.x, v.x, side), Mathf.Lerp(baseP.y, v.y, up), Mathf.Lerp(baseP.z, v.z, side)); rot = Quaternion.AngleAxis(p.spin * f, p.spinAxis) * baseR;
                    var away = pos - lens; float near = away.magnitude, keep = 1.7f; if (near < keep && t > Erupt + .5f) pos = lens + away / Mathf.Max(near, .01f) * Mathf.Lerp(near, .95f + near * .44f, S(Erupt + .5f, Erupt + 1.3f, t)); // gạch dạt ra khỏi ống kính
                    away = pos - lens; float depth = Vector3.Dot(away, look); var offAxis = away - look * depth; float off = offAxis.magnitude, open = .34f * depth; // và không bay chắn trước cụm đang ráp
                    if (clear > 0 && depth > .3f && off < open * 1.6f) pos += offAxis / Mathf.Max(off, .001f) * ((open + off * .375f - off) * clear * (1 - S(eye.focus - .9f, eye.focus - .3f, depth)));
                    float g = c - (p.arrive - p.home);
                    if (g > 0)
                    {
                        float len = p.home - Push, u = S(0, len, g), twist = 1 - Back((g - len * .62f) / (len * .38f)); var axis = car.rotation * (mr[p.mod] * p.axis); float gap = p.wheel ? .5f : .38f, d = gap * (1 - Mathf.Pow(Mathf.Clamp01((g - len) / Push), 2));
                        var pre = car.TransformPoint(lp) + axis * d; pos = Vector3.Lerp(pos, pre, u); rot = Quaternion.Slerp(rot, Quaternion.AngleAxis(90 * twist, axis) * car.rotation * lr, S(0, .8f, u)); // xoay một nấc 90 độ rồi mới ấn vào
                    }
                }
                p.t.SetPositionAndRotation(pos, rot);
            }
            float sh = (t - 23.95f) / 1.5f; var dir = new Vector3(.15f, .25f, 1).normalized; Shader.SetGlobalVector("_BrickSweep", sh > 0 && sh < 1 ? new Vector4(dir.x, dir.y, dir.z, 0) : Vector4.zero); Shader.SetGlobalFloat("_BrickSweepAt", Mathf.Lerp(-3f, 3.2f, sh));
        }

        // Cụm lơ lửng -> xoay nửa chừng, khựng -> xoay nốt về trước chỗ lắp, khựng -> đóng sập vào.
        void ModulePose(Module m, float c, out Vector3 p, out Quaternion r)
        {
            float s = c - m.dock; if (m.dock < 0 || s >= 0) { p = Vector3.zero; r = Quaternion.identity; return; }
            float a = Back((s + 1.0f) / .36f), b = Back((s + .58f) / .33f), e = Mathf.Pow(Mathf.Clamp01((s + .13f) / .13f), 2); var half = Quaternion.Slerp(m.q, Quaternion.identity, .5f); var pre = m.axis.normalized * .42f;
            r = Quaternion.SlerpUnclamped(Quaternion.SlerpUnclamped(m.q, half, a), Quaternion.identity, b); p = Vector3.LerpUnclamped(Vector3.LerpUnclamped(m.offset, Vector3.Lerp(m.offset, pre, .45f), a), pre, b) * (1 - e); p += Vector3.up * (.03f * Mathf.Sin(c * 2.1f + m.offset.z) * (1 - Mathf.Clamp01((s + 1.4f) / .4f)));
            if (m.wheel) r *= Quaternion.AngleAxis(s * 900, Vector3.right);
        }

        void Finale(float t)
        {
            if (!finaleOn) { finaleOn = true; cine.ShowWheels(true); Shader.SetGlobalVector("_BrickSweep", Vector4.zero); foreach (var p in pieces) if (p.wheel) p.t.gameObject.SetActive(false); else { var i = pieces.IndexOf(p); p.t.SetLocalPositionAndRotation(level.pieces[i].pos, level.pieces[i].rot); } }
            cine.Sample(t - HeroEnd + FinaleFrom, key);
        }
        void StepSmoke(float t) { if (t < HeroEnd) { smokeT = -1; return; } if (smokeT < 0 || t < smokeT) smokeT = HeroEnd; while (smokeT < t - .001f) { smokeT += 1 / Fps; World(smokeT); cine.StepSmoke(1 / Fps); } }

        // ------------------------------------------------------------ tia lửa, chớp sáng, bụi

        static float H(int s, int k) { float x = Mathf.Sin(s * 12.9898f + k * 78.233f) * 43758.547f; return x - Mathf.Floor(x); }
        void Quad(Vector3 p, Vector3 r, Vector3 u, Color c) { int b = V.Count; V.Add(p - r - u); V.Add(p - r + u); V.Add(p + r + u); V.Add(p + r - u); U.Add(Vector2.zero); U.Add(Vector2.up); U.Add(Vector2.one); U.Add(Vector2.right); for (int i = 0; i < 4; i++) C.Add(c); I.Add(b); I.Add(b + 1); I.Add(b + 2); I.Add(b); I.Add(b + 2); I.Add(b + 3); }
        void Flush(Mesh m) { m.Clear(); m.SetVertices(V); m.SetUVs(0, U); m.SetColors(C); m.SetTriangles(I, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 400); V.Clear(); U.Clear(); C.Clear(); I.Clear(); }

        void Glows(float t)
        {
            Vector3 cr = cam.transform.right, cu = cam.transform.up, cp = cam.transform.position;
            foreach (var e in events)
            {
                float a = t - e.t; if (a < 0 || a > 1 || e.on == null || t > HeroEnd) continue; bool big = e.kind != "snap"; var at = big ? car.TransformPoint(e.p) : e.on.position; float ca = Clock(t) - Clock(e.t);
                if (a < (big ? .3f : .16f)) { float k = 1 - a / (big ? .3f : .16f), s = (big ? .55f : .10f + .16f * Mathf.Min(1, e.size)) * (1.2f - .4f * k); Quad(Vector3.MoveTowards(at, cp, big ? .5f : .25f), cr * s, cu * s, big ? new Color(1, .72f, .38f, k * k * .5f) : new Color(1, .80f, .50f, k * k * .8f)); }
                int n = big ? 34 : e.seed % 3 == 0 ? 5 : 0; float life = big ? .62f : .34f;
                for (int i = 0; i < n; i++)
                {
                    float l = life * (.45f + .55f * H(e.seed, i)); if (ca > l) continue; var d = new Vector3(H(e.seed, i + 40) - .5f, H(e.seed, i + 80) - .3f, H(e.seed, i + 120) - .5f).normalized * ((big ? 3.6f : 1.7f) * (.35f + .65f * H(e.seed, i + 160))); var g = Vector3.down * 5.5f; var q = at + d * ca + g * (ca * ca * .5f); var vel = d + g * ca; if (q.y < .02f) continue;
                    var u = vel * (big ? .018f : .013f); var r = Vector3.Cross(u, q - cp).normalized * (big ? .011f : .007f); float k = 1 - ca / l; Quad(q, r, u, new Color(1, .62f + .3f * k, .22f + .5f * k, k)); Quad(q, r * .5f, u * .8f, new Color(1, .9f, .7f, k));
                }
            }
            Flush(glowMesh);
            void Dust(float t0, int n, float speed, float size, float life, float alpha) { float a = t - t0; if (a < 0 || a > life || t > HeroEnd + 0) return; for (int i = 0; i < n; i++) { float l = life * (.55f + .45f * H(i, 3)); if (a > l) continue; float g = (i + H(i, 5)) / n * 6.283f, k = a / l, d = .7f + speed * (.5f + H(i, 7)) * (1 - Mathf.Exp(-a * 3.2f)) / 3.2f; var p = new Vector3(Mathf.Cos(g) * d, .08f + .35f * k * H(i, 9), Mathf.Sin(g) * d * 1.6f); float s = size * (.35f + 1.1f * Mathf.Sqrt(k)) * (.6f + .7f * H(i, 11)); Quad(p, cr * s, cu * s, new Color(.95f, .74f, .62f, alpha * (1 - k) * (1 - k) * Mathf.Clamp01(a * 14))); } }
            Dust(Land, 90, 4.6f, .55f, 1.9f, .26f); Dust(Erupt, 60, 4.0f, .45f, 1.6f, .20f); Flush(dustMesh);
        }

        // ------------------------------------------------------------ máy quay

        struct View { public Vector3 p; public Quaternion r; public float fov, focus, aperture, shadow; }

        View Look(Vector3 p, Vector3 l, float fov, float aperture = .008f, float roll = 0, float shadow = 14, Vector3? focus = null) => new View { p = p, r = Quaternion.LookRotation(l - p) * Quaternion.Euler(0, 0, roll), fov = fov, aperture = aperture, shadow = shadow, focus = Mathf.Max(.2f, Vector3.Distance(p, focus ?? l)) };
        static Vector3 Lp(float ax, float ay, float az, float bx, float by, float bz, float u) => Vector3.LerpUnclamped(new Vector3(ax, ay, az), new Vector3(bx, by, bz), u);
        void Sun(float x, float y, float z) => key.transform.rotation = Quaternion.LookRotation(-new Vector3(x, y, z));

        View At(float t)
        {
            if (t >= HeroEnd) { World(t); return new View { p = cam.transform.position, r = cam.transform.rotation, fov = cam.fieldOfView, focus = Mathf.Max(1, Vector3.Distance(cam.transform.position, car.position + Vector3.up * .5f)), aperture = .006f, shadow = 19 }; }
            View v; float U(float a, float b) => Mathf.Clamp01((t - a) / (b - a)); float E(float a, float b) => S(a, b, t);
            if (t < 3.1f)
            {
                float u = E(-.6f, 2.3f), d = U(1.9f, 3.1f); var hp = pieces[hero].p0; Sun(-.75f, .42f, .25f); // từ cả đống gạch đẩy máy vào một viên
                var p = hp + Lp(1.3f, .20f, 4.6f, .34f, .13f, 1.30f, u) + new Vector3(-.12f, 0, -.04f) * d; p.y = Mathf.Max(p.y, .16f); var wide = new Vector3(0, .42f, 0);
                v = Look(p, Vector3.Lerp(wide, hp + new Vector3(0, .02f + .30f * E(1.8f, 3.1f), 0), u), Mathf.Lerp(46, 40, u), Mathf.Lerp(.012f, .030f, u), -4 + 4 * u, Mathf.Lerp(12, 6, u), Vector3.Lerp(new Vector3(0, .3f, .7f), hp + Vector3.up * (.42f * E(1.75f, 3.3f)), u));
            }
            else if (t < 5.2f) { float u = E(2.6f, 5.6f); Sun(-.7f, .5f, .3f); v = Look(Lp(1.0f, .22f, 5.1f, -.5f, .55f, 5.9f, u), Lp(0, .45f, 0, 0, 1.75f, 0, E(3.1f, 4.4f)), 58, .010f, Mathf.Lerp(0, -5, u)); }
            else if (t < 8.3f)
            {
                float u = .16f * U(5.2f, 6.4f) + .70f * S(6.3f, 7.9f, t) + .14f * U(7.7f, 8.3f), a = Mathf.Lerp(35, 285, u) * Mathf.Deg2Rad, r = Mathf.Lerp(4.6f, 3.9f, Mathf.Sin(u * 3.14f)); Sun(Mathf.Cos(a + .9f), .55f, Mathf.Sin(a + .9f));
                v = Look(new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(.7f, 2.3f, S(0, 1, u)), Mathf.Sin(a) * r), new Vector3(0, 1.35f, 0), 60, .014f, -9 * Mathf.Sin(u * 3.14f));
            }
            else if (t < 10.4f) { float u = E(8.0f, 10.8f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(.8f, .55f, .1f); v = Look(q * Lp(2.2f, 1.85f, 2.9f, 1.95f, 2.1f, -1.7f, u), q * Lp(0, 1.25f, 1.0f, 0, 1.3f, -.7f, u), 50, .014f, 5 - 10 * u); }
            else if (t < 12.4f) { float u = E(10.0f, 12.9f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(.65f, .55f, .6f); v = Look(q * Lp(2.7f, 2.1f, 5.6f, .3f, 1.75f, 5.9f, u), q * new Vector3(0, 1.45f, 2.3f), 48, .012f, -4 + 6 * u); } // đầu xe mọc lên
            else if (t < 14.2f) { float u = E(12.0f, 14.6f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(.75f, .6f, .1f); v = Look(q * Lp(4.4f, 1.9f, 2.4f, 4.1f, 2.7f, -.9f, u), q * new Vector3(.4f, 1.85f, 0), 50, .012f, 4 - 6 * u); }      // nội thất, cửa
            else if (t < 15.9f) { float u = E(13.8f, 16.3f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(-.7f, .6f, -.45f); v = Look(q * Lp(-3.0f, 1.9f, -6.0f, -.6f, 2.5f, -6.6f, u), q * new Vector3(0, 1.85f, -2.3f), 48, .012f, 4); } // đuôi, cản sau
            else if (t < 17.25f) { float u = U(15.9f, 17.25f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(.6f, .6f, .6f); v = Look(q * Lp(4.4f, 3.3f, 7.2f, 2.9f, 2.7f, 7.9f, u), q * new Vector3(0, 1.95f, 0), 52, .008f, -3); }              // toàn cảnh các cụm tách rời
            else if (t < 18.22f) { float u = U(17.25f, 18.22f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(.65f, .5f, .6f); v = Look(q * Lp(3.1f, .65f, 6.4f, 2.1f, .95f, 6.2f, u), q * new Vector3(.1f, 1.75f, .3f), 50, .010f, -4); }
            else if (t < 19.12f) { float u = U(18.22f, 19.12f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(-.45f, .7f, .55f); v = Look(q * Lp(0, 2.9f, 6.3f, 0, 2.3f, 5.5f, u), q * new Vector3(0, 1.5f, 0), 50, .010f, 3 - 6 * u); }
            else if (t < 20.55f) { float u = U(19.12f, 20.55f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(-.7f, .6f, -.45f); v = Look(q * Lp(-3.8f, 1.6f, -5.0f, -2.2f, 2.8f, -5.1f, u), q * new Vector3(0, 1.65f, -.25f), 52, .010f, 5); }
            else if (t < 22.5f) { float u = E(21.35f, 22.25f); var q = Quaternion.Euler(0, Yaw(t), 0); Sun(.8f, .45f, .35f); v = Look(q * Lp(3.2f, .80f, 2.9f, 3.4f, .85f, -.5f, u), q * Lp(.8f, 1.2f, 1.15f, .8f, 1.15f, -1.1f, u), 44, .016f, -4 + 6 * u); }
            else if (t < 24.0f) { float u = U(22.5f, 24.0f); Sun(-.75f, .45f, .5f); v = Look(Lp(-1.7f, .17f, 6.3f, -1.4f, .24f, 5.9f, u), Lp(0, 1.45f, 0, 0, .95f, 0, E(22.85f, 23.3f)), 54, .006f, 2); }
            else { float u = E(23.6f, 26.6f), a = Mathf.Lerp(-28, 62, u) * Mathf.Deg2Rad, r = Mathf.Lerp(5.2f, 5.6f, u); Sun(.75f, .45f, .5f); v = Look(new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(1.15f, .50f, u), Mathf.Sin(a) * r), Lp(0, .95f, -.2f, 0, .90f, .2f, u), 52, .012f, 0); }
            float shake = 0; foreach (var e in events) { float a = t - e.t; if (a < 0 || a > 1.2f) continue; shake += e.kind switch { "erupt" => .030f, "land" => .055f, "lock" => .020f, "wheel" => .016f, _ => 0 } * Mathf.Exp(-a * (e.kind == "land" ? 5.5f : 9)); } shake += .004f * S(2.3f, 3.1f, t) * (t < 3.2f ? 1 : 0);
            v.p += v.r * new Vector3(Mathf.Sin(t * 97) + Mathf.Sin(t * 61 + 1), Mathf.Sin(t * 89 + 2) + Mathf.Sin(t * 53), 0) * shake * .7f + new Vector3(Mathf.PerlinNoise(t * .9f, 3) - .5f, Mathf.PerlinNoise(8, t * .8f) - .5f, 0) * .035f; return v;
        }
    }
}
#endif
