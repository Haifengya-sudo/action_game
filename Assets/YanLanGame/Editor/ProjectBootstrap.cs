using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace YanLanGame.EditorTools
{
    /// <summary>
    /// 项目首次打开时自动完成的设置：
    /// 如果还没有指定 URP 渲染管线资源，就在 Assets/YanLanGame/Settings 下创建一份并设为默认。
    /// 全部通过反射调用，没装 URP 的项目也能正常编译（此时什么都不做）。
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectBootstrap
    {
        const string SettingsDir = "Assets/YanLanGame/Settings";
        const string PipelinePath = SettingsDir + "/YanLan_URP.asset";
        const string RendererPath = SettingsDir + "/YanLan_URP_Renderer.asset";

        static ProjectBootstrap()
        {
            EditorApplication.delayCall += () => EnsureUrp();
        }

        [MenuItem("YanLan/修复渲染管线设置 (Setup URP)", priority = 20)]
        static void SetupMenu()
        {
            bool ok = EnsureUrp();
            EditorUtility.DisplayDialog("YanLan", ok ? "URP 渲染管线已就绪。" : "没有检测到 URP 包，将使用 Built-in 渲染管线。", "好");
        }

        /// <summary>确保项目使用 URP。返回 true 表示 URP 已启用。</summary>
        public static bool EnsureUrp()
        {
            if (GraphicsSettings.defaultRenderPipeline != null) return true;

            var assetType = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset");
            var dataType = FindType("UnityEngine.Rendering.Universal.UniversalRendererData");
            if (assetType == null || dataType == null) return false;

            try
            {
                EnsureFolder(SettingsDir);
                var pipeline = AssetDatabase.LoadAssetAtPath(PipelinePath, assetType) as RenderPipelineAsset;
                if (pipeline == null)
                {
                    var data = AssetDatabase.LoadAssetAtPath(RendererPath, dataType) as ScriptableObject;
                    if (data == null)
                    {
                        data = ScriptableObject.CreateInstance(dataType);
                        AssignDefaultPostProcessData(data);
                        AssetDatabase.CreateAsset(data, RendererPath);
                    }

                    var create = assetType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .FirstOrDefault(m => m.Name == "Create" && m.GetParameters().Length == 1);
                    if (create == null) return false;
                    pipeline = create.Invoke(null, new object[] { data }) as RenderPipelineAsset;
                    if (pipeline == null) return false;
                    SetMember(pipeline, "supportsHDR", true);
                    SetMember(pipeline, "shadowDistance", 60f);
                    AssetDatabase.CreateAsset(pipeline, PipelinePath);
                }

                GraphicsSettings.defaultRenderPipeline = pipeline;
                AssetDatabase.SaveAssets();
                Debug.Log("[YanLan] 已创建并启用 URP 渲染管线：" + PipelinePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[YanLan] 自动配置 URP 失败，请手动在 Project Settings > Graphics 指定 URP 资源： " + e.Message);
                return false;
            }
        }

        // 新建的渲染器数据在某些版本里不会自动带上后处理资源，这里尽量补上
        static void AssignDefaultPostProcessData(ScriptableObject data)
        {
            try
            {
                var ppType = FindType("UnityEngine.Rendering.Universal.PostProcessData");
                if (ppType == null) return;
                var getDefault = ppType.GetMethod("GetDefaultPostProcessData", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                var pp = getDefault?.Invoke(null, null);
                if (pp != null) SetMember(data, "postProcessData", pp);
            }
            catch { /* 非必需 */ }
        }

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
            var t = obj.GetType();
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var p = t.GetProperty(member, flags);
            if (p != null && p.CanWrite) { p.SetValue(obj, value); return; }
            var f = t.GetField(member, flags) ?? t.GetField("m_" + char.ToUpper(member[0]) + member.Substring(1), flags);
            if (f != null) f.SetValue(obj, value);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
