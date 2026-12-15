using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // A baked chunk of a CSS background pattern (background-size in px) repeated over the rect
    // from its top-left corner, as Chrome repeats it from the element origin. The last row and
    // column are cut, not squeezed. One quad per chunk; chunks are whole pattern periods.
    public sealed class ViceTiledImage : RawImage
    {
        const int MaxCells=8000;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!texture) return;
            var r=GetPixelAdjustedRect();
            var uv=uvRect;
            float tw=uv.width*texture.width, th=uv.height*texture.height;
            if (tw<=0 || th<=0 || r.width<=0 || r.height<=0) return;
            int cols=Mathf.CeilToInt(r.width/tw-1e-4f), rows=Mathf.CeilToInt(r.height/th-1e-4f);
            if ((long)cols*rows>MaxCells)
            {
                Debug.LogWarning("ViceTiledImage "+name+": "+cols+"x"+rows+" chunks is too many; the pattern is cut.",this);
                rows=Mathf.Max(1,MaxCells/Mathf.Max(1,cols));
            }
            for (int y=0;y<rows;y++)
            for (int x=0;x<cols;x++)
            {
                float x0=r.xMin+x*tw, x1=Mathf.Min(x0+tw,r.xMax);
                float y1=r.yMax-y*th, y0=Mathf.Max(y1-th,r.yMin);
                float u0=uv.xMin, u1=uv.xMin+uv.width*(x1-x0)/tw;
                float v1=uv.yMax, v0=uv.yMax-uv.height*(y1-y0)/th;
                int k=vh.currentVertCount;
                vh.AddVert(new Vector3(x0,y0),color,new Vector2(u0,v0));
                vh.AddVert(new Vector3(x0,y1),color,new Vector2(u0,v1));
                vh.AddVert(new Vector3(x1,y1),color,new Vector2(u1,v1));
                vh.AddVert(new Vector3(x1,y0),color,new Vector2(u1,v0));
                vh.AddTriangle(k,k+1,k+2);
                vh.AddTriangle(k+2,k+3,k);
            }
        }
    }
}
