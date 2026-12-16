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
        IViceRowActions receiver;
        public void CancelDrag() => Finish(null);
        void OnDisable()=>CancelDrag();
        void Finish(ViceBindings target)
        {
            if(origin==null) return;
            var owner=receiver;
            var source=Row;
            bool valid=source && source.Id==origin && source.ActionButton.IsInteractable();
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
            if(e.button!=PointerEventData.InputButton.Left || !Row.ActionButton.IsInteractable()) return;
            e.eligibleForClick=false;
            origin=Row.Id;
            receiver=Owner;
            receiver?.Drag(Row,e.position,true);
        }
        public void OnDrag(PointerEventData e)
        {
            if(origin==null || e.button!=PointerEventData.InputButton.Left) return;
            if(Row.Id!=origin){CancelDrag();return;}
            receiver?.Drag(Row,e.position,false);
            var scroll=GetComponentInParent<ScrollRect>();
            if(!scroll || !scroll.viewport || !scroll.vertical) return;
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
            if(e.pointerDrag.TryGetComponent<ViceDragTarget>(out var from) && from.Owner==Owner)
                from.Finish(Row);
        }
        public void OnEndDrag(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left) CancelDrag();
        }
    }
}
