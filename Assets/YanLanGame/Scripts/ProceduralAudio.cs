using UnityEngine;

namespace YanLanGame
{
    public enum Sfx { Whoosh, Punch, Heavy, Hurt, Roll, Jump, EnemyDeath, Spawn, Gong, Special, Win, Lose, Land }

    /// <summary>
    /// 运行时合成全部音效和背景音乐（不需要任何音频文件）：
    /// 挥拳破风、击打、重击、翻滚、太鼓 + 古筝风格（Karplus-Strong 拨弦）的循环配乐等。
    /// </summary>
    public class ProceduralAudio : MonoBehaviour
    {
        public static ProceduralAudio Instance { get; private set; }
        [Range(0, 1)] public float sfxVolume = 0.8f;
        [Range(0, 1)] public float musicVolume = 0.32f;

        const int Rate = 32000;
        AudioClip[] clips;
        AudioSource[] pool;
        AudioSource music;
        int next;
        System.Random rng = new System.Random(7);

        void Awake()
        {
            Instance = this;
            int n = System.Enum.GetValues(typeof(Sfx)).Length;
            clips = new AudioClip[n];
            clips[(int)Sfx.Whoosh] = Make("whoosh", 0.22f, Whoosh);
            clips[(int)Sfx.Punch] = Make("punch", 0.18f, Punch);
            clips[(int)Sfx.Heavy] = Make("heavy", 0.45f, HeavyHit);
            clips[(int)Sfx.Hurt] = Make("hurt", 0.3f, Hurt);
            clips[(int)Sfx.Roll] = Make("roll", 0.3f, RollSnd);
            clips[(int)Sfx.Jump] = Make("jump", 0.2f, JumpSnd);
            clips[(int)Sfx.Land] = Make("land", 0.15f, LandSnd);
            clips[(int)Sfx.EnemyDeath] = Make("death", 0.8f, DeathSnd);
            clips[(int)Sfx.Spawn] = Make("spawn", 0.7f, SpawnSnd);
            clips[(int)Sfx.Gong] = Make("gong", 2.6f, Gong);
            clips[(int)Sfx.Special] = Make("special", 1.0f, SpecialSnd);
            clips[(int)Sfx.Win] = MakeMelody("win", new[] { 62, 65, 67, 69, 72, 74, 77 }, 0.14f, 2.4f);
            clips[(int)Sfx.Lose] = MakeMelody("lose", new[] { 69, 67, 65, 62, 57 }, 0.28f, 2.6f);

            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0f;
            }
            music = gameObject.AddComponent<AudioSource>();
            music.clip = MakeMusic();
            music.loop = true;
            music.volume = musicVolume;
            music.playOnAwake = false;
        }

        public void PlayMusic(bool on)
        {
            if (on && !music.isPlaying) music.Play();
            if (!on) music.Stop();
        }

        public void SetMusicDuck(float factor) { music.volume = musicVolume * factor; }

        public static void Play(Sfx id, float volume = 1f, float pitchJitter = 0.06f)
        {
            if (Instance == null) return;
            Instance.PlayInternal(id, volume, pitchJitter);
        }

        void PlayInternal(Sfx id, float volume, float jitter)
        {
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter;
            src.PlayOneShot(clips[(int)id], volume * sfxVolume);
        }

        // ---------------- 合成工具 ----------------
        delegate float Gen(float t, float dur);

