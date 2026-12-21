using UnityEngine;

namespace YanLanGame
{
    /// <summary>统一管理时间缩放：暂停、打击停顿（hit stop）和慢动作。</summary>
    public static class TimeCtl
    {
        static float hitStopUntil, slowUntil, slowScale = 1f;
        public static bool Paused;

        public static void Reset()
        {
            hitStopUntil = slowUntil = 0f; slowScale = 1f; Paused = false;
            Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f;
        }

        public static void HitStop(float seconds)
        {
            hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds);
        }

        public static void SlowMo(float scale, float seconds)
        {
            slowScale = scale;
            slowUntil = Time.unscaledTime + seconds;
        }

        public static void Tick()
        {
            float now = Time.unscaledTime;
            float s = 1f;
            if (Paused) s = 0f;
            else if (now < hitStopUntil) s = 0.02f;
            else if (now < slowUntil) s = slowScale;
            Time.timeScale = s;
            Time.fixedDeltaTime = 0.02f * Mathf.Max(0.05f, s);
        }
    }
}
