using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ViceEmporium.ViceUI.Editor
{
    /// <summary>Creates the optional adapter from the local TMP Mobile source; does not redistribute the source.</summary>
    public static class ViceSrgbOverlayShaderGenerator
    {
        const string NativeName = "TextMeshPro/Mobile/Distance Field";
        const string Include = "#include \"TMPro_Properties.cginc\"";
        const string Return = "return c;";
        const string EncodeReturn = "c.rgb=LinearToGammaSpace(c.rgb/max(c.a,0.0001))*c.a;return c;";

        [MenuItem("Tools/ViceUI/Optional sRGB Overlay/Generate adapter from selected TMP Mobile shader")]
        static void GenerateSelected()
        {
            var selected = Selection.activeObject as Shader;
            if (!selected || selected.name != NativeName)
            {
                Debug.LogWarning("Select the project's TextMeshPro/Mobile/Distance Field shader asset first.");
                return;
            }
            var target = EditorUtility.SaveFilePanelInProject("Save the project-local ViceUI TMP adapter",
                "ViceSrgbOverlayTMP.generated", "shader", "This optional shader is generated from the selected local Unity TMP asset.");
            if (string.IsNullOrEmpty(target)) return;
            var adapter = Generate(selected, target);
            Selection.activeObject = adapter;
        }

        public static Shader Generate(Shader source, string destination)
        {
            if (!source || source.name != NativeName) throw new ArgumentException("The source must be the stock TMP Mobile shader.");
            var project = Directory.GetParent(Application.dataPath).FullName;
            var root = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            var srcAsset = AssetDatabase.GetAssetPath(source);
            if (!srcAsset.StartsWith("Assets/", StringComparison.Ordinal) || !srcAsset.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Import the project's TMP Essentials under Assets first.");
            if (string.IsNullOrEmpty(destination) || !destination.StartsWith("Assets/", StringComparison.Ordinal) || !destination.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a new .shader under Assets.");
            var from = Path.GetFullPath(Path.Combine(project, srcAsset));
            var to = Path.GetFullPath(Path.Combine(project, destination));
            if (!from.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !to.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Source and destination must be distinct local asset files.");
            var text = File.ReadAllText(from);
            if (text.Split(new[] { Include }, StringSplitOptions.None).Length != 2 ||
                text.Split(new[] { Return }, StringSplitOptions.None).Length != 2 ||
                text.Split(new[] { "Shader \"" + NativeName + "\"" }, StringSplitOptions.None).Length != 2)
                throw new NotSupportedException("The installed TMP Mobile shader does not match the supported adapter structure.");
            var includeFile = Path.Combine(Path.GetDirectoryName(from), "TMPro_Properties.cginc");
            if (!File.Exists(includeFile)) throw new FileNotFoundException("The installed TMP shader include is missing.", includeFile);
            var generated = "// Project-local ViceUI adapter. Regenerate explicitly after a TMP upgrade.\n" +
                text.Replace("Shader \"" + NativeName + "\"", "Shader \"" + ViceSrgbOverlay.TmpShaderName + "\"")
                    .Replace(Include, File.ReadAllText(includeFile)).Replace(Return, EncodeReturn);
            if (File.Exists(to))
            {
                if (File.ReadAllText(to) != generated) throw new IOException("Destination exists with different contents. Choose a new file.");
            }
            else
            {
                if (!Directory.Exists(Path.GetDirectoryName(to))) throw new DirectoryNotFoundException("Choose an existing Assets folder.");
                using (var file = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(file, new UTF8Encoding(false))) writer.Write(generated);
            }
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            var result = AssetDatabase.LoadAssetAtPath<Shader>(destination);
            if (!result || result.name != ViceSrgbOverlay.TmpShaderName || ShaderUtil.ShaderHasError(result))
                throw new InvalidOperationException("The generated project-local adapter did not compile.");
            return result;
        }
    }
}
