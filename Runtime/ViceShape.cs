using System;
using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // The shape that clips a box's contents: a rounded box (overflow with border-radius) or a CSS clip-path (polygon,
    // circle, ellipse, inset with round), optionally faded by a gradient mask-image. The shape follows the box's
    // runtime size. It is painted as an alpha texture (the stencil of a Mask, or the soft mask of a ViceFlatten layer)
    // and it filters pointer hits exactly as Chrome does: a point outside the shape reaches neither the box nor its
    // children.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ViceShape : RawImage, ICanvasRaycastFilter
    {
        [Serializable] public struct Point { public ViceBackgroundPaint.Len x, y; }
        [SerializeField] public string kind="box";              // box, polygon, circle, ellipse, inset
        [SerializeField] public float[] reference=new float[4];  // the reference box inside the border box: top, right, bottom, left
        [SerializeField] public ViceBackgroundPaint.Len[] radii; // corners (h, v) from top-left, clockwise
        [SerializeField] public Point[] points;
        [SerializeField] public ViceBackgroundPaint.Len rx, ry;
        [SerializeField] public string extent="";                // circle / ellipse: closest-side, farthest-side or a length
        [SerializeField] public Point at;
        [SerializeField] public ViceBackgroundPaint.Len[] inset; // inset(): top, right, bottom, left
        [SerializeField] public ViceBackgroundPaint.Spec gradient; // mask-image gradients (alpha)
        [SerializeField] public bool soft;

        Texture2D painted;
        Vector2Int paintedSize;

        protected override void OnRectTransformDimensionsChange(){base.OnRectTransformDimensionsChange();Refresh();}
        protected override void OnEnable(){base.OnEnable();Refresh();}
        protected override void OnDestroy(){if(painted){if(Application.isPlaying)Destroy(painted);else DestroyImmediate(painted);}base.OnDestroy();}
        void LateUpdate()=>Refresh();

        public Texture2D Painted{get{Refresh();return painted;}}

        public void Refresh()
        {
            if(!isActiveAndEnabled) return;
            var r=rectTransform.rect;
            float scale=Mathf.Clamp(canvas?canvas.scaleFactor:1,.25f,4);
            var size=new Vector2Int(Mathf.Max(1,Mathf.CeilToInt(r.width*scale-1e-3f)),Mathf.Max(1,Mathf.CeilToInt(r.height*scale-1e-3f)));
            if(painted && size==paintedSize) return;
            if(!painted || painted.width!=size.x || painted.height!=size.y)
            {
                if(painted){if(Application.isPlaying)Destroy(painted);else DestroyImmediate(painted);}
                painted=new Texture2D(size.x,size.y,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.DontSave};
            }
            painted.SetPixels32(Paint(r.width,r.height,size.x,size.y));
            painted.Apply(false);
            paintedSize=size;
            texture=painted;
            uvRect=new Rect(0,0,r.width*scale/size.x,r.height*scale/size.y);
        }

        // Alpha of the shape, rows bottom-up like a texture; 4×4 samples per pixel.
        public Color32[] Paint(float W,float H,int pw,int ph)
        {
            var px=new Color32[pw*ph];
            Color32[] fade=gradient!=null && gradient.layers!=null && gradient.layers.Length>0 ? ViceBackgroundPaint.Paint(gradient,W,H,pw,ph) : null;
            for(int y=0;y<ph;y++)
            for(int x=0;x<pw;x++)
            {
                int n=0;
                for(int j=0;j<4;j++)for(int i=0;i<4;i++)
                    if(Inside((x+(i+.5f)/4)*W/pw,(y+(j+.5f)/4)*H/ph,W,H)) n++;
                int k=(ph-1-y)*pw+x;
                byte a=(byte)Mathf.RoundToInt(n*255/16f);
                if(fade!=null) a=(byte)(a*fade[k].a/255);
                px[k]=new Color32(255,255,255,a);
            }
            return px;
        }

        // Point in CSS pixels from the top-left of the border box.
        public bool Inside(float x,float y,float W,float H)
        {
            var rf=reference??new float[4];
            float bx=rf.Length==4?rf[3]:0, by=rf.Length==4?rf[0]:0;
            float bw=W-(rf.Length==4?rf[1]+rf[3]:0), bh=H-(rf.Length==4?rf[0]+rf[2]:0);
            float u=x-bx, v=y-by;
            switch(kind)
            {
                case "polygon":
                {
                    if(points==null || points.Length<3) return false;
                    bool inside=false;
                    for(int i=0,j=points.Length-1;i<points.Length;j=i++)
                    {
                        float xi=points[i].x.Of(bw), yi=points[i].y.Of(bh), xj=points[j].x.Of(bw), yj=points[j].y.Of(bh);
                        if((yi>v)!=(yj>v) && u<(xj-xi)*(v-yi)/(yj-yi)+xi) inside=!inside;
                    }
                    return inside;
                }
                case "circle":
                case "ellipse":
                {
                    float cx=at.x.Of(bw), cy=at.y.Of(bh);
                    float a,b;
                    if(extent=="closest-side"||extent=="farthest-side")
                    {
                        bool far=extent=="farthest-side";
                        float sx=far?Mathf.Max(cx,bw-cx):Mathf.Min(cx,bw-cx), sy=far?Mathf.Max(cy,bh-cy):Mathf.Min(cy,bh-cy);
                        if(kind=="circle"){a=b=far?Mathf.Max(sx,sy):Mathf.Min(sx,sy);} else {a=sx;b=sy;}
                    }
                    else if(kind=="circle")
                    {
                        // A circle radius in % refers to sqrt(w² + h²) / sqrt(2).
                        a=b=rx.px+rx.pct/100f*Mathf.Sqrt(bw*bw+bh*bh)/Mathf.Sqrt(2);
                    }
                    else {a=rx.Of(bw);b=ry.Of(bh);}
                    if(a<=0||b<=0) return false;
                    float dx=(u-cx)/a, dy=(v-cy)/b;
                    return dx*dx+dy*dy<=1;
                }
                case "inset":
                {
                    var ins=inset!=null && inset.Length==4 ? inset : new ViceBackgroundPaint.Len[4];
                    var box=new Rect(ins[3].Of(bw),ins[0].Of(bh),bw-ins[1].Of(bw)-ins[3].Of(bw),bh-ins[0].Of(bh)-ins[2].Of(bh));
                    return Rounded(box,u,v);
                }
                default:
                    return Rounded(new Rect(0,0,bw,bh),u,v);
            }
        }

        bool Rounded(Rect b,float x,float y)
        {
            if(x<b.xMin||x>b.xMax||y<b.yMin||y>b.yMax) return false;
            if(radii==null || radii.Length!=8) return true;
            var r=new float[8];
            for(int i=0;i<8;i++) r[i]=Mathf.Max(0,radii[i].Of(i%2==0?b.width:b.height));
            float f=1;
            float Lim(float a,float c,float side)=>a+c>side&&a+c>0?side/(a+c):1;
            f=Mathf.Min(f,Lim(r[0],r[2],b.width));f=Mathf.Min(f,Lim(r[6],r[4],b.width));
            f=Mathf.Min(f,Lim(r[1],r[7],b.height));f=Mathf.Min(f,Lim(r[3],r[5],b.height));
            if(f<1) for(int i=0;i<8;i++) r[i]*=f;
            bool Corner(float cx,float cy,float a,float c,bool left,bool top)
            {
                if(a<=0||c<=0) return true;
                if(left?x>=cx:x<=cx) return true;
                if(top?y>=cy:y<=cy) return true;
                float dx=(x-cx)/a, dy=(y-cy)/c;
                return dx*dx+dy*dy<=1;
            }
            return Corner(b.xMin+r[0],b.yMin+r[1],r[0],r[1],true,true) && Corner(b.xMax-r[2],b.yMin+r[3],r[2],r[3],false,true) &&
                   Corner(b.xMax-r[4],b.yMax-r[5],r[4],r[5],false,false) && Corner(b.xMin+r[6],b.yMax-r[7],r[6],r[7],true,false);
        }

        // Hits outside the shape go through, for the box and everything inside it.
        public bool IsRaycastLocationValid(Vector2 screenPoint,Camera eventCamera)
        {
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screenPoint,eventCamera,out var local)) return false;
            var r=rectTransform.rect;
            return Inside(local.x-r.xMin,r.yMax-local.y,r.width,r.height);
        }
    }
}
