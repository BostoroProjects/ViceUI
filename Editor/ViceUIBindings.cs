using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ViceEmporium.ViceUI;
using Object=UnityEngine.Object;

namespace ViceEmporium.ViceUI.Editor
{
    public static partial class ViceUIPrefabBuilder
    {
        static ViceImage PictureOf(Transform t)
        {
            if(t.TryGetComponent<ViceImage>(out var own)) return own;
            var child=t.Find("Picture");
            return child && child.TryGetComponent<ViceImage>(out var inner) ? inner : null;
        }
        static void BindFields(Transform root,Node data)
        {
            var page=new List<ViceBindings.Field>();
            void Walk(Node node,Transform parent,List<ViceBindings.Field> fields)
            {
                var target=parent.Find(node.id);
                if(!target) throw new Exception("Missing node "+node.id);
                if(node.hidden) target.gameObject.SetActive(false);
                var slot=target;
                if(node.affine) target=target.Find("@axis/"+node.id);
                if(!string.IsNullOrEmpty(node.field)||!string.IsNullOrEmpty(node.loc))
                {
                    var key=string.IsNullOrEmpty(node.field)?node.id:node.field;
                    if(fields.Any(f=>f.key==key))throw new Exception("Duplicate binding "+key);
                    fields.Add(new ViceBindings.Field{
                        key=key,locale=node.loc,upper=node.upper,fallback=node.text,target=slot.gameObject,
                        text=target.Find(node.id+"-text")?.GetComponent<TMP_Text>(),
                        image=PictureOf(target) is ViceImage bound ? bound : target.GetComponent<Image>(),
                        picture=PictureOf(target)
                    });
                }
                // Bound parts of formatted text: <b data-field="count">12</b> inside a paragraph.
                foreach(var run in node.runs??Array.Empty<TextRun>())
                {
                    if(string.IsNullOrEmpty(run.field) && string.IsNullOrEmpty(run.loc)) continue;
                    var key=string.IsNullOrEmpty(run.field)?run.loc:run.field;
                    if(fields.Any(f=>f.key==key))throw new Exception("Duplicate binding "+key);
                    fields.Add(new ViceBindings.Field{
                        key=key,locale=run.loc,part=key,fallback=node.text.Substring(run.start,run.end-run.start),target=slot.gameObject,
                        text=target.Find(node.id+"-text")?.GetComponent<TMP_Text>()
                    });
                }
                var rows=new List<ViceBindings>();
                var container=Inner(node,target);
                foreach(var child in node.children)
                {
                    if(string.IsNullOrEmpty(child.row)) Walk(child,container,fields);
                    else
                    {
                        var item=new List<ViceBindings.Field>();
                        Walk(child,container,item);
                        var binding=container.Find(child.id).gameObject.AddComponent<ViceBindings>();
                        binding.Configure(item.ToArray(),child.row);
                        rows.Add(binding);
                    }
                }
                if(rows.Count>0) container.gameObject.AddComponent<ViceList>().Configure(node.repeat,rows);
            }
            Walk(data,root,page);
            if(page.Count>0) root.gameObject.AddComponent<ViceBindings>().Configure(page.ToArray(),"");
        }

    }
}
