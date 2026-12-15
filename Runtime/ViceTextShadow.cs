using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // CSS text-shadow for a live label: the glyphs are drawn into a texture whenever the text, its size or its font
    // change, blurred with a Gaussian of sigma = blur / 2 (as Chrome), and shown tinted and offset behind the label, one
    // image per shadow (the first shadow on top). A changed text never leaves the old text's shadow behind.
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class ViceTextShadow : MonoBehaviour
    {
        [Serializable] public struct Shadow { public Color color; public float x, y, blur; }
        [SerializeField] public Shadow[] shadows=new Shadow[0];

        TMP_Text label;
        RawImage[] layers=new RawImage[0];
        RenderTexture coverage;
        RenderTexture[] blurred=new RenderTexture[0];
        CommandBuffer buffer;
        Material blur;
        int signature;
        static readonly int ClipRect=Shader.PropertyToID("_ClipRect");

        public RawImage[] Layers=>layers;

        void OnEnable()
        {
            label=GetComponent<TMP_Text>();
            buffer??=new CommandBuffer{name="ViceUI text shadow"};
            signature=0;
        }

        void OnDisable(){foreach(var l in layers) if(l) l.enabled=false;}

        void OnDestroy()
        {
            Release();
            foreach(var l in layers) if(l) DestroyImmediate(l.gameObject);
            if(blur) DestroyImmediate(blur);
        }

        void Release()
        {
            if(coverage){coverage.Release();DestroyImmediate(coverage);coverage=null;}
            foreach(var t in blurred) if(t){t.Release();DestroyImmediate(t);}
            blurred=new RenderTexture[0];
        }

        void LateUpdate()=>Refresh();

        float Margin()
        {
            float m=0;
            foreach(var s in shadows) m=Mathf.Max(m,Mathf.Abs(s.x)+Mathf.Abs(s.y)+1.5f*s.blur);
            return Mathf.Ceil(m)+2;
        }

        // Redraws when the text, the label's rect, font or size changed; places the layers every call.
        public void Refresh()
        {
            if(!label) OnEnable();
            if(shadows==null || shadows.Length==0 || !label.isActiveAndEnabled) return;
            label.ForceMeshUpdate();
            var rect=label.rectTransform;
            var canvas=label.canvas;
            float ppu=canvas?canvas.rootCanvas.scaleFactor:1;
            int sig=HashCode.Combine(label.text,label.fontSize,label.font,rect.rect.size,ppu,label.color.a,label.mesh?label.mesh.vertexCount:0);
            EnsureLayers(rect);
            if(sig==signature && coverage) return;
            signature=sig;
            float margin=Margin();
            var area=rect.rect;
            area=new Rect(area.xMin-margin,area.yMin-margin,area.width+2*margin,area.height+2*margin);
            int w=Mathf.Clamp(Mathf.CeilToInt(area.width*ppu),1,4096), h=Mathf.Clamp(Mathf.CeilToInt(area.height*ppu),1,4096);
            if(!coverage || coverage.width!=w || coverage.height!=h)
            {
                Release();
                coverage=New(w,h,"coverage");
                blurred=new RenderTexture[shadows.Length];
                for(int i=0;i<blurred.Length;i++) blurred[i]=New(w,h,"shadow "+i);
            }
            if(blurred.Length!=shadows.Length)
            {
                foreach(var t in blurred) if(t){t.Release();DestroyImmediate(t);}
                blurred=new RenderTexture[shadows.Length];
                for(int i=0;i<blurred.Length;i++) blurred[i]=New(w,h,"shadow "+i);
            }
            // The glyphs at full opacity: the shadow takes its colour and opacity from CSS, not from the text.
            buffer.Clear();
            buffer.SetRenderTarget(coverage);
            buffer.ClearRenderTarget(false,true,Color.clear);
            var ortho=Matrix4x4.Ortho(area.xMin,area.xMax,area.yMin,area.yMax,-1000,1000);
            buffer.SetViewProjectionMatrices(Matrix4x4.identity,ortho);
            var block=new MaterialPropertyBlock();
            block.SetVector(ClipRect,new Vector4(-1e7f,-1e7f,1e7f,1e7f));
            // Glyph coverage from the distance field (TextMesh Pro's shaders need a camera's screen size).
            if(label.mesh && label.fontSharedMaterial)
            {
                block.SetTexture("_MainTex",label.fontSharedMaterial.mainTexture);
                buffer.DrawMesh(label.mesh,Matrix4x4.identity,ViceFlatten.TextCapture,0,0,block);
            }
            foreach(var sub in label.GetComponentsInChildren<TMP_SubMeshUI>())
                if(sub.mesh && sub.sharedMaterial)
                {
                    var m=Matrix4x4.TRS(sub.transform.localPosition,sub.transform.localRotation,sub.transform.localScale);
                    var subBlock=new MaterialPropertyBlock();
                    subBlock.SetTexture("_MainTex",sub.sharedMaterial.mainTexture);
                    buffer.DrawMesh(sub.mesh,m,ViceFlatten.TextCapture,0,0,subBlock);
                }
            Graphics.ExecuteCommandBuffer(buffer);
            if(!blur) blur=new Material(Resources.Load<Shader>("ViceUI/Blur")){hideFlags=HideFlags.DontSave};
            var temp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            for(int i=0;i<shadows.Length;i++)
            {
                float sigma=shadows[i].blur/2*ppu;
                blur.SetFloat("_Sigma",sigma);blur.SetFloat("_Mask",0);
                blur.SetVector("_Direction",new Vector2(1,0));
                Graphics.Blit(coverage,temp,blur,0);
                blur.SetFloat("_Mask",1);
                blur.SetVector("_Direction",new Vector2(0,1));
                Graphics.Blit(temp,blurred[i],blur,0);
            }
            RenderTexture.ReleaseTemporary(temp);
            for(int i=0;i<layers.Length;i++) layers[i].texture=blurred[i];
        }

        static RenderTexture New(int w,int h,string name)
        {
            var t=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32){name="ViceUI "+name,hideFlags=HideFlags.DontSave};
            t.Create();
            return t;
        }

        // One image per shadow, siblings drawn just before the label: the last CSS shadow lowest.
        void EnsureLayers(RectTransform rect)
        {
            if(layers.Length!=shadows.Length || Array.Exists(layers,l=>!l))
            {
                foreach(var l in layers) if(l) DestroyImmediate(l.gameObject);
                layers=new RawImage[shadows.Length];
                for(int i=0;i<shadows.Length;i++)
                {
                    var go=new GameObject(name+"-shadow"+i,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage),typeof(LayoutElement));
                    go.hideFlags=HideFlags.DontSave;
                    go.GetComponent<LayoutElement>().ignoreLayout=true;
                    go.transform.SetParent(rect.parent,false);
                    layers[i]=go.GetComponent<RawImage>();
                    layers[i].raycastTarget=false;
                }
            }
            float margin=Margin();
            for(int i=shadows.Length-1;i>=0;i--)
            {
                var l=layers[i];
                l.enabled=true;
                var r=l.rectTransform;
                if(r.parent!=rect.parent) r.SetParent(rect.parent,false);
                r.anchorMin=rect.anchorMin;r.anchorMax=rect.anchorMax;r.pivot=rect.pivot;
                r.localScale=rect.localScale;r.localRotation=rect.localRotation;
                r.sizeDelta=rect.sizeDelta+Vector2.one*2*margin;
                // CSS offsets grow downwards; Unity's y grows upwards. The pivot keeps its place inside the larger image.
                var grow=new Vector2((rect.pivot.x-.5f)*2*margin,(rect.pivot.y-.5f)*2*margin);
                r.anchoredPosition=rect.anchoredPosition+grow+new Vector2(shadows[i].x,-shadows[i].y);
                var c=shadows[i].color;c.a*=label.alpha;
                l.color=c;
            }
            // Order: the last shadow first, the first shadow just before the label.
            bool ordered=true;
            for(int i=0;i<layers.Length;i++) if(layers[i].transform.GetSiblingIndex()!=rect.GetSiblingIndex()-1-i) ordered=false;
            if(!ordered)
                for(int i=layers.Length-1;i>=0;i--)
                {
                    var t=layers[i].transform;
                    int at=rect.GetSiblingIndex();
                    t.SetSiblingIndex(t.GetSiblingIndex()<at?at-1:at);
                }
        }
    }
}
