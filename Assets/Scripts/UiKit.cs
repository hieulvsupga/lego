using System;
using UnityEngine;
using UnityEngine.UI;

namespace BrickBuild
{
    /// <summary>Hàm dựng uGUI bằng code: ô bo góc, chữ, nút.</summary>
    public static class UiKit
    {
        static Sprite round; static Font font;
        public static Font Font => font ? font : font = Resources.Load<Font>("Fonts/Main");

        public static Sprite Round
        {
            get
            {
                if (round) return round;
                const int s = 96; const float r = 46; var t = new Texture2D(s, s, TextureFormat.RGBA32, false); var px = new Color32[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Abs(x + .5f - s / 2f) - (s / 2f - r)), dy = Mathf.Max(0, Mathf.Abs(y + .5f - s / 2f) - (s / 2f - r));
                        px[y * s + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy))));
                    }
                t.SetPixels32(px); t.Apply();
                return round = Sprite.Create(t, new Rect(0, 0, s, s), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 46);
            }
        }

        public static RectTransform Rect(string n, Transform p, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(p, false);
            r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = oMin; r.offsetMax = oMax; return r;
        }

        /// <summary>Ô cỡ cố định, neo tại một điểm.</summary>
        public static RectTransform Box(string n, Transform p, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = Rect(n, p, anchor, anchor, Vector2.zero, Vector2.zero); r.pivot = anchor; r.sizeDelta = size; r.anchoredPosition = pos; return r;
        }

        public static Image Panel(RectTransform r, Color c, float radius = 46)
        {
            var i = r.gameObject.AddComponent<Image>(); i.sprite = Round; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 46f / radius; i.color = c; return i;
        }

        public static Text Label(string n, Transform p, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            var r = Rect(n, p, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var t = r.gameObject.AddComponent<LabelText>(); t.font = Font; t.fontSize = size; t.color = c; t.alignment = a; t.text = s; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
        }

        public static Button Button(RectTransform r, string s, int size, Color bg, Color fg, Action on)
        {
            var i = Panel(r, bg, Mathf.Min(46, r.sizeDelta.y * .5f)); var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = i;
            b.onClick.AddListener(() => on()); Label("Text", r, s, size, fg); return b;
        }
    }
}
