using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace BrickBuild
{
    /// <summary>Hiệu ứng lúc viên vào khớp: vòng sáng + tia, viên loé lên, cả mô hình nhún theo lực ấn, máy rung nhẹ; và vệt sáng quét qua mô hình khi xong chặng.</summary>
    public class SnapFx : MonoBehaviour
    {
        static readonly int T = Shader.PropertyToID("_T"), Seed = Shader.PropertyToID("_Seed"), Sweep = Shader.PropertyToID("_BrickSweep");
        public Camera cam; Material burst, flash, gloss, star; Mesh quad; Vector3 dip; float dipTime = 9;

        void Awake()
        {
            burst = new Material(Resources.Load<Shader>("Shaders/Burst")); flash = new Material(Resources.Load<Shader>("Shaders/Flash"));
            gloss = new Material(Resources.Load<Shader>("Shaders/Gloss")); star = new Material(Resources.Load<Shader>("Shaders/Star"));
            quad = new Mesh { vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) }, uv = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            Shader.SetGlobalVector(Sweep, Vector4.zero);
        }

        /// <summary>axis: hướng ngược chiều ấn.</summary>
        public void Impact(Transform piece, Vector3 axis, float size)
        {
            dip = -axis * Mathf.Lerp(.022f, .05f, Mathf.Clamp01(size)); dipTime = 0; Haptics.Tick();
            StartCoroutine(Play(piece, quad, burst, .48f, Mathf.Clamp(size * .95f, .6f, 1.2f))); StartCoroutine(Play(piece, piece.GetComponent<MeshFilter>().sharedMesh, flash, .4f, 0));
        }

        // billboard > 0: tấm vuông quay về camera cỡ đó; = 0: phủ đúng lên viên.
        IEnumerator Play(Transform piece, Mesh mesh, Material src, float time, float billboard)
        {
            var m = new Material(src); m.SetFloat(Seed, Random.value * 10); var g = new GameObject("Fx"); g.transform.SetParent(piece, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            for (float x = 0; x < 1 && g; x += Time.deltaTime / time)
            {
                m.SetFloat(T, x); if (billboard > 0) { g.transform.rotation = cam.transform.rotation; g.transform.localScale = Vector3.one * billboard; }
                yield return null;
            }
            if (g) Destroy(g); Destroy(m);
        }

        /// <summary>Độ nhún của mô hình ở khung hình này.</summary>
        public Vector3 Offset() { dipTime += Time.deltaTime; return dipTime > .6f ? Vector3.zero : dip * (Mathf.Exp(-11 * dipTime) * Mathf.Sin(dipTime * 38) * 1.35f); }

        /// <summary>Cụm vừa xong bóng loáng lên: phần khác dịu xuống, dải sáng trôi chậm qua cụm, lấp lánh rải theo sau.</summary>
        public IEnumerator Polish(MeshRenderer cluster, Material normal, Material hot, System.Collections.Generic.List<Vector3> points, Vector3 center, float radius, float time)
        {
            var g = new Material(gloss); cluster.sharedMaterials = new[] { hot, g }; float next = 0; var dir = Vector3.right;
            for (float x = 0; x < 1 && cluster; x += Time.deltaTime / time)
            {
                float k = Mathf.SmoothStep(0, 1, x / .14f) * Mathf.SmoothStep(0, 1, (1 - x) / .2f), s = Mathf.Clamp01((x - .12f) / .66f); s = s * s * (3 - 2 * s);
                if (x < .12f) dir = (cam.transform.right + cam.transform.up * .3f).normalized; float at = Vector3.Dot(center, dir) + Mathf.Lerp(-radius - .7f, radius + 1.1f, s);
                g.SetFloat("_K", k); g.SetFloat("_At", at); g.SetVector("_Dir", dir); Shader.SetGlobalFloat("_BrickDim", k);
                if (x > next && s > .08f && s < .98f)
                {
                    next = x + .045f / time * 3; float best = 9; var p = center; for (int i = 0; i < 6; i++) { var q = points[Random.Range(0, points.Count)]; float d = Mathf.Abs(Vector3.Dot(q, dir) - at + .25f) + Random.value * .15f; if (d < best) { best = d; p = q; } }
                    if (best < .6f) StartCoroutine(Twinkle(p + Random.insideUnitSphere * .12f, Random.Range(.16f, .36f), Random.Range(.7f, 1.2f)));
                }
                yield return null;
            }
            Shader.SetGlobalFloat("_BrickDim", 0); if (cluster) cluster.sharedMaterials = new[] { normal }; Destroy(g);
        }

        IEnumerator Twinkle(Vector3 at, float size, float time)
        {
            var t = new GameObject("Twinkle").transform; t.position = Vector3.MoveTowards(at, cam.transform.position, .4f); StartCoroutine(Play(t, quad, star, time, size)); yield return new WaitForSeconds(time + .1f); if (t) Destroy(t.gameObject);
        }

        /// <summary>Dừng mọi hiệu ứng đang chạy (về menu giữa chừng).</summary>
        public void Stop() { StopAllCoroutines(); Shader.SetGlobalFloat("_BrickDim", 0); Shader.SetGlobalVector(Sweep, Vector4.zero); foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == "Twinkle") Destroy(t.gameObject); }

        public void Shine(Bounds b) { StartCoroutine(ShineRun(b)); }
        IEnumerator ShineRun(Bounds b)
        {
            float r = b.extents.magnitude + .6f; var d = (cam.transform.right + cam.transform.up * .35f).normalized; float c = Vector3.Dot(b.center, d);
            for (float x = 0; x < 1; x += Time.deltaTime / 2.6f) { Shader.SetGlobalVector(Sweep, new Vector4(d.x, d.y, d.z, 0)); Shader.SetGlobalFloat("_BrickSweepAt", c + Mathf.Lerp(-r, r, x)); yield return null; }
            Shader.SetGlobalVector(Sweep, Vector4.zero);
        }
    }
}
