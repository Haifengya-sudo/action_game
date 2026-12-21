using System.Collections.Generic;
using UnityEngine;

namespace YanLanGame
{
    /// <summary>
    /// 全部粒子特效在代码里构建：击中火花、冲击闪光、尘土、影子烟雾、出生传送门、地面预警圈、拳脚拖尾。
    /// </summary>
    public class FX : MonoBehaviour
    {
        public static FX Instance { get; private set; }

        public Material additiveMaterial;   // 由编辑器生成，留空则运行时创建
        public Material alphaMaterial;

        ParticleSystem spark, flare, dust, smoke, portal, energy;
        Texture2D soft;
        Material add, alpha;
        readonly List<GameObject> telegraphPool = new List<GameObject>();

        void Awake()
        {
            Instance = this;
            soft = MakeSoftTexture(64);
            add = MakeMat(additiveMaterial, "Legacy Shaders/Particles/Additive");
            alpha = MakeMat(alphaMaterial, "Sprites/Default");

            spark = Build("Sparks", add, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 12f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
                m.gravityModifier = 1.2f;
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.7f), new Color(1f, 0.55f, 0.15f));
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.05f;
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1.5f;
                FadeOut(ps);
            });
            flare = Build("Flare", add, ps =>
            {
                var m = ps.main;
                m.startLifetime = 0.09f; m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.3f);
                m.startColor = new Color(1f, 0.85f, 0.6f, 1f);
                var sh = ps.shape; sh.enabled = false;
                var sol = ps.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.4f, 1, 1.4f));
                FadeOut(ps);
            });
            dust = Build("Dust", alpha, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
                m.startColor = new Color(0.62f, 0.56f, 0.52f, 0.45f);
                m.gravityModifier = -0.05f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var sol = ps.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
                FadeOut(ps);
            });
            smoke = Build("ShadowSmoke", alpha, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.2f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.12f, 0.03f, 0.2f, 0.8f), new Color(0.35f, 0.08f, 0.45f, 0.6f));
                m.gravityModifier = -0.15f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.5f;
                var sol = ps.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 1.5f));
                FadeOut(ps);
            });
            portal = Build("Portal", add, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.3f, 1f), new Color(1f, 0.2f, 0.5f));
                m.gravityModifier = -0.6f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.8f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                FadeOut(ps);
            });
            energy = Build("Energy", add, ps =>
            {
                var m = ps.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.4f, 0.95f, 1f), new Color(1f, 1f, 1f));
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.6f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 2f;
                FadeOut(ps);
            });
        }

        Material MakeMat(Material template, string shaderName)
        {
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                var sh = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
                m = new Material(sh);
            }
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", soft);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", soft);
            return m;
        }

        static Texture2D MakeSoftTexture(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        ParticleSystem Build(string fxName, Material mat, System.Action<ParticleSystem> setup)
        {
            var go = new GameObject("FX_" + fxName);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 500;
            var em = ps.emission; em.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            setup(ps);
            return ps;
        }

        static void FadeOut(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        static void Emit(ParticleSystem ps, Vector3 pos, int count, Vector3? forward = null)
        {
            if (ps == null) return;
            ps.transform.position = pos;
            if (forward.HasValue && forward.Value.sqrMagnitude > 0.001f) ps.transform.rotation = Quaternion.LookRotation(forward.Value);
            ps.Emit(count);
        }

        // ---------------- 外部调用 ----------------
        public static void Hit(Vector3 pos, bool heavy)
        {
            if (Instance == null) return;
            Emit(Instance.spark, pos, heavy ? 34 : 16);
            Emit(Instance.flare, pos, 1);
            if (heavy) Emit(Instance.dust, new Vector3(pos.x, 0.05f, pos.z), 10);
        }

        public static void Dust(Vector3 pos, int count = 8) { if (Instance) Emit(Instance.dust, pos + Vector3.up * 0.05f, count); }
        public static void Smoke(Vector3 pos, int count = 30) { if (Instance) Emit(Instance.smoke, pos, count); }
        public static void Portal(Vector3 pos) { if (Instance) { Emit(Instance.portal, pos + Vector3.up * 0.05f, 60); Emit(Instance.smoke, pos + Vector3.up, 12); } }
        public static void EnergyBurst(Vector3 pos) { if (Instance) Emit(Instance.energy, pos + Vector3.up * 0.3f, 70); }

        /// <summary>地面红色预警圈，在 duration 秒内从小变大。</summary>
        public static void Telegraph(Vector3 pos, float radius, float duration)
        {
            if (Instance == null) return;
            Instance.SpawnTelegraph(pos, radius, duration);
        }

        void SpawnTelegraph(Vector3 pos, float radius, float duration)
        {
            GameObject go = null;
            foreach (var g in telegraphPool) if (!g.activeSelf) { go = g; break; }
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Telegraph";
                Destroy(go.GetComponent<Collider>());
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = new Material(alpha);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<TelegraphRing>();
                go.transform.SetParent(transform, true);
                telegraphPool.Add(go);
            }
            go.transform.position = new Vector3(pos.x, 0.02f, pos.z);
            go.SetActive(true);
            go.GetComponent<TelegraphRing>().Begin(radius, duration);
        }

        /// <summary>给骨骼挂上拖尾（拳脚划过的光带）。</summary>
        public TrailRenderer AttachTrail(Transform bone, Color color, float width = 0.12f)
        {
            if (bone == null) return null;
            var go = new GameObject("Trail");
            go.transform.SetParent(bone, false);
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = add;
            tr.time = 0.16f;
            tr.minVertexDistance = 0.03f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0, width), new Keyframe(1, 0));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.3f), new GradientColorKey(color, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = g;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.emitting = false;
            return tr;
        }
    }

    public class TelegraphRing : MonoBehaviour
    {
        float t, dur, radius;
        Renderer rend;
        MaterialPropertyBlock mpb;

        public void Begin(float r, float d) { radius = r; dur = Mathf.Max(0.05f, d); t = 0f; }

        void Awake() { rend = GetComponent<Renderer>(); mpb = new MaterialPropertyBlock(); }

        void Update()
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float s = radius * 2f * Mathf.Lerp(0.2f, 1f, u * (2f - u));
            transform.localScale = new Vector3(s, 0.005f, s);
            var c = new Color(1f, 0.15f, 0.1f, Mathf.Lerp(0.15f, 0.5f, u) * (0.75f + 0.25f * Mathf.Sin(t * 40f)));
            mpb.SetColor("_Color", c);
            mpb.SetColor("_BaseColor", c);
            rend.SetPropertyBlock(mpb);
            if (t >= dur + 0.12f) gameObject.SetActive(false);
        }
    }
}
