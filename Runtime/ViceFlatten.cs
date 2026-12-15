using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // Group opacity as CSS does it: a box with opacity below 1 whose parts overlap is drawn as one layer and that layer
    // is faded, so a part never shows another part through it. The box's graphics are drawn into a texture each frame
    // (their meshes, materials and colours, in hierarchy order) and the texture is shown by a RawImage placed right
    // after the box with the box's opacity; the box itself stays in place, takes input and is made invisible.
    [DisallowMultipleComponent]
    public sealed class ViceFlatten : MonoBehaviour
    {
        [Range(0,1)] public float alpha=1;
        // A soft mask over the box (CSS mask-image), painted at the box's size.
        public ViceShape mask;
        // CSS filter on live contents: colour matrices (5 rows of 4 each: r, g, b, a, offset) applied in order, and a
        // Gaussian blur (sigma in CSS px).
        public float[] matrices;
        public float blur;
        // filter: drop-shadow() as the last step: the layer's coverage blurred (sigma = blur, as Chrome draws drop-shadow; box- and text-shadow use blur / 2), tinted and offset under it.
        public ViceTextShadow.Shadow[] shadows;
        RawImage[] shadowImages=new RawImage[0];
        RenderTexture[] shadowTextures=new RenderTexture[0];
        Material masked,blurring;
        RawImage flat;
        RenderTexture texture;
        CommandBuffer buffer;
        CanvasGroup hide;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly VertexHelper helper=new VertexHelper();
        static readonly MethodInfo populate=typeof(Graphic).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(VertexHelper)},null);
        static readonly int MainTex=Shader.PropertyToID("_MainTex"),ClipRect=Shader.PropertyToID("_ClipRect");
        MaterialPropertyBlock block;
        static Material capture,premultiplied;
        // Shared materials for layers: drawing into the texture and showing it (premultiplied alpha).
        internal static Material Capture=>capture?capture:capture=new Material(Resources.Load<Shader>("ViceUI/Capture")){hideFlags=HideFlags.HideAndDontSave};
        internal static Material TextCapture=>textCapture?textCapture:textCapture=new Material(Resources.Load<Shader>("ViceUI/TextCapture")){hideFlags=HideFlags.HideAndDontSave};
        static Material textCapture;
        internal static Material Premultiplied=>premultiplied?premultiplied:premultiplied=new Material(Resources.Load<Shader>("ViceUI/Premultiplied")){hideFlags=HideFlags.HideAndDontSave};
        public RawImage Layer=>flat;
        public RenderTexture Texture=>texture;

        void OnEnable()
        {
            var rect=(RectTransform)transform;
            if(!TryGetComponent(out hide)) hide=gameObject.AddComponent<CanvasGroup>();
            if(!flat)
            {
                var go=new GameObject(name+"@flat",typeof(RectTransform));
                go.hideFlags=HideFlags.DontSave;
                go.transform.SetParent(rect.parent,false);
                go.transform.SetSiblingIndex(rect.GetSiblingIndex()+1);
                go.AddComponent<LayoutElement>().ignoreLayout=true;
                flat=go.AddComponent<RawImage>();
                flat.raycastTarget=false;
                flat.material=Premultiplied;
            }
            flat.gameObject.SetActive(true);
            foreach(var im in shadowImages) if(im) im.gameObject.SetActive(true);
            buffer??=new CommandBuffer{name="ViceFlatten"};
            block??=new MaterialPropertyBlock();
        }
        void OnDisable()
        {
            if(flat) flat.gameObject.SetActive(false);
            foreach(var im in shadowImages) if(im) im.gameObject.SetActive(false);
            if(hide) hide.alpha=alpha;
        }
        void OnDestroy()
        {
            void Drop(Object o){ if(!o) return; if(Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            if(flat) Drop(flat.gameObject);
            if(texture){ texture.Release(); Drop(texture); }
            foreach(var m in meshes) Drop(m);
            buffer?.Release();
            if(masked) Drop(masked);
            if(blurring) Drop(blurring);
            foreach(var im in shadowImages) if(im) Drop(im.gameObject);
            foreach(var t in shadowTextures) if(t){t.Release();Drop(t);}
        }

        void LateUpdate()=>Render();

        // Draws the box's graphics into the texture and places the layer over the box.
        public void Render()
        {
            if(!flat) OnEnable();
            var rect=(RectTransform)transform;
            hide.alpha=0;
            // Everything under the box, in drawing order, with the transform into the box's local space.
            var graphics=new List<Graphic>();
            foreach(var g in GetComponentsInChildren<Graphic>(false)) if(g.enabled && g.gameObject.activeInHierarchy) graphics.Add(g);
            Rect bounds=rect.rect;
            float spread=blur*3;
            if(shadows!=null) foreach(var sh in shadows) spread=Mathf.Max(spread,blur*3+Mathf.Abs(sh.x)+Mathf.Abs(sh.y)+3*sh.blur);
            var local=new List<Matrix4x4>();
            foreach(var g in graphics)
            {
                var m=Matrix4x4.identity;
                for(var t=g.transform;t && t!=transform;t=t.parent) m=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*m;
                local.Add(m);
                var r=g.rectTransform.rect;
                Vector3 a=m.MultiplyPoint3x4(r.min),b=m.MultiplyPoint3x4(r.max);
                bounds=Rect.MinMaxRect(Mathf.Min(bounds.xMin,a.x,b.x),Mathf.Min(bounds.yMin,a.y,b.y),Mathf.Max(bounds.xMax,a.x,b.x),Mathf.Max(bounds.yMax,a.y,b.y));
            }
            if(spread>0) bounds=Rect.MinMaxRect(bounds.xMin-spread,bounds.yMin-spread,bounds.xMax+spread,bounds.yMax+spread);
            // Pixels per unit: the canvas scale and the local scales up to it.
            var canvas=GetComponentInParent<Canvas>();
            float ppu=canvas?canvas.rootCanvas.scaleFactor:1;
            for(var t=transform;t && (!canvas || t!=canvas.rootCanvas.transform);t=t.parent) ppu*=Mathf.Abs(t.localScale.x);
            int w=Mathf.Clamp(Mathf.CeilToInt(bounds.width*ppu),1,4096),h=Mathf.Clamp(Mathf.CeilToInt(bounds.height*ppu),1,4096);
            if(!texture || texture.width!=w || texture.height!=h)
            {
                if(texture) texture.Release();
                texture=new RenderTexture(w,h,0,RenderTextureFormat.ARGB32){name=name+" flat",hideFlags=HideFlags.DontSave};
                texture.Create();
            }
            buffer.Clear();
            buffer.SetRenderTarget(texture);
            buffer.ClearRenderTarget(false,true,Color.clear);
            var ortho=Matrix4x4.Ortho(bounds.xMin,bounds.xMax,bounds.yMin,bounds.yMax,-1000,1000);
            // Unity adapts the projection to the render target itself (the texture's upside-down convention on Direct3D).
            buffer.SetViewProjectionMatrices(Matrix4x4.identity,ortho);
            while(meshes.Count<graphics.Count) meshes.Add(new Mesh{hideFlags=HideFlags.DontSave});
            for(int i=0;i<graphics.Count;i++)
            {
                var g=graphics[i];
                // The colour the canvas would give it, without this box's own (hidden) group.
                var tint=g.canvasRenderer.GetColor();
                float inherited=1;
                for(var t=g.transform;t && t!=transform;t=t.parent) if(t.TryGetComponent<CanvasGroup>(out var cg)) inherited*=cg.alpha;
                // The canvas clamps the colour (a Selectable's tint times its colour multiplier can pass 1).
                tint=new Color(Mathf.Clamp01(tint.r),Mathf.Clamp01(tint.g),Mathf.Clamp01(tint.b),Mathf.Clamp01(tint.a)*inherited);
                if(tint.a<=0 || g is ViceShape) continue;
                Mesh mesh=meshes[i];
                Material material=g.materialForRendering;
                // uGUI's default material blends straight alpha; into a transparent texture that would square the
                // alpha. The layer keeps premultiplied colours instead (TextMesh Pro already draws them).
                if(material && material.shader && material.shader.name=="UI/Default") material=Capture;
                Texture glyphs=null;
                if(g is TMP_Text text)
                {
                    if(!text.mesh) continue;
                    mesh=text.mesh;glyphs=text.fontSharedMaterial?text.fontSharedMaterial.mainTexture:null;
                }
                else if(g is TMP_SubMeshUI sub)
                {
                    if(!sub.mesh) continue;
                    mesh=sub.mesh;glyphs=sub.sharedMaterial?sub.sharedMaterial.mainTexture:null;
                }
                else
                {
                    helper.Clear();
                    populate.Invoke(g,new object[]{helper});
                    foreach(var modifier in g.GetComponents<IMeshModifier>()) modifier.ModifyMesh(helper);
                    helper.FillMesh(mesh);
                }
                if(glyphs){material=TextCapture;tint.a*=1;}
                block.Clear();
                var tex=glyphs?glyphs:g.mainTexture;
                if(tex) block.SetTexture(MainTex,tex);
                block.SetVector(ClipRect,new Vector4(-1e7f,-1e7f,1e7f,1e7f));
                block.SetColor("_Color",tint);
                buffer.DrawMesh(mesh,local[i],material,0,0,block);
            }
            Graphics.ExecuteCommandBuffer(buffer);
            if(blur>0)
            {
                // filter: blur() on the layer (premultiplied colours blur correctly), sigma in texture pixels.
                if(!blurring) blurring=new Material(Resources.Load<Shader>("ViceUI/Blur")){hideFlags=HideFlags.HideAndDontSave};
                var temp=RenderTexture.GetTemporary(texture.width,texture.height,0,RenderTextureFormat.ARGB32);
                blurring.SetFloat("_Sigma",blur*ppu);blurring.SetFloat("_Mask",0);
                blurring.SetVector("_Direction",new Vector2(1,0));Graphics.Blit(texture,temp,blurring,0);
                blurring.SetVector("_Direction",new Vector2(0,1));Graphics.Blit(temp,texture,blurring,0);
                RenderTexture.ReleaseTemporary(temp);
            }
            // The layer: over the captured area, in the box's parent, with the box's opacity.
            var fr=flat.rectTransform;
            fr.anchorMin=rect.anchorMin;fr.anchorMax=rect.anchorMax;fr.pivot=rect.pivot;
            fr.localScale=rect.localScale;fr.localRotation=rect.localRotation;
            var own=rect.rect;
            fr.sizeDelta=rect.sizeDelta+new Vector2(bounds.width-own.width,bounds.height-own.height);
            // The layer's pivot sits where the captured area's pivot is, in the box's space scaled into the parent's.
            var shift=new Vector2((bounds.xMin-own.xMin)*(1-fr.pivot.x)+(bounds.xMax-own.xMax)*fr.pivot.x,(bounds.yMin-own.yMin)*(1-fr.pivot.y)+(bounds.yMax-own.yMax)*fr.pivot.y);
            fr.anchoredPosition=rect.anchoredPosition+Vector2.Scale(shift,(Vector2)rect.localScale);
            flat.texture=texture;
            flat.color=new Color(1,1,1,alpha);
            Shadows(fr,ppu);
            if(mask || matrices!=null && matrices.Length>=20)
            {
                if(!masked) masked=new Material(Premultiplied){hideFlags=HideFlags.HideAndDontSave};
                if(mask) masked.SetTexture("_MaskTex",mask.Painted);
                int count=matrices==null?0:Mathf.Min(8,matrices.Length/20);
                if(count>0)
                {
                    var rows=new Vector4[40];
                    for(int k=0;k<count*5;k++) rows[k]=new Vector4(matrices[k*4],matrices[k*4+1],matrices[k*4+2],matrices[k*4+3]);
                    masked.SetVectorArray("_Matrix",rows);
                }
                masked.SetFloat("_Matrices",count);
                // Layer uv (over the captured bounds) to mask uv (over the box).
                if(!mask) masked.SetVector("_MaskRect",new Vector4(0,0,1,1));
                else masked.SetVector("_MaskRect",new Vector4((bounds.xMin-own.xMin)/own.width,(bounds.yMin-own.yMin)/own.height,bounds.width/own.width,bounds.height/own.height));
                flat.material=masked;
            }
        }

        void Shadows(RectTransform layer,float ppu)
        {
            int n=shadows==null?0:shadows.Length;
            if(shadowImages.Length!=n)
            {
                foreach(var im in shadowImages) if(im) DestroyImmediate(im.gameObject);
                foreach(var t in shadowTextures) if(t){t.Release();DestroyImmediate(t);}
                shadowImages=new RawImage[n];shadowTextures=new RenderTexture[n];
                for(int i=0;i<n;i++)
                {
                    var go=new GameObject(name+"@shadow"+i,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage),typeof(LayoutElement));
                    go.hideFlags=HideFlags.DontSave;
                    go.GetComponent<LayoutElement>().ignoreLayout=true;
                    go.transform.SetParent(transform.parent,false);
                    shadowImages[i]=go.GetComponent<RawImage>();shadowImages[i].raycastTarget=false;
                }
            }
            if(n==0) return;
            if(!blurring) blurring=new Material(Resources.Load<Shader>("ViceUI/Blur")){hideFlags=HideFlags.HideAndDontSave};
            var temp=RenderTexture.GetTemporary(texture.width,texture.height,0,RenderTextureFormat.ARGB32);
            for(int i=n-1;i>=0;i--)
            {
                var t=shadowTextures[i];
                if(!t || t.width!=texture.width || t.height!=texture.height)
                {
                    if(t){t.Release();DestroyImmediate(t);}
                    t=shadowTextures[i]=new RenderTexture(texture.width,texture.height,0,RenderTextureFormat.ARGB32){hideFlags=HideFlags.DontSave};
                    t.Create();
                }
                blurring.SetFloat("_Sigma",shadows[i].blur*ppu);
                blurring.SetFloat("_Mask",0);blurring.SetVector("_Direction",new Vector2(1,0));Graphics.Blit(texture,temp,blurring,0);
                blurring.SetFloat("_Mask",1);blurring.SetVector("_Direction",new Vector2(0,1));Graphics.Blit(temp,t,blurring,0);
                var im=shadowImages[i];
                im.texture=t;
                var c=shadows[i].color;c.a*=alpha;im.color=c;
                var r=im.rectTransform;
                r.anchorMin=layer.anchorMin;r.anchorMax=layer.anchorMax;r.pivot=layer.pivot;r.localScale=layer.localScale;r.localRotation=layer.localRotation;
                r.sizeDelta=layer.sizeDelta;
                r.anchoredPosition=layer.anchoredPosition+Vector2.Scale(new Vector2(shadows[i].x,-shadows[i].y),(Vector2)layer.localScale);
                // Under the layer: the box, the last shadow, …, the first shadow, the layer.
                int at=flat.transform.GetSiblingIndex();
                if(r.GetSiblingIndex()!=at-1) r.SetSiblingIndex(r.GetSiblingIndex()<at?at-1:at);
            }
            RenderTexture.ReleaseTemporary(temp);
        }
    }
}
