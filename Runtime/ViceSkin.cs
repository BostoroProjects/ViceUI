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
            public ViceLayout.Style[] rules;
            public ViceMotion.Track animation;
            public ViceText.Face face;
            public bool replaceFont;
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
            if(caption){
                caption.color=style.ink;
                if(caption.TryGetComponent<ViceText>(out var text)) text.SetThemeFace(style.replaceFont?style.face:null);
            }
            if(style.rules?.Length>0 && TryGetComponent<ViceLayout>(out var layout)) layout.Configure(style.rules);
            if(style.animation?.frames?.Length>1 && TryGetComponent<ViceMotion>(out var motion)) motion.ChangeTrack(style.animation);
            if(button) button.ApplySkin(style.looks,style.hover);
        }
    }
}
