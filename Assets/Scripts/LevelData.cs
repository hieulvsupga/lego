using System;
using UnityEngine;

namespace BrickBuild
{
    /// <summary>Một mẫu lắp ráp, sinh tự động từ file .io của BrickLink Studio (xem IoLevelImporter).</summary>
    public class LevelData : ScriptableObject
    {
        public string title;
        public Texture2D thumbnail;
        public Bounds bounds;
        /// <summary>Hướng đầu xe trong mẫu. Khác 0 = lắp xong có cảnh xe chạy (chặng cuối phải là bánh xe).</summary>
        public Vector3 front;
        public string[] partIds;
        /// <summary>Mesh từng loại gạch, gốc toạ độ = tâm viên.</summary>
        public Mesh[] partMeshes;
        public BrickColor[] colors;
        /// <summary>Mọi viên theo đúng thứ tự lắp; các viên cùng bước nằm liền nhau.</summary>
        public Piece[] pieces;
        public Step[] steps;
        public Stage[] stages;

        [Serializable] public struct BrickColor { public int code; public Color32 color; public bool transparent; }
        [Serializable] public struct Piece { public int part, color, step; public Vector3 pos; public Quaternion rot; }

        [Serializable]
        public struct Step
        {
            /// <summary>Số bước in trong PDF hướng dẫn.</summary>
            public int number;
            public int firstPiece, count, stage;
            /// <summary>Góc camera nhìn rõ các viên của bước nhất.</summary>
            public float yaw, pitch;
            public Vector3 center;
            public float radius;
        }

        [Serializable]
        public struct Stage
        {
            public string name;
            public int firstStep, stepCount;
            /// <summary>Các viên đục của chặng, đã gộp và bỏ mặt bị che.</summary>
            public Mesh baked;
            /// <summary>indexCount[k] = số index cần vẽ khi các chặng 0..k đã xong.</summary>
            public int[] indexCount;
        }
    }
}
