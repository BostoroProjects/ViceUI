using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using ViceEmporium.ViceUI;

namespace ViceEmporium.ViceUI.Editor
{
    public static partial class ViceUIPrefabBuilder
    {
        static void Stretch(RectTransform r)
        {
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
        }

        static RectTransform Flow(Node n,RectTransform r)
        {
            if (string.IsNullOrEmpty(n.flow) || n.children.Length==0) return r;
            if (n.flow=="row")
            {
                var grid=r.gameObject.AddComponent<GridLayoutGroup>();
                grid.cellSize=new Vector2(n.children[0].w,n.children[0].h);
                grid.spacing=new Vector2(n.gapX,n.gapY);
                return r;
            }
            var container=r;
            if (n.list)
            {
                var scroll=r.gameObject.AddComponent<ScrollRect>();
                scroll.vertical=true;
                scroll.horizontal=false;
                scroll.movementType=ScrollRect.MovementType.Clamped;
                scroll.scrollSensitivity=38;
                var viewport=Rect("Viewport",r,r.gameObject.scene);
                Stretch(viewport);
                viewport.gameObject.AddComponent<Image>();
                viewport.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                container=Rect("Content",viewport,r.gameObject.scene);
                container.anchorMin=Vector2.up;
                container.anchorMax=Vector2.one;
                container.pivot=Vector2.up;
                container.sizeDelta=Vector2.zero;
                scroll.viewport=viewport;
                scroll.content=container;
                container.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            }
            var column=container.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing=n.gapY;
            column.childControlHeight=column.childControlWidth=false;
            column.childForceExpandHeight=column.childForceExpandWidth=false;
            return container;
        }

