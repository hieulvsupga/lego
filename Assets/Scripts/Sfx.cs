using UnityEngine;

namespace BrickBuild
{
    /// <summary>Âm thanh trong Resources/Audio (sinh bởi Tools/gen_sfx.py; chép đè file cùng tên để thay bản thu thật).</summary>
    public class Sfx
    {
        const float CalmVolume = .22f; // nền êm, 0 = tắt
        static readonly int[] Scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 }; // ngũ cung: nốt nào nối nhau cũng êm
        readonly AudioSource snapSrc, noteSrc, ui, calm, film; readonly AudioClip[] snaps = new AudioClip[6]; readonly AudioClip pick, hover, note, step, polish; int lastSnap = -1;

        public Sfx(GameObject host)
        {
            AudioSource S() { var s = host.AddComponent<AudioSource>(); s.playOnAwake = false; return s; }
            snapSrc = S(); noteSrc = S(); ui = S(); calm = S(); film = S(); AudioClip L(string n) => Resources.Load<AudioClip>("Audio/" + n);
            for (int i = 0; i < snaps.Length; i++) snaps[i] = L("snap_" + i);
            pick = L("pick"); hover = L("hover"); note = L("note"); step = L("step"); polish = L("polish");
            calm.clip = L("calm"); calm.loop = true; calm.volume = CalmVolume; calm.Play(); film.clip = L("cinema");
        }

        /// <summary>Tiếng vào khớp. size = đường chéo viên (viên to tiếng trầm hơn); order = viên thứ mấy trong bước, nốt nhạc cao dần.</summary>
        public void Snap(float size, int order)
        {
            int i = Random.Range(0, snaps.Length - 1); if (i >= lastSnap && lastSnap >= 0) i++; lastSnap = i; // không lặp lại tiếng vừa phát
            snapSrc.pitch = Mathf.Lerp(1.16f, .84f, Mathf.InverseLerp(.15f, 1.6f, size)) * Random.Range(.98f, 1.02f); snapSrc.PlayOneShot(snaps[i]);
            noteSrc.pitch = Mathf.Pow(2, Scale[Mathf.Min(order, Scale.Length - 1)] / 12f); noteSrc.PlayOneShot(note, .16f);
        }
        public void Pick() => ui.PlayOneShot(pick);
        public void Hover() => ui.PlayOneShot(hover);
        public void Step() => ui.PlayOneShot(step, .5f);
        /// <summary>Tiếng cụm bóng loáng lên.</summary>
        public void Polish() => ui.PlayOneShot(polish);
        /// <summary>Tiếng cảnh cuối; nhạc nền tắt trong lúc đó.</summary>
        public AudioSource Cinema(bool on) { film.volume = 1; if (on) { calm.Pause(); film.Play(); } else { film.Stop(); calm.UnPause(); } return film; }
    }
}
