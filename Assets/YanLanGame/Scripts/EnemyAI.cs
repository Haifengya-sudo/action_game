using System.Collections.Generic;
using UnityEngine;

namespace YanLanGame
{
    public enum EnemyKind { Grunt, Brute }

    /// <summary>
    /// 影分身 AI：接近 → 绕圈游走 → 拿到“出手令牌”后蓄力（发红光预警）→ 出招 → 硬直。
    /// 同一时间最多两个敌人出手，给玩家留出读招和闪避的空间。
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(ProcRig), typeof(Health))]
    public class EnemyAI : MonoBehaviour
    {
        public static readonly List<EnemyAI> All = new List<EnemyAI>();
        public static int ActiveAttackers;
        public static int MaxAttackers = 2;
        public static void ResetStatics() { All.Clear(); ActiveAttackers = 0; }

        public EnemyKind kind = EnemyKind.Grunt;
        public float moveSpeed = 3.4f;
        public float attackRange = 1.7f;
        public float preferredDistance = 2.8f;
        public float damage = 12f;
        public Color telegraphColor = new Color(2.5f, 0.25f, 0.15f);

        enum State { Spawning, Approach, Windup, Recover, Stagger, Dead }
        State state = State.Spawning;

        CharacterController cc;
        ProcRig rig;
        HitFlash flash;
        Health health;
        Transform player;
        Health playerHealth;
        AttackDef attack;
        HitScanner scanner;
        readonly List<Health> hits = new List<Health>();

        float stateTime, nextAttackTime, vy, strafeSign = 1f, strafeSwitch;
        Vector3 velocity, knock;
        bool hasToken;
        bool telegraphed;

        public bool IsDead => health == null || health.IsDead;
        public Health Health => health;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            rig = GetComponent<ProcRig>();
            flash = GetComponent<HitFlash>();
            health = GetComponent<Health>();
            health.team = Team.Enemy;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
            scanner = new HitScanner(transform, Team.Enemy);

            if (kind == EnemyKind.Brute)
                attack = new AttackDef { name = "影岚·崩山", clip = PoseLibrary.BruteSlam, damage = damage, knockback = 9f, heavy = true, aoeRadius = 2.3f, hitStop = 0.1f, shake = 0.6f, lungeSpeed = 2.5f, lungeStart = 0.7f, lungeEnd = 0.88f };
            else
                attack = new AttackDef { name = "影拳", clip = PoseLibrary.EnemyLunge, damage = damage, knockback = 4.5f, radius = 0.55f, hitStop = 0.06f, shake = 0.3f, lungeSpeed = 6.5f, lungeStart = 0.58f, lungeEnd = 0.72f };
        }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); ReleaseToken(); }

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            if (p) { player = p.transform; playerHealth = p.GetComponent<Health>(); }
            strafeSign = Random.value < 0.5f ? -1f : 1f;
            nextAttackTime = Time.time + Random.Range(1.2f, 2.4f);
            FX.Portal(transform.position);
            ProceduralAudio.Play(Sfx.Spawn, 0.5f);
            rig.Play(PoseLibrary.Victory, 1.6f, 0.01f); // 出场亮相
        }

        void SetState(State s) { state = s; stateTime = 0f; }

        void Update()
        {
            if (Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            stateTime += dt;

            Vector3 toPlayer = Vector3.zero; float dist = 99f;
            bool playerAlive = player != null && playerHealth != null && !playerHealth.IsDead;
            if (player != null)
            {
                toPlayer = player.position - transform.position; toPlayer.y = 0;
                dist = toPlayer.magnitude;
            }

            switch (state)
            {
                case State.Spawning:
                    velocity = Vector3.zero;
                    FacePlayer(toPlayer, 360f, dt);
                    if (stateTime > 0.9f) { rig.Stop(0.25f); SetState(State.Approach); }
                    break;

                case State.Approach:
                    UpdateApproach(toPlayer, dist, playerAlive, dt);
                    break;

                case State.Windup:
                    UpdateAttack(toPlayer, dist, dt);
                    break;

                case State.Recover:
                    velocity = Vector3.MoveTowards(velocity, Vector3.zero, 20f * dt);
                    if (stateTime > (kind == EnemyKind.Brute ? 0.9f : 0.45f)) SetState(State.Approach);
                    break;

                case State.Stagger:
                    velocity = Vector3.zero;
                    if (!rig.IsBusy) SetState(State.Approach);
                    break;

                case State.Dead:
                    velocity = Vector3.zero;
                    if (stateTime > 2.2f)
                    {
                        FX.Smoke(transform.position + Vector3.up * 0.4f, 40);
                        Destroy(gameObject);
                    }
                    else if (stateTime > 1.6f)
                    {
                        float s = Mathf.Lerp(1f, 0.01f, (stateTime - 1.6f) / 0.6f);
                        transform.localScale = baseScale * s;
                    }
                    break;
            }

            if (cc.enabled)
            {
                if (cc.isGrounded && vy < 0) vy = -2f;
                vy += -26f * dt;
                knock = Vector3.MoveTowards(knock, Vector3.zero, 16f * dt);
                cc.Move((velocity + knock + Separation() * 2f) * dt + Vector3.up * vy * dt);
                if (transform.position.y < -12f) health.TakeDamage(new DamageInfo { amount = 9999 });
            }

            Vector3 flat = velocity; flat.y = 0;
            rig.moveSpeed = state == State.Approach ? flat.magnitude : 0f;
            rig.grounded = true;
        }

        Vector3 baseScale = Vector3.one;

        void UpdateApproach(Vector3 toPlayer, float dist, bool playerAlive, float dt)
        {
            if (!playerAlive)
            {
                velocity = Vector3.MoveTowards(velocity, Vector3.zero, 10f * dt);
                return;
            }
            FacePlayer(toPlayer, 540f, dt);
            Vector3 dir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir) * strafeSign;

            bool wantsAttack = Time.time >= nextAttackTime;
            if (wantsAttack && !hasToken && ActiveAttackers < MaxAttackers) { hasToken = true; ActiveAttackers++; }

            Vector3 desired;
            if (hasToken)
            {
                desired = dist > attackRange ? dir * moveSpeed * 1.15f : Vector3.zero;
                if (dist <= attackRange + 0.2f) { BeginAttack(); return; }
            }
            else
            {
                // 保持距离并绕圈
                float radial = Mathf.Clamp(dist - preferredDistance, -1f, 1f);
                desired = (dir * radial + side * 0.55f) * moveSpeed * 0.7f;
                strafeSwitch -= dt;
                if (strafeSwitch <= 0f) { strafeSwitch = Random.Range(1.5f, 3.5f); if (Random.value < 0.4f) strafeSign = -strafeSign; }
            }
            velocity = Vector3.MoveTowards(velocity, desired, 18f * dt);
        }

        void BeginAttack()
        {
            SetState(State.Windup);
            velocity = Vector3.zero;
            scanner.Begin();
            telegraphed = false;
            rig.Play(attack.clip, 1f, 0.08f);
        }

        void UpdateAttack(Vector3 toPlayer, float dist, float dt)
        {
            var clip = attack.clip;
            float t = rig.ActionTime;
            bool before = t < clip.HitStart;

            if (before) FacePlayer(toPlayer, kind == EnemyKind.Brute ? 200f : 420f, dt);

            // 红光预警：蓄力阶段越来越亮
            if (flash)
            {
                float k = before ? Mathf.Clamp01(t / clip.HitStart) : Mathf.Clamp01(1f - (t - clip.HitStart) / 0.2f);
                flash.SetGlow(telegraphColor * (k * k));
            }
            if (!telegraphed && kind == EnemyKind.Brute && t > 0.2f)
            {
                telegraphed = true;
                FX.Telegraph(transform.position + transform.forward * 0.6f, attack.aoeRadius, clip.HitStart - 0.2f);
            }

            if (t >= attack.lungeStart && t <= attack.lungeEnd)
            {
                bool close = dist < 0.9f;
                velocity = close ? Vector3.zero : transform.forward * attack.lungeSpeed;
            }
            else velocity = Vector3.MoveTowards(velocity, Vector3.zero, 25f * dt);

            if (rig.InHitWindow)
            {
                if (t - clip.HitStart < Time.deltaTime * 1.5f) ProceduralAudio.Play(Sfx.Whoosh, 0.5f, 0.2f);
                Vector3 p; float r;
                if (attack.aoeRadius > 0f)
                {
                    p = transform.position + transform.forward * 0.6f + Vector3.up * 0.5f; r = attack.aoeRadius;
                    if (t - clip.HitStart < Time.deltaTime * 1.5f) { FX.Dust(p, 18); ThirdPersonCamera.Shake(0.35f); ProceduralAudio.Play(Sfx.Heavy, 0.7f); }
                }
                else
                {
                    var bone = rig.GetBone(clip.HitBone);
                    p = bone ? bone.position : transform.position + transform.forward + Vector3.up * 1.3f; r = attack.radius;
                }
                scanner.Scan(p, r, hits);
                foreach (var h in hits) Combat.Deal(transform, h, attack, Vector3.Lerp(p, h.transform.position + Vector3.up * 1.1f, 0.5f));
            }

            if (!rig.IsPlaying(clip))
            {
                if (flash) flash.SetGlow(Color.black);
                ReleaseToken();
                nextAttackTime = Time.time + (kind == EnemyKind.Brute ? Random.Range(1.6f, 2.6f) : Random.Range(1.4f, 3.0f));
                SetState(State.Recover);
            }
        }

        void FacePlayer(Vector3 toPlayer, float degPerSec, float dt)
        {
            if (toPlayer.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toPlayer), degPerSec * dt);
        }

        Vector3 Separation()
        {
            Vector3 push = Vector3.zero;
            foreach (var e in All)
            {
                if (e == this || e.IsDead) continue;
                Vector3 d = transform.position - e.transform.position; d.y = 0;
                float m = d.magnitude;
                if (m < 1.4f && m > 0.001f) push += d / m * (1.4f - m);
            }
            return push;
        }

        void ReleaseToken()
        {
            if (!hasToken) return;
            hasToken = false;
            ActiveAttackers = Mathf.Max(0, ActiveAttackers - 1);
        }

        void OnDamaged(DamageInfo info)
        {
            if (flash) flash.Flash(0.1f);
            if (health.IsDead) return;

            bool armored = kind == EnemyKind.Brute && state == State.Windup && !info.heavy;
            float kbScale = kind == EnemyKind.Brute ? 0.35f : 1f;
            knock = info.direction * info.knockback * (armored ? 0.15f : kbScale);
            if (armored) return; // 霸体：只闪白不硬直

            if (flash) flash.SetGlow(Color.black);
            ReleaseToken();
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.8f);
            SetState(State.Stagger);
            rig.Play(info.heavy || info.knockback >= 7f ? PoseLibrary.Knockback : PoseLibrary.Hit, 1f, 0.03f);
            if (info.direction.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-info.direction);
        }

        void OnDied()
        {
            ReleaseToken();
            if (flash) flash.SetGlow(Color.black);
            SetState(State.Dead);
            baseScale = transform.localScale;
            rig.Play(PoseLibrary.Death, 1f, 0.05f, hold: true);
            ProceduralAudio.Play(Sfx.EnemyDeath, 0.8f);
            FX.Smoke(transform.position + Vector3.up, 20);
            cc.enabled = false;
            All.Remove(this);
            GameManager.Instance?.OnEnemyDied(this);
        }
    }
}
