using UnityEngine;

namespace BrickBuild
{
    /// <summary>Luôn quay mặt về camera.</summary>
    public class Billboard : MonoBehaviour
    {
        public Transform cam;
        void LateUpdate() { if (cam) transform.rotation = cam.rotation; }
    }
}
