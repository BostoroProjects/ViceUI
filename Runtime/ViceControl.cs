using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    [Serializable] public class ViceSkinState
    {
        public Color bg, ink, edge;
        public float width;
    }

    // Lives on the native selectable (inside the HTML box for TMP controls).
    public sealed class ViceControl : MonoBehaviour, ISelectHandler, IDeselectHandler,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, ICancelHandler
    {
        [Serializable] public class Spec
        {
            public string id,kind,group,low,high,link,open;
            public int tab,order,minLength,maxLength,mask;
            public float step,@base;
            public bool customAppearance,required,readOnly,multiple,close,validate;
            public string[] optionValues,panels;
            public string tabPanel,context,tooltip;
            public Color accent,hint,row,rowBg,caret,thumb;
            public float thumbSize;
            public float[] inset;
            public ViceSkinState[] skins;
            public LabelStyle[] labels;
        }
        [Serializable] public class LabelStyle { public string id; public Color[] colors; }
        public TMP_Text[] captions;
        public Spec spec;
        public Spec[] themes;
        public void ApplyTheme(int index){
            if(themes==null || index>=themes.Length) return;
            spec=themes[index];
            if(Native is TMP_InputField input){input.placeholder.color=spec.hint;input.caretColor=spec.caret;}
            if(Native is Toggle toggle) toggle.graphic.color=spec.accent;
            if(Native is Slider slider){slider.fillRect.GetComponent<Image>().color=spec.accent;if(spec.thumbSize>0) slider.targetGraphic.color=spec.thumb;}
            if(Native is TMP_Dropdown menu){
                menu.itemText.color=spec.row;
                menu.template.GetComponent<Image>().color=spec.rowBg.a>0?spec.rowBg:spec.skins[0].bg;
            }
            Paint();
        }
        public bool insetBorder;
        public Image surface;
        public UnityEngine.UI.Outline edge;
        Selectable native;
        public Selectable Native => native ? native : (native=GetComponent<Selectable>());
        public ViceForm Form => GetComponentInParent<ViceForm>();
        public event Action<ViceControl> Action,Changed,Confirmed,Cancelled;
        bool hover,down,focus;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public bool Available
        {
            get
            {
                if(!isActiveAndEnabled) return false;
                var target=Native;
                // IsInteractable alone does not reflect a disabled Selectable component.
                return target && target.isActiveAndEnabled && target.IsInteractable() && Visible();
            }
        }
        readonly System.Collections.Generic.List<CanvasGroup> groups=new System.Collections.Generic.List<CanvasGroup>();
        bool Visible(){
            GetComponentsInParent(false,groups);
            foreach(var g in groups) if(g.alpha<=0) return false;
            return true;
        }
        public string Value {
            get {
                if(Native is TMP_InputField input) return input.text;
                if(Native is TMP_Dropdown menu) return menu.MultiSelect?menu.value.ToString(Inv):
                    menu.value<0?"":spec.optionValues[menu.value];
                if(Native is Toggle toggle) return toggle.isOn?"true":"false";
                if(Native is Slider slider) return slider.value.ToString("R",Inv);
                if(Native is ViceButton button) return button.Latched?"true":"false";
                return "";
            }
        }
        float Snap(float v) => spec.kind=="range" && spec.step>0?spec.@base+Mathf.Round((v-spec.@base)/spec.step)*spec.step:v;
        public void Set(string value,bool notify=false)
        {
            string old=Value;
            switch(Native)
            {
                case TMP_InputField input: input.SetTextWithoutNotify(value??""); break;
                case TMP_Dropdown menu:
                    int i=menu.MultiSelect?int.Parse(value,Inv):Array.IndexOf(spec.optionValues,value);
                    if(i<0 || (menu.MultiSelect && (i>>menu.options.Count)!=0)) throw new ArgumentOutOfRangeException(nameof(value));
                    menu.SetValueWithoutNotify(i); break;
                case Slider slider: slider.SetValueWithoutNotify(Snap(float.Parse(value,Inv))); break;
                case Toggle toggle:
                    toggle.SetIsOnWithoutNotify(bool.Parse(value));
                    if(toggle.isOn) UncheckPeers();
                    break;
                case ViceButton button: button.SetLatched(bool.Parse(value)); break;
                default: throw new InvalidOperationException(spec.id+" has no value");
            }
            Paint();
            if(notify && Value!=old) Changed?.Invoke(this);
        }
        ViceControl[] Group() => GetComponentInParent<Canvas>().GetComponentsInChildren<ViceControl>(true)
            .Where(c=>c.spec.kind=="radio" && c.spec.group==spec.group).ToArray();
        void UncheckPeers()
        {
            if(spec.kind=="radio") foreach(var c in Group()) if(c!=this){ ((Toggle)c.Native).SetIsOnWithoutNotify(false); c.Paint(); }
        }
        public string Error {
            get {
                if(!Native.IsInteractable() || spec.readOnly) return null;
                if(spec.kind=="radio"){
                    var peers=Group();
                    return peers.Any(p=>p.spec.required)&&!peers.Any(p=>((Toggle)p.Native).isOn)?"required":null;
                }
                string v=Value;
                if(spec.required && (v.Length==0 || Native is Toggle && v=="false" || spec.multiple && v=="0")) return "required";
                if(v.Length==0) return null;
                if(spec.minLength>0 && v.Length<spec.minLength) return "minlength";
                if(spec.maxLength>0 && v.Length>spec.maxLength) return "maxlength";
                if(spec.kind=="number"){
                    if(!double.TryParse(v,NumberStyles.Float,Inv,out double x) || double.IsNaN(x) || double.IsInfinity(x)) return "number";
                    if(double.TryParse(spec.low,NumberStyles.Float,Inv,out double min)&&x<min) return "min";
                    if(double.TryParse(spec.high,NumberStyles.Float,Inv,out double max)&&x>max) return "max";
                    if(spec.step>0){
                        double q=(x-spec.@base)/spec.step;
                        if(Math.Abs(q-Math.Round(q))>1e-5) return "step";
                    }
                }
                return null;
            }
        }
        void Awake()
        {
            if(Native is Button button) button.onClick.AddListener(Activate);
            if(Native is TMP_InputField input){
                input.onValueChanged.AddListener(_=>Change());
                input.onSubmit.AddListener(_=>Confirmed?.Invoke(this));
            }
            if(Native is TMP_Dropdown menu) menu.onValueChanged.AddListener(_=>Change());
            if(Native is Slider slider) slider.onValueChanged.AddListener(v=>{slider.SetValueWithoutNotify(Snap(v)); Change();});
            if(Native is Toggle toggle) toggle.onValueChanged.AddListener(on=>{
                if(spec.kind=="radio"&&!on){toggle.SetIsOnWithoutNotify(true);return;}
                UncheckPeers(); Change();
            });
        }
        void Change(){ Paint(); Changed?.Invoke(this); }
        void Activate(){
            if(!Available) return;
            if(spec.validate && Form && !Form.Validate()) return;
            Paint();
            Form?.Activate(this);
            Action?.Invoke(this);
            Confirmed?.Invoke(this);
        }
        bool wasAvailable;
        void LateUpdate(){
            if(Native && wasAvailable!=Native.IsInteractable()){
                down=false;
                Paint();
            }
        }
        void OnEnable()=>Paint();
        void OnDisable(){ hover=down=focus=false; }
        public void OnPointerClick(PointerEventData e){
            if(Available && e.button==PointerEventData.InputButton.Right) Form?.Popup(spec.context,e,true);
        }
        public void OnCancel(BaseEventData e){ Cancelled?.Invoke(this); Form?.Close(); }
        public void OnSelect(BaseEventData e){focus=true;Paint();}
        public void OnDeselect(BaseEventData e){focus=down=false;Paint();}
        public void OnPointerEnter(PointerEventData e){hover=true;Paint();if(Available) Form?.Popup(spec.tooltip,e,true);}
        public void OnPointerExit(PointerEventData e){hover=false;Paint();Form?.Popup(spec.tooltip,e,false);}
        public void OnPointerDown(PointerEventData e){down=Available && e.button==PointerEventData.InputButton.Left;Paint();}
        public void OnPointerUp(PointerEventData e){down=false;Paint();}
        public void Paint()
        {
            if(spec==null) return;
            wasAvailable=Native.IsInteractable();
            int state=!Native.IsInteractable()?4:down&&hover?2:Native is ViceButton b && b.Latched?5:focus?3:hover?1:0;
            if(captions!=null && spec.labels!=null) for(int i=0;i<captions.Length && i<spec.labels.Length;i++)
                if(captions[i]) captions[i].color=spec.labels[i].colors[state];
            if(!surface || spec?.skins==null || spec.skins.Length<5) return;
            int offset=spec.skins.Length==20?((Error!=null?5:0)+(Native is Toggle t && t.isOn?10:0)):0;
            var skin=spec.skins[offset+(!Native.IsInteractable()?4:down&&hover?2:focus?3:hover?1:0)];
            surface.color=skin.bg;
            if(insetBorder){
                var inset=Vector2.one*skin.width;
                surface.rectTransform.offsetMin=inset;
                surface.rectTransform.offsetMax=-inset;
            }
            edge.effectColor=skin.edge;
            edge.effectDistance=new Vector2(skin.width,-skin.width);
            edge.enabled=skin.width>0;
            if(Native is TMP_InputField input) input.textComponent.color=skin.ink;
            if(Native is TMP_Dropdown menu){
                menu.captionText.color=skin.ink;
                if(menu.MultiSelect) menu.captionText.text=string.Join(", ",menu.options.Where((o,i)=>(menu.value&(1<<i))!=0).Select(o=>o.text));
            }
        }
    }
}

