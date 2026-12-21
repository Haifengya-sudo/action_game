using UnityEngine;
using UnityEngine.InputSystem;

namespace YanLanGame
{
    /// <summary>第三人称环绕相机：鼠标 / 右摇杆旋转，碰撞回缩，震屏与 FOV 冲击。</summary>
    [DefaultExecutionOrder(200)]
    public class ThirdPersonCamera : MonoBehaviour
    {
        static ThirdPersonCamera instance;

        public Transform target;
        public Vector3 pivotOffset = new Vector3(0f, 1.55f, 0f);
        public float distance = 5.2f;
        public float minPitch = -25f, maxPitch = 65f;
        public float mouseSensitivity = 0.12f;
        public float stickSensitivity = 160f;
        public float followSharpness = 14f;
        public float collisionRadius = 0.25f;
        public float baseFov = 58f;

        [HideInInspector] public bool inputEnabled;
        float yaw, pitch = 16f, currentDist;
        Vector3 pivot;
        float trauma, fovKick;
        Camera cam;

        public static void Shake(float amount) { if (instance) instance.trauma = Mathf.Clamp01(instance.trauma + amount); }
        public static void Kick(float fov) { if (instance) instance.fovKick = Mathf.Max(instance.fovKick, fov); }

        void Awake()
        {
            instance = this;
            cam = GetComponent<Camera>();
            currentDist = distance;
        }

        void Start()
        {
            if (target == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p) target = p.transform;
            }
            if (target)
            {
                yaw = target.eulerAngles.y;
                pivot = target.position + pivotOffset;
            }
        }

        public void SnapBehind()
        {
            if (!target) return;
            yaw = target.eulerAngles.y;
            pivot = target.position + pivotOffset;
        }

        void LateUpdate()
        {
            if (!target) return;
            float udt = Time.unscaledDeltaTime;

            if (inputEnabled && !TimeCtl.Paused)
            {
                var ms = Mouse.current;
                if (ms != null)
                {
                    Vector2 d = ms.delta.ReadValue();
                    yaw += d.x * mouseSensitivity;
                    pitch -= d.y * mouseSensitivity;
                }
                var gp = Gamepad.current;
                if (gp != null)
                {
                    Vector2 s = gp.rightStick.ReadValue();
                    if (s.magnitude > 0.15f) { yaw += s.x * stickSensitivity * udt; pitch -= s.y * stickSensitivity * 0.6f * udt; }
                }
            }
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

            Vector3 desiredPivot = target.position + pivotOffset;
            pivot = Vector3.Lerp(pivot, desiredPivot, 1f - Mathf.Exp(-followSharpness * udt));

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 back = rot * Vector3.back;

            // 碰撞：忽略角色本身的 CharacterController
            float want = distance;
            var hitsArr = Physics.SphereCastAll(pivot, collisionRadius, back, distance, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hitsArr)
            {
                if (h.collider is CharacterController) continue;
                if (h.distance > 0f) want = Mathf.Min(want, h.distance);
            }
            currentDist = want < currentDist ? want : Mathf.Lerp(currentDist, want, 1f - Mathf.Exp(-6f * udt));

            // 震屏
            trauma = Mathf.Max(0f, trauma - 1.8f * udt);
            float sh = trauma * trauma;
            float tt = Time.unscaledTime * 30f;
            Vector3 shakeOffset = new Vector3(Mathf.PerlinNoise(tt, 0.1f) - 0.5f, Mathf.PerlinNoise(0.3f, tt) - 0.5f, 0f) * 0.6f * sh;
            Quaternion shakeRot = Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(tt, tt) - 0.5f) * 6f * sh);

            transform.position = pivot + back * currentDist + rot * shakeOffset;
            transform.rotation = rot * shakeRot;

            fovKick = Mathf.MoveTowards(fovKick, 0f, 20f * udt);
            if (cam) cam.fieldOfView = baseFov + fovKick;
        }
    }
}
