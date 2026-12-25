using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace YanLanGame.EditorTools
{
    /// <summary>
    /// 菜单 YanLan → 一键生成竞技场场景：
    /// 配置 FBX 导入、生成材质与预制体（主角 / 影分身 / 首领影岚）、搭建“断崖擂台”场景、灯光、雾、天空盒、后处理，并保存场景。
    /// 可以重复执行（会覆盖 Generated / Prefabs / Scenes 下同名资源）。
    /// </summary>
    public static class YanLanGameBuilder
    {
        const string Root = "Assets/YanLanGame";
        const string GenDir = Root + "/Generated";
        const string PrefabDir = Root + "/Prefabs";
        const string SceneDir = Root + "/Scenes";
        const string ScenePath = SceneDir + "/YanLan_Arena.unity";

        static Shader litShader;
        static bool urp;

        // FBX 里 13 个材质的原始颜色
        static readonly (string name, Color color, float smooth, float metal)[] CharacterPalette =
        {
            ("BracerDark", new Color(0.25f, 0.11f, 0.04f), 0.35f, 0.2f),
            ("FaceDark",   new Color(0.03f, 0.02f, 0.02f), 0.3f, 0f),
            ("EyeGlow",    new Color(0.55f, 0.97f, 1.0f), 0.6f, 0f),
            ("Jacket",     new Color(0.02f, 0.20f, 0.22f), 0.22f, 0f),
            ("Bracer",     new Color(0.55f, 0.28f, 0.12f), 0.45f, 0.35f),
            ("Wraps",      new Color(0.85f, 0.85f, 0.82f), 0.1f, 0f),
            ("Shoes",      new Color(0.03f, 0.03f, 0.03f), 0.45f, 0f),
            ("Pants",      new Color(0.30f, 0.30f, 0.32f), 0.15f, 0f),
            ("Brow",       new Color(0.12f, 0.005f, 0.01f), 0.2f, 0f),
            ("Hair",       new Color(0.42f, 0.02f, 0.03f), 0.38f, 0f),
            ("Vest",       new Color(0.02f, 0.02f, 0.025f), 0.3f, 0f),
            ("Skin",       new Color(0.85f, 0.58f, 0.45f), 0.32f, 0f),
            ("Belt",       new Color(0.60f, 0.04f, 0.04f), 0.3f, 0f),
        };

        [MenuItem("YanLan/一键生成竞技场场景 (Build Arena Scene)", priority = 0)]
        public static void BuildAllMenu() { BuildAll(true); }

        /// <summary>生成全部资源与场景。interactive=false 用于命令行 / CI（不弹窗）。返回场景路径，失败返回 null。</summary>
        public static string BuildAll(bool interactive)
        {
            if (interactive && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;

            try
            {
                EditorUtility.DisplayProgressBar("YanLan", "准备资源…", 0.05f);
                EnsureFolder(GenDir); EnsureFolder(PrefabDir); EnsureFolder(SceneDir);

                ProjectBootstrap.EnsureUrp();
                litShader = Shader.Find("Universal Render Pipeline/Lit");
                urp = litShader != null && GraphicsSettings.defaultRenderPipeline != null;
                if (!urp) litShader = Shader.Find("Standard");

                string fbxPath = FindModelPath();
                if (fbxPath == null)
                {
                    const string msg = "找不到 YanLan_Unity.fbx。请把模型放进 Assets/YanLanGame/Models/。";
                    if (interactive && !Application.isBatchMode) EditorUtility.DisplayDialog("YanLan", msg, "好");
                    Debug.LogError("[YanLan] " + msg);
                    return null;
                }
                ConfigureImporter(fbxPath);
                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);

                EditorUtility.DisplayProgressBar("YanLan", "生成材质…", 0.2f);
                var playerMats = MakeCharacterMaterials("Player", c => c, Color.black, new Color(0.55f, 0.97f, 1f) * 3.5f);
                var shadowMats = MakeCharacterMaterials("Shadow", ShadowTint, Color.black, new Color(1f, 0.12f, 0.35f) * 5f);
                var bruteMats = MakeCharacterMaterials("Brute", BruteTint, Color.black, new Color(1f, 0.45f, 0.05f) * 6f);

                EditorUtility.DisplayProgressBar("YanLan", "生成预制体…", 0.35f);
                var grunt = BuildEnemyPrefab("Shadow_Grunt", modelAsset, shadowMats, EnemyKind.Grunt);
                var brute = BuildEnemyPrefab("Shadow_Brute_YingLan", modelAsset, bruteMats, EnemyKind.Brute);
                var playerPrefab = BuildPlayerPrefab(modelAsset, playerMats);

                EditorUtility.DisplayProgressBar("YanLan", "搭建场景…", 0.55f);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var sun = BuildLighting();
                BuildArena();
                BuildBackdrop();

                var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
                player.transform.position = new Vector3(0f, 0.02f, -6f);
                player.transform.rotation = Quaternion.identity;

                var camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
                var cam = camGO.AddComponent<Camera>();
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 500f; cam.fieldOfView = 58f;
                cam.allowHDR = true;
                camGO.AddComponent<AudioListener>();
                camGO.transform.position = new Vector3(0f, 3f, -11.5f);
                camGO.transform.rotation = Quaternion.Euler(14f, 0f, 0f);
                var tpc = camGO.AddComponent<ThirdPersonCamera>();
                tpc.target = player.transform;

                var fxGO = new GameObject("FX");
                var fx = fxGO.AddComponent<FX>();
                fx.additiveMaterial = MakeFxMaterial("FX_Additive", "Legacy Shaders/Particles/Additive");
                fx.alphaMaterial = MakeFxMaterial("FX_Alpha", "Sprites/Default");

                var gmGO = new GameObject("GameManager");
                var gm = gmGO.AddComponent<GameManager>();
                gm.player = player.GetComponent<PlayerController>();
                gm.gameCamera = tpc;
                gm.gruntPrefab = grunt.GetComponent<EnemyAI>();
                gm.brutePrefab = brute.GetComponent<EnemyAI>();
                gmGO.AddComponent<ProceduralAudio>();

                EditorUtility.DisplayProgressBar("YanLan", "后处理…", 0.8f);
                if (urp) SetupUrpPostProcessing(camGO);
                RenderSettings.sun = sun;

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddSceneToBuild(ScenePath);
                AssetDatabase.SaveAssets();

                Selection.activeGameObject = player;
                SceneView.lastActiveSceneView?.FrameSelected();
                Debug.Log($"[YanLan] 场景已生成：{ScenePath}（渲染管线：{(urp ? "URP" : "Built-in")}）。点击 Play 开始游戏。");
                return ScenePath;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("YanLan/打开竞技场场景 (Open Arena)", priority = 1)]
        public static void OpenScene()
        {
            if (!System.IO.File.Exists(ScenePath)) { BuildAll(true); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        // ---------------- 模型 ----------------
        static string FindModelPath()
        {
            foreach (var guid in AssetDatabase.FindAssets("YanLan_Unity t:Model"))
                return AssetDatabase.GUIDToAssetPath(guid);
            foreach (var guid in AssetDatabase.FindAssets("YanLan t:Model"))
                return AssetDatabase.GUIDToAssetPath(guid);
            return null;
        }

        static void ConfigureImporter(string path)
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) return;
            bool changed = false;
            if (mi.animationType != ModelImporterAnimationType.Generic) { mi.animationType = ModelImporterAnimationType.Generic; changed = true; }
            if (mi.importAnimation) { mi.importAnimation = false; changed = true; }
            if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; changed = true; }
            if (changed) mi.SaveAndReimport();
        }

        // ---------------- 材质 ----------------
        static Color ShadowTint(Color c)
        {
            float l = c.grayscale;
            return Color.Lerp(new Color(0.05f, 0.03f, 0.09f), new Color(0.32f, 0.2f, 0.45f), Mathf.Sqrt(l));
        }

        static Color BruteTint(Color c)
        {
            float l = c.grayscale;
            return Color.Lerp(new Color(0.07f, 0.02f, 0.02f), new Color(0.5f, 0.16f, 0.1f), Mathf.Sqrt(l));
        }

        static Dictionary<string, Material> MakeCharacterMaterials(string set, Func<Color, Color> tint, Color emission, Color eyeEmission)
        {
            var dict = new Dictionary<string, Material>();
            foreach (var p in CharacterPalette)
            {
                bool eye = p.name == "EyeGlow";
                Color baseCol = tint(p.color);
                if (eye)
                {
                    float mx = Mathf.Max(0.001f, eyeEmission.maxColorComponent);
                    baseCol = new Color(eyeEmission.r / mx, eyeEmission.g / mx, eyeEmission.b / mx);
                }
                dict[p.name] = MakeLit($"{set}_{p.name}", baseCol, p.smooth, p.metal, eye ? eyeEmission : emission);
            }
            return dict;
        }

        static Material MakeLit(string matName, Color color, float smooth, float metal, Color emission)
        {
            string path = $"{GenDir}/{matName}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(litShader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = litShader;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MakeFxMaterial(string matName, string shaderName)
        {
            string path = $"{GenDir}/{matName}.mat";
            var sh = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------------- 角色 ----------------
        static GameObject BuildCharacter(string goName, GameObject modelAsset, Dictionary<string, Material> mats, float scale)
        {
            var root = new GameObject(goName);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;

            var keys = mats.Keys.OrderByDescending(k => k.Length).ToArray();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    string n = shared[i] != null ? shared[i].name : "";
                    string key = keys.FirstOrDefault(k => n.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
                    shared[i] = key != null ? mats[key] : mats["Jacket"];
                }
                r.sharedMaterials = shared;
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            root.transform.localScale = Vector3.one * scale;
            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.height = 1.9f;
            cc.radius = 0.32f;
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.04f;
            cc.slopeLimit = 50f;

            var rig = root.AddComponent<ProcRig>();
            rig.model = model.transform;
            root.AddComponent<Health>();
            root.AddComponent<HitFlash>();
            return root;
        }

        static GameObject BuildPlayerPrefab(GameObject modelAsset, Dictionary<string, Material> mats)
        {
            var go = BuildCharacter("YanLan_Player", modelAsset, mats, 1f);
            go.tag = "Player";
            var h = go.GetComponent<Health>();
            h.team = Team.Player;
            h.maxHealth = 120f;
            go.AddComponent<PlayerController>();
            return SavePrefab(go, $"{PrefabDir}/YanLan_Player.prefab");
        }

        static GameObject BuildEnemyPrefab(string goName, GameObject modelAsset, Dictionary<string, Material> mats, EnemyKind kind)
        {
            bool brute = kind == EnemyKind.Brute;
            var go = BuildCharacter(goName, modelAsset, mats, brute ? 1.32f : 0.96f);
            var h = go.GetComponent<Health>();
            h.team = Team.Enemy;
            h.maxHealth = brute ? 280f : 45f;
            var ai = go.AddComponent<EnemyAI>();
            ai.kind = kind;
            if (brute)
            {
                ai.moveSpeed = 2.6f; ai.attackRange = 2.3f; ai.preferredDistance = 3.8f; ai.damage = 26f;
                ai.telegraphColor = new Color(3f, 0.9f, 0.1f);
            }
            else
            {
                ai.moveSpeed = 3.4f; ai.attackRange = 1.7f; ai.preferredDistance = 2.8f; ai.damage = 10f;
                ai.telegraphColor = new Color(2.6f, 0.2f, 0.25f);
            }
            return SavePrefab(go, $"{PrefabDir}/{goName}.prefab");
        }

        static GameObject SavePrefab(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------------- 灯光与环境 ----------------
        static Light BuildLighting()
        {
            var sunGO = new GameObject("Sun (夕阳)");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.8f, 0.6f);
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGO.transform.rotation = Quaternion.Euler(34f, -55f, 0f);

            var fill = new GameObject("Rim Light (冷色轮廓光)").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.55f, 0.6f, 1f);
            fill.intensity = 0.45f;
            fill.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(20f, 150f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.46f, 0.64f);
            RenderSettings.ambientEquatorColor = new Color(0.44f, 0.34f, 0.37f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.13f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.58f, 0.46f, 0.52f);
            RenderSettings.fogDensity = 0.011f;

            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                string path = $"{GenDir}/Sky_Dusk.mat";
                var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (sky == null) { sky = new Material(skyShader); AssetDatabase.CreateAsset(sky, path); }
                sky.SetColor("_SkyTint", new Color(0.62f, 0.42f, 0.62f));
                sky.SetColor("_GroundColor", new Color(0.4f, 0.32f, 0.38f));
                sky.SetFloat("_AtmosphereThickness", 1.45f);
                sky.SetFloat("_Exposure", 1.15f);
                sky.SetFloat("_SunSize", 0.06f);
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;
            }
            return sun;
        }

        static Material Env(string n, Color c, float smooth = 0.12f, float metal = 0f, Color? emission = null)
            => MakeLit("Env_" + n, c, smooth, metal, emission ?? Color.black);

        static GameObject Prim(PrimitiveType type, string n, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = n;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = true;
            return go;
        }

        static void BuildArena()
        {
            var stone = Env("Stone", new Color(0.37f, 0.34f, 0.33f), 0.12f);
            var stoneDark = Env("StoneDark", new Color(0.2f, 0.18f, 0.2f), 0.08f);
            var inlay = Env("Inlay", new Color(0.46f, 0.11f, 0.08f), 0.25f);
            var gold = Env("Gold", new Color(0.78f, 0.56f, 0.2f), 0.55f, 0.65f);
            var lacquer = Env("Lacquer", new Color(0.62f, 0.09f, 0.06f), 0.4f);
            var roof = Env("Roof", new Color(0.09f, 0.08f, 0.1f), 0.3f);
            var paper = Env("LanternPaper", new Color(1f, 0.62f, 0.3f), 0.1f, 0f, new Color(1f, 0.5f, 0.2f) * 3f);

            var arena = new GameObject("Arena (断崖擂台)").transform;

            // 地面：圆柱自带的是胶囊碰撞体，换成网格碰撞体
            var floor = Prim(PrimitiveType.Cylinder, "Floor", arena, new Vector3(0, -0.5f, 0), new Vector3(30f, 0.5f, 30f), stone);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.AddComponent<MeshCollider>();
            Prim(PrimitiveType.Cylinder, "Cliff Base", arena, new Vector3(0, -7f, 0), new Vector3(31f, 6.5f, 31f), stoneDark, collider: false);
            Prim(PrimitiveType.Cylinder, "Cliff Base Lower", arena, new Vector3(0, -15f, 0), new Vector3(24f, 5f, 24f), stoneDark, collider: false);

            // 地面纹饰（多层薄圆盘）
            Prim(PrimitiveType.Cylinder, "Ring Outer", arena, new Vector3(0, 0.004f, 0), new Vector3(24f, 0.004f, 24f), inlay, collider: false);
            Prim(PrimitiveType.Cylinder, "Ring Inner", arena, new Vector3(0, 0.012f, 0), new Vector3(23f, 0.004f, 23f), stone, collider: false);
            Prim(PrimitiveType.Cylinder, "Emblem", arena, new Vector3(0, 0.02f, 0), new Vector3(5f, 0.004f, 5f), inlay, collider: false);
            Prim(PrimitiveType.Cylinder, "Emblem Inner", arena, new Vector3(0, 0.028f, 0), new Vector3(4.3f, 0.004f, 4.3f), stoneDark, collider: false);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var q = Quaternion.Euler(0, a, 0);
                Prim(PrimitiveType.Cube, "Spoke", arena, q * new Vector3(0, 0.016f, 7.2f), new Vector3(0.18f, 0.008f, 9f), inlay, q, false);
            }

            // 石栏 + 隐形边界
            int segs = 28; float rad = 15.1f;
            var walls = new GameObject("Walls").transform; walls.SetParent(arena, false);
            for (int i = 0; i < segs; i++)
            {
                float a = 360f * i / segs;
                var q = Quaternion.Euler(0, a, 0);
                float seg = 2f * Mathf.PI * rad / segs;
                Prim(PrimitiveType.Cube, "Rail", walls, q * new Vector3(0, 0.35f, rad), new Vector3(seg * 1.02f, 0.7f, 0.45f), stone, q, false);
                Prim(PrimitiveType.Cube, "Post", walls, q * new Vector3(0, 0.55f, rad), new Vector3(0.6f, 1.1f, 0.6f), stoneDark, q, false);
                Prim(PrimitiveType.Cube, "Post Cap", walls, q * new Vector3(0, 1.15f, rad), new Vector3(0.7f, 0.12f, 0.7f), gold, q, false);
                var wall = Prim(PrimitiveType.Cube, "Boundary", walls, q * new Vector3(0, 2f, rad + 0.1f), new Vector3(seg * 1.1f, 4f, 0.6f), stone, q, true);
                Object.DestroyImmediate(wall.GetComponent<MeshRenderer>());
            }

            // 朱漆柱 + 灯笼
            var pillars = new GameObject("Pillars").transform; pillars.SetParent(arena, false);
            for (int i = 0; i < 6; i++)
            {
                float a = 30f + i * 60f;
                var q = Quaternion.Euler(0, a, 0);
                Vector3 p = q * new Vector3(0, 0, 13.6f);
                Prim(PrimitiveType.Cube, "Pillar Base", pillars, p + Vector3.up * 0.25f, new Vector3(1.4f, 0.5f, 1.4f), stoneDark, q);
                Prim(PrimitiveType.Cylinder, "Pillar", pillars, p + Vector3.up * 3.5f, new Vector3(0.85f, 3.25f, 0.85f), lacquer, q);
                Prim(PrimitiveType.Cube, "Pillar Cap", pillars, p + Vector3.up * 6.85f, new Vector3(1.3f, 0.3f, 1.3f), gold, q, false);
                Prim(PrimitiveType.Cube, "Pillar Top", pillars, p + Vector3.up * 7.15f, new Vector3(1.7f, 0.3f, 1.7f), roof, q, false);
                Vector3 lp = q * new Vector3(0, 0, 12.75f) + Vector3.up * 3.2f;
                Prim(PrimitiveType.Cube, "Lantern Arm", pillars, q * new Vector3(0, 0, 13.1f) + Vector3.up * 4.05f, new Vector3(0.08f, 0.08f, 0.8f), roof, q, false);
                Prim(PrimitiveType.Sphere, "Lantern", pillars, lp, new Vector3(0.55f, 0.75f, 0.55f), paper, q, false);
                Prim(PrimitiveType.Cube, "Lantern Top", pillars, lp + Vector3.up * 0.42f, new Vector3(0.36f, 0.1f, 0.36f), roof, q, false);
                var l = new GameObject("Lantern Light").AddComponent<Light>();
                l.transform.SetParent(pillars, false);
                l.transform.localPosition = lp + (q * Vector3.back) * 0.4f;
                l.type = LightType.Point;
                l.color = new Color(1f, 0.58f, 0.28f);
                l.range = 9f;
                l.intensity = urp ? 6f : 2.2f;
                l.shadows = LightShadows.None;
            }

            // 鸟居
            var gate = new GameObject("Torii Gate (鸟居)").transform; gate.SetParent(arena, false);
            gate.localPosition = new Vector3(0, 0, 15.6f);
            Prim(PrimitiveType.Cylinder, "Leg L", gate, new Vector3(-3f, 3.4f, 0), new Vector3(0.7f, 3.4f, 0.7f), lacquer);
            Prim(PrimitiveType.Cylinder, "Leg R", gate, new Vector3(3f, 3.4f, 0), new Vector3(0.7f, 3.4f, 0.7f), lacquer);
            Prim(PrimitiveType.Cube, "Nuki", gate, new Vector3(0, 5.4f, 0), new Vector3(7.4f, 0.4f, 0.35f), lacquer, null, false);
            Prim(PrimitiveType.Cube, "Kasagi", gate, new Vector3(0, 6.75f, 0), new Vector3(9f, 0.45f, 0.8f), lacquer, null, false);
            Prim(PrimitiveType.Cube, "Kasagi Top", gate, new Vector3(0, 7.1f, 0), new Vector3(9.8f, 0.3f, 1f), roof, null, false);
            Prim(PrimitiveType.Cube, "Gakuzuka", gate, new Vector3(0, 6.05f, 0), new Vector3(0.9f, 1.05f, 0.25f), roof, null, false);
            Prim(PrimitiveType.Cube, "Plaque", gate, new Vector3(0, 6.05f, -0.14f), new Vector3(0.7f, 0.85f, 0.05f), gold, null, false);
        }

        static void BuildBackdrop()
        {
            var rng = new System.Random(42);
            Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);
            var backdrop = new GameObject("Backdrop (远山云海)").transform;
            var mountainNear = Env("MountainNear", new Color(0.2f, 0.19f, 0.27f), 0.05f);
            var mountainFar = Env("MountainFar", new Color(0.36f, 0.33f, 0.45f), 0.02f);
            var cloud = Env("Cloud", new Color(0.86f, 0.76f, 0.8f), 0f, 0f, new Color(0.25f, 0.16f, 0.16f));
            var rock = Env("Rock", new Color(0.25f, 0.23f, 0.25f), 0.05f);

            for (int i = 0; i < 22; i++)
            {
                float a = R(0f, 360f);
                float d = R(60f, 150f);
                float h = R(25f, 70f) * Mathf.Lerp(0.8f, 1.3f, Mathf.InverseLerp(60, 150, d));
                var pos = Quaternion.Euler(0, a, 0) * Vector3.forward * d;
                pos.y = -12f;
                var m = Prim(PrimitiveType.Cube, "Peak", backdrop, pos, new Vector3(h, h, R(10f, 25f)), d > 100 ? mountainFar : mountainNear, Quaternion.Euler(0, a, 0) * Quaternion.Euler(0, 0, 45f), false);
                m.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            for (int i = 0; i < 46; i++)
            {
                float a = R(0f, 360f);
                float d = R(22f, 120f);
                var pos = Quaternion.Euler(0, a, 0) * Vector3.forward * d;
                pos.y = R(-11f, -7f);
                float s = R(14f, 32f);
                var c = Prim(PrimitiveType.Sphere, "Cloud", backdrop, pos, new Vector3(s, R(3.5f, 7f), s * R(0.7f, 1.3f)), cloud, Quaternion.Euler(0, R(0, 360), 0), false);
                var cr = c.GetComponent<Renderer>();
                cr.shadowCastingMode = ShadowCastingMode.Off; cr.receiveShadows = false;
            }
            // 悬崖下方的碎石
            for (int i = 0; i < 18; i++)
            {
                float a = R(0f, 360f);
                var pos = Quaternion.Euler(0, a, 0) * Vector3.forward * R(13f, 16.5f);
                pos.y = R(-14f, -2f);
                float s = R(2f, 5f);
                var cliffRock = Prim(PrimitiveType.Cube, "Cliff Rock", backdrop, pos, new Vector3(s, s * R(1f, 2.2f), s), rock, Quaternion.Euler(R(0, 40), R(0, 360), R(0, 40)), true);
                var rockRenderer = cliffRock.GetComponent<Renderer>();
                if (rockRenderer.bounds.max.y > 0.05f)
                {
                    // 露出擂台地面的岩石会形成斜坡：保留碰撞体，角色（CharacterController，坡度上限 50°）可以走上去
                    cliffRock.name = "Cliff Rock (可攀登斜坡)";
                    rockRenderer.shadowCastingMode = ShadowCastingMode.On;
                    rockRenderer.receiveShadows = true;
                }
                else Object.DestroyImmediate(cliffRock.GetComponent<Collider>());
            }
        }

        // ---------------- URP 后处理（反射调用，Built-in 管线下自动跳过） ----------------
        static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        static void SetMember(object obj, string member, object value)
        {
            if (obj == null) return;
            var t = obj.GetType();
            var p = t.GetProperty(member, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(obj, Coerce(value, p.PropertyType)); return; }
            var f = t.GetField(member, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) f.SetValue(obj, Coerce(value, f.FieldType));
        }

        static object Coerce(object v, Type target)
        {
            if (v == null) return null;
            if (target.IsEnum) return Enum.ToObject(target, Convert.ToInt32(v));
            if (target == typeof(float)) return Convert.ToSingle(v);
            return v;
        }

        static void SetupUrpPostProcessing(GameObject camGO)
        {
            try
            {
                var volumeType = FindType("UnityEngine.Rendering.Volume");
                var profileType = FindType("UnityEngine.Rendering.VolumeProfile");
                var camDataType = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
                if (volumeType == null || profileType == null) return;

                string path = $"{GenDir}/PostFX_Profile.asset";
                AssetDatabase.DeleteAsset(path);
                var profile = ScriptableObject.CreateInstance(profileType);
                AssetDatabase.CreateAsset(profile, path);

                AddOverride(profile, "UnityEngine.Rendering.Universal.Tonemapping", ("mode", 2));               // ACES
                AddOverride(profile, "UnityEngine.Rendering.Universal.Bloom", ("intensity", 0.8f), ("threshold", 0.95f), ("scatter", 0.65f));
                AddOverride(profile, "UnityEngine.Rendering.Universal.ColorAdjustments", ("postExposure", 0.25f), ("contrast", 14f), ("saturation", 10f));
                AddOverride(profile, "UnityEngine.Rendering.Universal.Vignette", ("intensity", 0.3f), ("smoothness", 0.45f));
                EditorUtility.SetDirty(profile);

                var volGO = new GameObject("PostFX Volume");
                var vol = volGO.AddComponent(volumeType);
                SetMember(vol, "isGlobal", true);
                SetMember(vol, "sharedProfile", profile);

                if (camDataType != null)
                {
                    var data = camGO.GetComponent(camDataType) ?? camGO.AddComponent(camDataType);
                    SetMember(data, "renderPostProcessing", true);
                    SetMember(data, "antialiasing", 1); // FXAA
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[YanLan] 后处理配置失败（不影响游戏）： " + e.Message);
            }
        }

        static void AddOverride(Object profile, string typeName, params (string field, object value)[] values)
        {
            var t = FindType(typeName);
            if (t == null) return;
            var add = profile.GetType().GetMethod("Add", new[] { typeof(Type), typeof(bool) });
            if (add == null) return;
            var comp = add.Invoke(profile, new object[] { t, false }) as ScriptableObject;
            if (comp == null) return;
            comp.name = t.Name;
            comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(comp, profile);
            foreach (var kv in values)
            {
                string field = kv.field; object value = kv.value;
                var f = t.GetField(field, BindingFlags.Public | BindingFlags.Instance);
                if (f == null) continue;
                var param = f.GetValue(comp);
                if (param == null) continue;
                var vp = param.GetType().GetProperty("value", BindingFlags.Public | BindingFlags.Instance);
                if (vp != null && vp.CanWrite) vp.SetValue(param, Coerce(value, vp.PropertyType));
                var os = param.GetType().GetProperty("overrideState", BindingFlags.Public | BindingFlags.Instance);
                if (os != null && os.CanWrite) os.SetValue(param, true);
            }
            EditorUtility.SetDirty(comp);
        }

        // ---------------- 工具 ----------------
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        static void AddSceneToBuild(string path)
        {
            var list = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
