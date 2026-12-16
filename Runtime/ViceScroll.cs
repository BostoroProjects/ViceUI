using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // A scroll view that behaves as a browser one: a wheel turn scrolls along its own axis only (a vertical turn over a
    // strip that scrolls sideways scrolls the list around it), the turn passes to the view outside when this one cannot
    // move further that way, a drag across the axis of a one-axis view moves the view outside, and a control that gets
    // the focus is brought into view as Chrome's focus() does: left alone when it is fully visible, centred otherwise.
    [AddComponentMenu("ViceUI/Vice Scroll")]
    public class ViceScroll : ScrollRect
    {
        ScrollRect outer;
        bool routed;
        GameObject focused;

        ScrollRect Outer()
        {
            if(!outer && transform.parent) outer=transform.parent.GetComponentInParent<ScrollRect>();
            return outer;
        }

        // The content's edges along an axis in the viewport's local space, through the local transforms (world space
        // is empty until a canvas draws, and the view may sit in a scaled screen).
        void Edges(int axis,out float lo,out float hi)
        {
            lo=content.rect.min[axis];hi=content.rect.max[axis];
            for(Transform t=content;t && t!=viewport;t=t.parent)
            {
                lo=t.localPosition[axis]+lo*t.localScale[axis];
                hi=t.localPosition[axis]+hi*t.localScale[axis];
            }
        }

        // Whether the content can still move towards the start (toStart: left, top) or the end along an axis (0 = x, 1 = y).
        public bool CanMove(int axis,bool toStart)
        {
            if(!content || !viewport || !(axis==0?horizontal:vertical)) return false;
            Edges(axis,out float lo,out float hi);
            float viewLo=viewport.rect.min[axis],viewHi=viewport.rect.max[axis];
            if(axis==0) return toStart?lo<viewLo-.5f:hi>viewHi+.5f;
            return toStart?hi>viewHi+.5f:lo<viewLo-.5f;
        }

        public override void OnScroll(PointerEventData data)
        {
            if(!IsActive() || !content || !viewport) return;
            var d=data.scrollDelta;
            bool alongY=Mathf.Abs(d.y)>=Mathf.Abs(d.x);
            // Wheel up (y > 0) and x > 0 move towards the start, as ScrollRect reads them.
            bool mine=alongY?d.y!=0 && CanMove(1,d.y>0):d.x!=0 && CanMove(0,d.x>0);
            if(!mine)
            {
                if(Outer()) Outer().OnScroll(data);
                return;
            }
            var p=content.anchoredPosition;
            if(alongY) p.y-=d.y*scrollSensitivity;
            else p.x+=d.x*scrollSensitivity;
            content.anchoredPosition=p;
            ClampAxis(alongY?1:0);
        }

        // Dragging moves the content with the pointer (no inertia, as a mouse drag in a browser does nothing more);
        // a drag across the axis of a one-axis view moves the view outside. Positions go through the local
        // transforms and the canvas scale, never world space.
        Vector2 dragStart,contentStart;
        bool dragging;
        public bool RoutesDrag=>routed;

        public Vector2 PixelsPerUnit()
        {
            var canvas=GetComponentInParent<Canvas>();
            float k=canvas?canvas.rootCanvas.scaleFactor:1;
            Vector2 scale=new Vector2(k,k);
            for(Transform t=viewport;t && (!canvas || t!=canvas.rootCanvas.transform);t=t.parent) scale=Vector2.Scale(scale,t.localScale);
            return new Vector2(Mathf.Max(1e-5f,scale.x),Mathf.Max(1e-5f,scale.y));
        }

        public override void OnInitializePotentialDrag(PointerEventData data)
        {
            velocity=Vector2.zero;
            if(Outer()) Outer().OnInitializePotentialDrag(data);
        }
        public override void OnBeginDrag(PointerEventData data)
        {
            if(data.button!=PointerEventData.InputButton.Left || !IsActive()) return;
            var d=data.delta;
            bool alongY=Mathf.Abs(d.y)>=Mathf.Abs(d.x);
            routed=Outer() && !(alongY?vertical:horizontal);
            if(routed){ Outer().OnBeginDrag(data); return; }
            dragging=true;
            // From where the button went down, as the pointer has already moved by the drag threshold.
            dragStart=data.pressPosition;
            contentStart=content.anchoredPosition;
            OnDrag(data);
        }
        public override void OnDrag(PointerEventData data)
        {
            if(routed){ Outer().OnDrag(data); return; }
            if(!dragging || data.button!=PointerEventData.InputButton.Left) return;
            var moved=data.position-dragStart;
            var ppu=PixelsPerUnit();
            var p=contentStart;
            if(horizontal) p.x+=moved.x/ppu.x;
            if(vertical) p.y+=moved.y/ppu.y;
            content.anchoredPosition=p;
            if(horizontal) ClampAxis(0);
            if(vertical) ClampAxis(1);
        }
        public override void OnEndDrag(PointerEventData data)
        {
            if(routed) Outer().OnEndDrag(data);
            routed=false;
            dragging=false;
        }

        // Overlay scroll bars, kept in step through the local transforms (ScrollRect's own bars read world space).
        public Scrollbar barX,barY;
        bool listening;
        void ListenBars()
        {
            if(listening) return;
            listening=true;
            if(barX) barX.onValueChanged.AddListener(v=>FromBar(0,v));
            if(barY) barY.onValueChanged.AddListener(v=>FromBar(1,v));
        }
        void FromBar(int axis,float value)
        {
            if(!content || !viewport) return;
            Edges(axis,out float lo,out float hi);
            float range=Mathf.Max(0,(hi-lo)-viewport.rect.size[axis]);
            var p=content.anchoredPosition;
            // y: 1 is the top; x: 0 is the left.
            // How far the content has scrolled: its top above the view's top (y), the view's left past its left (x).
            if(axis==1) p.y+=(1-value)*range-(hi-viewport.rect.yMax);
            else p.x-=value*range-(viewport.rect.xMin-lo);
            content.anchoredPosition=p;
        }
        public void SyncBars()
        {
            ListenBars();
            if(!content || !viewport) return;
            for(int axis=0;axis<2;axis++)
            {
                var bar=axis==0?barX:barY;
                if(!bar) continue;
                Edges(axis,out float lo,out float hi);
                float size=hi-lo,view=viewport.rect.size[axis],range=size-view;
                bool needed=range>.5f;
                if(bar.gameObject.activeSelf!=needed) bar.gameObject.SetActive(needed);
                if(!needed) continue;
                bar.size=Mathf.Clamp01(view/size);
                float scrolled=axis==1?hi-viewport.rect.yMax:viewport.rect.xMin-lo;
                float t=Mathf.Clamp01(scrolled/range);
                bar.SetValueWithoutNotify(axis==1?1-t:t);
            }
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            ListenBars();
            SyncBars();
            var current=EventSystem.current?EventSystem.current.currentSelectedGameObject:null;
            if(current==focused) return;
            focused=current;
            // The innermost view around the control brings it into view, then each view outside it.
            if(current && content && current.transform.IsChildOf(content) && current.GetComponentInParent<ViceScroll>()==this)
                Reveal((RectTransform)current.transform);
        }

        // Brings a box inside the content into view along each axis that scrolls (centred unless fully visible), then
        // asks the views outside this one to do the same.
        public void Reveal(RectTransform target)
        {
            if(!content || !viewport || !target) return;
            var p=content.anchoredPosition;
            for(int axis=0;axis<2;axis++)
            {
                if(!(axis==0?horizontal:vertical)) continue;
                // The box in the viewport's local space, through the local transforms.
                float lo=target.rect.min[axis],hi=target.rect.max[axis];
                for(Transform t=target;t && t!=viewport;t=t.parent)
                {
                    lo=t.localPosition[axis]+lo*t.localScale[axis];
                    hi=t.localPosition[axis]+hi*t.localScale[axis];
                }
                float viewLo=viewport.rect.min[axis],viewHi=viewport.rect.max[axis];
                if(lo>=viewLo-.5f && hi<=viewHi+.5f) continue;
                float shift=(viewLo+viewHi)/2-(lo+hi)/2;
                // Keep the content inside the view (Clamped).
                p[axis]+=shift;
                content.anchoredPosition=p;
                ClampAxis(axis);
                p=content.anchoredPosition;
            }
            if(Outer() is ViceScroll up) up.Reveal(target);
        }

        void ClampAxis(int axis)
        {
            // Content edges in the viewport's space must cover the view.
            Edges(axis,out float lo,out float hi);
            float viewLo=viewport.rect.min[axis],viewHi=viewport.rect.max[axis],fix=0;
            if(hi-lo<=viewHi-viewLo) fix=axis==0?viewLo-lo:viewHi-hi;   // smaller than the view: keep to the start
            else if(lo>viewLo) fix=viewLo-lo;
            else if(hi<viewHi) fix=viewHi-hi;
            if(fix==0) return;
            var p=content.anchoredPosition;
            p[axis]+=fix;
            content.anchoredPosition=p;
        }
    }
}
