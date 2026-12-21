using UnityEngine;

namespace YanLanGame
{
    /// <summary>
    /// 程序化骨骼动画：不需要任何 AnimationClip，直接在 LateUpdate 中驱动人形骨骼。
    /// 骨骼按名字查找（Hips、Spine、LeftUpperArm …，兼容 "mixamorig:Hips" 之类的前缀）。
    /// 每根骨骼的旋转 = 根节点朝向 * 累计偏移 * 绑定姿势，所以与骨骼自身的轴向无关。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ProcRig : MonoBehaviour
    {
        [Tooltip("模型根节点（FBX 实例）。为空则使用第一个子物体。")]
        public Transform model;
        [Tooltip("自动把模型的脚尖方向对齐到角色前方 (+Z)。")]
        public bool autoAlignFacing = true;
        [Tooltip("走路 / 跑步动画对应的移动速度（米/秒），用来匹配步频。")]
        public float walkSpeed = 1.9f, runSpeed = 5.6f;

        // 由控制器每帧写入
        [HideInInspector] public float moveSpeed;
        [HideInInspector] public bool grounded = true;

        readonly Transform[] bones = new Transform[PoseLibrary.BoneCount];
        readonly Quaternion[] bindRot = new Quaternion[PoseLibrary.BoneCount];
        Vector3 hipsBindPos;
        bool ready;

        // 采样缓冲
        readonly Vector3[] eA = new Vector3[PoseLibrary.BoneCount];
        readonly Vector3[] eB = new Vector3[PoseLibrary.BoneCount];
        readonly Vector3[] eC = new Vector3[PoseLibrary.BoneCount];
        readonly Quaternion[] target = new Quaternion[PoseLibrary.BoneCount];
        readonly Quaternion[] last = new Quaternion[PoseLibrary.BoneCount];
        readonly Quaternion[] from = new Quaternion[PoseLibrary.BoneCount];
        readonly Quaternion[] acc = new Quaternion[PoseLibrary.BoneCount];
        Vector3 lastHip, fromHip;
        float blendT = 1f, blendDur = 0.0001f;

        // 动作层
        ProcClip action;
        float actionTime, actionSpeed = 1f;
        bool actionHold;
        bool wasGrounded = true;
        float idleTime, locoPhase; // locoPhase 0..1

        public ProcClip Current => action;
        public float ActionTime => actionTime;
        public bool IsBusy => action != null;
        public bool IsPlaying(ProcClip c) => action == c;
        public bool InHitWindow => action != null && action.HasHit && actionTime >= action.HitStart && actionTime <= action.HitEnd;
        public bool InIFrames => action != null && action.IFrameStart >= 0 && actionTime >= action.IFrameStart && actionTime <= action.IFrameEnd;
        public bool PastCancel => action == null || (action.CancelTime >= 0 && actionTime >= action.CancelTime) || actionTime >= action.Duration;
        public bool PastHit => action == null || !action.HasHit || actionTime > action.HitEnd;

        void Awake()
        {
            if (model == null && transform.childCount > 0) model = transform.GetChild(0);
            foreach (var anim in GetComponentsInChildren<Animator>()) anim.enabled = false;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            for (int i = 0; i < bones.Length; i++) bones[i] = FindBone(transform, PoseLibrary.BoneNames[i]);
            if (bones[0] == null)
            {
                Debug.LogError($"[ProcRig] {name}: 找不到 Hips 骨骼，程序化动画已停用。", this);
                enabled = false;
                return;
            }
            if (autoAlignFacing && model != null) AlignFacing();

            Quaternion inv = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < bones.Length; i++)
                bindRot[i] = bones[i] != null ? inv * bones[i].rotation : Quaternion.identity;
            hipsBindPos = transform.InverseTransformPoint(bones[0].position);
            for (int i = 0; i < last.Length; i++) last[i] = Quaternion.identity;
            ready = true;
        }

        void AlignFacing()
        {
            Transform lf = bones[16], lt = bones[17], rf = bones[20], rt = bones[21];
            Vector3 dir = Vector3.zero;
            if (lf && lt) dir += lt.position - lf.position;
            if (rf && rt) dir += rt.position - rf.position;
            dir = transform.InverseTransformDirection(dir);
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return;
            float ang = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float snapped = Mathf.Round(ang / 90f) * 90f;
            if (Mathf.Abs(snapped) > 1f)
                model.RotateAround(transform.position, transform.up, -snapped);
        }

        static Transform FindBone(Transform root, string boneName)
        {
            if (root.name == boneName || root.name.EndsWith(":" + boneName) || root.name.EndsWith("_" + boneName)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var r = FindBone(root.GetChild(i), boneName);
                if (r != null) return r;
            }
            return null;
        }

