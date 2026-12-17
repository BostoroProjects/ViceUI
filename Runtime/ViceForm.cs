using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace ViceEmporium.ViceUI
{
    public sealed class ViceForm : MonoBehaviour
    {
        public string[] dialogs;
        Transform modal;
        RectTransform context;
        GameObject previous,shield;

        void OnEnable() => ViceSrgbSurface.RegisterLegacy(this);
        void BlockBehind(Transform panel){
            if(!shield){
                shield=new GameObject("Modal blocker",typeof(RectTransform),typeof(Image),typeof(LayoutElement));
                shield.GetComponent<Image>().color=Color.clear;
                shield.GetComponent<LayoutElement>().ignoreLayout=true;
            }
            shield.SetActive(true);
            var r=(RectTransform)shield.transform;
            r.SetParent(panel.parent,false);
            panel.SetAsLastSibling();
            r.SetSiblingIndex(panel.GetSiblingIndex()-1);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
        }
        public ViceControl this[string id] => GetComponentsInChildren<ViceControl>(true).FirstOrDefault(c=>c.spec.id==id);
        public Transform Find(string id)=>GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==id);
        ViceControl[] Ordered()=> (modal?modal:transform).GetComponentsInChildren<ViceControl>()
            .Where(c=>c.Available&&c.spec.tab>=0).OrderBy(c=>c.spec.tab==0?int.MaxValue:c.spec.tab).ThenBy(c=>c.spec.order).ToArray();
        public bool Validate(){
            foreach(var c in (modal?modal:transform).GetComponentsInChildren<ViceControl>()) if(c.Available && c.Error!=null){ c.Native.Select(); return false; }
            return true;
        }
        public void Tab(bool backwards=false){
            var list=Ordered();
            if(list.Length==0 || !EventSystem.current) return;
            int i=System.Array.FindIndex(list,c=>c.gameObject==EventSystem.current.currentSelectedGameObject);
            if(i<0) i=backwards?0:-1;
            list[(i+list.Length+(backwards?-1:1))%list.Length].Native.Select();
        }
        internal void Popup(string id,PointerEventData e,bool show)
        {
            if(string.IsNullOrEmpty(id)) return;
            var r=Find(id) as RectTransform;
            if(!r) return;
            if(show && e.button==PointerEventData.InputButton.Right){
                if(context && context!=r) context.gameObject.SetActive(false);
                context=r;
            }
            r.gameObject.SetActive(show);
            if(!show) return;
            var parent=(RectTransform)r.parent;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,e.position,e.enterEventCamera,out var p)) return;
            var area=parent.rect;
            float x=p.x+12+r.rect.width>area.xMax?p.x-r.rect.width-12:p.x+12;
            float y=p.y-12-r.rect.height<area.yMin?p.y+12:p.y-r.rect.height-12;
            r.localPosition=new Vector3(Mathf.Clamp(x,area.xMin,area.xMax-r.rect.width)-r.rect.xMin,
                Mathf.Clamp(y,area.yMin,area.yMax-r.rect.height)-r.rect.yMin,0);
            r.SetAsLastSibling();
        }
        internal void Activate(ViceControl c)
        {
            if(c.spec.kind=="summary") foreach(string id in c.spec.panels){
                var body=Find(id);
                if(body) body.gameObject.SetActive(!body.gameObject.activeSelf);
            }
            if(!string.IsNullOrEmpty(c.spec.tabPanel)){
                foreach(var tab in c.transform.parent.GetComponentsInChildren<ViceControl>(true)){
                    if(string.IsNullOrEmpty(tab.spec.tabPanel)) continue;
                    Find(tab.spec.tabPanel)?.gameObject.SetActive(tab==c);
                    if(tab.Native is ViceButton b) b.SetLatched(tab==c);
                }
            }
            if(c.spec.close){ Close(); return; }
            if(!string.IsNullOrEmpty(c.spec.open)){
                var panel=Find(c.spec.open);
                if(!panel) return;
                if(dialogs.Contains(c.spec.open)){
                    if(modal) Close();
                    previous=c.gameObject;
                    modal=panel;
                    BlockBehind(panel);
                    panel.gameObject.SetActive(true);
                    Tab();
                }else panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            }
            if(c.spec.link?.StartsWith("#")==true) Find(c.spec.link.Substring(1))?.GetComponentInChildren<Selectable>()?.Select();
        }
        public void Close(){
            if(context && context.gameObject.activeSelf){
                context.gameObject.SetActive(false);
                context=null;
                return;
            }
            if(!modal) return;
            modal.gameObject.SetActive(false);
            modal=null;
            if(shield) shield.SetActive(false);
            // The opener may have been hidden, disabled or removed while the modal was open.
            var opener=previous ? previous.GetComponent<ViceControl>() : null;
            previous=null;
            var es=EventSystem.current;
            if(!es) return;
            if(opener && opener.Available) es.SetSelectedGameObject(opener.gameObject);
            else
            {
                es.SetSelectedGameObject(null);
                Tab();
            }
        }
        void LateUpdate(){
            if(!EventSystem.current) return;
            var selected=EventSystem.current.currentSelectedGameObject;
            if(modal && (!selected || !selected.transform.IsChildOf(modal))) Tab();
        }
        void OnGUI(){
            var e=Event.current;
            if(e.type!=EventType.KeyDown || !EventSystem.current) return;
            var selected=EventSystem.current.currentSelectedGameObject;
            if(selected && !selected.transform.IsChildOf(transform)) return;
            if(e.keyCode==KeyCode.Escape){
                foreach(var drag in GetComponentsInChildren<ViceDragTarget>()) drag.CancelDrag();
                if(context && context.gameObject.activeSelf) Close();
            }
            if(e.keyCode==KeyCode.Tab){Tab(e.shift);e.Use();}
        }
    }
}
