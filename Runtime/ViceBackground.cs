using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // A CSS background painted at the box's current size: the background colour and linear, radial and conic gradient
    // layers (repeating or not) with background-size, -position, -repeat, -origin and -clip, inside the rounded border
    // box. The compiler exports it for a box whose size changes at runtime when a baked tile would distort its
    // gradients. The texture is painted again only when the size or the canvas scale changes.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ViceBackground : RawImage
    {
        [SerializeField] public ViceBackgroundPaint.Spec spec;
        Texture2D painted;
        Vector2Int paintedSize;
        float paintedScale;

        public void Configure(ViceBackgroundPaint.Spec value){spec=value;paintedSize=default;SetVerticesDirty();}

        protected override void OnRectTransformDimensionsChange(){base.OnRectTransformDimensionsChange();Refresh();}
        protected override void OnEnable(){base.OnEnable();Refresh();}
        protected override void OnDestroy(){if(painted){if(Application.isPlaying)Destroy(painted);else DestroyImmediate(painted);}base.OnDestroy();}
        void LateUpdate(){Refresh();}

        float Scale=>canvas?canvas.scaleFactor:1f;

        void Refresh()
        {
            if(spec==null || !isActiveAndEnabled) return;
            var r=rectTransform.rect;
            float scale=Mathf.Clamp(Scale,.25f,4f);
            var size=new Vector2Int(Mathf.Max(1,Mathf.CeilToInt(r.width*scale-1e-3f)),Mathf.Max(1,Mathf.CeilToInt(r.height*scale-1e-3f)));
            if(painted && size==paintedSize && Mathf.Approximately(scale,paintedScale)) return;
            if(!painted || painted.width!=size.x || painted.height!=size.y)
            {
                if(painted){if(Application.isPlaying)Destroy(painted);else DestroyImmediate(painted);}
                painted=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.DontSave};
            }
            painted.SetPixels32(ViceBackgroundPaint.Paint(spec,r.width,r.height,size.x,size.y));
            painted.Apply(false);
            paintedSize=size;paintedScale=scale;
            texture=painted;
            uvRect=new Rect(0,0,r.width*scale/size.x,r.height*scale/size.y);
        }

    }
}
