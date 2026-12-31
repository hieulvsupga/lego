using System.Collections.Generic;
using UnityEngine;

namespace BrickBuild
{
    /// <summary>Tạo và giữ các material dùng chung.</summary>
    public class BrickMaterials
    {
        public readonly Material baked, bakedHot, ghost, ghostHot, floor, sky;
        readonly Dictionary<(Color32, bool), Material> byColor = new();
        readonly Shader brick;

        public BrickMaterials()
        {
            brick = Resources.Load<Shader>("Shaders/Brick");
            baked = new Material(brick); bakedHot = new Material(brick); bakedHot.SetFloat("_Hot", 1);
            var g = Resources.Load<Shader>("Shaders/Ghost");
            ghost = new Material(g); ghost.SetColor("_BaseColor", new Color(.05f, .72f, 1f, .42f));
            ghostHot = new Material(g); ghostHot.SetColor("_BaseColor", new Color(1f, .72f, .1f, .62f));
            floor = new Material(Resources.Load<Shader>("Shaders/Floor"));
            sky = new Material(Resources.Load<Shader>("Shaders/Sky"));
        }

        /// <summary>Material theo màu viên. onTray: viên nằm trên khay, viên trong suốt phải vẽ sau nền khay (UI ở hàng 3000).</summary>
        public Material Get(LevelData.BrickColor c, bool onTray = false)
        {
            var key = (c.color, onTray && c.transparent); if (byColor.TryGetValue(key, out var m)) return m;
            m = new Material(brick); m.SetColor("_BaseColor", (Color)c.color);
            if (c.transparent)
            {
                m.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZW", 0); m.renderQueue = onTray ? 3100 : 2900;
            }
            return byColor[key] = m;
        }
    }
}
