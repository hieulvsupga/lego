using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BrickBuild.IoImport
{
    /// <summary>Tạo mesh có pháp tuyến mượt ở mặt cong, gắt ở cạnh; và tính mặt bị che bằng z-buffer CPU.</summary>
    public static class MeshTools
    {
        const float CreaseCos = 0.8f; // ~37 độ

        /// <summary>tris: 3 đỉnh mỗi tam giác, hệ Unity. Trả pháp tuyến cho từng góc tam giác.</summary>
        public static Vector3[] CornerNormals(Vector3[] v)
        {
            int nt = v.Length / 3; var face = new Vector3[nt]; var map = new Dictionary<Vector3Int, List<int>>();
            var id = new Vector3Int[v.Length];
            for (int t = 0; t < nt; t++)
            {
                face[t] = Vector3.Cross(v[t * 3 + 1] - v[t * 3], v[t * 3 + 2] - v[t * 3]); // độ dài = 2*diện tích
                for (int k = 0; k < 3; k++)
                {
                    var p = v[t * 3 + k] * 2000f; var q = id[t * 3 + k] = Vector3Int.RoundToInt(p);
                    if (!map.TryGetValue(q, out var l)) map[q] = l = new List<int>(); l.Add(t);
                }
            }
            var o = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var f = face[i / 3].normalized; var n = Vector3.zero;
                foreach (var t in map[id[i]]) if (Vector3.Dot(face[t].normalized, f) > CreaseCos) n += face[t];
                o[i] = n.sqrMagnitude > 0 ? n.normalized : f;
            }
            return o;
        }

        /// <summary>Khoảng cách (LDU) từ mỗi góc tam giác tới 3 cạnh của nó; cạnh không gắt = 100. Shader dùng để vẽ mép vát.</summary>
        public static Vector3[] EdgeDistances(Vector3[] v)
        {
            int nt = v.Length / 3; var o = new Vector3[v.Length]; var face = new Vector3[nt]; var map = new Dictionary<(Vector3Int, Vector3Int), List<int>>();
            (Vector3Int, Vector3Int) Key(Vector3 a, Vector3 b)
            {
                var p = Vector3Int.RoundToInt(a * 2000f); var q = Vector3Int.RoundToInt(b * 2000f);
                return p.x != q.x ? p.x < q.x ? (p, q) : (q, p) : p.y != q.y ? p.y < q.y ? (p, q) : (q, p) : p.z < q.z ? (p, q) : (q, p);
            }
            for (int t = 0; t < nt; t++)
            {
                face[t] = Vector3.Cross(v[t * 3 + 1] - v[t * 3], v[t * 3 + 2] - v[t * 3]).normalized;
                for (int k = 0; k < 3; k++) { var key = Key(v[t * 3 + k], v[t * 3 + (k + 1) % 3]); if (!map.TryGetValue(key, out var l)) map[key] = l = new List<int>(); l.Add(t); }
            }
            for (int t = 0; t < nt; t++)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 a = v[t * 3 + k], b = v[t * 3 + (k + 1) % 3], c = v[t * 3 + (k + 2) % 3], n = face[t]; var l = map[Key(a, b)]; bool sharp = true;
                    foreach (var u in l) if (u != t && Mathf.Abs(Vector3.Dot(face[u], n)) > CreaseCos) { sharp = false; break; }
                    if (sharp && l.Count == 1)
                    {
                        // cạnh lẻ: có thể chỉ là chỗ lưới không khớp đỉnh (mặt vẫn liền) -> thử điểm sát ngoài cạnh
                        var q = (a + b) * .5f + Vector3.Cross(b - a, n).normalized * .0015f;
                        for (int u = 0; u < nt && sharp; u++) if (u != t && Mathf.Abs(Vector3.Dot(face[u], n)) > CreaseCos && Inside(q, v[u * 3], v[u * 3 + 1], v[u * 3 + 2], face[u])) sharp = false;
                    }
                    float h = sharp ? Vector3.Cross(b - a, c - a).magnitude / Mathf.Max((b - a).magnitude, 1e-6f) * 100f : 100f;
                    for (int j = 0; j < 3; j++) o[t * 3 + j][k] = !sharp ? 100f : j == (k + 2) % 3 ? h : 0;
                }
            return o;
        }

        static bool Inside(Vector3 p, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            if (Mathf.Abs(Vector3.Dot(p - a, n)) > .002f) return false;
            return Vector3.Dot(Vector3.Cross(b - a, p - a), n) >= 0 && Vector3.Dot(Vector3.Cross(c - b, p - b), n) >= 0 && Vector3.Dot(Vector3.Cross(a - c, p - c), n) >= 0;
        }

        /// <summary>Gộp đỉnh trùng thành mesh. colors null = trắng, alpha 255 (nhận màu từ material).</summary>
        public static Mesh Build(string name, IList<Vector3> v, IList<Vector3> n, IList<Color32> c, IList<Vector3> e)
        {
            var key = new Dictionary<(Vector3Int, Vector3Int, int, Vector3Int), int>();
            var P = new List<Vector3>(); var N = new List<Vector3>(); var C = new List<Color32>(); var E = new List<Vector3>(); var I = new int[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                Color32 col = c != null ? c[i] : new Color32(255, 255, 255, 255);
                var k = (Vector3Int.RoundToInt(v[i] * 2000f), Vector3Int.RoundToInt(n[i] * 50f), col.r | col.g << 8 | col.b << 16 | col.a << 24, Vector3Int.RoundToInt(e[i] * 50f));
                if (!key.TryGetValue(k, out var id)) { key[k] = id = P.Count; P.Add(v[i]); N.Add(n[i]); C.Add(col); E.Add(e[i]); }
                I[i] = id;
            }
            var m = new Mesh { name = name, indexFormat = P.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(P); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, E); m.SetTriangles(I, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>Khung nhìn trực giao để thử che khuất.</summary>
        public class View
        {
            readonly int size; readonly float scale; readonly Vector3 r, u, f, c; public readonly float[] z;
            public View(Quaternion rot, Vector3 center, float radius, int size)
            {
                this.size = size; scale = size * 0.49f / radius; c = center;
                r = rot * Vector3.right; u = rot * Vector3.up; f = rot * Vector3.forward;
                z = new float[size * size]; for (int i = 0; i < z.Length; i++) z[i] = 1e9f;
            }

            Vector3 P(Vector3 p) { p -= c; return new Vector3(Vector3.Dot(p, r) * scale + size * .5f, Vector3.Dot(p, u) * scale + size * .5f, Vector3.Dot(p, f)); }

            public bool Visible(Vector3 p, float bias)
            {
                var q = P(p); int x = (int)q.x, y = (int)q.y;
                return x >= 0 && y >= 0 && x < size && y < size && q.z <= z[y * size + x] + bias;
            }

            /// <summary>write: ghi z-buffer. Ngược lại đếm số điểm ảnh phủ / nhìn thấy được.</summary>
            public void Raster(Vector3 a, Vector3 b, Vector3 d, bool write, float bias, ref int covered, ref int seen)
            {
                a = P(a); b = P(b); d = P(d);
                float det = (b.y - d.y) * (a.x - d.x) + (d.x - b.x) * (a.y - d.y);
                if (det > -1e-6f && det < 1e-6f) return; det = 1f / det;
                int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x, d.x)) - .5f)), x1 = Mathf.Min(size - 1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, d.x)) - .5f));
                int y0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.y, Mathf.Min(b.y, d.y)) - .5f)), y1 = Mathf.Min(size - 1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, d.y)) - .5f));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + .5f, py = y + .5f;
                        float w0 = ((b.y - d.y) * (px - d.x) + (d.x - b.x) * (py - d.y)) * det, w1 = ((d.y - a.y) * (px - d.x) + (a.x - d.x) * (py - d.y)) * det, w2 = 1 - w0 - w1;
                        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        float zz = w0 * a.z + w1 * b.z + w2 * d.z; int i = y * size + x;
                        if (write) { if (zz < z[i]) z[i] = zz; }
                        else { covered++; if (zz <= z[i] + bias) seen++; }
                    }
            }
        }
    }
}
