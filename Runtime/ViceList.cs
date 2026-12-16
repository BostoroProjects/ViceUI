using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ViceEmporium.ViceUI
{
    // Reuses views up to the largest list seen. Each action reads its current key.
    public sealed class ViceList : MonoBehaviour
    {
        [SerializeField] string listId;
        [SerializeField] List<ViceBindings> slots;
        // Fixed-slot screens bind actions to physical positions. New screens can retain the whole view by key.
        [SerializeField] bool keyed;
        public bool Keyed { get=>keyed; set=>keyed=value; }
        public string Id => listId;
        public int Capacity => slots.Count;
        public int Count { get; private set; }
        public ViceBindings this[int i] => slots[i];
        readonly HashSet<string> keys=new HashSet<string>(StringComparer.Ordinal);

        readonly Dictionary<string,ViceBindings> previous=new Dictionary<string,ViceBindings>(StringComparer.Ordinal);
        readonly Queue<ViceBindings> free=new Queue<ViceBindings>();
        readonly List<string> orderedKeys=new List<string>();

#if UNITY_EDITOR
        public void Configure(string id,List<ViceBindings> rows)
        {
            listId=id;
            slots=rows;
        }
#endif
        public void Bind<T>(IReadOnlyList<T> source,Func<T,string> key,Action<ViceBindings,T> render,Action<string> click=null)
        {
            if(binding) throw new InvalidOperationException($"Cannot bind {listId} from its own bind callback");
            binding=true;
            try { BindRows(source,key,render,click); }
            finally { binding=false; }
        }

        bool binding;
        void BindRows<T>(IReadOnlyList<T> source,Func<T,string> key,Action<ViceBindings,T> render,Action<string> click)
        {
            keys.Clear();
            orderedKeys.Clear();
            for(int i=0;i<source.Count;i++)
            {
                string id=key(source[i]);
                orderedKeys.Add(id);
                if(string.IsNullOrEmpty(id) || !keys.Add(id))
                    throw new ArgumentException($"Invalid or duplicate key in {listId}: {id}");
            }
            int focusIndex=-1;
            string focus=null;
            var current=EventSystem.current?.currentSelectedGameObject;
            if(current) for(int i=0;i<slots.Count;i++) if(current.transform.IsChildOf(slots[i].transform)){
                focus=slots[i].Id;focusIndex=i;break;
            }
            // Reserve surviving keys before recycling any views. Bindings, values and selection travel together.
            previous.Clear();
            free.Clear();
            foreach(var slot in slots){
                if(keyed && !string.IsNullOrEmpty(slot.Id) && keys.Contains(slot.Id) && !previous.ContainsKey(slot.Id))
                    previous.Add(slot.Id,slot);
                else free.Enqueue(slot);
            }
            int first=slots.Count>0?slots[0].transform.GetSiblingIndex():0;
            for(int i=0;i<source.Count;i++)
            {
                string id=orderedKeys[i];
                if(!previous.TryGetValue(id,out var item)){
                    if(free.Count>0) item=free.Dequeue();
                    else{
                        item=Instantiate(slots[0],transform,false);
                        item.name=listId+"-"+slots.Count;
                        slots.Add(item);
                    }
                    if(item.Id!=id && item.ActionButton is ViceButton button) button.SetLatched(false);
                }
                slots[i]=item;
                if(keyed && item.transform.GetSiblingIndex()!=first+i) item.transform.SetSiblingIndex(first+i);
                item.SetKey(id,click);
                render(item,source[i]);
                if(!item.gameObject.activeSelf) item.gameObject.SetActive(true);
            }
            for(int i=source.Count;i<slots.Count;i++)
            {
                slots[i]=free.Dequeue();
                if(slots[i].gameObject.activeSelf) slots[i].gameObject.SetActive(false);
            }
            Count=source.Count;
            if(focus!=null && Count>0)
            {
                var next=slots[Math.Min(focusIndex,Count-1)];
                for(int i=0;i<Count;i++) if(slots[i].Id==focus) next=slots[i];
                if(next.ActionButton && !current.transform.IsChildOf(next.transform)) next.ActionButton.Select();
            }
        }
    }
}
