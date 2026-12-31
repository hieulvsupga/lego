using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace BrickBuild.IoImport
{
    /// <summary>Đọc file .io (zip của BrickLink Studio): vị trí viên gạch, thứ tự bước, hình khối nhúng sẵn.</summary>
    public class IoModel
    {
        public struct Placement { public string part; public int color; public int step; public double[] m; } // m: x y z a..i (LDraw)

        public readonly List<Placement> placements = new();
        /// <summary>Số bước trong PDF của từng bước tuần tự.</summary>
        public int[] pageStep;
        public byte[] thumbnail;
        public readonly List<string> warnings = new();
        public readonly HashSet<string> missing = new();

        Dictionary<string, List<string>> geo;
        readonly Dictionary<string, List<double>> cache = new();

        class Ref { public string name, name2; public int color; public double[] m; }

        public static IoModel Load(string path)
        {
            var r = new IoModel();
            using var zip = ZipFile.OpenRead(path);
            string model, model2, ins;
            try
            {
                model = Text(zip, "model.ldr"); model2 = Text(zip, "model2.ldr"); ins = Text(zip, "model.ins");
            }
            catch (InvalidDataException)
            {
                throw new Exception("File .io bị mã hoá (Studio bản cũ). Mở bằng Studio mới rồi Save lại.");
            }
            if (model == null || model2 == null) throw new Exception("File .io thiếu model.ldr/model2.ldr. Mở bằng Studio mới rồi Save lại.");
            var th = zip.GetEntry("thumbnail.png");
            if (th != null) { using var s = th.Open(); using var ms = new MemoryStream(); s.CopyTo(ms); r.thumbnail = ms.ToArray(); }

            var a = Blocks(model, out var root);
            r.geo = Blocks(model2, out _);
            int serial = 0;
            r.Walk(a, root, Identity(), ref serial);
            r.ReadPageSteps(ins, serial);
            return r;
        }

        static string Text(ZipArchive z, string n)
        {
            var e = z.GetEntry(n); if (e == null) return null;
            using var s = new StreamReader(e.Open(), Encoding.UTF8, true); return s.ReadToEnd();
        }

        static Dictionary<string, List<string>> Blocks(string text, out string root)
        {
            var d = new Dictionary<string, List<string>>(); List<string> cur = null; root = null;
            foreach (var raw in text.Split('\n'))
            {
                var l = raw.Trim().TrimStart('\ufeff'); if (l.Length == 0) continue;
                if (l.StartsWith("0 FILE ")) { var n = Norm(l.Substring(7)); root ??= n; d[n] = cur = new List<string>(); }
                else cur?.Add(l);
            }
            return d;
        }

        static string Norm(string s) => s.Trim().ToLowerInvariant().Replace('\\', '/');
        static double D(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        static double[] Identity() => new double[] { 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1 };

        static bool ParseRef(string l, out string name, out int color, out double[] m)
        {
            name = null; color = 0; m = null;
            if (!l.StartsWith("1 ")) return false;
            var t = l.Split(new[] { ' ', '\t' }, 15, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 15) return false;
            if (!int.TryParse(t[1], out color)) color = 16;
            m = new double[12]; for (int i = 0; i < 12; i++) m[i] = D(t[2 + i]);
            name = Norm(t[14]); return true;
        }

        /// <summary>o = a * b (b là con của a).</summary>
        static double[] Mul(double[] a, double[] b)
        {
            var o = new double[12];
            for (int r = 0; r < 3; r++)
            {
                o[r] = a[r] + a[3 + r * 3] * b[0] + a[4 + r * 3] * b[1] + a[5 + r * 3] * b[2];
                for (int c = 0; c < 3; c++)
                    o[3 + r * 3 + c] = a[3 + r * 3] * b[3 + c] + a[4 + r * 3] * b[6 + c] + a[5 + r * 3] * b[9 + c];
            }
            return o;
        }

        // Thứ tự bước của Studio: cụm con lắp trước, rồi tới bước cha chứa cụm đó.
        void Walk(Dictionary<string, List<string>> a, string model, double[] parent, ref int serial)
        {
            // model.ldr dùng tên LDraw, model2.ldr dùng tên BrickLink cho cùng một viên -> ghép theo thứ tự dòng.
            var names2 = new List<string>();
            if (geo.TryGetValue(model, out var other))
                foreach (var l in other) if (ParseRef(l, out var n, out _, out _)) names2.Add(n);
            int refCount = a[model].Count(l => l.StartsWith("1 "));
            bool paired = names2.Count == refCount;
            if (!paired) warnings.Add($"'{model}': model.ldr và model2.ldr lệch số viên, ghép theo tên.");

            var pend = new List<Ref>(); int idx = 0;
            foreach (var l in a[model])
            {
                if (l == "0 STEP") { Flush(a, parent, pend, ref serial); continue; }
                if (!ParseRef(l, out var n, out var c, out var m)) continue;
                pend.Add(new Ref { name = n, name2 = paired ? names2[idx] : n, color = c, m = m }); idx++;
            }
            if (pend.Count > 0) Flush(a, parent, pend, ref serial);
        }

        void Flush(Dictionary<string, List<string>> a, double[] parent, List<Ref> pend, ref int serial)
        {
            var list = pend.ToArray(); pend.Clear();
            foreach (var p in list) if (a.ContainsKey(p.name)) Walk(a, p.name, Mul(parent, p.m), ref serial);
            foreach (var p in list)
                if (!a.ContainsKey(p.name))
                    placements.Add(new Placement { part = geo.ContainsKey(p.name2) ? p.name2 : p.name, color = p.color, step = serial, m = Mul(parent, p.m) });
            serial++;
        }

        // Trong model.ins, <Step> nằm trên <Page> là bước có số trong PDF; bước khác là khung chú thích của bước số kế sau.
        void ReadPageSteps(string ins, int count)
        {
            pageStep = new int[count];
            var paged = new SortedSet<int>();
            if (ins != null)
                try
                {
                    foreach (var e in XDocument.Parse(ins).Descendants("Step"))
                        if (e.Ancestors("Page").Any() && int.TryParse((string)e.Attribute("SerializedIndex"), out var i)) paged.Add(i);
                }
                catch (Exception e) { warnings.Add("Không đọc được model.ins: " + e.Message); }
            if (paged.Count == 0 || paged.Max >= count)
            {
                warnings.Add("Không có trang hướng dẫn khớp với model, dùng bước gốc của model.");
                for (int i = 0; i < count; i++) pageStep[i] = i + 1;
                return;
            }
            var arr = paged.ToArray();
            for (int i = 0, k = 0; i < count; i++) { while (k < arr.Length - 1 && arr[k] < i) k++; pageStep[i] = k + 1; }
        }

        /// <summary>Tam giác của một viên trong hệ LDraw, 9 số mỗi tam giác, chiều quay CCW.</summary>
        public List<double> Triangles(string f)
        {
            if (cache.TryGetValue(f, out var hit)) return hit;
            var o = new List<double>(); cache[f] = o;
            if (!geo.TryGetValue(f, out var body))
            {
                // Không có bản chi tiết cao/thấp thì dùng bản thường.
                if (f.StartsWith("48/") && geo.ContainsKey(f.Substring(3))) return cache[f] = Triangles(f.Substring(3));
                if (f.StartsWith("8/") && geo.ContainsKey(f.Substring(2))) return cache[f] = Triangles(f.Substring(2));
                if (!f.Contains("edge")) missing.Add(f);
                return o;
            }
            bool ccw = true, inv = false;
            foreach (var l in body)
            {
                if (l[0] == '0')
                {
                    if (l.Contains("BFC"))
                    {
                        if (l.Contains("CCW")) ccw = true; else if (l.Contains(" CW")) ccw = false;
                        if (l.Contains("INVERTNEXT")) inv = true;
                    }
                    continue;
                }
                if (ParseRef(l, out var n, out _, out var m))
                {
                    var s = Triangles(n);
                    double det = m[3] * (m[7] * m[11] - m[8] * m[10]) - m[4] * (m[6] * m[11] - m[8] * m[9]) + m[5] * (m[6] * m[10] - m[7] * m[9]);
                    bool flip = (det < 0) != inv;
                    for (int t = 0; t + 8 < s.Count; t += 9)
                        for (int k = 0; k < 3; k++)
                        {
                            int q = t + 3 * (flip ? 2 - k : k); double x = s[q], y = s[q + 1], z = s[q + 2];
                            for (int r = 0; r < 3; r++) o.Add(m[r] + m[3 + r * 3] * x + m[4 + r * 3] * y + m[5 + r * 3] * z);
                        }
                }
                else if (l[0] == '3' || l[0] == '4')
                {
                    var t = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); int nv = l[0] - '0';
                    if (t.Length < 2 + nv * 3) { inv = false; continue; }
                    void V(int i) { for (int k = 0; k < 3; k++) o.Add(D(t[2 + i * 3 + k])); }
                    void Tri(int i, int j, int k) { if (ccw) { V(i); V(j); V(k); } else { V(k); V(j); V(i); } }
                    Tri(0, 1, 2); if (nv == 4) Tri(0, 2, 3);
                }
                inv = false;
            }
            return o;
        }
    }
}
