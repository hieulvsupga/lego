using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace BrickBuild.IoImport
{
    /// <summary>Thả file .io vào Assets/Resources/Levels là ra level. Tên và mốc chia chặng chỉnh trong Inspector của file .io.</summary>
    [ScriptedImporter(9, "io")]
    public class IoLevelImporter : ScriptedImporter
    {
        [Serializable] public struct StageDef { public string name; [Tooltip("Bước cuối của chặng, theo số in trong PDF")] public int lastStep; }

        [Tooltip("Để trống = dùng tên file")] public string title;
        [Tooltip("Để trống = tự chia khoảng 50 viên mỗi chặng")] public StageDef[] stages;

        [Tooltip("Mẫu xe: hướng đầu xe, ví dụ (0,0,-1). Lắp xong sẽ có cảnh xe nổ máy chạy đi; chặng cuối phải là bánh xe. Để 0 = không có cảnh này")] public Vector3 driveFront;

        public const float Scale = 0.01f; // 1 LDU -> 0.01 đơn vị Unity

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var io = IoModel.Load(ctx.assetPath);
            var lv = ScriptableObject.CreateInstance<LevelData>();
            lv.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            lv.title = string.IsNullOrEmpty(title) ? lv.name : title; lv.front = driveFront.normalized;

            // ---- loại gạch, màu, viên
            var partId = new Dictionary<string, int>(); var names = new List<string>(); var meshes = new List<Mesh>();
            var tri = new List<Vector3[]>(); var nor = new List<Vector3[]>(); var edge = new List<Vector3[]>(); var center = new List<Vector3>();
            var colId = new Dictionary<int, int>(); var cols = new List<LevelData.BrickColor>();
            var pcs = new List<LevelData.Piece>(); var number = new List<int>();

            foreach (var pl in io.placements.OrderBy(p => io.pageStep[p.step])) // OrderBy giữ nguyên thứ tự trong cùng bước
            {
                var m = pl.m; bool rigid = IsRotation(m);
                var key = rigid ? pl.part : pl.part + "|" + string.Join(",", m.Skip(3).Select(x => x.ToString("F3")));
                if (!partId.TryGetValue(key, out var pi))
                {
                    var d = io.Triangles(pl.part); var v = new List<Vector3>();
                    for (int t = 0; t + 8 < d.Count; t += 9)
                    {
                        var q = new Vector3[3];
                        for (int k = 0; k < 3; k++)
                        {
                            double x = d[t + k * 3], y = d[t + k * 3 + 1], z = d[t + k * 3 + 2];
                            if (!rigid) (x, y, z) = (m[3] * x + m[4] * y + m[5] * z, m[6] * x + m[7] * y + m[8] * z, m[9] * x + m[10] * y + m[11] * z);
                            q[2 - k] = new Vector3((float)x, (float)-y, (float)z) * Scale; // lật Y: hệ tay phải -> tay trái, nên đảo chiều quay
                        }
                        if (Vector3.Cross(q[1] - q[0], q[2] - q[0]).sqrMagnitude > 1e-14f) v.AddRange(q);
                    }
                    if (v.Count == 0) { ctx.LogImportWarning($"Viên {pl.part} không có hình khối trong file .io, bỏ qua."); partId[key] = -1; continue; }
                    var b = new Bounds(v[0], Vector3.zero); foreach (var p in v) b.Encapsulate(p);
                    var arr = v.Select(p => p - b.center).ToArray(); var n = MeshTools.CornerNormals(arr);
                    partId[key] = pi = names.Count; names.Add(Path.GetFileNameWithoutExtension(pl.part));
                    var ed = MeshTools.EdgeDistances(arr); edge.Add(ed); tri.Add(arr); nor.Add(n); center.Add(b.center); meshes.Add(MeshTools.Build("part_" + names[pi], arr, n, null, ed));
                }
                if (pi < 0) continue;
                if (!colId.TryGetValue(pl.color, out var ci)) { colId[pl.color] = ci = cols.Count; cols.Add(LDrawColors.Get(pl.color, io.warnings)); }
                var rot = rigid ? Rotation(m) : Quaternion.identity;
                pcs.Add(new LevelData.Piece { part = pi, color = ci, rot = rot, pos = new Vector3((float)m[0], (float)-m[1], (float)m[2]) * Scale + rot * center[pi] });
                number.Add(io.pageStep[pl.step]);
            }

            // ---- đưa model về giữa, đáy nằm trên y = 0
            var world = new Vector3[pcs.Count][]; Bounds all = default;
            for (int i = 0; i < pcs.Count; i++)
            {
                var p = pcs[i]; world[i] = tri[p.part].Select(x => p.pos + p.rot * x).ToArray();
                if (i == 0) all = new Bounds(world[0][0], Vector3.zero);
                foreach (var x in world[i]) all.Encapsulate(x);
            }
            var shift = new Vector3(-all.center.x, -all.min.y, -all.center.z);
            for (int i = 0; i < pcs.Count; i++) { var p = pcs[i]; p.pos += shift; pcs[i] = p; for (int k = 0; k < world[i].Length; k++) world[i][k] += shift; }
            all.center += shift; lv.bounds = all;

            // ---- bước (bỏ bước chỉ ghép cụm, không có viên mới) và chặng
            var steps = new List<LevelData.Step>();
            for (int i = 0; i < pcs.Count;)
            {
                int j = i; while (j < pcs.Count && number[j] == number[i]) j++;
                var b = new Bounds(world[i][0], Vector3.zero);
                for (int k = i; k < j; k++) { var p = pcs[k]; p.step = steps.Count; pcs[k] = p; foreach (var x in world[k]) b.Encapsulate(x); }
                steps.Add(new LevelData.Step { number = number[i], firstPiece = i, count = j - i, center = b.center, radius = b.extents.magnitude });
                i = j;
            }
            var st = MakeStages(steps);

            // ---- che khuất
            var opaque = pcs.Select(p => !cols[p.color].transparent).ToArray();
            BakeStages(ctx, st, steps, pcs, world, nor, edge, cols, opaque, all);
            ChooseViews(steps, pcs, world, opaque, all);

            lv.partIds = names.ToArray(); lv.partMeshes = meshes.ToArray(); lv.colors = cols.ToArray(); lv.pieces = pcs.ToArray();
            lv.steps = steps.ToArray(); lv.stages = st;
            if (io.thumbnail != null)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "thumbnail" };
                if (tex.LoadImage(io.thumbnail)) { lv.thumbnail = tex; ctx.AddObjectToAsset("thumbnail", tex); }
            }
            foreach (var m in meshes) m.UploadMeshData(false);
            for (int i = 0; i < meshes.Count; i++) ctx.AddObjectToAsset("part" + i, meshes[i]);
            for (int i = 0; i < st.Length; i++) ctx.AddObjectToAsset("stage" + i, st[i].baked);
            ctx.AddObjectToAsset("level", lv); ctx.SetMainObject(lv);

            foreach (var w in io.warnings) ctx.LogImportWarning(w);
            if (io.missing.Count > 0) ctx.LogImportWarning("Thiếu hình phụ (viên có thể hụt chi tiết nhỏ): " + string.Join(", ", io.missing));
            Debug.Log($"[IoImport] {lv.title}: {pcs.Count}/{io.placements.Count} viên, {names.Count} loại, {steps.Count} bước có viên (PDF {number.Last()}), {st.Length} chặng, " +
                      $"tam giác {world.Sum(w => w.Length) / 3} -> {st.Sum(s => s.indexCount[^1]) / 3} khi xong");
        }

        static bool IsRotation(double[] m)
        {
            for (int a = 0; a < 3; a++)
                for (int b = a; b < 3; b++)
                {
                    double d = 0; for (int k = 0; k < 3; k++) d += m[3 + k * 3 + a] * m[3 + k * 3 + b];
                    if (Math.Abs(d - (a == b ? 1 : 0)) > 0.005) return false;
                }
            return m[3] * (m[7] * m[11] - m[8] * m[10]) - m[4] * (m[6] * m[11] - m[8] * m[9]) + m[5] * (m[6] * m[10] - m[7] * m[9]) > 0;
        }

        // R' = S R S với S = diag(1,-1,1)
        static Quaternion Rotation(double[] m) => Quaternion.LookRotation(
            new Vector3((float)m[5], (float)-m[8], (float)m[11]), new Vector3((float)-m[4], (float)m[7], (float)-m[10]));

        LevelData.Stage[] MakeStages(List<LevelData.Step> steps)
        {
            var defs = stages != null && stages.Length > 0 ? stages.ToList() : new List<StageDef>();
            if (defs.Count == 0)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(steps.Sum(s => s.count) / 50f)), total = steps.Sum(s => s.count), acc = 0;
                foreach (var s in steps) { acc += s.count; if (acc >= total * (defs.Count + 1f) / n - .001f) defs.Add(new StageDef { name = "Chặng " + (defs.Count + 1), lastStep = s.number }); }
            }
            var o = new List<LevelData.Stage>(); int i = 0;
            for (int d = 0; d < defs.Count && i < steps.Count; d++)
            {
                int j = i; while (j < steps.Count && (steps[j].number <= defs[d].lastStep || d == defs.Count - 1)) j++;
                if (j == i) continue;
                for (int k = i; k < j; k++) { var s = steps[k]; s.stage = o.Count; steps[k] = s; }
                o.Add(new LevelData.Stage { name = defs[d].name, firstStep = i, stepCount = j - i }); i = j;
            }
            return o.ToArray();
        }

        static List<Quaternion> Sphere(int n)
        {
            var o = new List<Quaternion>(); float g = Mathf.PI * (3 - Mathf.Sqrt(5));
            for (int i = 0; i < n; i++)
            {
                float y = 1 - 2 * (i + .5f) / n, r = Mathf.Sqrt(1 - y * y);
                o.Add(Quaternion.LookRotation(new Vector3(Mathf.Cos(g * i) * r, y, Mathf.Sin(g * i) * r)));
            }
            return o;
        }

        // Tam giác nào không thấy được từ 96 hướng thì bỏ. Tam giác xếp theo chặng cuối cùng còn nhìn thấy, để lúc chơi chỉ vẽ phần đầu của mesh.
        static void BakeStages(AssetImportContext ctx, LevelData.Stage[] st, List<LevelData.Step> steps, List<LevelData.Piece> pcs, Vector3[][] world,
            List<Vector3[]> nor, List<Vector3[]> edge, List<LevelData.BrickColor> cols, bool[] opaque, Bounds all)
        {
            int nS = st.Length; var dirs = Sphere(96); float bias = 1.2f * Scale;
            var last = new sbyte[pcs.Count][]; for (int i = 0; i < last.Length; i++) { last[i] = new sbyte[world[i].Length / 3]; Array.Fill(last[i], (sbyte)-1); }
            var stageOf = pcs.Select(p => steps[p.step].stage).ToArray(); var gate = new object();
            Parallel.ForEach(dirs, dir =>
            {
                var view = new MeshTools.View(dir, all.center, all.extents.magnitude, 768); int a = 0, b = 0;
                var mine = new sbyte[pcs.Count][];
                for (int i = 0; i < mine.Length; i++) { mine[i] = new sbyte[last[i].Length]; Array.Fill(mine[i], (sbyte)-1); }
                for (int s = 0; s < nS; s++)
                {
                    for (int i = 0; i < pcs.Count; i++)
                        if (opaque[i] && stageOf[i] == s) { var w = world[i]; for (int t = 0; t < w.Length; t += 3) view.Raster(w[t], w[t + 1], w[t + 2], true, 0, ref a, ref b); }
                    for (int i = 0; i < pcs.Count; i++)
                    {
                        if (!opaque[i] || stageOf[i] > s) continue; var w = world[i];
                        for (int t = 0; t < w.Length; t += 3)
                        {
                            if (stageOf[i] < s && mine[i][t / 3] < s - 1) continue; // đã khuất thì về sau vẫn khuất
                            Vector3 p = w[t], q = w[t + 1], r = w[t + 2], c = (p + q + r) / 3;
                            if (view.Visible(c, bias) || view.Visible(Vector3.Lerp(p, c, .1f), bias) || view.Visible(Vector3.Lerp(q, c, .1f), bias) || view.Visible(Vector3.Lerp(r, c, .1f), bias)
                                || view.Visible((p + q) * .5f, bias) || view.Visible((q + r) * .5f, bias) || view.Visible((r + p) * .5f, bias)) mine[i][t / 3] = (sbyte)s;
                        }
                    }
                }
                lock (gate) for (int i = 0; i < last.Length; i++) for (int t = 0; t < last[i].Length; t++) if (mine[i][t] > last[i][t]) last[i][t] = mine[i][t];
            });

            for (int s = 0; s < nS; s++)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var ed = new List<Vector3>(); var count = new int[nS];
                for (int k = nS - 1; k >= s; k--)
                {
                    for (int i = 0; i < pcs.Count; i++)
                    {
                        if (!opaque[i] || stageOf[i] != s) continue;
                        var col = cols[pcs[i].color].color; col.a = 0; var src = nor[pcs[i].part]; var se = edge[pcs[i].part];
                        for (int t = 0; t < last[i].Length; t++)
                            if (last[i][t] == k) for (int e = 0; e < 3; e++) { v.Add(world[i][t * 3 + e]); n.Add(pcs[i].rot * src[t * 3 + e]); c.Add(col); ed.Add(se[t * 3 + e]); }
                    }
                    count[k] = v.Count;
                }
                st[s].baked = MeshTools.Build("stage_" + s, v, n, c, ed); st[s].indexCount = count;
            }
        }

        // Với mỗi bước: thử 48 góc camera, chọn góc thấy rõ mọi viên của bước mà ít phải xoay so với bước trước.
        static void ChooseViews(List<LevelData.Step> steps, List<LevelData.Piece> pcs, Vector3[][] world, bool[] opaque, Bounds all)
        {
            var yaw = new List<float>(); var pitch = new List<float>();
            foreach (var p in new[] { 32f, 55f, -28f }) for (int i = 0; i < 16; i++) { yaw.Add(i * 22.5f + 11.25f); pitch.Add(p); }
            var score = new float[yaw.Count, steps.Count];
            Parallel.For(0, yaw.Count, k =>
            {
                var view = new MeshTools.View(Euler(pitch[k], yaw[k]), all.center, all.extents.magnitude, 512); int a = 0, b = 0;
                for (int s = 0; s < steps.Count; s++)
                {
                    var st = steps[s]; float sum = 0, min = 1;
                    for (int i = st.firstPiece; i < st.firstPiece + st.count; i++)
                    {
                        int cov = 0, seen = 0; var w = world[i];
                        for (int t = 0; t < w.Length; t += 3) view.Raster(w[t], w[t + 1], w[t + 2], false, .02f, ref cov, ref seen);
                        float f = cov > 0 ? (float)seen / cov : 0; sum += f; min = Mathf.Min(min, f);
                    }
                    score[k, s] = sum / st.count + min * .6f;
                    for (int i = st.firstPiece; i < st.firstPiece + st.count; i++)
                        if (opaque[i]) { var w = world[i]; for (int t = 0; t < w.Length; t += 3) view.Raster(w[t], w[t + 1], w[t + 2], true, 0, ref a, ref b); }
                }
            });
            var prev = Euler(32, 33.75f) * Vector3.forward;
            for (int s = 0; s < steps.Count; s++)
            {
                int best = 0; float bv = -99;
                for (int k = 0; k < yaw.Count; k++)
                {
                    float v = score[k, s] + .35f * Vector3.Dot(prev, Euler(pitch[k], yaw[k]) * Vector3.forward) + (pitch[k] < 0 ? -.35f : 0);
                    if (v > bv) { bv = v; best = k; }
                }
                var st = steps[s]; st.yaw = yaw[best]; st.pitch = pitch[best]; steps[s] = st; prev = Euler(st.pitch, st.yaw) * Vector3.forward;
            }
        }

        static Quaternion Euler(float p, float y) => Quaternion.AngleAxis(y, Vector3.up) * Quaternion.AngleAxis(p, Vector3.right);
    }
}
