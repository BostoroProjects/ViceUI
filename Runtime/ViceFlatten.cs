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
        RawImage flat;
        RenderTexture texture;
        CommandBuffer buffer;
        CanvasGroup hide;
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly VertexHelper helper=new VertexHelper();
        static readonly MethodInfo populate=typeof(Graphic).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(VertexHelper)},null);
        static readonly int MainTex=Shader.PropertyToID("_MainTex"),ClipRect=Shader.PropertyToID("_ClipRect");
        MaterialPropertyBlock block;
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
            }
            flat.gameObject.SetActive(true);
            buffer??=new CommandBuffer{name="ViceFlatten"};
            block??=new MaterialPropertyBlock();
        }
        void OnDisable()
        {
            if(flat) flat.gameObject.SetActive(false);
            if(hide) hide.alpha=alpha;
        }
        void OnDestroy()
        {
            void Drop(Object o){ if(!o) return; if(Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            if(flat) Drop(flat.gameObject);
            if(texture){ texture.Release(); Drop(texture); }
            foreach(var m in meshes) Drop(m);
            buffer?.Release();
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
            buffer.SetViewProjectionMatrices(Matrix4x4.identity,GL.GetGPUProjectionMatrix(ortho,true));
            while(meshes.Count<graphics.Count) meshes.Add(new Mesh{hideFlags=HideFlags.DontSave});
            for(int i=0;i<graphics.Count;i++)
            {
                var g=graphics[i];
                // The colour the canvas would give it, without this box's own (hidden) group.
                var tint=g.canvasRenderer.GetColor();
                float inherited=1;
                for(var t=g.transform;t && t!=transform;t=t.parent) if(t.TryGetComponent<CanvasGroup>(out var cg)) inherited*=cg.alpha;
                tint.a*=inherited;
                if(tint.a<=0) continue;
                Mesh mesh=meshes[i];
                Material material=g.materialForRendering;
                if(g is TMP_Text text)
                {
                    if(!text.mesh) continue;
                    mesh=text.mesh;
                }
                else if(g is TMP_SubMeshUI sub)
                {
                    if(!sub.mesh) continue;
                    mesh=sub.mesh;
                }
                else
                {
                    helper.Clear();
                    populate.Invoke(g,new object[]{helper});
                    foreach(var modifier in g.GetComponents<IMeshModifier>()) modifier.ModifyMesh(helper);
                    helper.FillMesh(mesh);
                }
                block.Clear();
                var tex=g.mainTexture;
                if(tex) block.SetTexture(MainTex,tex);
                block.SetVector(ClipRect,new Vector4(-1e7f,-1e7f,1e7f,1e7f));
                block.SetColor("_Color",tint);
                buffer.DrawMesh(mesh,local[i],material,0,0,block);
            }
            Graphics.ExecuteCommandBuffer(buffer);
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
        }
    }
}