        public Transform GetBone(string boneName)
        {
            for (int i = 0; i < bones.Length; i++)
                if (PoseLibrary.BoneNames[i] == boneName) return bones[i];
            return null;
        }

        // ---------------- 播放接口 ----------------
        public void Play(ProcClip clip, float speed = 1f, float blend = 0.06f, bool hold = false)
        {
            action = clip; actionTime = 0f; actionSpeed = speed; actionHold = hold;
            StartBlend(blend);
        }

        public void Stop(float blend = 0.15f)
        {
            if (action == null) return;
            action = null;
            StartBlend(blend);
        }

        void StartBlend(float dur)
        {
            System.Array.Copy(last, from, last.Length);
            fromHip = lastHip;
            blendT = 0f; blendDur = Mathf.Max(0.0001f, dur);
        }

        static Quaternion ToQ(Vector3 e) =>
            Quaternion.AngleAxis(e.x, Vector3.right) * Quaternion.AngleAxis(e.y, Vector3.up) * Quaternion.AngleAxis(e.z, Vector3.forward);

        void LateUpdate()
        {
            if (!ready) return;
            float dt = Time.deltaTime;
            Vector3 hip;

            if (grounded != wasGrounded && action == null) StartBlend(grounded ? 0.08f : 0.15f);
            wasGrounded = grounded;

            if (action != null)
            {
                actionTime += dt * actionSpeed;
                if (actionTime >= action.Duration && !action.Loop)
                {
                    if (actionHold) actionTime = action.Duration;
                    else { action = null; StartBlend(0.14f); }
                }
            }

            if (action != null)
            {
                hip = action.Sample(actionTime, eA);
                for (int i = 0; i < eA.Length; i++) target[i] = ToQ(eA[i]);
            }
            else if (!grounded)
            {
                idleTime += dt;
                hip = PoseLibrary.Air.Sample(idleTime, eA);
                for (int i = 0; i < eA.Length; i++) target[i] = ToQ(eA[i]);
            }
            else
            {
                hip = SampleLocomotion(dt);
            }

            // 过渡混合
            blendT += dt;
            float w = Mathf.Clamp01(blendT / blendDur);
            w = w * w * (3f - 2f * w);
            for (int i = 0; i < target.Length; i++)
                last[i] = w >= 1f ? target[i] : Quaternion.Slerp(from[i], target[i], w);
            lastHip = Vector3.Lerp(fromHip, hip, w);

            Apply();
        }

        Vector3 SampleLocomotion(float dt)
        {
            float s = Mathf.Max(0f, moveSpeed);
            idleTime += dt;
            Vector3 hipIdle = PoseLibrary.Idle.Sample(idleTime, eA);
            if (s < 0.05f)
            {
                for (int i = 0; i < eA.Length; i++) target[i] = ToQ(eA[i]);
                return hipIdle;
            }

            float runW = Mathf.InverseLerp(walkSpeed, runSpeed, s);
            float idleW = 1f - Mathf.Clamp01(s / (walkSpeed * 0.6f));
            float strideHz = Mathf.Lerp(1f / PoseLibrary.Walk.Duration * Mathf.Clamp(s / walkSpeed, 0.6f, 1.2f),
                                        1f / PoseLibrary.Run.Duration * Mathf.Clamp(s / runSpeed, 0.75f, 1.3f), runW);
            locoPhase = Mathf.Repeat(locoPhase + strideHz * dt, 1f);

            Vector3 hipW = PoseLibrary.Walk.Sample(locoPhase * PoseLibrary.Walk.Duration, eB);
            Vector3 hipR = PoseLibrary.Run.Sample(locoPhase * PoseLibrary.Run.Duration, eC);
            for (int i = 0; i < eA.Length; i++)
            {
                Vector3 loco = Vector3.LerpUnclamped(eB[i], eC[i], runW);
                target[i] = Quaternion.Slerp(ToQ(loco), ToQ(eA[i]), idleW);
            }
            Vector3 hipLoco = Vector3.LerpUnclamped(hipW, hipR, runW);
            return Vector3.Lerp(hipLoco, hipIdle, idleW);
        }

        void Apply()
        {
            Quaternion rootRot = transform.rotation;
            for (int i = 0; i < bones.Length; i++)
            {
                int p = PoseLibrary.Parent[i];
                acc[i] = p < 0 ? last[i] : acc[p] * last[i];
                if (bones[i] != null) bones[i].rotation = rootRot * acc[i] * bindRot[i];
            }
            bones[0].position = transform.TransformPoint(hipsBindPos + lastHip);
        }
    }
}
