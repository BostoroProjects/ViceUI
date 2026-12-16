using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // One atlas subrect, one mesh. Only the centre and straight edges stretch.
    // inset: the same border on every side (plain boxes). border: left, bottom, right, top in
    // tile pixels (CSS border-image); used when any side is set. A rectangle smaller than the
    // borders shrinks them proportionally, as CSS does.
    public sealed class ViceSlicedImage : RawImage
    {
        [SerializeField] public int inset;
        [SerializeField] public Vector4 border;
        [SerializeField] public bool fillCenter=true;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            var b=border!=Vector4.zero ? border : new Vector4(inset,inset,inset,inset);
            if (b==Vector4.zero || !texture) { base.OnPopulateMesh(vh); return; }
            vh.Clear();
            var r=GetPixelAdjustedRect();
            var uv=uvRect;
            float sx=b.x+b.z>r.width ? r.width/(b.x+b.z) : 1, sy=b.y+b.w>r.height ? r.height/(b.y+b.w) : 1;
            float s=Mathf.Min(sx,sy);
            float[] xs={r.xMin,r.xMin+b.x*s,r.xMax-b.z*s,r.xMax};
            float[] ys={r.yMin,r.yMin+b.y*s,r.yMax-b.w*s,r.yMax};
            float tw=texture.width,th=texture.height;
            float[] us={uv.xMin,uv.xMin+b.x/tw,uv.xMax-b.z/tw,uv.xMax};
            float[] vs={uv.yMin,uv.yMin+b.y/th,uv.yMax-b.w/th,uv.yMax};
            for(int y=0;y<4;y++)
            for(int x=0;x<4;x++)
            {
                vh.AddVert(new Vector3(xs[x],ys[y],0),color,new Vector2(us[x],vs[y]));
                if(x==0 || y==0) continue;
                if(!fillCenter && x==2 && y==2) continue;
                int k=y*4+x;
                vh.AddTriangle(k-5,k-1,k);
                vh.AddTriangle(k,k-4,k-5);
            }
        }
    }
}
