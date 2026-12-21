using System;
using UnityEngine;

namespace YanLanGame
{
    public enum Team { Player, Enemy }

    public struct DamageInfo
    {
        public float amount;
        public Vector3 point;
        public Vector3 direction;   // 水平击退方向
        public float knockback;     // 初速度（米/秒）
        public bool heavy;          // 重击：会打断霸体、造成击飞
        public GameObject source;
    }

    public class Health : MonoBehaviour
    {
        public Team team = Team.Enemy;
        public float maxHealth = 100f;
        [HideInInspector] public float current;
        [HideInInspector] public bool invulnerable;

        public event Action<DamageInfo> Damaged;
        public event Action Died;

        public bool IsDead => current <= 0f;
        public float Fraction => maxHealth > 0 ? current / maxHealth : 0f;

        void Awake() { current = maxHealth; }

        public bool TakeDamage(DamageInfo info)
        {
            if (IsDead || invulnerable) return false;
            current = Mathf.Max(0f, current - info.amount);
            Damaged?.Invoke(info);
            if (current <= 0f) Died?.Invoke();
            return true;
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            current = Mathf.Min(maxHealth, current + amount);
        }
    }
}
