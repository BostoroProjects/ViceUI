using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // Geometry alternatives are computed by the browser at build time.
    [RequireComponent(typeof(Canvas))]
    public sealed class ViceResponsive : MonoBehaviour
    {
        [System.Serializable] public struct Box
        {
            public float x,y,w,h,gapX,gapY,cellW,cellH;
            public bool pinned;
            public float ax,ay,bx,by;
            public void Place(RectTransform r)
            {
                if(pinned)
                {
                    r.anchorMin=new Vector2(ax,1-by);
                    r.anchorMax=new Vector2(bx,1-ay);
                }
                r.sizeDelta=new Vector2(w,h);
                r.anchoredPosition=new Vector2(x+r.pivot.x*w,-y-(1-r.pivot.y)*h);
            }
        }
        [System.Serializable] public class Binding
        {
            public RectTransform rect;
            public GridLayoutGroup grid;
            public VerticalLayoutGroup column;
            public ViceLayout layout;
            public Box[] boxes;
        }
        [SerializeField] int[] widths;
        [SerializeField] Binding[] bindings;
        Canvas canvas;
        int active=-1;
        public void Configure(int[] sizes,Binding[] targets)
        {
            widths=sizes;
            bindings=targets;
        }
        void OnEnable()
        {
            canvas=GetComponent<Canvas>();
            if (Application.isPlaying) LateUpdate();
        }
        void LateUpdate()
        {
            if (widths==null || widths.Length==0) return;
            var size=canvas.pixelRect;
            Apply(Mathf.Min(size.width,size.height*16f/9f));
        }
        public void Apply(float width)
        {
            if (width<=0) return;
            int index=0;
            for(int i=1;i<widths.Length;i++)
                if(Mathf.Abs(widths[i]-width)<Mathf.Abs(widths[index]-width)) index=i;
            if(active==index) return;
            active=index;
            foreach(var item in bindings)
            {
                var b=item.boxes[index];
                var r=item.rect;
                if (!r) continue;
                b.Place(r);
                if(item.grid)
                {
                    item.grid.cellSize=new Vector2(b.cellW,b.cellH);
                    item.grid.spacing=new Vector2(b.gapX,b.gapY);
                }
                if(item.column) item.column.spacing=b.gapY;
                if(item.layout) item.layout.Apply(index);
            }
        }
    }
}
