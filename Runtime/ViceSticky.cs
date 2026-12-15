using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // position:sticky with a top offset inside a scroll view (ScrollRect): the box keeps its place in the layout and,
    // while the view scrolls past it, stays `top` pixels below the top of the view, never leaving its containing
    // block (the parent's content box). Only the drawn position moves: the layout keeps the natural one, and a new
    // layout pass is picked up as the new natural position.
    [DisallowMultipleComponent]
    public sealed class ViceSticky : MonoBehaviour
    {
        public float top;
        // The name of the containing block (an ancestor) the box never leaves; empty: the parent.
        public string limit;
        // How far the box is drawn below its place in the layout now, in its parent's units.
        public float Shift=>-applied.y;
        ScrollRect scroll;
        RectTransform rect;
        Vector2 applied,placed;
        bool hasPlaced;

        void OnEnable()
        {
            rect=(RectTransform)transform;
            scroll=GetComponentInParent<ScrollRect>(true);
            if(scroll) scroll.onValueChanged.AddListener(OnScroll);
            hasPlaced=false;
        }
        void OnDisable()
        {
            if(scroll) scroll.onValueChanged.RemoveListener(OnScroll);
            if(hasPlaced && rect.anchoredPosition==placed) rect.anchoredPosition=placed-applied;
            hasPlaced=false;
        }
        void OnScroll(Vector2 _)=>Apply();
        void LateUpdate()=>Apply();

        // Places the box for the current scroll position; also callable after moving the content by hand.
        public void Apply()
        {
            if(!rect) rect=(RectTransform)transform;
            if(!scroll) scroll=GetComponentInParent<ScrollRect>(true);
            if(!scroll || !scroll.viewport || !(rect.parent is RectTransform parent)) return;
            var position=rect.anchoredPosition;
            var natural=hasPlaced && (position-placed).sqrMagnitude<1e-8f?position-applied:position;
            rect.anchoredPosition=natural;
            var view=scroll.viewport;
            // In the viewport's space, through the local transforms (no world space: it is empty until a canvas draws).
            float boxTop=InView(rect,rect.rect.yMax,view,out _),boxBottom=InView(rect,rect.rect.yMin,view,out _);
            var block=parent;
            if(!string.IsNullOrEmpty(limit)) for(var t=parent;t && t!=view;t=t.parent as RectTransform) if(t.name==limit){block=t;break;}
            float bottom=InView(block,block.rect.yMin,view,out float blockScale);
            if(block.TryGetComponent<ViceLayout>(out var layout)) bottom+=layout.PaddingBottom*blockScale;
            InView(parent,0,view,out float scale);
            // y grows upwards: below the view's top edge by `top`, but not lower than the containing block allows.
            float shift=Mathf.Max(0,boxTop-(view.rect.yMax-top));
            shift=Mathf.Min(shift,Mathf.Max(0,boxBottom-bottom));
            applied=new Vector2(0,scale>0?-shift/scale:0);
            placed=natural+applied;
            rect.anchoredPosition=placed;
            hasPlaced=true;
        }

        // A height inside `from` (its local y) in `view`'s local space; scale converts from's units into view units.
        static float InView(Transform from,float y,Transform view,out float scale)
        {
            scale=1;
            for(var t=from;t && t!=view;t=t.parent)
            {
                y=t.localPosition.y+y*t.localScale.y;
                scale*=t.localScale.y;
            }
            return y;
        }
    }
}
