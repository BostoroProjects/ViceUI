using UnityEngine;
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
            Owner?.Drag(Row,e.position,true);
        }
        public void OnDrag(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left) Owner?.Drag(Row,e.position,false);
        }
        public void OnDrop(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || !e.pointerDrag || !Row.ActionButton.IsInteractable()) return;
            if(e.pointerDrag.TryGetComponent<ViceDragTarget>(out var from) && from.Owner==Owner)
                Owner?.FinishDrag(from.Row,Row);
        }
        public void OnEndDrag(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left) Owner?.FinishDrag(Row,null);
        }
    }
}