        static void Control(Node n,RectTransform r,TMP_FontAsset font)
        {
            var accent=n.spec?.accent??new Color32(255,63,168,255);
            var gold=new Color32(233,178,92,255);
            var bg=r.gameObject.AddComponent<Image>();
            bg.color=n.bg;
            Selectable control;
            if (n.control=="checkbox" || n.control=="radio")
            {
                var toggle=r.gameObject.AddComponent<Toggle>();
                var mark=Rect("Check",r,r.gameObject.scene);
                Stretch(mark);
                mark.offsetMin=Vector2.one*5;
                mark.offsetMax=-mark.offsetMin;
                toggle.graphic=mark.gameObject.AddComponent<Image>();
                toggle.graphic.color=accent;
                toggle.targetGraphic=bg;
                toggle.toggleTransition=Toggle.ToggleTransition.None;
                toggle.isOn=n.@checked;
                control=toggle;
            }
            else if (n.control=="range" || n.control=="meter" || n.control=="progress")
            {
                var slider=r.gameObject.AddComponent<Slider>();
                var track=Rect("Track",r,r.gameObject.scene);
                Stretch(track);
                track.offsetMin=new Vector2(10,0);
                track.offsetMax=new Vector2(-10,0);
                var fill=Rect("Fill",track,r.gameObject.scene);
                Stretch(fill);
                var fillImage=fill.gameObject.AddComponent<Image>();
                fillImage.color=accent;
                if(n.control=="range" && n.spec?.customAppearance==true) fillImage.enabled=false;
                var handle=Rect("Handle",track,r.gameObject.scene);
                handle.pivot=Vector2.one*.5f;
                handle.sizeDelta=new Vector2(20,10);
                slider.targetGraphic=handle.gameObject.AddComponent<Image>();
                slider.targetGraphic.color=gold;
                if(n.spec?.thumbSize>0){
                    float size=n.spec.thumbSize;
                    slider.targetGraphic.color=n.spec.thumb;
                    track.offsetMin=new Vector2(size/2,0);
                    track.offsetMax=-track.offsetMin;
                    handle.sizeDelta=new Vector2(size,size-n.h);
                }
                slider.fillRect=fill;
                slider.handleRect=handle;
                slider.minValue=n.min;
                slider.maxValue=n.max;
                slider.wholeNumbers=n.step==1 && n.min==Mathf.Round(n.min);
                if(n.control!="range"){
                    handle.gameObject.SetActive(false);
                    slider.wholeNumbers=false;
                    track.offsetMin=track.offsetMax=Vector2.zero;
                }
                slider.value=float.Parse(n.value,CultureInfo.InvariantCulture);
                control=slider;
            }
            else
            {
                var obj=n.control=="select"?TMP_DefaultControls.CreateDropdown(default):TMP_DefaultControls.CreateInputField(default);
                SceneManager.MoveGameObjectToScene(obj,r.gameObject.scene);
                obj.transform.SetParent(r,false);
                Stretch((RectTransform)obj.transform);
                obj.GetComponent<Image>().color=n.bg;
                foreach(var text in obj.GetComponentsInChildren<TMP_Text>(true))
                {
                    text.font=font;
                    text.fontSize=n.size;
                    text.color=n.ink;
                    text.richText=false;
                    text.alignment=TextAlignmentOptions.Left;
                }
                if(n.control=="select")
                {
                    var menu=obj.GetComponent<TMP_Dropdown>();
                    menu.ClearOptions();
                    menu.AddOptions(n.options.ToList());
                    menu.MultiSelect=n.spec?.multiple==true;
                    menu.value=menu.MultiSelect?n.spec.mask:n.index;
                    menu.RefreshShownValue();
                    menu.itemText.color=n.spec?.row??new Color32(35,21,41,255);
                    if(n.spec!=null) menu.template.GetComponent<Image>().color=n.spec.rowBg.a>0?n.spec.rowBg:n.bg;
                    var arrow=(RectTransform)obj.transform.Find("Arrow");
                    arrow.GetComponent<Image>().enabled=false;
                    if(n.spec?.customAppearance==true){
                        arrow.gameObject.SetActive(false);
                        var pad=n.spec.inset;
                        if(pad?.Length==4){
                            var caption=menu.captionText.rectTransform;
                            caption.offsetMin=new Vector2(pad[0],pad[1]);
                            caption.offsetMax=new Vector2(-pad[2],-pad[3]);
                        }
                    }
                    else foreach(int sign in new[]{-1,1})
                    {
                        var stroke=Rect("Chevron",arrow,r.gameObject.scene);
                        stroke.anchorMin=stroke.anchorMax=stroke.pivot=Vector2.one*.5f;
                        stroke.sizeDelta=new Vector2(12,3);
                        stroke.anchoredPosition=new Vector2(sign*4,0);
                        stroke.localRotation=Quaternion.Euler(0,0,sign*45);
                        var ink=stroke.gameObject.AddComponent<Image>();
                        ink.color=gold;
                        ink.raycastTarget=false;
                    }
                    control=menu;
                }
                else
                {
                    var input=obj.GetComponent<TMP_InputField>();
                    input.richText=false;
                    input.readOnly=n.spec?.readOnly==true;
                    if(n.spec?.maxLength>0) input.characterLimit=n.spec.maxLength;
                    if(n.control=="textarea") {
                        input.lineType=TMP_InputField.LineType.MultiLineNewline;
                        input.textComponent.alignment=TextAlignmentOptions.TopLeft;
                    }
                    if(n.control=="password") input.inputType=TMP_InputField.InputType.Password;
                    if(n.spec!=null) input.placeholder.color=n.spec.hint;
                    input.text=n.value;
                    ((TMP_Text)input.placeholder).text=n.placeholder;
                    input.customCaretColor=true;
                    input.caretColor=n.spec?.caret??gold;
                    if(n.spec?.inset?.Length==4){
                        var pad=n.spec.inset;
                        input.textViewport.offsetMin=new Vector2(pad[0],pad[1]);
                        input.textViewport.offsetMax=new Vector2(-pad[2],-pad[3]);
                        var hint=(TMP_Text)input.placeholder;
                        hint.fontStyle=FontStyles.Normal;
                        hint.alignment=input.textComponent.alignment;
                    }
                    control=input;
                }
            }
            control.interactable=!n.disabled;
            if(n.spec!=null)
            {
                control.transition=Selectable.Transition.None;
                var view=control.gameObject.AddComponent<ViceControl>();
                view.spec=n.spec;
                // Outline grows outwards. Inset only its mesh, preserving the HTML hit box.
                var surface=Rect("Control surface",r,r.gameObject.scene);
                surface.SetAsFirstSibling();
                Stretch(surface);
                bg.color=Color.clear;
                view.surface=surface.gameObject.AddComponent<Image>();
                view.insetBorder=true;
                view.surface.raycastTarget=false;
                if(control.transform!=r) control.GetComponent<Image>().color=Color.clear;
                var edge=surface.gameObject.AddComponent<UnityEngine.UI.Outline>();
                edge.useGraphicAlpha=false;
                view.edge=edge;
                view.Paint();
            }
        }

    }
}
