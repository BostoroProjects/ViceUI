using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // Both appearances share a texture. No camera copies or per-frame work.
    [RequireComponent(typeof(RawImage))]
    public sealed class ViceComposite : MonoBehaviour
    {
        [SerializeField] RawImage surface;
        [SerializeField] Rect filtered,original;
        public bool FiltersEnabled => surface.uvRect==filtered;

        public void SetFilters(bool enabled) => surface.uvRect=enabled?filtered:original;
        public void Toggle() => SetFilters(!FiltersEnabled);

#if UNITY_EDITOR
        public void Configure(RawImage image, Rect source)
        {
            surface=image;
            filtered=image.uvRect;
            original=source;
        }
#endif
    }
}