        AudioClip Make(string clipName, float dur, Gen g)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(g(i / (float)Rate, dur), -1f, 1f);
            var c = AudioClip.Create(clipName, n, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        float Noise() => (float)rng.NextDouble() * 2f - 1f;
        static float Tanh(float x) { float e = Mathf.Exp(2f * x); return (e - 1f) / (e + 1f); }

        float lp; // 简单一阶低通状态
        float LowPass(float x, float cutoff)
        {
            float a = Mathf.Clamp01(2f * Mathf.PI * cutoff / Rate);
            lp += a * (x - lp);
            return lp;
        }

        float Whoosh(float t, float d)
        {
            float u = t / d;
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f));
            return LowPass(Noise(), Mathf.Lerp(600f, 3200f, Mathf.Sin(Mathf.PI * u))) * env * 0.9f;
        }

        float Punch(float t, float d)
        {
            float f = Mathf.Lerp(170f, 45f, Mathf.Clamp01(t / 0.09f));
            float body = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 28f);
            float click = Noise() * Mathf.Exp(-t * 120f) * 0.7f;
            return Tanh((body * 1.4f + click) * 1.5f) * 0.9f;
        }

        float HeavyHit(float t, float d)
        {
            float f = Mathf.Lerp(130f, 32f, Mathf.Clamp01(t / 0.2f));
            float body = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 9f);
            float crunch = LowPass(Noise(), 2500f) * Mathf.Exp(-t * 30f) * 1.2f;
            return Tanh((body * 1.6f + crunch) * 2f) * 0.95f;
        }

        float Hurt(float t, float d)
        {
            float f = Mathf.Lerp(260f, 110f, t / d);
            float tone = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.25f * Mathf.Exp(-t * 10f);
            return Punch(t, d) * 0.8f + LowPass(tone, 1200f);
        }

        float RollSnd(float t, float d)
        {
            float u = t / d;
            return LowPass(Noise(), 900f) * Mathf.Sin(Mathf.PI * u) * 0.8f;
        }

        float JumpSnd(float t, float d)
        {
            return LowPass(Noise(), 1500f) * Mathf.Exp(-t * 18f) * 0.6f + Mathf.Sin(2f * Mathf.PI * (200f + 600f * t) * t) * 0.1f * Mathf.Exp(-t * 15f);
        }

        float LandSnd(float t, float d) => Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 40f, t / d) * t) * Mathf.Exp(-t * 30f) * 0.7f + LowPass(Noise(), 700f) * Mathf.Exp(-t * 25f) * 0.5f;

        float DeathSnd(float t, float d)
        {
            float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(70f, 28f, t / d) * t) * Mathf.Exp(-t * 4f);
            float hiss = LowPass(Noise(), Mathf.Lerp(4000f, 300f, t / d)) * Mathf.Exp(-t * 3f) * 0.6f;
            return Tanh((boom + hiss) * 1.5f) * 0.8f;
        }

        float SpawnSnd(float t, float d)
        {
            float u = t / d;
            float s = 0f;
            for (int k = 1; k <= 4; k++) s += Mathf.Sin(2f * Mathf.PI * (180f * k + 400f * u * k) * t) / k;
            return s * Mathf.Sin(Mathf.PI * u) * 0.25f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 18f * t));
        }

        float Gong(float t, float d)
        {
            float[] partials = { 1f, 2.76f, 5.4f, 8.93f, 1.5f };
            float[] amps = { 1f, 0.6f, 0.35f, 0.2f, 0.3f };
            float s = 0f;
            for (int i = 0; i < partials.Length; i++)
                s += Mathf.Sin(2f * Mathf.PI * 98f * partials[i] * t) * amps[i] * Mathf.Exp(-t * (1.2f + i * 0.9f));
            return s * 0.35f * Mathf.Min(1f, t * 200f);
        }

        float SpecialSnd(float t, float d)
        {
            float u = t / d;
            float w = LowPass(Noise(), Mathf.Lerp(500f, 5000f, u)) * Mathf.Sin(Mathf.PI * u);
            float tone = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(220f, 880f, u * u) * t) * 0.25f * Mathf.Sin(Mathf.PI * u);
            return w * 0.8f + tone;
        }

        // Karplus-Strong 拨弦（古筝感）
        void Pluck(float[] buf, int start, float midi, float amp, float decay = 0.996f)
        {
            float freq = 440f * Mathf.Pow(2f, (midi - 69f) / 12f);
            int period = Mathf.Max(2, Mathf.RoundToInt(Rate / freq));
            var ring = new float[period];
            for (int i = 0; i < period; i++) ring[i] = Noise();
            int len = Mathf.Min(buf.Length - start, Rate * 2);
            int idx = 0;
            for (int i = 0; i < len; i++)
            {
                int j = (idx + 1) % period;
                float v = ring[idx];
                ring[idx] = decay * 0.5f * (ring[idx] + ring[j]);
                idx = j;
                buf[start + i] += v * amp;
            }
        }

        AudioClip MakeMelody(string clipName, int[] notes, float step, float dur)
        {
            int n = Mathf.CeilToInt(dur * Rate);
            var buf = new float[n];
            for (int i = 0; i < notes.Length; i++) Pluck(buf, Mathf.RoundToInt(i * step * Rate), notes[i], 0.45f);
            var c = AudioClip.Create(clipName, n, 1, Rate, false);
            c.SetData(buf, 0);
            return c;
        }

        AudioClip MakeMusic()
        {
            const float bpm = 104f;
            float beat = 60f / bpm;
            int bars = 8;
            int n = Mathf.RoundToInt(bars * 4 * beat * Rate);
            var buf = new float[n];

            // 太鼓节奏
            int[] drumPattern = { 1, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1, 1, 0, 1, 1 }; // 16 分音符 * 4 拍
            float sixteenth = beat / 4f;
            for (int bar = 0; bar < bars; bar++)
                for (int s = 0; s < 16; s++)
                {
                    if (drumPattern[s] == 0) continue;
                    int start = Mathf.RoundToInt((bar * 4 * beat + s * sixteenth) * Rate);
                    float accent = (s % 4 == 0) ? 1f : 0.6f;
                    int len = Mathf.Min(n - start, (int)(0.35f * Rate));
                    for (int i = 0; i < len; i++)
                    {
                        float t = i / (float)Rate;
                        float f = Mathf.Lerp(85f, 48f, Mathf.Clamp01(t / 0.12f));
                        buf[start + i] += (Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 11f) + Noise() * 0.15f * Mathf.Exp(-t * 60f)) * 0.5f * accent;
                    }
                }

            // 五声音阶旋律（D 小调五声）
            int[] scale = { 50, 53, 55, 57, 60, 62, 65, 67, 69 };
            int[] melody = { 5, -1, 4, 5, 7, -1, 6, 5, 4, -1, 2, 3, 4, -1, -1, -1,
                             5, -1, 6, 7, 8, -1, 7, 6, 5, -1, 4, 2, 3, -1, -1, -1 };
            float eighth = beat / 2f;
            for (int bar = 0; bar < bars; bar++)
                for (int s = 0; s < 8; s++)
                {
                    int m = melody[(bar % 4) * 8 + s];
                    if (m < 0) continue;
                    int start = Mathf.RoundToInt((bar * 4 * beat + s * eighth) * Rate);
                    Pluck(buf, start, scale[m], 0.22f, 0.997f);
                }
            // 低音持续音
            for (int bar = 0; bar < bars; bar++)
                Pluck(buf, Mathf.RoundToInt(bar * 4 * beat * Rate), (bar % 4 < 2) ? 38 : 41, 0.3f, 0.999f);

            float peak = 0.001f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
            for (int i = 0; i < n; i++) buf[i] = buf[i] / peak * 0.85f;
            var c = AudioClip.Create("music", n, 1, Rate, false);
            c.SetData(buf, 0);
            return c;
        }
    }
}
