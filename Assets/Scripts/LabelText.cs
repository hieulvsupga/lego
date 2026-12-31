using UnityEngine;
using UnityEngine.UI;

namespace BrickBuild
{
    /// <summary>Text hạ chữ xuống một chút vì font Baloo Tammudu có khoảng trống lớn phía dưới.</summary>
    public class LabelText : Text
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            base.OnPopulateMesh(vh); var v = new UIVertex(); float d = fontSize * .15f;
            for (int i = 0; i < vh.currentVertCount; i++) { vh.PopulateUIVertex(ref v, i); v.position.y -= d; vh.SetUIVertex(v, i); }
        }
    }
}
