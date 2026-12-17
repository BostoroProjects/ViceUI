using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // Serialized references survive prefab instantiation, including repeated rows.
    public sealed class ViceBindings : MonoBehaviour
    {
        [Serializable] public class Field
        {
            public string key,locale,fallback;
            // Key of a formatted part of the label (a run of ViceText), or empty for the whole label.
            public string part;
            public bool upper;
            public GameObject target;
            public TMP_Text text;
            public Image image;
            public ViceImage picture;
            // Keep only the last conversion, even for recycled list rows.
            [NonSerialized] string original,uppercase;
            public void SetUpper(string value)
            {
                if(original!=value)
                {
                    original=value;
                    uppercase=value?.ToUpperInvariant();
                }
                Show(uppercase);
            }
            public void Show(string value)
            {
                if(!string.IsNullOrEmpty(part) && text && text.TryGetComponent<ViceText>(out var exact) && exact.SetPart(part,value)) return;
                Show(text,value);
            }
            // Values go through ViceText when the label has one, so CSS white-space,
            // text-transform and escaping apply to them as to the compiled text.
            public static void Show(TMP_Text label,string value)
            {
                if(label.TryGetComponent<ViceText>(out var exact)) exact.Set(value);
                else label.text=value ?? "";
            }
        }
        [SerializeField] Field[] fields;
        [SerializeField] string itemId;
        [SerializeField] Button action;
        public string Id => itemId;
        [SerializeField] string previewId;
        public string PreviewId => previewId;
        public Button ActionButton => action;
        Action<string> callback;
        bool listening;

        void OnEnable() => ViceSrgbSurface.RegisterLegacy(this);

#if UNITY_EDITOR
        public void Configure(Field[] entries,string id)
        {
            fields=entries;
            itemId=id;
            previewId=id;
            action=GetComponent<Button>();
        }
#endif
        public void SetKey(string id,Action<string> onClick)
        {
            if(itemId!=id && TryGetComponent<ViceDragTarget>(out var drag)) drag.CancelDrag();
            itemId=id;
            callback=onClick;
            if (listening || !action) return;
            action.onClick.AddListener(Invoke);
            listening=true;
        }

        void Invoke() => callback?.Invoke(itemId);

        public Field this[string key]
        {
            get
            {
                foreach (var field in fields) if (field.key==key) return field;
                throw new ArgumentException($"Unknown Vice UI binding {name}/{key}");
            }
        }

        public void Text(string key,string value) => this[key].Show(value);
        // A bound image: an <img> keeps its object-fit, object-position and corners (ViceImage).
        public void Sprite(string key,Sprite value)
        {
            var field=this[key];
            if(field.picture) field.picture.Sprite=value;
            else field.image.sprite=value;
        }
        public void Enable(string key,bool enabled)
        {
            var target=this[key].target.GetComponentInChildren<Selectable>(true);
            target.interactable=enabled;
            target.GetComponent<ViceControl>()?.Paint();
        }
        public void Value(string key,string value,bool notify=false) =>
            this[key].target.GetComponentInChildren<ViceControl>(true).Set(value,notify);
        public void Select(string key,bool selected)
        {
            var target=this[key].target;
            if(target.TryGetComponent<ViceButton>(out var button)) button.SetLatched(selected);
            else Value(key,selected.ToString());
        }
        public void Show(string key,bool visible)
        {
            var target=this[key].target;
            // Elements that @media can hide keep the game's choice separately from the profile's.
            if(target.TryGetComponent<ViceProfileGate>(out var gate)) { gate.SetShown(visible); return; }
            if(target.activeSelf!=visible) target.SetActive(visible);
        }

        public void Localize(Func<string,string> translate)
        {
            foreach(var field in fields)
            {
                if(string.IsNullOrEmpty(field.locale)) continue;
                var value=translate?.Invoke(field.locale);
                if(string.IsNullOrEmpty(value) || value==field.locale) value=field.fallback;
                if(field.upper) field.SetUpper(value);
                else field.Show(value);
            }
        }

        // Also selects the fonts that CSS gives this language, for example through :lang().
        public void Localize(Func<string,string> translate,string language)
        {
            ViceText.SetLanguage(gameObject,language);
            Localize(translate);
        }
    }
}
