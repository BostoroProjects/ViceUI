using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    public sealed class ViceLabel : MonoBehaviour, IPointerClickHandler
    {
        public string target;
        public void OnPointerClick(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left) return;
            var control=GetComponentInParent<ViceForm>()?[target];
            if(!control || !control.Available) return;
            control.Native.Select();
            if(control.Native is Toggle toggle) toggle.OnPointerClick(e);
        }
    }
}
