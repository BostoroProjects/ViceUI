using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ViceEmporium.ViceUI;

namespace ViceEmporium.ViceUI.Editor
{
    public static partial class ViceUIPrefabBuilder
    {
        static void BindThemes(string name,Transform root,Node data,Texture2D atlas,string inputDirectory,string outputDirectory)
        {
            var variants=new List<Node>{data};
            var textures=new List<Texture2D>{atlas};
            foreach(string theme in data.themes.Skip(1))
            {
                if(!System.Text.RegularExpressions.Regex.IsMatch(theme,"^[a-z][a-z0-9-]*$"))
                    throw new Exception("Invalid theme id");
                var key=name+"-"+theme;
                var other=JsonUtility.FromJson<Node>(File.ReadAllText(Path.Combine(inputDirectory,key+".json")));
                variants.Add(other);
                textures.Add(ImportAtlas(key,other,inputDirectory,outputDirectory));
            }
            var manager=root.gameObject.AddComponent<ViceTheme>();
            manager.Configure(data.themes);
            void Visit(Transform parent,Node[] nodes)
            {
                var n=nodes[0];
                var obj=parent.Find(n.id);
                if(n.affine)obj=obj.Find("@axis/"+n.id);
                if(!string.IsNullOrEmpty(n.control) && !string.IsNullOrEmpty(n.spec?.id))
                    obj.GetComponentInChildren<ViceControl>(true).themes=nodes.Select(v=>v.spec).ToArray();
                if(n.nextTheme) WireAction(obj.GetComponent<Button>(),manager.Next);
                var surface=n.tile!=null&&obj.Find("Decoration") is Transform deco?deco.GetComponent<Graphic>():obj.GetComponent<Graphic>();
                if(!string.IsNullOrEmpty(n.image))surface=null;
                var text=obj.Find(n.id+"-text")?.GetComponent<TMP_Text>();
                if((surface||text)&&string.IsNullOrEmpty(n.control))
                {
                    var styles=new ViceSkin.Variant[nodes.Length];
                    for(int i=0;i<nodes.Length;i++)
                    {
                        var item=nodes[i];
                        var texture=textures[i];
                        Rect UV(Tile tile)=>tile==null||tile.w==0?default:new Rect(
                            (float)tile.x/texture.width,1f-(float)(tile.y+tile.h)/texture.height,
                            (float)tile.w/texture.width,(float)tile.h/texture.height);
                        styles[i]=new ViceSkin.Variant{
                            background=item.bg,ink=item.ink,atlas=texture,uv=UV(item.tile),
                            hover=item.hoverFrames?.Select(UV).ToArray(),
                            looks=item.states?.Select(st=>new ViceButton.Look{
                                uv=UV(st.tile),bg=st.bg,ink=st.ink,pose=st.pose,sx=st.sx,sy=st.sy,alpha=st.alpha
                            }).ToArray()
                        };
                    }
                    obj.gameObject.AddComponent<ViceSkin>().Configure(surface,text,styles);
                }
                var container=Inner(n,obj);
                for(int i=0;i<n.children.Length;i++)Visit(container,nodes.Select(v=>v.children[i]).ToArray());
            }
            Visit(root,variants.ToArray());
        }

    }
}
