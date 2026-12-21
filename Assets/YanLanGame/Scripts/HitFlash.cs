using UnityEngine;

namespace YanLanGame
{
    /// <summary>
    /// 受击闪白 + 持续发光（敌人出招前的红光预警）。
    /// 通过 MaterialPropertyBlock 按材质槽修改 _EmissionColor，保留每个材质原本的自发光（比如发光的眼睛）。
    /// </summary>
    public class HitFlash : MonoBehaviour
    {
        public Color flashColor = new Color(1f, 0.95f, 0.85f);
        public float flashIntensity = 2.2f;

        Renderer[] renderers;
        Color[][] baseEmission;
        MaterialPropertyBlock block;
        float flashUntil, flashDur = 0.1f;
        Color glow = Color.black;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            block = new MaterialPropertyBlock();
            renderers = GetComponentsInChildren<Renderer>();
            baseEmission = new Color[renderers.Length][];
            for (int r = 0; r < renderers.Length; r++)
            {
                var mats = renderers[r].sharedMaterials;
                baseEmission[r] = new Color[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                    baseEmission[r][m] = mats[m] != null && mats[m].HasProperty(EmissionId) ? mats[m].GetColor(EmissionId) : Color.black;
            }
        }

        public void Flash(float duration = 0.1f)
        {
            flashDur = duration;
            flashUntil = Time.time + duration;
        }

        /// <summary>持续发光（例如出招预警）。传入 Color.black 关闭。</summary>
        public void SetGlow(Color c) { glow = c; }

        void LateUpdate()
        {
            float f = flashUntil > Time.time ? (flashUntil - Time.time) / flashDur : 0f;
            Color add = glow + flashColor * (flashIntensity * f);
            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] == null) continue;
                for (int m = 0; m < baseEmission[r].Length; m++)
                {
                    renderers[r].GetPropertyBlock(block, m);
                    block.SetColor(EmissionId, baseEmission[r][m] + add);
                    renderers[r].SetPropertyBlock(block, m);
                }
            }
        }
    }
}
