using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ViceEmporium.ViceUI
{
    // Applies the layout profiles that Chrome computed at build time.
    //
    // Units. window: pixels of the screen or render target. area: pixels available to this screen
    // (the canvas, the safe area, or the parent rectangle of a nested canvas). viewport: CSS pixels
    // of the layout. scale: pixels per CSS pixel.
    //
    // Fixed screens (data-fit="fixed", the 0.4 behaviour) keep one composition of the reference
    // size that the CanvasScaler fits into the area. Profiles compiled from data-widths are chosen
    // by the nearest width to min(width, height * 16 / 9); profiles compiled from @media rules are
    // chosen by evaluating those rules on the area in pixels.
    //
    // Adaptive screens (data-fit="adaptive") fill the area. scale = clamp(min(areaW / refW,
    // areaH / refH), minScale, maxScale), viewport = area / scale, and the @media rules are
    // evaluated on the viewport. Pinned edges follow the area through anchors; live containers
    // (ViceLayout) reflow; elements keep their identity and data when the profile changes.
    [RequireComponent(typeof(Canvas))]
    public sealed class ViceResponsive : MonoBehaviour
    {
        public enum Fit { Fixed, Adaptive }

        [System.Serializable] public struct Box
        {
            public float x,y,w,h,gapX,gapY,cellW,cellH;
            public bool pinned;
            public float ax,ay,bx,by;
            // position:fixed below main: the box is pinned against the screen (ViceFixed), not its parent.
            public bool screen;
            public void Place(RectTransform r)
            {
                if(pinned)
                {
                    r.anchorMin=new Vector2(ax,1-by);
                    r.anchorMax=new Vector2(bx,1-ay);
                }
                r.sizeDelta=new Vector2(w,h);
                r.anchoredPosition=new Vector2(x+r.pivot.x*w,-y-(1-r.pivot.y)*h);
            }
        }
        [System.Serializable] public class Binding
        {
            public RectTransform rect;
            public GridLayoutGroup grid;
            public VerticalLayoutGroup column;
            public ViceLayout layout;
            public Box[] boxes;
            // Per profile, empty when the value does not change between profiles.
            public ViceProfileGate gate;
            public bool[] shown;
            public TMP_Text text;
            public float[] sizes;
            public float minRatio;
            public Color[] inks;
            public Graphic fill;
            public Color[] fills;
            public RawImage art;
            public Rect[] uvs;
            public CanvasGroup group;
            public float[] alphas;
        }
        public struct Metrics
        {
            public Vector2 window,area,viewport;
            public float scale;
            public int profile;
            public bool exact;
            public string signature;
        }

        [SerializeField] int[] widths;
        [SerializeField] Binding[] bindings;
        [SerializeField] Fit fit;
        [SerializeField] RectTransform root;
        [SerializeField] Vector2 reference=new Vector2(1920,1080);
        [SerializeField] float minScale,maxScale;
        [SerializeField] bool safeArea;
        [SerializeField] bool useMatch,linearMatch;
        [SerializeField] float match;
        [SerializeField] Vector2[] viewports;
        [SerializeField] string[] signatures;
        [SerializeField] ViceMediaRule[] media;

        Canvas canvas;
        CanvasScaler scaler;
        int active=-1;
        Vector2 lastArea=new Vector2(-1,-1);
        Rect? safeOverride;
        Metrics current;
        bool warned;

        public Fit Mode=>fit;
        public Metrics Current=>current;
        public int Profile=>active;
        public int ProfileCount=>bindings==null?0:viewports!=null && viewports.Length>0?viewports.Length:widths?.Length??0;
        public RectTransform Root=>root;
        public Vector2 Reference=>reference;
        public event System.Action<Metrics> Changed;

        // 0.4 prefabs: legacy widths only.
        public void Configure(int[] sizes,Binding[] targets)
        {
            widths=sizes;
            bindings=targets;
        }

        public void Configure(Fit mode,RectTransform main,Vector2 referenceSize,float min,float max,bool useSafeArea,
            int[] legacyWidths,Vector2[] profileViewports,string[] profileSignatures,ViceMediaRule[] rules,Binding[] targets,float matchWeight=-1,bool linear=false)
        {
            fit=mode;
            root=main;
            reference=referenceSize;
            minScale=min;
            maxScale=max;
            safeArea=useSafeArea;
            useMatch=matchWeight>=0;
            linearMatch=linear;
            match=Mathf.Clamp01(matchWeight);
            widths=legacyWidths;
            viewports=profileViewports;
            signatures=profileSignatures;
            media=rules;
            bindings=targets;
        }

        // Tests and platform code can replace Screen.safeArea (window pixels).
        public void OverrideSafeArea(Rect? area){ safeOverride=area; lastArea=new Vector2(-1,-1); }

        void OnEnable()
        {
            canvas=GetComponent<Canvas>();
            ViceSrgbSurface.RegisterLegacy(this);
            scaler=GetComponent<CanvasScaler>();
            lastArea=new Vector2(-1,-1);
            if (Application.isPlaying) LateUpdate();
        }

        void LateUpdate()
        {
            if(!canvas) return;
            Refresh(false);
        }

        // Measures the area and applies scale and profile. Returns false while the area is empty,
        // for example when the window is minimised; the previous state is kept.
        public bool Refresh(bool force)
        {
            if(!canvas) { canvas=GetComponent<Canvas>(); scaler=GetComponent<CanvasScaler>(); }
            var root=canvas.rootCanvas;
            // A camera canvas covers its camera's pixel rectangle. Canvas.pixelRect can lag one layout
            // behind a new render texture in Edit Mode; the camera's own rectangle is always current.
            var cam=root.renderMode==RenderMode.ScreenSpaceCamera ? root.worldCamera : null;
            var window=cam ? cam.pixelRect.size : root.pixelRect.size;
            Rect area;
            float pixelsPerUnit;
            if(canvas.isRootCanvas)
            {
                area=new Rect(Vector2.zero,window);
                // Screen.safeArea is in screen pixels: it applies only to a canvas drawn to the screen.
                bool toScreen=root.renderMode==RenderMode.ScreenSpaceOverlay || (cam && !cam.targetTexture);
                if(safeArea && (safeOverride.HasValue || toScreen))
                {
                    var safe=safeOverride ?? Screen.safeArea;
                    if(!safeOverride.HasValue && cam) safe.position-=cam.pixelRect.position;
                    area=Rect.MinMaxRect(Mathf.Max(0,safe.xMin),Mathf.Max(0,safe.yMin),
                        Mathf.Min(window.x,safe.xMax),Mathf.Min(window.y,safe.yMax));
                }
                pixelsPerUnit=1;
            }
            else
            {
                // Nested canvas: the parent rectangle is the area, in window pixels of the root canvas.
                // Transforms of the ancestors (an opening animation scaling the window) are left out,
                // as in CSS: they scale the drawn result and never lay the screen out again.
                var rect=(RectTransform)transform;
                pixelsPerUnit=canvas.rootCanvas.scaleFactor;
                area=new Rect(Vector2.zero,rect.rect.size*pixelsPerUnit);
            }
            if(area.width<1 || area.height<1) return false;
            if(!force && area.size==lastArea && active>=0) return true;
            lastArea=area.size;
            // 0.4 measured this canvas's pixel rectangle, also when nested; kept for those profiles.
            Apply(window,area,pixelsPerUnit,canvas.isRootCanvas ? window : canvas.pixelRect.size);
            return true;
        }

        // Editor tests: lays the screen out as in a window of this size, without a Play Mode window.
        public Metrics Simulate(Vector2 windowPixels)
        {
            if(!canvas) { canvas=GetComponent<Canvas>(); scaler=GetComponent<CanvasScaler>(); }
            var area=new Rect(Vector2.zero,windowPixels);
            if(safeArea && safeOverride.HasValue)
                area=Rect.MinMaxRect(Mathf.Max(0,safeOverride.Value.xMin),Mathf.Max(0,safeOverride.Value.yMin),
                    Mathf.Min(windowPixels.x,safeOverride.Value.xMax),Mathf.Min(windowPixels.y,safeOverride.Value.yMax));
            lastArea=area.size;
            active=-1;
            Apply(windowPixels,area,1,windowPixels);
            return current;
        }

        void Apply(Vector2 window,Rect area,float pixelsPerUnit,Vector2 legacySize)
        {
            var m=new Metrics{window=window,area=area.size,profile=-1};
            bool hasMedia=signatures!=null && signatures.Length>0 && viewports!=null && viewports.Length==signatures.Length;
            if(fit==Fit.Adaptive)
            {
                double s=ViceMedia.FitScale(area.width,area.height,reference.x,reference.y,minScale,maxScale,useMatch?match:-1,linearMatch);
                m.scale=(float)s;
                m.viewport=new Vector2((float)(area.width/s),(float)(area.height/s));
                if(canvas.isRootCanvas)
                {
                    if(scaler)
                    {
                        scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
                        scaler.scaleFactor=m.scale;
                    }
                    canvas.scaleFactor=m.scale;
                    if(root)
                    {
                        // Placed from the canvas centre in canvas units, not by stretched anchors: the canvas
                        // rectangle is updated when the canvas next renders, which in Edit Mode may be after
                        // this call when the scale factor stays the same.
                        root.localScale=Vector3.one;
                        root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
                        root.sizeDelta=m.viewport;
                        root.anchoredPosition=(area.center-window*.5f)/m.scale;
                    }
                }
                else if(root)
                {
                    root.anchorMin=root.anchorMax=root.pivot=new Vector2(.5f,.5f);
                    root.localScale=Vector3.one*(m.scale/pixelsPerUnit);
                    root.sizeDelta=m.viewport;
                    root.anchoredPosition=Vector2.zero;
                }
                if(hasMedia) m.profile=ViceMedia.Select(media,signatures,Widths(),Heights(),m.viewport.x,m.viewport.y,out m.exact);
            }
            else
            {
                m.scale=canvas.scaleFactor;
                m.viewport=reference;
                if(hasMedia && (widths==null || widths.Length<=1 || viewports.Length!=widths.Length || !IsLegacy()))
                    m.profile=ViceMedia.Select(media,signatures,Widths(),Heights(),area.width,area.height,out m.exact);
                else
                {
                    m.profile=ViceMedia.SelectLegacy(widths,legacySize.x,legacySize.y);
                    m.exact=true;
                }
            }
            if(m.profile<0) m.profile=0;
            m.signature=hasMedia?ViceMedia.Signature(media,fit==Fit.Adaptive?m.viewport.x:area.width,fit==Fit.Adaptive?m.viewport.y:area.height):"";
            if(!m.exact && !warned)
            {
                warned=true;
                Debug.LogWarning($"{name}: no compiled @media profile for {m.viewport.x:0.#}x{m.viewport.y:0.#} ({m.signature}); using {viewports[m.profile].x}x{viewports[m.profile].y}. Widen data-range and rebuild.",this);
            }
            current=m;
            ApplyProfile(m.profile);
            Changed?.Invoke(m);
        }

        bool IsLegacy()
        {
            // Profiles compiled from data-widths have 16:9 viewports in the same order.
            for(int i=0;i<widths.Length;i++)
                if(Mathf.Abs(viewports[i].x-widths[i])>.5f || Mathf.Abs(viewports[i].y-Mathf.Round(widths[i]*9f/16f))>.5f) return false;
            return true;
        }
        double[] Widths(){ var v=new double[viewports.Length]; for(int i=0;i<v.Length;i++) v[i]=viewports[i].x; return v; }
        double[] Heights(){ var v=new double[viewports.Length]; for(int i=0;i<v.Length;i++) v[i]=viewports[i].y; return v; }

        // 0.4 API: selects the legacy profile nearest to this width.
        public void Apply(float width)
        {
            if (width<=0 || widths==null || widths.Length==0) return;
            int index=0;
            for(int i=1;i<widths.Length;i++)
                if(Mathf.Abs(widths[i]-width)<Mathf.Abs(widths[index]-width)) index=i;
            ApplyProfile(index);
        }

        public void ApplyProfile(int index)
        {
            if(active==index || bindings==null) return;
            active=index;
            foreach(var item in bindings)
            {
                var r=item.rect;
                if (!r) continue;
                if(item.gate && item.shown!=null && index<item.shown.Length) item.gate.SetProfile(item.shown[index]);
                if(item.boxes!=null && index<item.boxes.Length)
                {
                    var b=item.boxes[index];
                    b.Place(r);
                    if(item.grid)
                    {
                        item.grid.cellSize=new Vector2(b.cellW,b.cellH);
                        item.grid.spacing=new Vector2(b.gapX,b.gapY);
                    }
                    if(item.column) item.column.spacing=b.gapY;
                }
                if(item.layout) item.layout.Apply(index);
                if(item.text)
                {
                    // Exact text keeps size, spacing and the line box per profile itself.
                    if(item.text.TryGetComponent<ViceText>(out var exact)) exact.SetProfile(index);
                    else if(item.sizes!=null && index<item.sizes.Length)
                    {
                        float size=item.sizes[index];
                        item.text.fontSizeMax=size;
                        item.text.fontSizeMin=size*(item.minRatio>0?item.minRatio:1);
                        item.text.fontSize=size;
                    }
                    if(item.inks!=null && index<item.inks.Length) item.text.color=item.inks[index];
                }
                if(item.fill && item.fills!=null && index<item.fills.Length) item.fill.color=item.fills[index];
                if(item.art && item.uvs!=null && index<item.uvs.Length) item.art.uvRect=item.uvs[index];
                if(item.group && item.alphas!=null && index<item.alphas.Length) item.group.alpha=item.alphas[index];
            }
        }
    }
}
