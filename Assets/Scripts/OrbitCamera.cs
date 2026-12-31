using UnityEngine;

namespace BrickBuild
{
    /// <summary>Camera xoay quanh model. Model nằm ở phần màn hình phía trên khay.</summary>
    public class OrbitCamera : MonoBehaviour
    {
        public Camera cam;
        public Light key;
        /// <summary>Tâm vùng nhìn theo chiều dọc màn hình (0 dưới, 1 trên).</summary>
        public float viewCenterY = .6f;
        float yaw = 34, pitch = 32, radius = 2.4f; Vector3 focus;
        float tYaw = 34, tPitch = 32, tRadius = 2.4f, zoom = 1; Vector3 tFocus;
        public float autoSpin; float follow = 7;

        public Quaternion TargetRotation => Quaternion.Euler(tPitch, tYaw, 0);

        /// <summary>Đưa camera tới góc nhìn mới; radius = bán kính vùng cần thấy.</summary>
        public void Frame(Vector3 f, float r, float y, float p, bool instant = false)
        {
            tFocus = f; tRadius = r; tYaw = yaw + Mathf.DeltaAngle(yaw, y); tPitch = p; zoom = 1; follow = 3.4f; // tự lướt tới góc mới thật êm
            if (instant) { focus = f; radius = r; yaw = tYaw; pitch = p; Apply(); }
        }

        public void Orbit(Vector2 px)
        {
            follow = 12; float k = 260f / Screen.height * 1.2f; tYaw += px.x * k; tPitch = Mathf.Clamp(tPitch - px.y * k, -60, 85);
        }

        public void Zoom(float factor) { follow = 12; zoom = Mathf.Clamp(zoom * factor, .45f, 2f); }

        void LateUpdate()
        {
            if (autoSpin != 0) tYaw += autoSpin * Time.deltaTime;
            float k = 1 - Mathf.Exp(-follow * Time.deltaTime);
            yaw = Mathf.Lerp(yaw, tYaw, k); pitch = Mathf.Lerp(pitch, tPitch, k);
            radius = Mathf.Lerp(radius, tRadius * zoom, k); focus = Vector3.Lerp(focus, tFocus, k);
            Apply();
        }

        void Apply()
        {
            float half = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            float room = Mathf.Min(half * cam.aspect, half * 2 * Mathf.Min(1 - viewCenterY - .1f, .5f)); // nửa vùng trống theo chiều hẹp nhất
            float d = Mathf.Max(radius / room, 3f);
            var rot = Quaternion.Euler(pitch, yaw, 0);
            transform.rotation = rot;
            transform.position = focus - rot * Vector3.forward * d - rot * Vector3.up * ((viewCenterY - .5f) * 2 * half * d);
            key.transform.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(52, 38, 0);
        }
    }
}
