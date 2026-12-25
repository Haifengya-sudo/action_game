using System.Collections.Generic;
using UnityEngine;

namespace YanLanGame
{
    /// <summary>一个招式的全部数值。动作时间点（判定窗口、取消点）来自 ProcClip。</summary>
    public class AttackDef
    {
        public string name;
        public ProcClip clip;
        public float damage = 10f;
        public float knockback = 3f;
        public bool heavy;
        public float radius = 0.45f;       // 判定球半径
        public float aoeRadius = 0f;       // >0 时以身体为中心的范围判定
        public float hitStop = 0.05f;
        public float shake = 0.25f;
        public float lungeSpeed = 3f;      // 出招时向前冲的速度
        public float lungeStart = 0f, lungeEnd = 0.15f;
        public float energyGain = 8f;
        public float speed = 1f;           // 动作播放速度
        public bool air;                   // 空中招式（飞拳 / 飞脚）
        public float hop;                  // 空中出招时给的向上速度（滞空感）
    }

    /// <summary>判定：在判定窗口内每帧用球体检测（从上一帧位置扫到当前位置），同一招对同一目标只命中一次。</summary>
    public class HitScanner
    {
        readonly Team team;
        readonly Transform owner;
        readonly HashSet<Health> already = new HashSet<Health>();
        readonly Collider[] buffer = new Collider[24];
        Vector3 lastPoint;
        bool hasLast;

        public HitScanner(Transform owner, Team team) { this.owner = owner; this.team = team; }

        public void Begin() { already.Clear(); hasLast = false; }

        /// <summary>返回本帧命中的目标列表（可能为空）。</summary>
        public List<Health> Scan(Vector3 point, float radius, List<Health> results)
        {
            results.Clear();
            int steps = hasLast ? Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(lastPoint, point) / (radius * 0.5f)), 1, 6) : 1;
            for (int s = 1; s <= steps; s++)
            {
                Vector3 p = hasLast ? Vector3.Lerp(lastPoint, point, s / (float)steps) : point;
                int n = Physics.OverlapSphereNonAlloc(p, radius, buffer, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var h = buffer[i].GetComponentInParent<Health>();
                    if (h == null || h.team == team || h.IsDead || already.Contains(h)) continue;
                    if (h.transform == owner) continue;
                    already.Add(h);
                    results.Add(h);
                }
            }
            lastPoint = point; hasLast = true;
            return results;
        }
    }

    public static class Combat
    {
        /// <summary>造成伤害并播放全部打击反馈（停顿、震屏、火花、音效）。返回是否真的造成伤害。</summary>
        public static bool Deal(Transform attacker, Health target, AttackDef atk, Vector3 hitPoint, float damageMul = 1f)
        {
            Vector3 dir = target.transform.position - attacker.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = attacker.forward;
            dir.Normalize();

            var info = new DamageInfo
            {
                amount = atk.damage * damageMul,
                point = hitPoint,
                direction = dir,
                knockback = atk.knockback,
                heavy = atk.heavy,
                source = attacker.gameObject
            };
            if (!target.TakeDamage(info)) return false;

            bool playerHit = target.team == Team.Player;
            TimeCtl.HitStop(playerHit ? atk.hitStop * 1.4f : atk.hitStop);
            ThirdPersonCamera.Shake(playerHit ? atk.shake * 1.3f : atk.shake);
            FX.Hit(hitPoint, atk.heavy);
            if (playerHit) ProceduralAudio.Play(Sfx.Hurt, 1f);
            else ProceduralAudio.Play(atk.heavy ? Sfx.Heavy : Sfx.Punch, atk.heavy ? 1f : 0.85f, 0.12f);
            return true;
        }
    }
}
