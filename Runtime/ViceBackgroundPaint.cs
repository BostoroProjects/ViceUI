using System;
using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // Paints a CSS background (colour and gradient layers) into pixels: the model ViceBackground draws and the tests
    // compare with Chrome. Pure arithmetic, no Unity objects.
    public static class ViceBackgroundPaint
    {
        [Serializable] public struct Len { public float px, pct; public float Of(float size)=>px+pct*size/100f; }
        [Serializable] public struct Stop { public Color c; public float px, pct; public bool set, hint; }
        [Serializable] public sealed class Layer
        {
            public string type="linear";
            public bool repeating, circle;
            public float angle=180, from;
            public int cx, cy;
            public string extent="farthest-corner";
            public Len rx, ry, atX, atY, sw, sh, posX, posY;
            public Stop[] stops;
            public string sizeX="auto", sizeY="auto", repX="repeat", repY="repeat";
            public int origin=1, clip;
            public Layer Copy()=>(Layer)MemberwiseClone();
        }
        [Serializable] public sealed class Spec
        {
            public Color color;
            public int clip;
            public Layer[] layers;
            public Len[] radii;           // top-left h, v, top-right h, v, bottom-right h, v, bottom-left h, v
            public float[] border, padding; // top, right, bottom, left
        }

        // Rows from the top: the texture is uploaded bottom-up, so row y of the result is texture row h-1-y.
        public static Color32[] Paint(Spec spec,float W,float H,int pw,int ph)
        {
            var px=new Color32[pw*ph];
            if(spec==null || W<=0 || H<=0) return px;
            float sx=pw/W, sy=ph/H;
            var acc=new Vector4[pw*ph]; // premultiplied RGBA
            var radii=Radii(spec,W,H);
            var bd=spec.border??new float[4];
            var pd=spec.padding??new float[4];
            Rect Box(int k)=>k==0?new Rect(0,0,W,H):k==1?new Rect(bd[3],bd[0],W-bd[1]-bd[3],H-bd[0]-bd[2]):
                new Rect(bd[3]+pd[3],bd[0]+pd[0],W-bd[1]-bd[3]-pd[1]-pd[3],H-bd[0]-bd[2]-pd[0]-pd[2]);
            float[] Inner(int k)
            {
                var o=(float[])radii.Clone();
                if(k==0) return o;
                float t=bd[0]+(k==2?pd[0]:0), rr=bd[1]+(k==2?pd[1]:0), b=bd[2]+(k==2?pd[2]:0), l=bd[3]+(k==2?pd[3]:0);
                o[0]=Mathf.Max(0,o[0]-l);o[1]=Mathf.Max(0,o[1]-t);o[2]=Mathf.Max(0,o[2]-rr);o[3]=Mathf.Max(0,o[3]-t);
                o[4]=Mathf.Max(0,o[4]-rr);o[5]=Mathf.Max(0,o[5]-b);o[6]=Mathf.Max(0,o[6]-l);o[7]=Mathf.Max(0,o[7]-b);
                return o;
            }
            // Background colour: under all layers, clipped by the bottom layer's clip box.
            if(spec.color.a>0) Fill(acc,pw,ph,sx,sy,Box(spec.clip),Inner(spec.clip),(x,y)=>Pre(spec.color),null);
            if(spec.layers!=null)
                for(int i=spec.layers.Length-1;i>=0;i--)
                {
                    var L=spec.layers[i];
                    var o=Box(L.origin);
                    float tw=L.sizeX=="len"?L.sw.Of(o.width):o.width, th=L.sizeY=="len"?L.sh.Of(o.height):o.height;
                    if(L.repX=="round"&&tw>0) tw=o.width/Mathf.Max(1,Mathf.Round(o.width/tw));
                    if(L.repY=="round"&&th>0) th=o.height/Mathf.Max(1,Mathf.Round(o.height/th));
                    if(tw<=0||th<=0) continue;
                    var stops=Resolve(L,tw,th,out float length);
                    float x0=o.x+L.posX.Of(o.width-tw), y0=o.y+L.posY.Of(o.height-th);
                    float gapX=0,gapY=0;
                    if(L.repX=="space"){int n=Mathf.FloorToInt(o.width/tw);if(n>1){gapX=(o.width-n*tw)/(n-1);x0=o.x;}else L=Clone(L,"no-repeat",null);}
                    if(L.repY=="space"){int n=Mathf.FloorToInt(o.height/th);if(n>1){gapY=(o.height-n*th)/(n-1);y0=o.y;}else L=Clone(L,null,"no-repeat");}
                    var layer=L;
                    Fill(acc,pw,ph,sx,sy,Box(L.clip),Inner(L.clip),(x,y)=>
                    {
                        float u=x-x0, v=y-y0;
                        if(layer.repX=="no-repeat"){if(u<0||u>=tw)return Vector4.zero;}
                        else {float p=tw+gapX;u=Mod(u,p);if(u>=tw)return Vector4.zero;}
                        if(layer.repY=="no-repeat"){if(v<0||v>=th)return Vector4.zero;}
                        else {float p=th+gapY;v=Mod(v,p);if(v>=th)return Vector4.zero;}
                        return Pre(Sample(layer,stops,length,u,v,tw,th));
                    },null);
                }
            for(int y=0;y<ph;y++)
            for(int x=0;x<pw;x++)
            {
                var a=acc[y*pw+x];
                float al=Mathf.Clamp01(a.w);
                var c=al>0?new Color(a.x/al,a.y/al,a.z/al,al):new Color(0,0,0,0);
                px[(ph-1-y)*pw+x]=c;
            }
            return px;
        }

        static Layer Clone(Layer L,string rx,string ry)
        {
            var c=L.Copy();
            if(rx!=null)c.repX=rx;if(ry!=null)c.repY=ry;
            return c;
        }

        static float Mod(float a,float b)=>a-b*Mathf.Floor(a/b);
        static Vector4 Pre(Color c)=>new Vector4(c.r*c.a,c.g*c.a,c.b*c.a,c.a);

        static float[] Radii(Spec spec,float W,float H)
        {
            var r=new float[8];
            if(spec.radii==null || spec.radii.Length!=8) return r;
            for(int i=0;i<8;i++) r[i]=Mathf.Max(0,spec.radii[i].Of(i%2==0?W:H));
            // CSS scales all radii down together when adjacent ones overlap.
            float f=1;
            float Lim(float a,float b,float side)=>a+b>side&&a+b>0?side/(a+b):1;
            f=Mathf.Min(f,Lim(r[0],r[2],W));f=Mathf.Min(f,Lim(r[6],r[4],W));
            f=Mathf.Min(f,Lim(r[1],r[7],H));f=Mathf.Min(f,Lim(r[3],r[5],H));
            if(f<1) for(int i=0;i<8;i++) r[i]*=f;
            return r;
        }

        // Inside test of a rounded rectangle: radii per corner (h, v) in the order top-left, top-right, bottom-right,
        // bottom-left.
        static bool Inside(Rect b,float[] r,float x,float y)
        {
            if(x<b.xMin||x>b.xMax||y<b.yMin||y>b.yMax) return false;
            bool Corner(float cx,float cy,float rx,float ry,bool left,bool top)
            {
                if(rx<=0||ry<=0) return true;
                if(left?x>=cx:x<=cx) return true;
                if(top?y>=cy:y<=cy) return true;
                float dx=(x-cx)/rx, dy=(y-cy)/ry;
                return dx*dx+dy*dy<=1;
            }
            return Corner(b.xMin+r[0],b.yMin+r[1],r[0],r[1],true,true) && Corner(b.xMax-r[2],b.yMin+r[3],r[2],r[3],false,true) &&
                   Corner(b.xMax-r[4],b.yMax-r[5],r[4],r[5],false,false) && Corner(b.xMin+r[6],b.yMax-r[7],r[6],r[7],true,false);
        }

        // Paints one source-over layer, clipped by a rounded box. Pixels on the box edge or in a corner are sampled 4×4
        // for coverage, the paint itself once at the pixel centre.
        static void Fill(Vector4[] acc,int pw,int ph,float sx,float sy,Rect b,float[] r,Func<float,float,Vector4> paint,object _)
        {
            if(b.width<=0||b.height<=0) return;
            int x0=Mathf.Max(0,Mathf.FloorToInt(b.xMin*sx)), x1=Mathf.Min(pw,Mathf.CeilToInt(b.xMax*sx));
            int y0=Mathf.Max(0,Mathf.FloorToInt(b.yMin*sy)), y1=Mathf.Min(ph,Mathf.CeilToInt(b.yMax*sy));
            float cl=Mathf.Max(r[0],r[6]), cr=Mathf.Max(r[2],r[4]), ct=Mathf.Max(r[1],r[3]), cb=Mathf.Max(r[5],r[7]);
            for(int y=y0;y<y1;y++)
            {
                float cy=(y+.5f)/sy;
                for(int x=x0;x<x1;x++)
                {
                    float cx=(x+.5f)/sx;
                    float pxl=x/sx, pxr=(x+1)/sx, pyt=y/sy, pyb=(y+1)/sy;
                    bool edge=pxl<b.xMin||pxr>b.xMax||pyt<b.yMin||pyb>b.yMax||
                        (pxl<b.xMin+cl||pxr>b.xMax-cr)&&(pyt<b.yMin+ct||pyb>b.yMax-cb);
                    float cover=1;
                    if(edge)
                    {
                        int n=0;
                        for(int j=0;j<4;j++)for(int i=0;i<4;i++)
                            if(Inside(b,r,(x+(i+.5f)/4)/sx,(y+(j+.5f)/4)/sy)) n++;
                        cover=n/16f;
                        if(cover<=0) continue;
                    }
                    var c=paint(Mathf.Clamp(cx,b.xMin,b.xMax),Mathf.Clamp(cy,b.yMin,b.yMax))*cover;
                    if(c.w<=0) continue;
                    ref var d=ref acc[y*pw+x];
                    d=c+d*(1-c.w);
                }
            }
        }

        struct Resolved { public Color c; public float t; public bool hint; }

        // Stop positions as fractions of the gradient line, fixed up as CSS Images 4 says.
        static Resolved[] Resolve(Layer L,float w,float h,out float length)
        {
            length=1;
            if(L.type=="linear")
            {
                Direction(L,w,h,out var d);
                length=Mathf.Abs(w*d.x)+Mathf.Abs(h*d.y);
            }
            else if(L.type=="radial")
            {
                Radius(L,w,h,out float rx,out float ry);
                length=rx;
            }
            var s=L.stops??new Stop[0];
            var o=new Resolved[s.Length];
            var set=new bool[s.Length];
            for(int i=0;i<s.Length;i++)
            {
                o[i].c=s[i].c;o[i].hint=s[i].hint;
                if(s[i].set){o[i].t=L.type=="conic"?s[i].pct/100f:(length>0?(s[i].px+s[i].pct*length/100f)/length:0);set[i]=true;}
            }
            if(o.Length==0) return o;
            if(!set[0]){o[0].t=0;set[0]=true;}
            if(!set[o.Length-1]){o[o.Length-1].t=1;set[o.Length-1]=true;}
            float max=float.NegativeInfinity;
            for(int i=0;i<o.Length;i++) if(set[i]){o[i].t=Mathf.Max(o[i].t,max);max=o[i].t;}
            for(int i=1;i<o.Length;)
            {
                if(set[i]){i++;continue;}
                int j=i;while(!set[j])j++;
                float a=o[i-1].t,b=o[j].t;
                for(int k=i;k<j;k++) o[k].t=a+(b-a)*(k-i+1)/(j-i+1);
                i=j;
            }
            return o;
        }

        static void Direction(Layer L,float w,float h,out Vector2 d)
        {
            if(L.cx!=0&&L.cy!=0){d=new Vector2(L.cx*h,L.cy*w).normalized;return;}
            float a=L.angle*Mathf.Deg2Rad;
            d=new Vector2(Mathf.Sin(a),-Mathf.Cos(a));
        }

        static void Radius(Layer L,float w,float h,out float rx,out float ry)
        {
            float cx=L.atX.Of(w), cy=L.atY.Of(h);
            if(string.IsNullOrEmpty(L.extent))
            {
                rx=L.rx.Of(w);ry=L.circle?rx:L.ry.Of(h);
                return;
            }
            float l=Mathf.Abs(cx), r=Mathf.Abs(w-cx), t=Mathf.Abs(cy), b=Mathf.Abs(h-cy);
            bool far=L.extent.StartsWith("farthest");
            float sideX=far?Mathf.Max(l,r):Mathf.Min(l,r), sideY=far?Mathf.Max(t,b):Mathf.Min(t,b);
            if(L.extent.EndsWith("side"))
            {
                if(L.circle){rx=ry=far?Mathf.Max(sideX,sideY):Mathf.Min(sideX,sideY);}
                else {rx=sideX;ry=sideY;}
                return;
            }
            // Corner: the corner farthest from (or closest to) the centre.
            float dx=sideX, dy=sideY;
            if(L.circle){rx=ry=Mathf.Sqrt(dx*dx+dy*dy);return;}
            if(sideY<=0||sideX<=0){rx=dx;ry=dy;return;}
            float k=sideX/sideY;
            ry=Mathf.Sqrt(dx*dx/(k*k)+dy*dy);rx=k*ry;
        }

        static Color Sample(Layer L,Resolved[] s,float length,float u,float v,float w,float h)
        {
            if(s.Length==0) return Color.clear;
            float t;
            if(L.type=="linear")
            {
                Direction(L,w,h,out var d);
                t=length>0?((u-w/2)*d.x+(v-h/2)*d.y)/length+.5f:0;
            }
            else if(L.type=="radial")
            {
                Radius(L,w,h,out float rx,out float ry);
                float dx=u-L.atX.Of(w), dy=v-L.atY.Of(h);
                if(rx<=0||ry<=0) return s[s.Length-1].c;
                t=Mathf.Sqrt(dx*dx/(rx*rx)+dy*dy/(ry*ry));
            }
            else
            {
                float dx=u-L.atX.Of(w), dy=v-L.atY.Of(h);
                float a=Mathf.Atan2(dx,-dy)*Mathf.Rad2Deg-L.from;
                t=Mod(a,360f)/360f;
            }
            float first=s[0].t, last=s[s.Length-1].t;
            if(L.repeating)
            {
                if(last-first<=1e-6f) return s[s.Length-1].c;
                t=first+Mod(t-first,last-first);
            }
            if(t<=first) return s[0].c;
            if(t>=last) return s[s.Length-1].c;
            // Find the colour stops around t; a hint between them bends the interpolation.
            int lo=0;
            for(int i=0;i<s.Length;i++) if(!s[i].hint && s[i].t<=t) lo=i;
            int hi=lo+1;
            float hint=-1;
            if(hi<s.Length&&s[hi].hint){hint=s[hi].t;hi++;}
            if(hi>=s.Length) return s[lo].c;
            float a0=s[lo].t, a1=s[hi].t;
            float p=a1>a0?(t-a0)/(a1-a0):1;
            if(hint>=0&&a1>a0)
            {
                float hp=(hint-a0)/(a1-a0);
                p=hp<=0?1:hp>=1?0:Mathf.Pow(p,Mathf.Log(.5f)/Mathf.Log(hp));
            }
            // Premultiplied interpolation, as CSS Images 4 specifies.
            var c0=Pre(s[lo].c); var c1=Pre(s[hi].c);
            var m=Vector4.Lerp(c0,c1,p);
            return m.w>0?new Color(m.x/m.w,m.y/m.w,m.z/m.w,m.w):new Color(0,0,0,0);
        }
    }
}
