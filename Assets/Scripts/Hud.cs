using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BrickBuild
{
    /// <summary>Toàn bộ giao diện: menu chọn mẫu, thanh trên, khay, bảng xong chặng. backCanvas nằm sau các viên 3D trong khay.</summary>
    public class Hud : MonoBehaviour
    {
        public const float TrayHeight = 470;
        static readonly Color Ink = new(.12f, .17f, .27f), Blue = new(.11f, .47f, .95f), Yellow = new(1f, .78f, .16f), Soft = new(.90f, .94f, .98f);

        public Canvas front, back;
        RectTransform safeFront, safeBack, play, menu, dialog, trayPanel;
        Text stageText, stepText; RectTransform barFill, badgeRoot; Button hint;
        readonly List<Text> badges = new();
        public Action onMenu, onHint, onRecenter;
        public Button HintButton => hint;
        public Button DialogButton { get; private set; }

        public void Init(Camera cam)
        {
            back = MakeCanvas("BackCanvas"); back.renderMode = RenderMode.ScreenSpaceCamera; back.worldCamera = cam; back.planeDistance = 1.6f;
            front = MakeCanvas("FrontCanvas"); front.renderMode = RenderMode.ScreenSpaceOverlay; front.gameObject.AddComponent<GraphicRaycaster>();
            safeBack = UiKit.Rect("Safe", back.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safeFront = UiKit.Rect("Safe", front.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // khay kéo xuống tận mép dưới màn hình, kể cả vùng ngoài safe area
            trayPanel = UiKit.Rect("Tray", safeBack, Vector2.zero, new Vector2(1, 0), new Vector2(24, -400), new Vector2(-24, TrayHeight)); UiKit.Panel(trayPanel, Soft, 60);

            play = UiKit.Rect("Play", safeFront, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var home = UiKit.Box("Home", play, new Vector2(0, 1), new Vector2(32, -32), new Vector2(150, 104)); UiKit.Button(home, "Menu", 42, Color.white, Ink, () => onMenu());
            var info = UiKit.Rect("Info", play, new Vector2(0, 1), Vector2.one, new Vector2(206, -136), new Vector2(-32, -32)); UiKit.Panel(info, Color.white, 46);
            stageText = UiKit.Label("Stage", info, "", 40, Ink, TextAnchor.MiddleLeft); stageText.rectTransform.offsetMin = new Vector2(36, 22); stageText.rectTransform.offsetMax = new Vector2(-250, 0);
            stageText.resizeTextForBestFit = true; stageText.resizeTextMaxSize = 40; stageText.resizeTextMinSize = 24; stageText.verticalOverflow = VerticalWrapMode.Truncate;
            stepText = UiKit.Label("Step", info, "", 36, Blue, TextAnchor.MiddleRight); stepText.rectTransform.offsetMin = new Vector2(0, 22); stepText.rectTransform.offsetMax = new Vector2(-36, 0);
            var bar = UiKit.Rect("Bar", info, Vector2.zero, new Vector2(1, 0), new Vector2(36, 14), new Vector2(-36, 28)); UiKit.Panel(bar, Soft, 7);
            barFill = UiKit.Rect("Fill", bar, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero); UiKit.Panel(barFill, Yellow, 7);
            hint = UiKit.Button(UiKit.Box("Hint", play, new Vector2(1, 0), new Vector2(-32, TrayHeight + 28), new Vector2(230, 104)), "Gợi ý", 42, Yellow, Ink, () => onHint());
            UiKit.Button(UiKit.Box("Recenter", play, Vector2.zero, new Vector2(32, TrayHeight + 28), new Vector2(230, 104)), "Góc nhìn", 42, Color.white, Ink, () => onRecenter());
            badgeRoot = UiKit.Rect("Badges", front.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            ShowPlay(false);
        }

        Canvas MakeCanvas(string n)
        {
            var c = new GameObject(n).AddComponent<Canvas>(); c.transform.SetParent(transform, false);
            var s = c.gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1080, 1920); s.matchWidthOrHeight = 0; return c;
        }

        void Update()
        {
            var a = Screen.safeArea; var min = new Vector2(a.xMin / Screen.width, a.yMin / Screen.height); var max = new Vector2(a.xMax / Screen.width, a.yMax / Screen.height);
            foreach (var r in new[] { safeFront, safeBack }) if (r.anchorMin != min || r.anchorMax != max) { r.anchorMin = min; r.anchorMax = max; }
        }

        /// <summary>Vùng khay theo pixel màn hình.</summary>
        public Rect TrayRect
        {
            get { float k = Screen.width / 1080f; return new Rect(24 * k, Screen.safeArea.yMin, Screen.width - 48 * k, TrayHeight * k); }
        }

        public void ShowPlay(bool on) { play.gameObject.SetActive(on); trayPanel.gameObject.SetActive(on); badgeRoot.gameObject.SetActive(on); }

        public void SetProgress(LevelData l, int step, int placed)
        {
            var s = l.steps[Mathf.Min(step, l.steps.Length - 1)]; var g = l.stages[s.stage];
            stageText.text = $"{s.stage + 1}/{l.stages.Length}  {g.name}"; stepText.text = $"Bước {step - g.firstStep + 1}/{g.stepCount}";
            int first = l.steps[g.firstStep].firstPiece; var e = l.steps[g.firstStep + g.stepCount - 1];
            barFill.anchorMax = new Vector2(Mathf.Clamp01((placed - first) / (float)(e.firstPiece + e.count - first)), 1);
        }

        /// <summary>Số lượng còn lại của từng loại viên; pos = góc ô trong khay, theo pixel.</summary>
        public void SetBadge(int i, Vector2 pos, int count)
        {
            while (badges.Count <= i)
            {
                var r = UiKit.Box("Badge", badgeRoot, Vector2.zero, Vector2.zero, new Vector2(92, 60)); r.pivot = Vector2.one * .5f; UiKit.Panel(r, Blue, 30);
                badges.Add(UiKit.Label("Count", r, "", 40, Color.white));
            }
            var b = badges[i]; b.transform.parent.gameObject.SetActive(count > 1); b.text = "x" + count;
            ((RectTransform)b.transform.parent).anchoredPosition = pos / front.scaleFactor;
        }

        public void ClearBadges(int from) { for (int i = from; i < badges.Count; i++) badges[i].transform.parent.gameObject.SetActive(false); }

        public void Dialog(string title, string body, string button, Action on, string second = null, Action onSecond = null)
        {
            CloseDialog();
            dialog = UiKit.Rect("Dialog", safeFront, new Vector2(0, 0), new Vector2(1, 0), new Vector2(60, 60), new Vector2(-60, 540)); UiKit.Panel(dialog, Color.white, 60);
            var t = UiKit.Label("Title", dialog, title, 70, Ink); t.rectTransform.offsetMin = new Vector2(30, 330); t.rectTransform.offsetMax = new Vector2(-30, -20);
            var b = UiKit.Label("Body", dialog, body, 42, new Color(.35f, .42f, .54f)); b.rectTransform.offsetMin = new Vector2(40, 200); b.rectTransform.offsetMax = new Vector2(-40, -150);
            var r = UiKit.Box("Next", dialog, new Vector2(.5f, 0), new Vector2(0, 50), new Vector2(560, 132));
            DialogButton = UiKit.Button(r, button, 54, Blue, Color.white, () => { CloseDialog(); on(); });
            if (second == null) return;
            dialog.offsetMax += Vector2.up * 120; r.anchoredPosition += Vector2.up * 120; foreach (var x in new[] { t, b }) x.rectTransform.offsetMin += Vector2.up * 120;
            UiKit.Button(UiKit.Box("Second", dialog, new Vector2(.5f, 0), new Vector2(0, 44), new Vector2(560, 104)), second, 42, Soft, Ink, () => { CloseDialog(); onSecond(); });
        }

        public void CloseDialog() { if (dialog) Destroy(dialog.gameObject); dialog = null; DialogButton = null; }

        public void ShowMenu(LevelData[] levels, Action<LevelData, bool> start)
        {
            HideMenu(); CloseDialog(); ShowPlay(false);
            menu = UiKit.Rect("Menu", safeFront, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var title = UiKit.Label("Title", menu, "Chọn mẫu để lắp", 84, Color.white, TextAnchor.UpperCenter); title.rectTransform.offsetMax = new Vector2(0, -90);
            title.gameObject.AddComponent<Shadow>().effectColor = new Color(0, .1f, .3f, .35f);
            var view = UiKit.Rect("View", menu, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(0, -270)); view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = Color.clear;
            const float H = 1010; var content = UiKit.Rect("Content", view, new Vector2(0, 1), Vector2.one, new Vector2(0, -levels.Length * (H + 40)), Vector2.zero); content.pivot = new Vector2(.5f, 1);
            var sc = view.gameObject.AddComponent<ScrollRect>(); sc.content = content; sc.viewport = view; sc.horizontal = false;
            for (int i = 0; i < levels.Length; i++)
            {
                var l = levels[i]; var save = SaveData.Load(l); int done = save.PlacedCount(l); bool full = done >= l.pieces.Length;
                var card = UiKit.Rect("Card_" + l.name, content, new Vector2(0, 1), Vector2.one, new Vector2(60, -(i + 1) * (H + 40) + 40), new Vector2(-60, -i * (H + 40))); UiKit.Panel(card, Color.white, 60);
                if (l.thumbnail)
                {
                    var img = UiKit.Rect("Thumb", card, new Vector2(0, 1), Vector2.one, new Vector2(40, -560), new Vector2(-40, -30)).gameObject.AddComponent<RawImage>(); img.texture = l.thumbnail; img.raycastTarget = false;
                    var f = img.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = l.thumbnail.width / (float)l.thumbnail.height;
                    // FitInParent bám theo cha: bọc thêm một khung để ảnh không tràn thẻ
                    var frame = UiKit.Rect("Frame", card, new Vector2(0, 1), Vector2.one, new Vector2(40, -560), new Vector2(-40, -30)); img.transform.SetParent(frame, false);
                }
                Text T(string s, int size, Color c, float top) { var t = UiKit.Label("T", card, s, size, c); t.rectTransform.anchorMin = new Vector2(0, 1); t.rectTransform.offsetMin = new Vector2(40, -top - size * 1.4f); t.rectTransform.offsetMax = new Vector2(-40, -top); return t; }
                T(l.title, 58, Ink, 575); T($"{l.pieces.Length} viên  ·  {l.stages.Length} chặng  ·  đã lắp {done * 100 / l.pieces.Length}%", 38, new Color(.35f, .42f, .54f), 665);
                var bar = UiKit.Rect("Bar", card, new Vector2(0, 1), Vector2.one, new Vector2(60, -760), new Vector2(-60, -738)); UiKit.Panel(bar, Soft, 11);
                if (done > 0) UiKit.Panel(UiKit.Rect("Fill", bar, Vector2.zero, new Vector2(done / (float)l.pieces.Length, 1), Vector2.zero, Vector2.zero), Yellow, 11);
                var go = UiKit.Box("Start", card, new Vector2(.5f, 0), new Vector2(0, 110), new Vector2(560, 124));
                UiKit.Button(go, full ? "Xem mẫu" : done > 0 ? "Lắp tiếp" : "Bắt đầu", 52, Blue, Color.white, () => start(l, false));
                if (done > 0)
                {
                    // bấm hai lần mới xoá, tránh lỡ tay mất tiến độ
                    var rr = UiKit.Box("Reset", card, new Vector2(.5f, 0), new Vector2(0, 18), new Vector2(560, 80)); bool armed = false; Button rb = null;
                    rb = UiKit.Button(rr, "Lắp lại từ đầu", 36, Color.clear, new Color(.35f, .42f, .54f), () =>
                    { if (armed) start(l, true); else { armed = true; rb.GetComponentInChildren<Text>().text = "Bấm lần nữa để xoá tiến độ"; } });
                }
            }
        }

        public void HideMenu() { if (menu) Destroy(menu.gameObject); menu = null; }
    }
}
