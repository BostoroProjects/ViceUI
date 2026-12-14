using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    public sealed class ViceSkin : MonoBehaviour
    {
        [System.Serializable] public class Variant
        {
            public Color background,ink;
            public Texture2D atlas;
            public Rect uv;
            public ViceButton.Look[] looks;
            public Rect[] hover;
        }
        [SerializeField] Graphic surface;
        [SerializeField] TMP_Text caption;
        [SerializeField] ViceButton button;
        [SerializeField] Variant[] styles;
#if UNITY_EDITOR
        public void Configure(Graphic graphic,TMP_Text text,Variant[] variants)
        {
            surface=graphic;
            caption=text;
            button=GetComponent<ViceButton>();
            styles=variants;
        }
#endif
        public void Apply(int index)
        {
            var style=styles[index];
            if(surface is RawImage raw)
            {
                raw.texture=style.atlas;
                raw.uvRect=style.uv;
            }
            else if(surface) surface.color=style.background;
            if(caption) caption.color=style.ink;
            if(button) button.ApplySkin(style.looks,style.hover);
        }
    }
}
