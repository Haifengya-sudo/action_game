using UnityEngine;

namespace YanLanGame
{
    /// <summary>
    /// 一段程序化动作：若干关键帧，每帧保存 22 根骨骼在“角色空间”中的欧拉偏移（度）和髋部位移。
    /// 关键帧之间做（可选平滑的）线性插值，所以 360° 旋转之类的动作可以直接写进数据里。
    /// </summary>
    public class ProcClip
    {
        public readonly string Name;
        public readonly float Duration;
        public readonly bool Loop;
        public readonly bool Ease;
        readonly float[] times;
        readonly float[] rot;   // keys * BoneCount * 3
        readonly float[] hip;   // keys * 3

        // 事件（单位：秒，-1 表示没有）
        public readonly float HitStart, HitEnd, CancelTime, IFrameStart, IFrameEnd;
        public readonly string HitBone;
        public readonly bool Aoe;

        public ProcClip(string name, float duration, bool loop, bool ease, float[] times, float[] rot, float[] hip,
            float hitStart, float hitEnd, float cancel, float iStart, float iEnd, string hitBone, bool aoe)
        {
            Name = name; Duration = duration; Loop = loop; Ease = ease;
            this.times = times; this.rot = rot; this.hip = hip;
            HitStart = hitStart; HitEnd = hitEnd; CancelTime = cancel; IFrameStart = iStart; IFrameEnd = iEnd;
            HitBone = hitBone; Aoe = aoe;
        }

        public bool HasHit => HitStart >= 0f;

        /// <summary>在 t 秒处采样，写入 outRot（BoneCount 个欧拉角）并返回髋部位移。</summary>
        public Vector3 Sample(float t, Vector3[] outRot)
        {
            int keys = times.Length;
            if (Loop && Duration > 0f) { t %= Duration; if (t < 0f) t += Duration; }

            int a = 0, b = 0; float u = 0f;
            if (t <= times[0]) { a = b = 0; }
            else if (t >= times[keys - 1]) { a = b = keys - 1; }
            else
            {
                for (int k = 0; k < keys - 1; k++)
                {
                    if (t <= times[k + 1])
                    {
                        a = k; b = k + 1;
                        float span = times[b] - times[a];
                        u = span > 1e-5f ? (t - times[a]) / span : 1f;
                        if (Ease) u = u * u * (3f - 2f * u);
                        break;
                    }
                }
            }

            int n = PoseLibrary.BoneCount;
            int oa = a * n * 3, ob = b * n * 3;
            for (int i = 0; i < n; i++)
            {
                int ia = oa + i * 3, ib = ob + i * 3;
                outRot[i] = new Vector3(
                    Mathf.LerpUnclamped(rot[ia], rot[ib], u),
                    Mathf.LerpUnclamped(rot[ia + 1], rot[ib + 1], u),
                    Mathf.LerpUnclamped(rot[ia + 2], rot[ib + 2], u));
            }
            return new Vector3(
                Mathf.LerpUnclamped(hip[a * 3], hip[b * 3], u),
                Mathf.LerpUnclamped(hip[a * 3 + 1], hip[b * 3 + 1], u),
                Mathf.LerpUnclamped(hip[a * 3 + 2], hip[b * 3 + 2], u));
        }
    }
}
