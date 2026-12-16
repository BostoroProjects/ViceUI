using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace ViceEmporium.ViceUI
{
    // An <img>: the sprite placed in the box as object-fit (fill, contain, cover, none, scale-down) and object-position
    // say, cut to the box and to its rounded corners (border-radius, elliptical too) with a one-pixel soft edge, as
    // Chrome antialiases them. Assigning another sprite (game data) keeps the fit, the position and the corners.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ViceImage : Image
    {
        // Prefabs created before ViceImage became an Image stored their sprite here.
        [FormerlySerializedAs("sprite"), SerializeField, HideInInspector] Sprite legacySprite;
        protected override void Awake(){
            base.Awake();
            if(legacySprite && !sprite) sprite=legacySprite;
            legacySprite=null;
        }
        [SerializeField] public string fit="fill";
        [SerializeField] public ViceBackgroundPaint.Len posX=new ViceBackgroundPaint.Len{pct=50}, posY=new ViceBackgroundPaint.Len{pct=50};
        [SerializeField] public ViceBackgroundPaint.Len[] radii;

        public Sprite Sprite { get=>sprite; set{ if(sprite==value) return; sprite=value; SetAllDirty(); } }
        public override Texture mainTexture=>sprite?sprite.texture:s_WhiteTexture;

        // The rectangle the whole image covers in the box's local space (it may reach outside the box).
        public Rect Placed
        {
            get
            {
                var r=rectTransform.rect;
                if(!sprite) return r;
                float nw=sprite.rect.width, nh=sprite.rect.height;
                float w=r.width, h=r.height;
                if(nw>0 && nh>0)
                    switch(preserveAspect?"contain":fit)
                    {
                        case "contain": { float k=Mathf.Min(r.width/nw,r.height/nh); w=nw*k; h=nh*k; break; }
                        case "cover": { float k=Mathf.Max(r.width/nw,r.height/nh); w=nw*k; h=nh*k; break; }
                        case "none": w=nw; h=nh; break;
                        case "scale-down": { float k=Mathf.Min(1,Mathf.Min(r.width/nw,r.height/nh)); w=nw*k; h=nh*k; break; }
                    }
                // object-position: percentages of the free space from the top-left corner (CSS y grows downwards).
                float x=r.xMin+posX.Of(r.width-w), top=posY.Of(r.height-h);
                return new Rect(x,r.yMax-top-h,w,h);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var box=rectTransform.rect;
            var placed=Placed;
            var clip=Rect.MinMaxRect(Mathf.Max(box.xMin,placed.xMin),Mathf.Max(box.yMin,placed.yMin),Mathf.Min(box.xMax,placed.xMax),Mathf.Min(box.yMax,placed.yMax));
            if(clip.width<=0 || clip.height<=0) return;
            Rect uv=new Rect(0,0,1,1);
            if(sprite && sprite.texture)
            {
                var t=sprite.textureRect; float tw=sprite.texture.width, th=sprite.texture.height;
                uv=new Rect(t.x/tw,t.y/th,t.width/tw,t.height/th);
            }
            Vector2 UV(Vector2 p)=>new Vector2(uv.xMin+(p.x-placed.xMin)/placed.width*uv.width,uv.yMin+(p.y-placed.yMin)/placed.height*uv.height);
            float[] r=Corners(box);
            bool round=false; foreach(var v in r) if(v>0) round=true;
            Color32 c=color, clear=new Color32(c.r,c.g,c.b,0);
            if(!round)
            {
                Vector2[] q={new Vector2(clip.xMin,clip.yMin),new Vector2(clip.xMin,clip.yMax),new Vector2(clip.xMax,clip.yMax),new Vector2(clip.xMax,clip.yMin)};
                foreach(var p in q) vh.AddVert(p,c,UV(p));
                vh.AddTriangle(0,1,2);vh.AddTriangle(2,3,0);
                return;
            }
            // The rounded outline of the box, inset and outset by half a pixel: the outer ring fades to transparent.
            float px=canvas?.5f/canvas.scaleFactor:.5f;
            var inner=Outline(box,r,-px); var outer=Outline(box,r,px);
            Vector2 Clamp(Vector2 p)=>new Vector2(Mathf.Clamp(p.x,clip.xMin,clip.xMax),Mathf.Clamp(p.y,clip.yMin,clip.yMax));
            int n=inner.Length;
            var centre=Clamp(box.center);
            vh.AddVert(centre,c,UV(centre));
            for(int i=0;i<n;i++){var p=Clamp(inner[i]);vh.AddVert(p,c,UV(p));}
            for(int i=0;i<n;i++){var p=Clamp(outer[i]);vh.AddVert(p,clear,UV(p));}
            for(int i=0;i<n;i++)
            {
                int a=1+i, b=1+(i+1)%n;
                vh.AddTriangle(0,a,b);
                vh.AddTriangle(a,n+a,n+b);
                vh.AddTriangle(n+b,b,a);
            }
        }

        // Radii in px: top-left (h, v), top-right, bottom-right, bottom-left, scaled down together when they overlap.
        float[] Corners(Rect box)
        {
            var r=new float[8];
            if(radii==null || radii.Length!=8) return r;
            for(int i=0;i<8;i++) r[i]=Mathf.Max(0,radii[i].Of(i%2==0?box.width:box.height));
            float f=1;
            float Lim(float a,float b,float side)=>a+b>side&&a+b>0?side/(a+b):1;
            f=Mathf.Min(f,Lim(r[0],r[2],box.width));f=Mathf.Min(f,Lim(r[6],r[4],box.width));
            f=Mathf.Min(f,Lim(r[1],r[7],box.height));f=Mathf.Min(f,Lim(r[3],r[5],box.height));
            if(f<1) for(int i=0;i<8;i++) r[i]*=f;
            return r;
        }

        // Points around a rounded rectangle (local space, y up), grown by d (negative: shrunk), clockwise from the
        // top-left corner.
        static Vector2[] Outline(Rect b,float[] r,float d)
        {
            const int Steps=12;
            var pts=new System.Collections.Generic.List<Vector2>();
            void Corner(float cx,float cy,float rx,float ry,float from)
            {
                for(int s=0;s<=Steps;s++)
                {
                    float a=(from-90f*s/Steps)*Mathf.Deg2Rad;
                    float x=Mathf.Max(0,rx+d), y=Mathf.Max(0,ry+d);
                    pts.Add(new Vector2(cx+Mathf.Cos(a)*x,cy+Mathf.Sin(a)*y));
                }
            }
            // Corner centres in y-up space: top-left, top-right, bottom-right, bottom-left.
            Corner(b.xMin+r[0],b.yMax-r[1],r[0],r[1],180);
            Corner(b.xMax-r[2],b.yMax-r[3],r[2],r[3],90);
            Corner(b.xMax-r[4],b.yMin+r[5],r[4],r[5],0);
            Corner(b.xMin+r[6],b.yMin+r[7],r[6],r[7],-90);
            return pts.ToArray();
        }
    }
}
