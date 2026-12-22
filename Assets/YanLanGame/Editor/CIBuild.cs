using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace YanLanGame.EditorTools
{
    /// <summary>
    /// 云端（GitHub Actions / GameCI）构建入口，不需要在本地打开 Unity：
    ///   1. 打开新输入系统（Input System）后端
    ///   2. 创建并启用 URP 渲染管线
    ///   3. 运行“一键生成竞技场场景”
    ///   4. 打包 Windows 64 位版本
    /// 用法：-executeMethod YanLanGame.EditorTools.CIBuild.BuildWindows [-yanlanOutput 路径]
    /// 只做第 1–3 步：-executeMethod YanLanGame.EditorTools.CIBuild.PrepareProject
    /// </summary>
    public static class CIBuild
    {
        const string DefaultOutput = "build/StandaloneWindows64/YanLanShadowDuel.exe";

        [MenuItem("YanLan/准备工程 (Prepare Project for CI)", priority = 30)]
        public static void PrepareProjectMenu()
        {
            bool ok = Prepare() != null;
            EditorUtility.DisplayDialog("YanLan", ok ? "工程已准备好。" : "准备失败，请查看 Console。", "好");
        }

        /// <summary>只准备工程（输入系统、URP、生成场景），不打包。</summary>
        public static void PrepareProject()
        {
            Exit(Prepare() != null);
        }

        /// <summary>准备工程并打包 Windows 64 位。</summary>
        public static void BuildWindows()
        {
            bool ok = false;
            try
            {
                string scene = Prepare();
                if (scene != null)
                {
                    string output = GetArg("-yanlanOutput") ?? GetArg("-customBuildPath") ?? DefaultOutput;
                    if (!output.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        output = Path.Combine(output, "YanLanShadowDuel.exe");
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));

                    PlayerSettings.productName = "燕岚·影斗 YanLan Shadow Duel";
                    PlayerSettings.companyName = "Haifengya";

                    var options = new BuildPlayerOptions
                    {
                        scenes = new[] { scene },
                        locationPathName = output,
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.None
                    };
                    Debug.Log("[YanLan CI] 开始打包 → " + output);
                    BuildReport report = BuildPipeline.BuildPlayer(options);
                    var s = report.summary;
                    Debug.Log($"[YanLan CI] 打包结果：{s.result}，大小 {s.totalSize / (1024f * 1024f):0.0} MB，错误 {s.totalErrors} 个，用时 {s.totalTime}");
                    ok = s.result == BuildResult.Succeeded;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[YanLan CI] 打包异常：" + e);
            }
            Exit(ok);
        }

        static string Prepare()
        {
            try
            {
                EnableInputSystemBackend();
                bool urp = ProjectBootstrap.EnsureUrp();
                Debug.Log("[YanLan CI] 渲染管线：" + (urp ? "URP" : "Built-in"));
                string scene = YanLanGameBuilder.BuildAll(false);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                if (scene == null) Debug.LogError("[YanLan CI] 场景生成失败。");
                return scene;
            }
            catch (Exception e)
            {
                Debug.LogError("[YanLan CI] 准备工程失败：" + e);
                return null;
            }
        }

        /// <summary>把 Player Settings 里的 Active Input Handling 设为 Input System Package (New)。</summary>
        static void EnableInputSystemBackend()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) { Debug.LogWarning("[YanLan CI] 找不到 ProjectSettings.asset"); return; }
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null) { Debug.LogWarning("[YanLan CI] 找不到 activeInputHandler 设置"); return; }
            if (prop.intValue == 1 || prop.intValue == 2) return; // 已经是 New 或 Both
            prop.intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[YanLan CI] 已启用 Input System Package (New)。");
        }

        static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name && !string.IsNullOrEmpty(args[i + 1]) && !args[i + 1].StartsWith("-"))
                    return args[i + 1];
            return null;
        }

        static void Exit(bool ok)
        {
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
