using System.Collections.Generic;
using UnityEngine;

namespace BrickBuild.IoImport
{
    /// <summary>Bảng màu LDraw thường gặp. Màu tối được nâng nhẹ để nhìn rõ khối trên màn hình nhỏ.</summary>
    public static class LDrawColors
    {
        static readonly Dictionary<int, uint> Solid = new()
        {
            {0,0x222429},{1,0x1E5AA8},{2,0x00852B},{3,0x069D9F},{4,0xC91A09},{5,0xD3359D},{6,0x543324},{7,0x8A928D},{8,0x545955},
            {9,0x97CBD9},{10,0x58AB41},{11,0x00AAA4},{12,0xF06D61},{13,0xF6A9BB},{14,0xFAC80A},{15,0xF4F4F4},{17,0xADD9A8},{18,0xFFD67F},
            {19,0xD7BA8C},{20,0xAFBED6},{22,0x671F81},{25,0xD67923},{26,0x901F76},{27,0xA5CA18},{28,0x897D62},{29,0xFF9ECD},{30,0xA06EB9},
            {31,0xCDA4DE},{68,0xFDC383},{69,0x8A12A8},{70,0x5F3109},{71,0x969696},{72,0x6A6E6B},{73,0x7396C8},{74,0x7FC475},{77,0xFECCCF},
            {78,0xFFC995},{84,0xAA7D55},{85,0x441A91},{86,0x7B5D41},{89,0x1C58A7},{92,0xBB805A},{100,0xF9B7A5},{110,0x26469A},{112,0x4861AC},
            {115,0xB7D425},{118,0x9CD6CC},{120,0xDEEA92},{125,0xF9A777},{135,0xA0A0A0},{148,0x4A5058},{151,0xC8C8C8},{179,0x8D949C},
            {191,0xFCAC00},{212,0x9DC3F7},{216,0x872B17},{226,0xFFEC6C},{232,0x77C9D8},{256,0x1E2024},{272,0x24406B},{288,0x1B5A36},
            {294,0xD5DC8A},{297,0xAA7F2E},{308,0x47392F},{313,0x3592C3},{320,0x7D2A2C},{321,0x469BC3},{322,0x68C3E2},{323,0xD3F2EA},
            {326,0xE2F99A},{330,0x77774E},{335,0x88605E},{353,0xFF6D77},{366,0xD86D2C},{373,0x75657D},{378,0x708E7C},{379,0x70819A},
            {383,0xD3D3D3},{450,0xD27744},{462,0xF58624},{484,0x91501C},{503,0xBCB4A5},{511,0xFAFAFA}
        };
        static readonly Dictionary<int, uint> Trans = new()
        {
            {33,0x0020A0},{34,0x237841},{35,0x56E646},{36,0xD0201A},{37,0xDF6695},{38,0xFF800D},{40,0x635F52},{41,0x559AB7},{42,0xC0FF00},
            {43,0xAEE9EF},{44,0x96709F},{45,0xFC97AC},{46,0xF5CD2F},{47,0xE8F2F8},{52,0xA5A5CB},{54,0xDAB000},{57,0xF08F1C},{182,0xF08F1C}
        };

        public static LevelData.BrickColor Get(int code, List<string> warnings)
        {
            if (Solid.TryGetValue(code, out var s)) return Make(code, s, 255);
            if (Trans.TryGetValue(code, out var t)) return Make(code, t, (byte)(code == 47 ? 110 : 190));
            if (code >= 0x2000000) return Make(code, (uint)(code & 0xFFFFFF), (byte)(code >= 0x3000000 ? 170 : 255));
            var w = $"Chưa có màu LDraw {code}, tạm dùng xám. Thêm vào LDrawColors.cs.";
            if (!warnings.Contains(w)) warnings.Add(w);
            return Make(code, 0x969696, 255);
        }

        static LevelData.BrickColor Make(int code, uint rgb, byte a) => new()
        { code = code, transparent = a < 255, color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, a) };
    }
}
