using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ViceEmporium.ViceUI.Editor
{
    // This is a project-local derived asset. Never distribute stock TMP source in the package
    // and never replace an existing, different user file to update an adapter.
    sealed class ViceSrgbShaderProvisioner : AssetPostprocessor
    {
        const string StockFile = "TMP_SDF-Mobile.shader";
        const string StockName = "TextMeshPro/Mobile/Distance Field";
        const string DirectoryPath = "Assets/ViceUI.Generated/Resources/ViceUI";
        const string ShaderPath = DirectoryPath + "/SrgbOverlayTMP.generated.shader";
        const string AssetPath = DirectoryPath + "/SrgbOverlayShaderSet.asset";
        static bool queued;

        [InitializeOnLoadMethod]
        static void AfterDomainReload() => Queue();

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] from, bool didDomainReload)
        {
            if (didDomainReload || imported.Concat(deleted).Concat(moved).Concat(from)
                .Any(path => path.EndsWith("/" + StockFile, StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith("/TMPro_Properties.cginc", StringComparison.OrdinalIgnoreCase)))
                Queue();
        }

        static void Queue()
        {
            if (queued || AssetDatabase.IsAssetImportWorkerProcess()) return;
            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                PrepareActiveProject();
            };
        }

        internal static void PrepareActiveProject()
        {
            // A validated URP project may select URP through a quality level instead of Graphics Settings.
            if (!UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Any(p => p.name == "com.unity.render-pipelines.universal")) return;
            var existing = AssetDatabase.LoadMainAssetAtPath(AssetPath);
            // The reserved location might have been used by somebody else. Do not overwrite it.
            if (existing && !(existing is ViceSrgbShaderSet)) return;
            var set = existing as ViceSrgbShaderSet;
            var stock = AssetDatabase.FindAssets("TMP_SDF-Mobile t:Shader", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith("/" + StockFile, StringComparison.OrdinalIgnoreCase))
                .Select(AssetDatabase.LoadAssetAtPath<Shader>)
                .Where(shader => shader && shader.name == StockName).ToArray();
            Shader shaderAdapter = null;
            if (stock.Length == 1)
            {
                try
                {
                    if (!AssetDatabase.IsValidFolder(DirectoryPath))
                    {
                        var parent = "Assets";
                        foreach (var segment in new[] { "ViceUI.Generated", "Resources", "ViceUI" })
                        {
                            var child = parent + "/" + segment;
                            if (!AssetDatabase.IsValidFolder(child) && string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, segment)))
                                throw new IOException("Cannot prepare the local ViceUI shader directory.");
                            parent = child;
                        }
                    }
                    shaderAdapter = ViceSrgbOverlayShaderGenerator.Generate(stock[0], ShaderPath);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("ViceUI kept native rendering; its local TMP adapter is unavailable. " + e.Message);
                }
            }
            if (!set && !shaderAdapter) return;
            if (!set)
            {
                set = ScriptableObject.CreateInstance<ViceSrgbShaderSet>();
                set.Configure(shaderAdapter);
                AssetDatabase.CreateAsset(set, AssetPath);
            }
            else
            {
                set.Configure(shaderAdapter);
                EditorUtility.SetDirty(set);
            }
            AssetDatabase.SaveAssetIfDirty(set);
        }
    }
}
