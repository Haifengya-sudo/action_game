using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace YanLanGame
{
    /// <summary>
    /// 燕岚的操作：移动 / 跳跃 / 三段连击（刺拳→直拳→回旋踢）/ 重击崩掌 / 翻滚闪避（无敌帧）/ 气满释放旋风腿。
    /// 支持键鼠与手柄（新输入系统 Input System）。
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(ProcRig), typeof(Health))]
    public class PlayerController : MonoBehaviour
    {
        [Header("移动")]
        public float runSpeed = 5.6f;
        public float walkSpeed = 2.2f;
        public float acceleration = 38f;
        public float turnSpeed = 900f;
        public float gravity = -26f;
        public float jumpSpeed = 8.6f;
        [Header("闪避")]
        public float dodgeSpeed = 10.5f;
        public float dodgeCooldown = 0.12f;
        [Header("战斗")]
        public float autoAimRange = 5.5f;
        public float maxEnergy = 100f;

        enum State { Frozen, Free, Attack, Dodge, Hurt, Dead, Victory }
        State state = State.Frozen;

        CharacterController cc;
        ProcRig rig;
        HitFlash flash;
        public Health Health { get; private set; }

        Vector3 velocity;          // 水平速度
        float vy;                  // 垂直速度
        float lastGrounded = -1f;
        bool wasGrounded = true;
        Vector3 knock;

        AttackDef jab, cross, spin, heavy, special, airPunch, flyKick, current;
        bool airPunchUsed, airKickUsed;   // 每次跳跃各能用一次
        AttackDef[] chain;
        int comboStep;
        HitScanner scanner;
        readonly List<Health> hits = new List<Health>();
        float rearmAt;
        bool whooshPlayed;
        Transform aimTarget;
        Vector3 dodgeDir;
        float dodgeReadyAt;
        float graceUntil;

        // 输入缓冲
        float lightBuf = -9f, heavyBuf = -9f, dodgeBuf = -9f, jumpBuf = -9f, specialBuf = -9f;
        const float BufferTime = 0.28f;

        TrailRenderer[] trails;

        public float Energy { get; private set; }
        public float Energy01 => Energy / maxEnergy;
        public int ComboHits { get; private set; }
        public float ComboTimer { get; private set; }
        public bool IsDead => state == State.Dead;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            rig = GetComponent<ProcRig>();
            flash = GetComponent<HitFlash>();
            Health = GetComponent<Health>();
            Health.team = Team.Player;
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
            scanner = new HitScanner(transform, Team.Player);

            jab = new AttackDef { name = "刺拳", clip = PoseLibrary.Jab, damage = 8, knockback = 2.5f, radius = 0.5f, hitStop = 0.045f, shake = 0.16f, lungeSpeed = 3.5f, lungeEnd = 0.12f, energyGain = 7 };
            cross = new AttackDef { name = "直拳", clip = PoseLibrary.Cross, damage = 10, knockback = 3.2f, radius = 0.5f, hitStop = 0.055f, shake = 0.2f, lungeSpeed = 4.2f, lungeEnd = 0.14f, energyGain = 8 };
            spin = new AttackDef { name = "回旋踢", clip = PoseLibrary.SpinKick, damage = 16, knockback = 7f, radius = 0.7f, hitStop = 0.085f, shake = 0.35f, lungeSpeed = 2.5f, lungeStart = 0.08f, lungeEnd = 0.3f, energyGain = 12 };
            heavy = new AttackDef { name = "崩掌", clip = PoseLibrary.HeavyPalm, damage = 24, knockback = 10f, heavy = true, radius = 0.65f, hitStop = 0.12f, shake = 0.55f, lungeSpeed = 7.5f, lungeStart = 0.3f, lungeEnd = 0.46f, energyGain = 14 };
            special = new AttackDef { name = "燕旋风", clip = PoseLibrary.Whirlwind, damage = 13, knockback = 7f, heavy = true, aoeRadius = 2.7f, hitStop = 0.05f, shake = 0.4f, lungeSpeed = 1.5f, lungeStart = 0.2f, lungeEnd = 0.75f, energyGain = 0 };
            airPunch = new AttackDef { name = "飞拳", clip = PoseLibrary.AirPunch, damage = 10, knockback = 4f, radius = 0.55f, hitStop = 0.06f, shake = 0.22f, lungeSpeed = 4.5f, lungeEnd = 0.24f, energyGain = 9, air = true, hop = 2.5f };
            flyKick = new AttackDef { name = "飞脚", clip = PoseLibrary.FlyingKick, damage = 18, knockback = 9f, heavy = true, radius = 0.75f, hitStop = 0.1f, shake = 0.45f, lungeSpeed = 9f, lungeStart = 0.1f, lungeEnd = 0.52f, energyGain = 14, air = true, hop = 3f };
            chain = new[] { jab, cross, spin };
        }

        void Start()
        {
            var fx = FX.Instance;
            if (fx != null)
            {
                var c = new Color(0.45f, 0.95f, 1f);
                trails = new[]
                {
                    fx.AttachTrail(rig.GetBone("LeftHand"), c),
                    fx.AttachTrail(rig.GetBone("RightHand"), c),
                    fx.AttachTrail(rig.GetBone("RightFoot"), c, 0.16f),
                    fx.AttachTrail(rig.GetBone("LeftFoot"), c, 0.16f),
                };
            }
        }

        // ---------------- 外部控制 ----------------
        public void SetControllable(bool on)
        {
            if (state == State.Dead || state == State.Victory) return;
            state = on ? State.Free : State.Frozen;
            if (!on) { velocity = Vector3.zero; rig.Stop(); }
        }

        public void Celebrate()
        {
            if (state == State.Dead) return;
            state = State.Victory;
            velocity = Vector3.zero;
            Health.invulnerable = true;
            SetTrails(false);
            rig.Play(PoseLibrary.Victory, 1f, 0.2f, hold: true);
        }

        // ---------------- 输入 ----------------
        Vector2 ReadMove()
        {
            Vector2 v = Vector2.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1;
            }
            var gp = Gamepad.current;
            if (gp != null)
            {
                var s = gp.leftStick.ReadValue();
                if (s.magnitude > 0.15f && s.sqrMagnitude > v.sqrMagnitude) v = s;
            }
            return Vector2.ClampMagnitude(v, 1f);
        }

        bool WalkHeld()
        {
            var kb = Keyboard.current;
            return kb != null && (kb.leftCtrlKey.isPressed || kb.leftAltKey.isPressed);
        }

        void PollButtons()
        {
            var kb = Keyboard.current; var ms = Mouse.current; var gp = Gamepad.current;
            float now = Time.unscaledTime;
            if ((ms != null && ms.leftButton.wasPressedThisFrame) || (kb != null && kb.jKey.wasPressedThisFrame) || (gp != null && gp.buttonWest.wasPressedThisFrame)) lightBuf = now;
            if ((ms != null && ms.rightButton.wasPressedThisFrame) || (kb != null && kb.kKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame)) heavyBuf = now;
            if ((kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame)) || (gp != null && gp.buttonEast.wasPressedThisFrame)) dodgeBuf = now;
            if ((kb != null && kb.spaceKey.wasPressedThisFrame) || (gp != null && gp.buttonSouth.wasPressedThisFrame)) jumpBuf = now;
            if ((kb != null && (kb.qKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame)) || (gp != null && (gp.rightShoulder.wasPressedThisFrame || gp.rightTrigger.wasPressedThisFrame))) specialBuf = now;
        }

        static bool Take(ref float buf)
        {
            if (Time.unscaledTime - buf <= BufferTime) { buf = -9f; return true; }
            return false;
        }
        static bool Has(float buf) => Time.unscaledTime - buf <= BufferTime;

        Vector3 CameraRelative(Vector2 m)
        {
            var cam = Camera.main;
            Vector3 f = cam ? cam.transform.forward : Vector3.forward;
            Vector3 r = cam ? cam.transform.right : Vector3.right;
            f.y = 0; r.y = 0; f.Normalize(); r.Normalize();
            return f * m.y + r * m.x;
        }

        // ---------------- 主循环 ----------------
        void Update()
        {
            if (Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            if (state != State.Frozen && state != State.Dead && state != State.Victory) PollButtons();

            bool grounded = cc.isGrounded;
            if (grounded) { lastGrounded = Time.time; if (state != State.Attack) airPunchUsed = airKickUsed = false; }
            if (grounded && !wasGrounded && vy < -6f) { FX.Dust(transform.position, 6); ProceduralAudio.Play(Sfx.Land, 0.6f); }
            wasGrounded = grounded;

            Vector2 move = (state == State.Frozen || state == State.Dead || state == State.Victory) ? Vector2.zero : ReadMove();
            Vector3 wish = CameraRelative(move);

            switch (state)
            {
                case State.Frozen:
                case State.Victory:
                    velocity = Vector3.MoveTowards(velocity, Vector3.zero, acceleration * dt);
                    break;
                case State.Free: UpdateFree(wish, move.magnitude, grounded, dt); break;
                case State.Attack: UpdateAttack(wish, dt); break;
                case State.Dodge: UpdateDodge(wish, dt); break;
                case State.Hurt:
                    velocity = Vector3.MoveTowards(velocity, Vector3.zero, acceleration * dt);
                    if (!rig.IsBusy) state = State.Free;
                    break;
                case State.Dead:
                    velocity = Vector3.MoveTowards(velocity, Vector3.zero, 20f * dt);
                    break;
            }

            // 重力与击退
            if (grounded && vy < 0f) vy = -2f;
            vy += gravity * dt;
            knock = Vector3.MoveTowards(knock, Vector3.zero, 14f * dt);
            Vector3 motion = (velocity + knock) * dt + Vector3.up * vy * dt;
            if (cc.enabled) cc.Move(motion);

            // 掉出场地保护
            if (transform.position.y < -12f) { cc.enabled = false; transform.position = new Vector3(0, 0.5f, 0); cc.enabled = true; vy = 0; }

            Vector3 flat = velocity; flat.y = 0;
            rig.moveSpeed = state == State.Free ? flat.magnitude : 0f;
            rig.grounded = grounded || Time.time - lastGrounded < 0.1f;

            Health.invulnerable = state == State.Victory || Time.time < graceUntil ||
                                  (state == State.Dodge && rig.InIFrames) ||
                                  (state == State.Attack && current == special);

            if (ComboTimer > 0f) { ComboTimer -= dt; if (ComboTimer <= 0f) ComboHits = 0; }
        }

        void UpdateFree(Vector3 wish, float mag, bool grounded, float dt)
        {
            float speed = (WalkHeld() ? walkSpeed : runSpeed) * Mathf.Clamp01(mag * 1.2f);
            Vector3 desired = wish.sqrMagnitude > 0.0001f ? wish.normalized * speed : Vector3.zero;
            velocity = Vector3.MoveTowards(velocity, desired, acceleration * dt);
            if (wish.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(wish), turnSpeed * dt);

            bool canGround = grounded || Time.time - lastGrounded < 0.12f;
            if (canGround && Take(ref jumpBuf))
            {
                vy = jumpSpeed; lastGrounded = -1f;
                ProceduralAudio.Play(Sfx.Jump, 0.7f);
                FX.Dust(transform.position, 5);
                return;
            }
            if (Has(dodgeBuf) && Time.time >= dodgeReadyAt && canGround) { dodgeBuf = -9f; StartDodge(wish); return; }
            if (!grounded)
            {
                // 空中：左键飞拳 / 右键飞脚（每次跳跃各一次）
                if (!airPunchUsed && Take(ref lightBuf)) { airPunchUsed = true; StartAttack(airPunch, wish); }
                else if (!airKickUsed && Take(ref heavyBuf)) { airKickUsed = true; StartAttack(flyKick, wish); }
                return;
            }
            if (Has(specialBuf) && Energy >= maxEnergy) { specialBuf = -9f; StartSpecial(); return; }
            if (Take(ref heavyBuf)) { StartAttack(heavy, wish); return; }
            if (Take(ref lightBuf)) { comboStep = 0; StartAttack(chain[0], wish); }
        }

        void StartAttack(AttackDef atk, Vector3 wish)
        {
            current = atk;
            state = State.Attack;
            scanner.Begin();
            whooshPlayed = false;
            rearmAt = 0f;
            velocity *= 0.3f;
            if (atk.air) vy = Mathf.Max(vy, atk.hop);
            aimTarget = FindAimTarget(wish);
            if (aimTarget == null && wish.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(wish);
            rig.Play(atk.clip, atk.speed, 0.05f);
        }

        void StartSpecial()
        {
            Energy = 0f;
            FX.EnergyBurst(transform.position);
            ProceduralAudio.Play(Sfx.Special, 1f, 0f);
            TimeCtl.SlowMo(0.45f, 0.25f);
            ThirdPersonCamera.Kick(8f);
            StartAttack(special, Vector3.zero);
        }

        Transform FindAimTarget(Vector3 wish)
        {
            Vector3 refDir = wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward;
            Transform best = null; float bestScore = float.MaxValue;
            foreach (var e in EnemyAI.All)
            {
                if (e == null || e.IsDead) continue;
                Vector3 d = e.transform.position - transform.position; d.y = 0;
                float dist = d.magnitude;
                if (dist > autoAimRange) continue;
                float ang = Vector3.Angle(refDir, d);
                if (ang > 110f && dist > 1.6f) continue;
                float score = dist + ang * 0.03f;
                if (score < bestScore) { bestScore = score; best = e.transform; }
            }
            return best;
        }

        void UpdateAttack(Vector3 wish, float dt)
        {
            var clip = current.clip;
            float t = rig.ActionTime;

            // 朝向目标（判定开始前）
            if (aimTarget != null && (!clip.HasHit || t < clip.HitStart))
            {
                Vector3 d = aimTarget.position - transform.position; d.y = 0;
                if (d.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 1400f * dt);
            }

            // 前冲
            if (t >= current.lungeStart && t <= current.lungeEnd)
            {
                float stopDist = 1.05f;
                bool close = aimTarget != null && Vector3.Distance(Flat(aimTarget.position), Flat(transform.position)) < stopDist;
                velocity = close ? Vector3.zero : transform.forward * current.lungeSpeed;
            }
            else velocity = Vector3.MoveTowards(velocity, Vector3.zero, 30f * dt);

            // 破风声 + 拖尾
            if (clip.HasHit)
            {
                if (!whooshPlayed && t >= clip.HitStart - 0.05f) { whooshPlayed = true; ProceduralAudio.Play(Sfx.Whoosh, current.heavy ? 0.9f : 0.6f, 0.15f); }
                SetTrails(t >= clip.HitStart - 0.06f && t <= clip.HitEnd + 0.05f);
            }

            // 判定
            if (rig.InHitWindow)
            {
                if (current.aoeRadius > 0f && Time.time >= rearmAt) { scanner.Begin(); rearmAt = Time.time + 0.16f; }
                Vector3 p; float r;
                if (current.aoeRadius > 0f) { p = transform.position + Vector3.up * 1.0f; r = current.aoeRadius; }
                else
                {
                    var bone = rig.GetBone(clip.HitBone);
                    p = bone ? bone.position : transform.position + transform.forward * 1.0f + Vector3.up * 1.3f;
                    r = current.radius;
                }
                scanner.Scan(p, r, hits);
                foreach (var h in hits)
                {
                    Vector3 hp = h.transform.position + Vector3.up * 1.1f;
                    hp = Vector3.Lerp(hp, p, 0.5f);
                    if (Combat.Deal(transform, h, current, hp))
                    {
                        Energy = Mathf.Min(maxEnergy, Energy + current.energyGain);
                        ComboHits++;
                        ComboTimer = 2.2f;
                    }
                }
            }

            // 空中招式：落地即收招；飞拳可以接飞脚
            if (current.air)
            {
                bool onGround = cc.isGrounded;
                if (onGround && t > 0.12f)
                {
                    if (current == flyKick) { FX.Dust(transform.position, 12); ThirdPersonCamera.Shake(0.2f); ProceduralAudio.Play(Sfx.Land, 0.9f); }
                    SetTrails(false); rig.Stop(0.08f); state = State.Free; comboStep = 0;
                    return;
                }
                if (rig.PastCancel && current == airPunch && !airKickUsed && !onGround && Take(ref heavyBuf))
                {
                    airKickUsed = true; StartAttack(flyKick, wish); return;
                }
                if (!rig.IsPlaying(current.clip)) { SetTrails(false); state = State.Free; }
                return;
            }

            // 取消 / 连段
            if (rig.PastCancel)
            {
                int idx = System.Array.IndexOf(chain, current);
                if (idx >= 0 && idx < chain.Length - 1 && Take(ref lightBuf)) { comboStep = idx + 1; StartAttack(chain[comboStep], wish); return; }
                if (current != heavy && current != special && Take(ref heavyBuf)) { StartAttack(heavy, wish); return; }
                if (Has(specialBuf) && Energy >= maxEnergy && current != special) { specialBuf = -9f; StartSpecial(); return; }
            }
            if (rig.PastHit && current != special && Has(dodgeBuf) && Time.time >= dodgeReadyAt)
            {
                dodgeBuf = -9f; SetTrails(false); StartDodge(wish); return;
            }

            if (!rig.IsPlaying(current.clip))
            {
                SetTrails(false);
                state = State.Free;
                comboStep = 0;
            }
        }

        void StartDodge(Vector3 wish)
        {
            state = State.Dodge;
            dodgeDir = wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(dodgeDir);
            rig.Play(PoseLibrary.Roll, 1f, 0.04f);
            ProceduralAudio.Play(Sfx.Roll, 0.8f);
            FX.Dust(transform.position, 6);
        }

        void UpdateDodge(Vector3 wish, float dt)
        {
            float u = Mathf.Clamp01(rig.ActionTime / PoseLibrary.Roll.Duration);
            velocity = dodgeDir * dodgeSpeed * Mathf.Lerp(1f, 0.35f, u * u);
            if (!rig.IsPlaying(PoseLibrary.Roll))
            {
                state = State.Free;
                dodgeReadyAt = Time.time + dodgeCooldown;
                velocity = dodgeDir * runSpeed * 0.8f;
                // 翻滚结束可直接接攻击
                if (Take(ref lightBuf)) { comboStep = 0; StartAttack(chain[0], wish); }
                else if (Take(ref heavyBuf)) StartAttack(heavy, wish);
            }
        }

        void OnDamaged(DamageInfo info)
        {
            if (flash) flash.Flash(0.12f);
            if (Health.IsDead) return;
            SetTrails(false);
            state = State.Hurt;
            current = null;
            velocity = Vector3.zero;
            knock = info.direction * info.knockback;
            graceUntil = Time.time + 0.55f;
            ComboHits = 0; ComboTimer = 0f;
            rig.Play(info.heavy ? PoseLibrary.Knockback : PoseLibrary.Hit, 1f, 0.04f);
            if (info.direction.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(-info.direction);
        }

        void OnDied()
        {
            state = State.Dead;
            SetTrails(false);
            rig.Play(PoseLibrary.Death, 1f, 0.06f, hold: true);
            GameManager.Instance?.OnPlayerDied();
        }

        void SetTrails(bool on)
        {
            if (trails == null) return;
            foreach (var t in trails) if (t) t.emitting = on;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
