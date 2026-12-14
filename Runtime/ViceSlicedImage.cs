using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // One atlas subrect, one mesh. Only the centre and straight edges stretch.
    public sealed class ViceSlicedImage : RawImage
    {
        [SerializeField] public int inset;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            if (inset<=0 || !texture) { base.OnPopulateMesh(vh); return; }
            vh.Clear();
            var r=GetPixelAdjustedRect();
            var uv=uvRect;
            float dx=Mathf.Min(inset,r.width/2), dy=Mathf.Min(inset,r.height/2);
            float u=(float)inset/texture.width, v=(float)inset/texture.height;
            for(int y=0;y<4;y++)
            for(int x=0;x<4;x++)
            {
                float At(int i,float lo,float hi,float edge) =>
                    i==0 ? lo : i==1 ? lo+edge : i==2 ? hi-edge : hi;
                vh.AddVert(new Vector3(At(x,r.xMin,r.xMax,dx),At(y,r.yMin,r.yMax,dy),0),color,
                    new Vector2(At(x,uv.xMin,uv.xMax,u),At(y,uv.yMin,uv.yMax,v)));
                if(x==0 || y==0) continue;
                int k=y*4+x;
                vh.AddTriangle(k-5,k-1,k);
                vh.AddTriangle(k,k-4,k-5);
            }
        }
    }
}
