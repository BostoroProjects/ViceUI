using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ViceEmporium.ViceUI
{
    public interface IViceRowActions
    {
        void Hover(ViceBindings row,bool inside);
        void Context(ViceBindings row,Vector2 position);
        void Drag(ViceBindings row,Vector2 position,bool begin);
        void FinishDrag(ViceBindings source,ViceBindings destination);
    }

    // Opt-in only. Normal scroll rows keep their parent ScrollRect drag handler.
    public sealed class ViceDragTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        string origin;
        int pointer;
        RectTransform viewport;
        Rect bounds;
        ScrollRect scroll;
        PointerEventData gesture;
        bool scrolling;
        public bool Dragging=>origin!=null;
        bool Valid=>Row && Row.Id==origin && Row.ActionButton && Row.ActionButton.IsInteractable()
            && Owner==receiver && viewport && viewport.rect==bounds;
        IViceRowActions receiver;
        public void CancelDrag(){
            if(scrolling && scroll) scroll.OnEndDrag(gesture);
            scrolling=false;
            gesture=null;
            Finish(null);
        }
        void OnDisable()=>CancelDrag();
        void Finish(ViceBindings target)
        {
            if(origin==null) return;
            var owner=receiver;
            var source=Row;
            bool valid=Valid;
            origin=null;
            receiver=null;
            owner?.FinishDrag(source,valid?target:null);
        }
        ViceBindings Row => GetComponent<ViceBindings>();
        IViceRowActions Owner => GetComponentInParent<IViceRowActions>();
        public void OnPointerEnter(PointerEventData e)
        {
            if(Row.ActionButton.IsInteractable()) Owner?.Hover(Row,true);
        }
        public void OnPointerExit(PointerEventData e) => Owner?.Hover(Row,false);
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Right && Row.ActionButton.IsInteractable())
                Owner?.Context(Row,e.position);
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if(Dragging || scrolling || e.button!=PointerEventData.InputButton.Left) return;
            scroll=GetComponentInParent<ScrollRect>();
            pointer=e.pointerId;
            gesture=e;
            // Vertical swipes scroll. Start sideways to pick up a row in a vertical list.
            var delta=e.position-e.pressPosition;
            if(scroll && scroll.isActiveAndEnabled && (scroll.vertical && Mathf.Abs(delta.y)>Mathf.Abs(delta.x)
                || !Row.ActionButton.IsInteractable())){
                scrolling=true;
                e.eligibleForClick=false;
                scroll.OnBeginDrag(e);
                return;
            }
            if(!Row.ActionButton.IsInteractable() || Owner==null || Row.Id==null) return;
            if(scroll) scroll.StopMovement();
            viewport=scroll && scroll.viewport ? scroll.viewport : transform.root as RectTransform;
            if(!viewport) viewport=(RectTransform)transform;
            bounds=viewport.rect;
            e.eligibleForClick=false;
            origin=Row.Id;
            receiver=Owner;
            receiver?.Drag(Row,e.position,true);
        }
        public void OnDrag(PointerEventData e)
        {
            if(pointer!=e.pointerId || e.button!=PointerEventData.InputButton.Left) return;
            if(scrolling && scroll){scroll.OnDrag(e);return;}
            if(!Dragging) return;
            if(!Valid){CancelDrag();return;}
            gesture=e;
            receiver?.Drag(Row,e.position,false);
            }
        void LateUpdate()
        {
            if(!Dragging) return;
            if(!Valid){CancelDrag();return;}
            if(!scroll || !scroll.viewport || !scroll.content || !scroll.vertical) return;
            var e=gesture;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(scroll.viewport,e.position,e.pressEventCamera,out var p)){
                var r=scroll.viewport.rect;
                float extent=scroll.content.rect.height-r.height;
                if(extent>0 && p.x>=r.xMin && p.x<=r.xMax){
                    float dy=p.y>r.yMax-24?1:p.y<r.yMin+24?-1:0;
                    scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+dy*360*Time.unscaledDeltaTime/extent);
                }
            }
        }
        public void OnDrop(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || !e.pointerDrag || !Row.ActionButton.IsInteractable()) return;
            if(e.pointerDrag.TryGetComponent<ViceDragTarget>(out var from) && from.pointer==e.pointerId && from.Owner==Owner && from!=this)
                from.Finish(Row);
        }
        public void OnEndDrag(PointerEventData e)
        {
            if(e.pointerId==pointer && e.button==PointerEventData.InputButton.Left) CancelDrag();
        }
    }
}
