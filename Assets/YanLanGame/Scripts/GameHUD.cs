using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YanLanGame
{
    /// <summary>运行时用代码搭建的 uGUI 界面：血条、气槽、连击数、波次、横幅、标题 / 暂停 / 结算面板、敌人头顶血条。</summary>
    public class GameHUD : MonoBehaviour
    {
        // 美术规范调色板：墨黑 / 朱漆红 / 玉青 / 宣纸白 / 影紫
        public static readonly Color Ink = new Color(0.06f, 0.05f, 0.07f, 0.85f);
        public static readonly Color Lacquer = new Color(0.82f, 0.17f, 0.12f);
        public static readonly Color Jade = new Color(0.45f, 0.95f, 1f);
        public static readonly Color Paper = new Color(0.96f, 0.91f, 0.8f);
        public static readonly Color ShadowPurple = new Color(0.62f, 0.3f, 0.95f);

        Font font;
        RectTransform root;
        RectTransform hpFill, hpTrail, enFill;
        Text energyHint, waveText, comboNum, comboLabel, banner, bannerSub, help;
        GameObject titlePanel, pausePanel, endPanel;
        Text endTitle, endBody;
        CanvasGroup bannerGroup;
        float bannerUntil, bannerStart;
        float hpTrailFrac = 1f;
        float comboPunch;
        int lastCombo;
        readonly List<RectTransform> enemyBars = new List<RectTransform>();
        readonly List<RectTransform> enemyFills = new List<RectTransform>();

        public void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasGO = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            root = canvasGO.GetComponent<RectTransform>();

            // 左上：头像名 + 血条 + 气槽
            var hpBox = Rect("PlayerBox", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -40), new Vector2(560, 110), new Vector2(0, 1));
            Label(hpBox, "燕  岚", 34, Paper, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(300, 44));
            var hpBg = Rect("HPBg", hpBox, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -48), new Vector2(520, 26), new Vector2(0, 1));
            Img(hpBg, Ink);
            hpTrail = Fill(hpBg, Paper * 0.9f);
            hpFill = Fill(hpBg, Lacquer);
            var enBg = Rect("ENBg", hpBox, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -82), new Vector2(360, 14), new Vector2(0, 1));
            Img(enBg, Ink);
            enFill = Fill(enBg, Jade);
            energyHint = Label(hpBox, "气满！按 Q / RB 释放【燕旋风】", 22, Jade, TextAnchor.MiddleLeft, new Vector2(372, -74), new Vector2(420, 30));

            // 顶部中间：波次
            waveText = Label(root, "", 30, Paper, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(900, 50), new Vector2(0.5f, 1), new Vector2(0, -50));

            // 右侧：连击
            comboNum = Label(root, "", 110, Paper, TextAnchor.MiddleRight, Vector2.zero, new Vector2(400, 130), new Vector2(1, 0.62f), new Vector2(-70, 0));
            comboLabel = Label(root, "", 34, Jade, TextAnchor.MiddleRight, Vector2.zero, new Vector2(400, 50), new Vector2(1, 0.62f), new Vector2(-74, -80));

            // 中央横幅
            var bannerRT = Rect("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(1400, 220), new Vector2(0.5f, 0.5f));
            bannerGroup = bannerRT.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            banner = Label(bannerRT, "", 96, Paper, TextAnchor.MiddleCenter, new Vector2(0, 30), new Vector2(1400, 130), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            bannerSub = Label(bannerRT, "", 32, Jade, TextAnchor.MiddleCenter, new Vector2(0, -55), new Vector2(1400, 50), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);

            // 左下：操作说明
            help = Label(root, "WASD 移动   鼠标 视角   左键/J 连击   右键/K 崩掌   Shift/L 翻滚   空格 跳跃（空中：左键飞拳 / 右键飞脚）   Q 燕旋风   Esc 暂停",
                20, new Color(Paper.r, Paper.g, Paper.b, 0.75f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(1500, 40), new Vector2(0, 0), new Vector2(40, 30), pivot: new Vector2(0, 0));

            // 面板
            titlePanel = Panel("Title", 0.55f);
            Label(titlePanel.transform, "燕岚 · 影斗", 140, Paper, TextAnchor.MiddleCenter, new Vector2(0, 150), new Vector2(1600, 200), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            Label(titlePanel.transform, "击败三波影分身，守住断崖擂台", 36, Jade, TextAnchor.MiddleCenter, new Vector2(0, 30), new Vector2(1600, 60), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            var press = Label(titlePanel.transform, "按 Enter / 鼠标左键 / 手柄 A 开始", 34, Paper, TextAnchor.MiddleCenter, new Vector2(0, -120), new Vector2(1600, 60), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            press.gameObject.AddComponent<Blink>();
            Label(titlePanel.transform, "连段：左键 ×3（刺拳 → 直拳 → 回旋踢），任意时机接右键崩掌；被红光蓄力的敌人攻击前翻滚可无伤躲避。",
                24, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, new Vector2(0, -220), new Vector2(1600, 50), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);

            pausePanel = Panel("Pause", 0.6f);
            Label(pausePanel.transform, "暂  停", 110, Paper, TextAnchor.MiddleCenter, new Vector2(0, 60), new Vector2(1200, 160), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            Label(pausePanel.transform, "Esc 继续    R 重新开始", 34, Jade, TextAnchor.MiddleCenter, new Vector2(0, -60), new Vector2(1200, 60), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            pausePanel.SetActive(false);

            endPanel = Panel("End", 0.6f);
            endTitle = Label(endPanel.transform, "", 130, Paper, TextAnchor.MiddleCenter, new Vector2(0, 130), new Vector2(1600, 180), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            endBody = Label(endPanel.transform, "", 34, Paper, TextAnchor.MiddleCenter, new Vector2(0, -40), new Vector2(1600, 160), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            var again = Label(endPanel.transform, "按 R / Enter / 手柄 A 再来一局", 34, Jade, TextAnchor.MiddleCenter, new Vector2(0, -170), new Vector2(1600, 60), new Vector2(0.5f, 0.5f), Vector2.zero, center: true);
            again.gameObject.AddComponent<Blink>();
            endPanel.SetActive(false);

        }

        // ---------------- 公共接口 ----------------
        public void ShowTitle(bool on) { titlePanel.SetActive(on); help.gameObject.SetActive(!on); }
        public void ShowPause(bool on) { pausePanel.SetActive(on); }

        public void ShowEnd(bool won, string body)
        {
            endPanel.SetActive(true);
            endTitle.text = won ? "胜  利" : "败  北";
            endTitle.color = won ? Paper : Lacquer;
            endBody.text = body;
        }

        public void Banner(string main, string sub, float seconds = 2.2f)
        {
            banner.text = main; bannerSub.text = sub;
            bannerStart = Time.unscaledTime;
            bannerUntil = Time.unscaledTime + seconds;
        }

        public void SetWave(string s) { waveText.text = s; }

        public void Tick(PlayerController player)
        {
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            if (player != null)
            {
                float hp = player.Health.Fraction;
                SetFill(hpFill, hp);
                hpTrailFrac = hp > hpTrailFrac ? hp : Mathf.MoveTowards(hpTrailFrac, hp, 0.45f * dt);
                SetFill(hpTrail, hpTrailFrac);
                SetFill(enFill, player.Energy01);
                bool full = player.Energy01 >= 1f;
                energyHint.gameObject.SetActive(full);
                if (full) energyHint.color = Color.Lerp(Jade, Color.white, 0.5f + 0.5f * Mathf.Sin(now * 8f));
                enFill.GetComponent<Image>().color = full ? Color.Lerp(Jade, Color.white, 0.5f + 0.5f * Mathf.Sin(now * 8f)) : Jade;

                int c = player.ComboHits;
                if (c != lastCombo) { if (c > lastCombo) comboPunch = 1f; lastCombo = c; }
                comboPunch = Mathf.MoveTowards(comboPunch, 0f, 5f * dt);
                bool showCombo = c >= 2;
                comboNum.gameObject.SetActive(showCombo);
                comboLabel.gameObject.SetActive(showCombo);
                if (showCombo)
                {
                    comboNum.text = c.ToString();
                    comboLabel.text = c >= 20 ? "连击 · 燕舞" : c >= 10 ? "连击 · 疾风" : "连击";
                    comboNum.color = c >= 10 ? Color.Lerp(Paper, Lacquer, 0.6f) : Paper;
                    float s = 1f + comboPunch * 0.35f;
                    comboNum.rectTransform.localScale = new Vector3(s, s, 1f);
                }
            }

            // 横幅淡入淡出
            float a = 0f;
            if (now < bannerUntil)
            {
                float into = now - bannerStart, left = bannerUntil - now;
                a = Mathf.Min(1f, into / 0.2f, left / 0.4f);
                float s = 1f + Mathf.Max(0f, 0.25f - into) * 0.8f;
                banner.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            bannerGroup.alpha = a;

            UpdateEnemyBars();
        }

        void UpdateEnemyBars()
        {
            var cam = Camera.main;
            int i = 0;
            if (cam != null)
            {
                foreach (var e in EnemyAI.All)
                {
                    if (e == null || e.IsDead) continue;
                    Vector3 head = e.transform.position + Vector3.up * (2.25f * e.transform.localScale.y);
                    Vector3 sp = cam.WorldToScreenPoint(head);
                    if (sp.z <= 0f) continue;
                    while (enemyBars.Count <= i) AddEnemyBar();
                    var bar = enemyBars[i];
                    bar.gameObject.SetActive(true);
                    Vector2 local;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out local);
                    bar.anchoredPosition = local;
                    bool brute = e.kind == EnemyKind.Brute;
                    bar.sizeDelta = new Vector2(brute ? 200 : 110, brute ? 14 : 9);
                    SetFill(enemyFills[i], e.Health.Fraction);
                    i++;
                }
            }
            for (; i < enemyBars.Count; i++) enemyBars[i].gameObject.SetActive(false);
        }

        void AddEnemyBar()
        {
            var bar = Rect("EnemyBar", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 9), new Vector2(0.5f, 0.5f));
            Img(bar, Ink);
            var f = Fill(bar, ShadowPurple);
            bar.SetAsFirstSibling();
            enemyBars.Add(bar); enemyFills.Add(f);
        }

        // ---------------- 构建工具 ----------------
        GameObject Panel(string panelName, float dark)
        {
            var rt = Rect(panelName, root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Img(rt, new Color(0.03f, 0.02f, 0.05f, dark));
            return rt.gameObject;
        }

        static RectTransform Rect(string n, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(n, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        static Image Img(RectTransform rt, Color c)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static RectTransform Fill(RectTransform parent, Color c)
        {
            var rt = Rect("Fill", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0, 0.5f));
            rt.offsetMin = new Vector2(3, 3); rt.offsetMax = new Vector2(-3, -3);
            Img(rt, c);
            return rt;
        }

        static void SetFill(RectTransform fill, float frac)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
            fill.offsetMax = new Vector2(frac > 0.001f ? -3 : 0, -3);
        }

        Text Label(Transform parent, string s, int size, Color c, TextAnchor align, Vector2 pos, Vector2 boxSize,
            Vector2? anchor = null, Vector2? anchoredPos = null, bool center = false, Vector2? pivot = null)
        {
            Vector2 an = anchor ?? new Vector2(0, 1);
            Vector2 pv = pivot ?? (center ? new Vector2(0.5f, 0.5f) : (anchor.HasValue ? an : new Vector2(0, 1)));
            var rt = Rect("Text", parent, an, an, anchoredPos.HasValue ? anchoredPos.Value + pos : pos, boxSize, pv);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.75f);
            sh.effectDistance = new Vector2(2, -2);
            return t;
        }
    }

    public class Blink : MonoBehaviour
    {
        Text t; Color baseColor;
        void Awake() { t = GetComponent<Text>(); baseColor = t.color; }
        void Update()
        {
            var c = baseColor;
            c.a *= 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f));
            t.color = c;
        }
    }
}
