using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // position:fixed inside the page: the box is placed against the screen (main, which fills the viewport), not its
    // parent, so it stays where it is while the boxes around it move or scroll. Its edges are kept per profile as a
    // pinned box relative to the screen and converted into the parent's space through the local transforms.
    [DisallowMultipleComponent]
    public sealed class ViceFixed : MonoBehaviour
    {
        public ViceResponsive.Box[] boxes;
        RectTransform rect,screen;
        ViceResponsive responsive;

        RectTransform Screen()
        {
            if(screen) return screen;
            for(var t=transform.parent;t;t=t.parent)
                if(t.parent && t.parent.GetComponent<Canvas>()){ screen=(RectTransform)t; break; }
            return screen;
        }

        void OnEnable(){ rect=(RectTransform)transform; Apply(); }
        void LateUpdate()=>Apply();

        public void Apply()
        {
            if(!rect) rect=(RectTransform)transform;
            if(boxes==null || boxes.Length==0 || !Screen() || !(rect.parent is RectTransform parent)) return;
            if(!responsive) responsive=GetComponentInParent<ViceResponsive>(true);
            int index=responsive?Mathf.Clamp(responsive.Profile,0,boxes.Length-1):0;
            var b=boxes[index];
            var s=screen.rect;
            // The box in the screen's local space (y up): anchors share the screen, offsets in pixels.
            float left=s.xMin+b.ax*s.width+b.x,top=s.yMax-b.ay*s.height-b.y;
            float width=b.w+(b.bx-b.ax)*s.width,height=b.h+(b.by-b.ay)*s.height;
            // From the screen's space into the parent's: undo the local transforms between them.
            Vector2 corner=new Vector2(left,top);float scaleX=1,scaleY=1;
            var chain=new System.Collections.Generic.List<Transform>();
            for(var t=(Transform)parent;t && t!=screen;t=t.parent) chain.Add(t);
            for(int i=chain.Count-1;i>=0;i--)
            {
                var t=chain[i];
                corner=new Vector2((corner.x-t.localPosition.x)/Mathf.Max(1e-5f,t.localScale.x),(corner.y-t.localPosition.y)/Mathf.Max(1e-5f,t.localScale.y));
                scaleX*=t.localScale.x;scaleY*=t.localScale.y;
            }
            rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
            var pr=parent.rect;
            float w=width/Mathf.Max(1e-5f,scaleX),h=height/Mathf.Max(1e-5f,scaleY);
            rect.sizeDelta=new Vector2(w,h);
            // anchoredPosition is the pivot's offset from the parent's centre.
            rect.anchoredPosition=new Vector2(corner.x+rect.pivot.x*w-pr.center.x,corner.y-(1-rect.pivot.y)*h-pr.center.y);
        }
    }
}
