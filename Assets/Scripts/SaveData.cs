using System;
using System.Linq;
using UnityEngine;

namespace BrickBuild
{
    /// <summary>Tiến độ một level: bước đang làm và các viên đã đặt trong bước đó.</summary>
    [Serializable]
    public class SaveData
    {
        public int step;
        public bool[] placed = Array.Empty<bool>();

        static string Key(LevelData l) => "progress_" + l.name;

        /// <summary>Đọc tiến độ; dữ liệu không khớp level (level vừa đổi) thì bắt đầu lại phần không khớp.</summary>
        public static SaveData Load(LevelData l)
        {
            SaveData s = null;
            try { s = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key(l), "")); } catch (ArgumentException) { }
            s ??= new SaveData(); s.step = Mathf.Clamp(s.step, 0, l.steps.Length);
            int n = s.step < l.steps.Length ? l.steps[s.step].count : 0;
            if (s.placed == null || s.placed.Length != n) s.placed = new bool[n];
            return s;
        }

        public void Save(LevelData l) { PlayerPrefs.SetString(Key(l), JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
        public static void Clear(LevelData l) => PlayerPrefs.DeleteKey(Key(l));
        public int PlacedCount(LevelData l) => step >= l.steps.Length ? l.pieces.Length : l.steps[step].firstPiece + placed.Count(p => p);
    }
}
