using System;
using System.Collections.Generic;
using UnityEngine;

namespace ViceEmporium.ViceUI
{
    public sealed class ViceTheme : MonoBehaviour
    {
        [SerializeField] string[] names;
        [SerializeField] int active;
        readonly List<ViceSkin> targets=new List<ViceSkin>();
        public string Current=>names[active];
        public IReadOnlyList<string> Names=>names;

#if UNITY_EDITOR
        public void Configure(string[] variants)=>names=variants;
#endif
        public void Next()=>Set(names[(active+1)%names.Length]);

        public void Set(string theme)
        {
            int index=Array.IndexOf(names,theme);
            if(index<0) throw new ArgumentException("Unknown Vice UI theme "+theme+". Declare it in data-themes and rebuild. Available: "+string.Join(", ",names));
            if(index==active)return;
            // Include inactive panels and pooled rows created since the last change.
            GetComponentsInChildren(true,targets);
            foreach(var target in targets) target.Apply(index);
            targets.Clear();
            foreach(var c in GetComponentsInChildren<ViceControl>(true)) c.ApplyTheme(index);
            active=index;
        }
    }
}
