using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.PackageManager;
using UnityEditor.UnityLinker;

namespace ViceEmporium.ViceUI.Editor
{
    // A package-local link.xml is ignored unless a package callback supplies it.
    public sealed class ViceSrgbLinker : IUnityLinkerProcessor
    {
        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            var package = PackageInfo.FindForAssembly(typeof(ViceSrgbLinker).Assembly);
            if (package == null) return null;
            var path = Path.Combine(package.resolvedPath, "Editor", "Rendering", "ViceSrgb-link.xml");
            return File.Exists(path) ? path : null;
        }
    }
}
