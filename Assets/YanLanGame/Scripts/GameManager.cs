using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace YanLanGame
{
    /// <summary>游戏流程：标题 → 三波影分身（第三波有首领“影岚”）→ 胜利 / 败北 → 重开。</summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("引用")]
        public PlayerController player;
        public ThirdPersonCamera gameCamera;
        public EnemyAI gruntPrefab;
        public EnemyAI brutePrefab;
        [Header("场地")]
        public float spawnRadius = 9f;
        public float waveHeal = 30f;

        enum Phase { Title, Playing, Between, Won, Lost }
        Phase phase = Phase.Title;
        bool paused;

        GameHUD hud;
        int wave;           // 1..3
        int aliveCount, pendingSpawns;
        int kills, maxCombo;
        float startTime, endTime;

        struct WaveDef { public int grunts; public int brutes; public string title; public string sub; }
        readonly WaveDef[] waves =
        {
            new WaveDef { grunts = 3, brutes = 0, title = "第一波", sub = "影分身来袭" },
            new WaveDef { grunts = 5, brutes = 0, title = "第二波", sub = "影子越来越多了" },
            new WaveDef { grunts = 3, brutes = 1, title = "最终波", sub = "首领 · 影岚 现身 —— 它蓄力时有霸体，用崩掌破防，或者翻滚躲开" },
        };

        void Awake()
        {
            Instance = this;
            TimeCtl.Reset();
            EnemyAI.ResetStatics();
            if (FindAnyObjectByType<ProceduralAudio>() == null) gameObject.AddComponent<ProceduralAudio>();
            if (FindAnyObjectByType<FX>() == null) new GameObject("FX").AddComponent<FX>();
            hud = gameObject.AddComponent<GameHUD>();
            hud.Build();
        }

        void Start()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (gameCamera == null) gameCamera = FindAnyObjectByType<ThirdPersonCamera>();
            player.SetControllable(false);
            hud.ShowTitle(true);
            hud.SetWave("");
            ProceduralAudio.Instance?.PlayMusic(true);
            ProceduralAudio.Instance?.SetMusicDuck(0.6f);
            if (Keyboard.current == null && Gamepad.current == null)
                Debug.LogWarning("[YanLan] 没有检测到 Input System 设备。请在 Project Settings > Player > Active Input Handling 选择 \"Input System Package (New)\" 或 \"Both\"。");
        }

        bool ConfirmPressed()
        {
            var kb = Keyboard.current; var ms = Mouse.current; var gp = Gamepad.current;
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (ms != null && ms.leftButton.wasPressedThisFrame)
                || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame));
        }

        void Update()
        {
            TimeCtl.Tick();
            var kb = Keyboard.current; var gp = Gamepad.current;

            switch (phase)
            {
                case Phase.Title:
                    if (ConfirmPressed()) BeginGame();
                    break;
                case Phase.Playing:
                case Phase.Between:
                    bool pausePressed = (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasPressedThisFrame);
                    if (pausePressed) SetPaused(!paused);
                    if (paused && kb != null && kb.rKey.wasPressedThisFrame) Restart();
                    if (player.ComboHits > maxCombo) maxCombo = player.ComboHits;
                    break;
                case Phase.Won:
                case Phase.Lost:
                    if (Time.unscaledTime - endTime > 1.2f &&
                        ((kb != null && (kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) || (gp != null && gp.buttonSouth.wasPressedThisFrame)))
                        Restart();
                    break;
            }

            hud.Tick(player);
            if (phase == Phase.Playing || phase == Phase.Between)
            {
                int left = aliveCount + pendingSpawns;
                hud.SetWave($"第 {wave} / {waves.Length} 波    剩余影分身  {left}");
            }
        }

        void BeginGame()
        {
            hud.ShowTitle(false);
            ProceduralAudio.Instance?.SetMusicDuck(1f);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (gameCamera) { gameCamera.inputEnabled = true; gameCamera.SnapBehind(); }
            player.SetControllable(true);
            startTime = Time.time;
            phase = Phase.Between;
            StartCoroutine(StartWave(1));
        }

        IEnumerator StartWave(int index)
        {
            wave = index;
            var def = waves[index - 1];
            phase = Phase.Between;
            yield return new WaitForSeconds(0.6f);
            hud.Banner(def.title, def.sub, 2.6f);
            ProceduralAudio.Play(Sfx.Gong, 0.9f, 0f);
            pendingSpawns = def.grunts + def.brutes;
            yield return new WaitForSeconds(1.2f);
            phase = Phase.Playing;

            int total = def.grunts + def.brutes;
            float baseAngle = Random.Range(0f, 360f);
            int n = 0;
            for (int b = 0; b < def.brutes; b++) { Spawn(brutePrefab, baseAngle + 360f * n / total); n++; yield return new WaitForSeconds(0.5f); }
            for (int g = 0; g < def.grunts; g++) { Spawn(gruntPrefab, baseAngle + 360f * n / total); n++; yield return new WaitForSeconds(0.45f); }
        }

        void Spawn(EnemyAI prefab, float angleDeg)
        {
            pendingSpawns = Mathf.Max(0, pendingSpawns - 1);
            if (prefab == null) return;
            // 尽量刷在玩家视野前方的半圆上，且远离玩家
            Vector3 center = Vector3.zero;
            Vector3 pos = center + Quaternion.Euler(0, angleDeg, 0) * Vector3.forward * spawnRadius;
            if (player && Vector3.Distance(pos, player.transform.position) < 4f)
                pos = center - (player.transform.position - center).normalized * spawnRadius;
            pos.y = 0.05f;
            Vector3 look = (player ? player.transform.position : Vector3.zero) - pos; look.y = 0;
            var e = Instantiate(prefab, pos, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
            e.gameObject.SetActive(true);
            aliveCount++;
        }

        public void OnEnemyDied(EnemyAI e)
        {
            aliveCount = Mathf.Max(0, aliveCount - 1);
            kills++;
            if (phase != Phase.Playing) return;
            if (aliveCount == 0 && pendingSpawns == 0)
            {
                if (wave >= waves.Length) StartCoroutine(Victory());
                else StartCoroutine(WaveCleared());
            }
        }

        IEnumerator WaveCleared()
        {
            phase = Phase.Between;
            TimeCtl.SlowMo(0.3f, 0.6f);
            yield return new WaitForSecondsRealtime(0.7f);
            hud.Banner("击破！", $"气血恢复 {waveHeal:0}", 1.8f);
            player.Health.Heal(waveHeal);
            yield return new WaitForSeconds(1.6f);
            StartCoroutine(StartWave(wave + 1));
        }

        IEnumerator Victory()
        {
            phase = Phase.Won;
            TimeCtl.SlowMo(0.25f, 1.0f);
            ThirdPersonCamera.Kick(6f);
            yield return new WaitForSecondsRealtime(1.0f);
            player.Celebrate();
            ProceduralAudio.Play(Sfx.Win, 1f, 0f);
            ProceduralAudio.Instance?.SetMusicDuck(0.5f);
            yield return new WaitForSecondsRealtime(1.2f);
            endTime = Time.unscaledTime;
            float t = Time.time - startTime;
            hud.ShowEnd(true, $"用时 {Mathf.FloorToInt(t / 60)}:{Mathf.FloorToInt(t % 60):00}    击破 {kills}    最高连击 {maxCombo}");
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        public void OnPlayerDied()
        {
            if (phase == Phase.Won || phase == Phase.Lost) return;
            StopAllCoroutines();
            phase = Phase.Lost;
            StartCoroutine(Defeat());
        }

        IEnumerator Defeat()
        {
            TimeCtl.SlowMo(0.3f, 1.2f);
            ProceduralAudio.Instance?.SetMusicDuck(0.3f);
            yield return new WaitForSecondsRealtime(1.0f);
            ProceduralAudio.Play(Sfx.Lose, 1f, 0f);
            yield return new WaitForSecondsRealtime(0.8f);
            endTime = Time.unscaledTime;
            hud.ShowEnd(false, $"止步第 {wave} 波    击破 {kills}    最高连击 {maxCombo}\n提示：敌人身上红光最亮时就是出手瞬间，按 Shift 翻滚");
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        void SetPaused(bool p)
        {
            paused = p;
            TimeCtl.Paused = p;
            hud.ShowPause(p);
            Cursor.lockState = p ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = p;
            ProceduralAudio.Instance?.SetMusicDuck(p ? 0.35f : 1f);
        }

        void Restart()
        {
            TimeCtl.Reset();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus && phase == Phase.Playing && !paused) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }
    }
}
