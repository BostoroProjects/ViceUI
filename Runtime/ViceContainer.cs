using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // A size container (container-type: inline-size) whose @container rules switch at runtime: its content width picks
    // a state (how many of the condition edges it reaches), and the descendants take that state's rules — live layouts
    // (ViceLayout.states), item rules (ViceLayoutItem.states) and display:none (targets). The state Chrome had at
    // export uses the profile's own rules.
    [DisallowMultipleComponent]
    public sealed class ViceContainer : MonoBehaviour
    {
        [System.Serializable] public class Target { public GameObject target; public bool[] hidden; }
        public float[] bounds;
        public int natural;
        public ViceLayout[] layouts;
        public ViceLayoutItem[] items;
        public Target[] targets;
        int current=-2;
        public int State=>current;

        void OnEnable(){ current=-2; Apply(); }
        void OnRectTransformDimensionsChange(){ if(isActiveAndEnabled) Apply(); }
        void LateUpdate()=>Apply();

        // The content width: the box without the padding and border of its own live layout.
        float ContentWidth()
        {
            var rect=(RectTransform)transform;
            float w=rect.rect.width;
            if(TryGetComponent<ViceLayout>(out var own)) w-=own.PaddingLeft+own.PaddingRight;
            return w;
        }

        public void Apply()
        {
            if(bounds==null) return;
            float w=ContentWidth();
            int index=0;
            foreach(var b in bounds) if(w>=b-.01f) index++;
            if(index==current) return;
            current=index;
            int state=index==natural?-1:index;
            var dirty=new HashSet<RectTransform>();
            if(layouts!=null) foreach(var l in layouts) if(l){ l.SetContainerState(state); dirty.Add((RectTransform)l.transform); }
            if(items!=null) foreach(var i in items) if(i){ i.state=state; if(i.transform.parent is RectTransform p) dirty.Add(p); }
            if(targets!=null) foreach(var t in targets)
                if(t.target && t.hidden!=null && index<t.hidden.Length && t.target.activeSelf==t.hidden[index]) t.target.SetActive(!t.hidden[index]);
            foreach(var r in dirty) LayoutRebuilder.MarkLayoutForRebuild(r);
        }
    }
}
