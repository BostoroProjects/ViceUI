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
        public string Id => listId;
        public int Capacity => slots.Count;
        public int Count { get; private set; }
        public ViceBindings this[int i] => slots[i];
        readonly HashSet<string> keys=new HashSet<string>(StringComparer.Ordinal);

#if UNITY_EDITOR
        public void Configure(string id,List<ViceBindings> rows)
        {
            listId=id;
            slots=rows;
        }
#endif
        public void Bind<T>(IReadOnlyList<T> source,Func<T,string> key,Action<ViceBindings,T> render,Action<string> click=null)
        {
            keys.Clear();
            for(int i=0;i<source.Count;i++)
            {
                string id=key(source[i]);
                if(string.IsNullOrEmpty(id) || !keys.Add(id))
                    throw new ArgumentException($"Invalid or duplicate key in {listId}: {id}");
            }
            string focus=null;
            var current=EventSystem.current?.currentSelectedGameObject;
            if(current) foreach(var slot in slots) if(slot.gameObject==current) focus=slot.Id;
            for(int i=0;i<source.Count;i++)
            {
                if(i==slots.Count)
                {
                    var copy=Instantiate(slots[0],transform,false);
                    copy.name=listId+"-"+i;
                    slots.Add(copy);
                }
                var item=slots[i];
                item.SetKey(key(source[i]),click);
                render(item,source[i]);
                if(!item.gameObject.activeSelf) item.gameObject.SetActive(true);
            }
            for(int i=source.Count;i<slots.Count;i++)
                if(slots[i].gameObject.activeSelf) slots[i].gameObject.SetActive(false);
            Count=source.Count;
            if(focus!=null && Count>0)
            {
                var next=slots[0];
                for(int i=0;i<Count;i++) if(slots[i].Id==focus) next=slots[i];
                if(next.ActionButton) next.ActionButton.Select();
            }
        }
    }
}
