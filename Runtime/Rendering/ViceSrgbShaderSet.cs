using UnityEngine;

namespace ViceEmporium.ViceUI
{
    /// <summary>Reference to the project-local TMP adapter, not to redistributed TMP source.</summary>
    public sealed class ViceSrgbShaderSet : ScriptableObject
    {
        public const string ResourcePath = "ViceUI/SrgbOverlayShaderSet";
        [SerializeField] Shader tmpAdapter;

#if UNITY_EDITOR
        public void Configure(Shader adapter) => tmpAdapter = adapter;
#endif

        internal static bool TryResolve(out Shader ui, out Shader tmp, out Shader presentation)
        {
            var set = Resources.Load<ViceSrgbShaderSet>(ResourcePath);
            ui = Resources.Load<Shader>("ViceUI/ViceSrgbOverlayUI");
            presentation = Resources.Load<Shader>("ViceUI/ViceSrgbOverlayPresentation");
            tmp = set ? set.tmpAdapter : null;
            return ui && ui.isSupported && tmp && tmp.isSupported && presentation && presentation.isSupported;
        }
    }
}
