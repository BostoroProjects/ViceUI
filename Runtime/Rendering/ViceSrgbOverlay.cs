using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace ViceEmporium.ViceUI
{
 /// <summary>
 /// DX12/Linear URP overlay for one eligible, full-viewport Canvas. It blends the
 /// UI layer in display sRGB, then presents it using native alpha blending in the authored
 /// overlay stratum. The original Canvas, raycasters, graphics and selection objects stay in place.
 /// </summary>
 /// <remarks>
 /// Creating this session does nothing. Call TryEnable explicitly, Tick in LateUpdate and Dispose
 /// when closing the view. Provide package UI/presentation shaders, the compatible project TMP
 /// variant, and a host camera configuration which disables URP post-processing and shadows.
 /// Unsupported state restores the original drawing path; this does not change project defaults.
 /// </remarks>
 public sealed class ViceSrgbOverlay : IDisposable
 {
  public const string UiShaderName="Hidden/ViceUI/SrgbOverlay/UI";
  public const string TmpShaderName="Hidden/ViceUI/SrgbOverlay/TMP Mobile";
  public const string PresentationShaderName="Hidden/ViceUI/SrgbOverlay/Presentation";
  static readonly HashSet<Canvas> RoutedCanvases=new HashSet<Canvas>();
  Canvas leasedCanvas;
  Survey survey;
  RawImage presenter;
  Material presentation;
  int w,h,gpuClock=-1;
  bool repaint,updating,waitingNativeDepth;int depthDeadline;
  public bool IsActive {get;private set;}
  public bool IsSrgb {get;private set;}
  public bool IsPresenting=>!waitingNativeDepth&&presenter&&presenter.isActiveAndEnabled;
  public string Status {get;private set;}="Disabled";
  public int LastValidatedFrame {get;private set;}=-1;
  public int ValidatedFrames {get;private set;}
  public int LayerRenders {get;private set;}
  public int LayerReuses {get;private set;}
  public int MeshRefreshes=>survey?.MeshUpdates??lastMeshRefreshes;
  int lastMeshRefreshes;
  /// <summary>Diagnostic view of the owned target. Do not modify or release it.</summary>
  public RenderTexture LayerTexture=>survey?.layer;

  // Read the actual Canvas viewport, not its CSS reference size or CanvasScaler design size.
  // Position-dependent partial/secondary-display overlays need a different presentation mapping.
  internal static bool TryGetViewport(Canvas source,out Vector2Int dimensions)
  {
   dimensions=default;
   if(!source||!source.isActiveAndEnabled||source.rootCanvas!=source||
      source.renderMode!=RenderMode.ScreenSpaceOverlay||source.targetDisplay!=0)return false;
   var rect=source.pixelRect;
   var width=Mathf.RoundToInt(rect.width);
   var height=Mathf.RoundToInt(rect.height);
   if(Mathf.Abs(rect.x)>.01f||Mathf.Abs(rect.y)>.01f||width!=Screen.width||height!=Screen.height||
      width<=0||height<=0||width>SystemInfo.maxTextureSize||height>SystemInfo.maxTextureSize||
      (long)width*height>9000000||Mathf.Abs(rect.width-width)>.01f||Mathf.Abs(rect.height-height)>.01f)return false;
   dimensions=new Vector2Int(width,height);
   return true;
  }

  public bool TryEnable(Canvas native,Shader ui,Shader tmp,Shader overlay,Action<Camera> configureCamera,bool srgb=true)
  {
   if(IsActive)return survey.root==native;
   if(!Application.isPlaying||!TryGetViewport(native,out var viewport)||
      QualitySettings.activeColorSpace!=ColorSpace.Linear||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D12||
      GraphicsSettings.currentRenderPipeline?.GetType().FullName!="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"||
      !ShaderMatches(ui,UiShaderName)||!ShaderMatches(tmp,TmpShaderName)||!ShaderMatches(overlay,PresentationShaderName)||configureCamera==null)
   {
    Status="Unsupported Canvas, viewport, graphics backend, or shader set. Native drawing remains active.";
    return false;
   }
   try{
    Need(native.GetComponentsInChildren<Canvas>(false).All(x=>x==native||!x.overrideSorting||(x.sortingLayerID==native.sortingLayerID&&x.sortingOrder==native.sortingOrder)),
     "A nested Canvas uses a separate HUD sorting stratum.");
    Need(RoutedCanvases.Add(native),"This Canvas already has an sRGB overlay session.");
    leasedCanvas=native;
    w=viewport.x;h=viewport.y;lastMeshRefreshes=0;LayerRenders=LayerReuses=ValidatedFrames=0;
    survey=new Survey();
    survey.Start(native,w,h,ui,tmp,configureCamera);
    var go=new GameObject("ViceUI sRGB presentation",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
    go.hideFlags=HideFlags.HideAndDontSave;go.SetActive(false);go.layer=native.gameObject.layer;go.transform.SetParent(native.transform,false);
    go.transform.SetAsLastSibling();
    var rect=(RectTransform)go.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;
    presenter=go.GetComponent<RawImage>();presenter.raycastTarget=false;presenter.maskable=false;presenter.color=Color.white;presenter.texture=survey.layer;
    presentation=new Material(overlay){hideFlags=HideFlags.HideAndDontSave};presenter.material=presentation;
    survey.IgnoreRoot=go.transform;
    survey.PresentationRenderer=presenter.canvasRenderer;
    if(survey.HasNativeIslands)survey.PlaceBeforeNativeImage(rect);
    survey.OnInvalidating=()=>{if(presenter)presenter.enabled=false;};
    IsActive=true;IsSrgb=srgb;repaint=true;LastValidatedFrame=-1;gpuClock=-1;
    presentation.SetFloat("_DecodeEncodedLayer",srgb?1:0);
    survey.Bind(srgb);
    RenderPipelineManager.endCameraRendering+=OnLayer;
    Tick();
    if(!IsActive)return false; // Keep the specific reason from Tick's fail-closed check.
    Need(LayerRenders==1&&LastValidatedFrame==Time.frameCount,"The first offscreen frame did not complete.");
    if(survey.HasNativeIslands){
     waitingNativeDepth=true;depthDeadline=Time.frameCount+8;
     presentation.SetFloat("_PendingNativeDepth",1);
     Status="Preparing the live camera image's original native draw position.";
     go.SetActive(true);Canvas.ForceUpdateCanvases();
     FinishNativeDepthIfReady();
    }else{
     survey.SetMute(true);Need(survey.ColorRouteIssue==null,survey.ColorRouteIssue??"");
     go.SetActive(true);Status=IsSrgb?"Active: hybrid sRGB overlay.":"Active: stock linear control.";
    }
    return true;
   }catch(Exception e){Disable(e.Message);return false;}
  }
  void FinishNativeDepthIfReady()
  {
   if(!waitingNativeDepth)return;
   if(!survey.NativeDepthAvailable()){
    Need(Time.frameCount<=depthDeadline,"A live camera image never reached a determinate original draw depth.");
    return;
   }
   survey.CheckNativeIslands(true);
   survey.PresentationVisible=true;
   survey.SetMute(true);Need(survey.ColorRouteIssue==null,survey.ColorRouteIssue??"");
   presentation.SetFloat("_PendingNativeDepth",0);
   waitingNativeDepth=false;
   Status=IsSrgb?"Active: hybrid sRGB overlay (live camera image remains native).":"Active: stock linear control.";
  }

  static bool ShaderMatches(Shader s,string expected)=>s&&s.isSupported&&s.name==expected;
  void OnLayer(ScriptableRenderContext _,Camera camera){if(IsActive&&camera==survey?.cam)gpuClock=Time.frameCount;}

  public void SetSrgb(bool enabled)
  {
   if(!IsActive||IsSrgb==enabled)return;
   IsSrgb=enabled;presentation.SetFloat("_DecodeEncodedLayer",enabled?1:0);
   survey.Bind(enabled);repaint=true;
   Status=enabled?"Active: hybrid sRGB overlay.":"Active: stock linear control.";
  }
  /// <summary>Checks the native visual state and submits the layer before the original overlay draws.</summary>
  public void Tick()
  {
   if(!IsActive||updating||LastValidatedFrame==Time.frameCount)return;
   updating=true;
   try{
    Need(TryGetViewport(survey.root,out var viewport)&&viewport.x==w&&viewport.y==h,
     "The authored Canvas or viewport changed.");
    if(survey.HasNativeIslands)survey.PlaceBeforeNativeImage(presenter.rectTransform);
    var changed=survey.RefreshNative();
    Need(survey.ColorRouteIssue==null,survey.ColorRouteIssue??"");
    if(repaint||changed||LayerRenders==0){
     gpuClock=-1;survey.Render();
     Need(gpuClock==Time.frameCount,"The updated layer did not render this frame.");
     repaint=false;LayerRenders++;
    }else LayerReuses++;
    FinishNativeDepthIfReady();
    LastValidatedFrame=Time.frameCount;ValidatedFrames++;
   }catch(Exception e){Disable(e.Message);}
   finally{updating=false;}
  }
  public void Disable()=>Disable("Disabled by the caller.");
  void Disable(string reason)
  {
   IsActive=false;waitingNativeDepth=false;Status=reason;LastValidatedFrame=-1;
   if(!ReferenceEquals(leasedCanvas,null)){RoutedCanvases.Remove(leasedCanvas);leasedCanvas=null;}
   RenderPipelineManager.endCameraRendering-=OnLayer;
   if(presenter){presenter.gameObject.SetActive(false);Object.Destroy(presenter.gameObject);presenter=null;}
   if(survey!=null){lastMeshRefreshes=survey.MeshUpdates;survey.Dispose();survey=null;}
   if(presentation){Object.Destroy(presentation);presentation=null;}
  }
  public void Dispose(){if(IsActive||survey!=null)Disable();}
  static void Need(bool b,string message){if(!b)throw new InvalidOperationException(message);}
  static float Distance(Transform a,Transform b,Camera cam)
  {
   float max=0;
   foreach(var p in new[]{Vector3.zero,new Vector3(10,0,0),new Vector3(0,10,0)}){
    var x=RectTransformUtility.WorldToScreenPoint(null,a.TransformPoint(p));
    var y=RectTransformUtility.WorldToScreenPoint(cam,b.TransformPoint(p));
    max=Mathf.Max(max,Mathf.Abs(x.x-y.x),Mathf.Abs(x.y-y.y));
   }
   return max;
  }
  static string PathOf(Transform t){if(!t)return "";var p=t.name;for(t=t.parent;t;t=t.parent)p=t.name+"/"+p;return p;}
   sealed class Draw {
  public CanvasRenderer src,dst;
  public Graphic graphic;
  public Material[] normal,pop,decoded,decodedPop,silent;
  public Mesh mesh;
  public Texture texture;
  public int triangles;public uint textureUpdate;public Color nativeTint;public bool dirty;public UnityEngine.Events.UnityAction dirtyAction;
  public bool clips,clipCull;public Rect clipRect;public Vector2 clipSoftness;
 }
 sealed class Survey {
  public Canvas root,mirror;public Camera cam;
  public RenderTexture layer;
  public readonly List<Object> created = new List<Object>();
  public readonly List<Draw> items = new List<Draw>();
  readonly Dictionary<Material,Material> variants=new Dictionary<Material,Material>();
  readonly Dictionary<Material,Material> silents=new Dictionary<Material,Material>();
  public bool muted;
  public Transform IgnoreRoot;
  public CanvasRenderer PresentationRenderer;public bool PresentationVisible;
  public bool HasNativeIslands=>nativeIslands.Count>0;
  readonly Dictionary<CanvasRenderer,NativeIsland> nativeIslands=new Dictionary<CanvasRenderer,NativeIsland>();
  sealed class NativeIsland {
   public RawImage graphic;
   public RenderTexture target;
   public Camera producer;
   public Material material;
  }
  public string ColorRouteIssue;
  public Action OnInvalidating;
  public int MeshUpdates{get;private set;}
  readonly Dictionary<Transform,Transform> nodes=new Dictionary<Transform,Transform>();
  readonly List<Transform> liveNodes=new List<Transform>();
  readonly List<CanvasRenderer> liveRenderers=new List<CanvasRenderer>();
  readonly HashSet<CanvasRenderer> nativeRenderers=new HashSet<CanvasRenderer>();
  readonly HashSet<CanvasRenderer> copiedRenderers=new HashSet<CanvasRenderer>();
  readonly Dictionary<Canvas,CanvasState> canvasStates=new Dictionary<Canvas,CanvasState>();
  readonly List<Canvas> liveCanvases=new List<Canvas>();
  readonly List<CanvasGroup> rootOpacityGroups=new List<CanvasGroup>();
  readonly List<RectMask2D> clipChain=new List<RectMask2D>();
  readonly List<Tuple<CanvasGroup,CanvasGroup>> groups=new List<Tuple<CanvasGroup,CanvasGroup>>();
  bool watchingDirty;
  int poseChanges,tintChanges,textureChanges,groupChanges;
  public string RefreshCounters => "pose="+poseChanges+" tint="+tintChanges+" texture="+textureChanges+" group="+groupChanges+" meshes="+MeshUpdates;
  readonly Dictionary<Transform,Pose> nativePose=new Dictionary<Transform,Pose>();
  readonly Dictionary<CanvasGroup,Vector2> nativeGroups=new Dictionary<CanvasGroup,Vector2>();
  readonly struct Pose {
   readonly Vector3 pos,scale;readonly Quaternion rotation;
   public readonly Transform parent;
   public readonly int sibling;
   readonly Vector2 anchorMin,anchorMax,pivot,size;
   public Pose(Transform t,Transform presenter=null){
    pos=t is RectTransform r?r.anchoredPosition3D:t.localPosition;scale=t.localScale;rotation=t.localRotation;
    parent=t.parent;sibling=t.GetSiblingIndex();
    if(presenter&&presenter.parent==parent&&presenter.GetSiblingIndex()<sibling)sibling--;
    if(t is RectTransform x){anchorMin=x.anchorMin;anchorMax=x.anchorMax;pivot=x.pivot;size=x.sizeDelta;}
    else{anchorMin=anchorMax=pivot=size=Vector2.zero;}
   }
   public bool Same(Pose other)=>pos==other.pos&&scale==other.scale&&rotation==other.rotation&&anchorMin==other.anchorMin&&anchorMax==other.anchorMax&&pivot==other.pivot&&size==other.size;
  }
  readonly struct CanvasState {
   readonly int layer,order,display;
   readonly bool overrideSorting,overridePixel,pixel,gamma,enabled;
   readonly float scaleFactor;
   readonly RenderMode mode;
   readonly AdditionalCanvasShaderChannels channels;
   public CanvasState(Canvas c) {
    layer=c.sortingLayerID;order=c.sortingOrder;display=c.targetDisplay;overrideSorting=c.overrideSorting;
    overridePixel=c.overridePixelPerfect;pixel=c.pixelPerfect;gamma=c.vertexColorAlwaysGammaSpace;
    enabled=c.isActiveAndEnabled;scaleFactor=c.scaleFactor;mode=c.renderMode;channels=c.additionalShaderChannels;
   }
   public bool Matches(Canvas c)=>layer==c.sortingLayerID&&order==c.sortingOrder&&display==c.targetDisplay&&
    overrideSorting==c.overrideSorting&&overridePixel==c.overridePixelPerfect&&pixel==c.pixelPerfect&&
    gamma==c.vertexColorAlwaysGammaSpace&&enabled==c.isActiveAndEnabled&&Mathf.Approximately(scaleFactor,c.scaleFactor)&&
    mode==c.renderMode&&channels==c.additionalShaderChannels;
  }
  public T Own<T>(T o) where T:Object {created.Add(o);return o;}
  Material Style(Material old,Shader ui,Shader tmp){
   if(variants.TryGetValue(old,out var m))return m;
   var n=old.shader.name;
   Need(n=="UI/Default"||n=="TextMeshPro/Mobile/Distance Field","No opt-in conversion for "+n);
   m=Own(new Material(old){hideFlags=HideFlags.HideAndDontSave});m.shader=n=="UI/Default"?ui:tmp;
   variants.Add(old,m);return m;
  }
  Material Silence(Material old){
   if(silents.TryGetValue(old,out var m))return m;
   Need(old.HasProperty("_ColorMask"),"No safe draw-only silence for "+old.shader.name);
   m=Own(new Material(old){hideFlags=HideFlags.HideAndDontSave});m.SetInt("_ColorMask",0);silents.Add(old,m);return m;
  }
  public RenderTexture Target(int w,int h,int depth,RenderTextureReadWrite rw){
   var t=Own(new RenderTexture(w,h,depth,RenderTextureFormat.ARGB32,rw){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp});
   Need(t.Create(),"target allocation failed");return t;
  }
  static bool CopyTr(Transform original,Transform target){
   bool changed=false;
   if(original is RectTransform a&&target is RectTransform b){
    if(b.anchorMin!=a.anchorMin){b.anchorMin=a.anchorMin;changed=true;}
    if(b.anchorMax!=a.anchorMax){b.anchorMax=a.anchorMax;changed=true;}
    if(b.pivot!=a.pivot){b.pivot=a.pivot;changed=true;}
    if(b.sizeDelta!=a.sizeDelta){b.sizeDelta=a.sizeDelta;changed=true;}
    if(b.anchoredPosition3D!=a.anchoredPosition3D){b.anchoredPosition3D=a.anchoredPosition3D;changed=true;}
   }else if(target.localPosition!=original.localPosition){target.localPosition=original.localPosition;changed=true;}
   if(target.localRotation!=original.localRotation){target.localRotation=original.localRotation;changed=true;}if(target.localScale!=original.localScale){target.localScale=original.localScale;changed=true;}return changed;
  }
  static void CopyCanvas(Canvas original,Canvas target,bool nested){
   target.overrideSorting=original.overrideSorting;target.sortingLayerID=original.sortingLayerID;target.sortingOrder=original.sortingOrder;
   target.overridePixelPerfect=original.overridePixelPerfect;target.pixelPerfect=original.pixelPerfect;
   target.additionalShaderChannels=original.additionalShaderChannels;
   target.vertexColorAlwaysGammaSpace=original.vertexColorAlwaysGammaSpace;
   if(!nested)target.scaleFactor=original.scaleFactor;
  }
  void CopyNode(Transform original,Transform parent,int only,Shader ui,Shader tmp){
   if(!original.gameObject.activeInHierarchy)return;
   var g=original is RectTransform?new GameObject("sRGB draw",typeof(RectTransform)):new GameObject("sRGB draw");
   g.layer=only;g.transform.SetParent(parent,false);
   CopyTr(original,g.transform);nodes.Add(original,g.transform);nativePose.Add(original,new Pose(original));
   foreach(var c in original.GetComponents<CanvasGroup>())
    if(c.isActiveAndEnabled){
     var group=g.AddComponent<CanvasGroup>();group.alpha=c.alpha;group.ignoreParentGroups=c.ignoreParentGroups;
     group.interactable=false;group.blocksRaycasts=false;groups.Add(Tuple.Create(c,group));nativeGroups.Add(c,new Vector2(c.alpha,c.ignoreParentGroups?1:0));
    }
   var sub=original.GetComponent<Canvas>();
   if(sub&&sub.isActiveAndEnabled){
    var cp=g.AddComponent<Canvas>();CopyCanvas(sub,cp,true);
   }
   var native=original.GetComponent<CanvasRenderer>();
   if(native)nativeRenderers.Add(native);
   if(native&&native.materialCount>0&&native.absoluteDepth>=0){
    var mesh=native.GetMesh();
    if(mesh&&mesh.vertexCount>0){
     // GetMesh snapshot is Unity-owned. Do not mutate or destroy it.
     var raw=original.GetComponent<RawImage>();
     if(raw&&raw.mainTexture is RenderTexture dynamicTarget){
      AddNativeIsland(raw,native,dynamicTarget);
      for(int i=0;i<original.childCount;i++)CopyNode(original.GetChild(i),g.transform,only,ui,tmp);
      return;
     }
     var copyMesh=Own(Object.Instantiate(mesh));copyMesh.hideFlags=HideFlags.HideAndDontSave;
     var gg=original.GetComponent<Graphic>();
     Need(gg,"Unmapped drawable "+PathOf(original));
     Need(gg.isActiveAndEnabled,"Disabled source graphic reported a native draw: "+PathOf(original));
     var dst=g.AddComponent<CanvasRenderer>();dst.cullTransparentMesh=native.cullTransparentMesh;
     var draw=new Draw{src=native,dst=dst,graphic=gg,mesh=copyMesh,
      normal=Enumerable.Range(0,native.materialCount).Select(native.GetMaterial).ToArray(),
      pop=Enumerable.Range(0,native.popMaterialCount).Select(native.GetPopMaterial).ToArray(),
      texture=gg.mainTexture,triangles=(int)Enumerable.Range(0,copyMesh.subMeshCount).Sum(n=>(long)copyMesh.GetIndexCount(n)/3)};
     Need(draw.normal.All(m=>m)&&draw.pop.All(m=>m),"Null native material "+PathOf(original));
     Need(draw.pop.All(m=>m.HasProperty("_ColorMask")&&m.GetInt("_ColorMask")==0),
      "A native pop draw writes color outside the supported stencil mask protocol: "+PathOf(original));
     if(draw.normal[0].shader.name=="TextMeshPro/Mobile/Distance Field"){
      // TMP's Graphic.mainTexture is not its render atlas in this setup.
      draw.texture=draw.normal[0].GetTexture("_MainTex");
      Need(draw.texture&&draw.texture.width>=128&&draw.texture.height>=128,"Missing real TMP atlas at "+PathOf(original));
     }
     draw.decoded=draw.normal.Select(m=>Style(m,ui,tmp)).ToArray();
     draw.decodedPop=draw.pop.Select(m=>Style(m,ui,tmp)).ToArray();
     draw.silent=draw.normal.Select(Silence).ToArray();
     if(gg is UnityEngine.UI.Image img&&img.overrideSprite&&img.overrideSprite.associatedAlphaSplitTexture)
      dst.SetAlphaTexture(img.overrideSprite.associatedAlphaSplitTexture);
     draw.textureUpdate=draw.texture?draw.texture.updateCount:0;draw.nativeTint=native.GetColor();dst.SetMesh(copyMesh);dst.SetColor(draw.nativeTint);dst.hasPopInstruction=native.hasPopInstruction;
     CopyClipping(draw, true);
     items.Add(draw);copiedRenderers.Add(native);
    }
   }
   for(int i=0;i<original.childCount;i++)CopyNode(original.GetChild(i),g.transform,only,ui,tmp);
  }
  public void Start(Canvas c,int w,int h,Shader ui,Shader tmp,Action<Camera> configureCamera){
   root=c;
   CheckRootOpacity();
   // A root mask would also affect our presentation quad. Nested masks are transferred
   // from the authored native draw, not introduced as active masks on the proxy.
   Need(!root.GetComponents<RectMask2D>().Any(m=>m.isActiveAndEnabled),
    "A RectMask2D on the presentation root needs native painting.");
   layer=Target(w,h,24,RenderTextureReadWrite.Linear);
   Need(!layer.sRGB&&layer.depthStencilFormat.ToString().Contains("S8"),"Linear RGBA target with stencil unavailable.");
   var outside=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Select(t=>t.gameObject.layer).ToHashSet();
   int only=Enumerable.Range(24,7).FirstOrDefault(n=>!outside.Contains(n));Need(only!=0,"No unused isolated render layer; no game state changed");
   var camGo=Own(new GameObject("ViceUI sRGB capture camera"));cam=camGo.AddComponent<Camera>();camGo.hideFlags=HideFlags.HideAndDontSave;cam.enabled=false;
   cam.transform.position=new Vector3(0,0,-10);cam.cullingMask=1<<only;
   cam.orthographic=true;cam.orthographicSize=h*.5f;cam.nearClipPlane=.1f;cam.farClipPlane=30;
   cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;cam.allowHDR=false;cam.allowMSAA=false;
   cam.useOcclusionCulling=false;cam.targetTexture=layer;
   configureCamera(cam);
   Need(cam&& !cam.enabled&&cam.targetTexture==layer&&cam.cullingMask==(1<<only)&&!cam.allowHDR&&!cam.allowMSAA&&
        cam.rect==new Rect(0,0,1,1),"The host camera setup changed the overlay camera or its isolated target.");
   var clone=Own(new GameObject("ViceUI sRGB draw-only canvas",typeof(RectTransform),typeof(Canvas)));clone.layer=only;clone.hideFlags=HideFlags.HideAndDontSave;
   mirror=clone.GetComponent<Canvas>();mirror.renderMode=RenderMode.ScreenSpaceCamera;mirror.worldCamera=cam;mirror.planeDistance=5;
   CopyCanvas(root,mirror,false);
   for(int i=0;i<root.transform.childCount;i++)CopyNode(root.transform.GetChild(i),clone.transform,only,ui,tmp);
   Need(root.GetComponent<CanvasRenderer>()==null,"A graphic on the root Canvas cannot be isolated.");
   foreach(var sourceCanvas in root.GetComponentsInChildren<Canvas>(false))
    canvasStates.Add(sourceCanvas,new CanvasState(sourceCanvas));
   Canvas.ForceUpdateCanvases();
   Need(items.Count>0,"No supported visible native draw geometry.");
   CheckNativeIslands(false);
   Need(!clone.GetComponentsInChildren<Graphic>(true).Any()&&!clone.GetComponentsInChildren<BaseRaycaster>(true).Any(),
     "Proxy accidentally includes input or paint components instead of draw-only mesh sinks");
   var errors=items.Select(i=>Distance(i.src.transform,i.dst.transform,cam)).ToArray();
   Need(errors.Max()<.5f,"Some render-only transforms drifted from original by "+errors.Max()+" px");
  }
  public bool RefreshNative(){
   CheckRootOpacity();
   bool changed=false,first=!watchingDirty;
   if(!watchingDirty){
    foreach(var d in items){
     d.dirtyAction=()=>d.dirty=true;
     d.graphic.RegisterDirtyVerticesCallback(d.dirtyAction);
     d.graphic.RegisterDirtyMaterialCallback(d.dirtyAction);
    }
    watchingDirty=true;
   }
   if(first||items.Any(d=>d.dirty))Canvas.ForceUpdateCanvases();
   Need(ColorRouteIssue==null,ColorRouteIssue??"");
   liveNodes.Clear();root.GetComponentsInChildren(false,liveNodes);
   int count=0;
   foreach(var item in liveNodes){
    if(item==root.transform||(IgnoreRoot&&item.IsChildOf(IgnoreRoot)))continue;
    Need(nodes.TryGetValue(item,out var copy)&&copy,"Authored Canvas hierarchy changed; use stock");
    var current=new Pose(item,IgnoreRoot);var prior=nativePose[item];
    Need(current.parent==prior.parent&&current.sibling==prior.sibling,"Authored draw order changed; use stock");
    if(!prior.Same(current)){nativePose[item]=current;CopyTr(item,copy);changed=true;poseChanges++;}count++;
   }
   Need(count==nodes.Count,"Authored Canvas active structure changed; use stock");
   liveCanvases.Clear();root.GetComponentsInChildren(false,liveCanvases);
   Need(liveCanvases.Count==canvasStates.Count,"Authored Canvas nesting changed; use stock");
   foreach(var current in liveCanvases)
    Need(canvasStates.TryGetValue(current,out var state)&&state.Matches(current),"Canvas rendering settings changed; use stock");
   ValidateRendererSet();
   CheckNativeIslands(PresentationVisible);
   foreach(var pair in groups){
    Need(pair.Item1&&pair.Item2&&pair.Item1.isActiveAndEnabled,"CanvasGroup changed; use stock");
    var native=new Vector2(pair.Item1.alpha,pair.Item1.ignoreParentGroups?1:0);if(native!=nativeGroups[pair.Item1]){nativeGroups[pair.Item1]=native;pair.Item2.alpha=native.x;pair.Item2.ignoreParentGroups=native.y>0;changed=true;groupChanges++;}

   }
   foreach(var d in items){
    Need(d.src&&d.graphic&&d.graphic.isActiveAndEnabled,"Native draw became ineligible");
    if(CopyClipping(d, false))changed=true;
    Need(d.src.materialCount==d.normal.Length&&d.src.popMaterialCount==d.pop.Length&&
      d.src.hasPopInstruction==d.dst.hasPopInstruction,"Native material or stencil pop count changed");
    for(int n=0;n<d.pop.Length;n++)
     Need(d.src.GetPopMaterial(n)==d.pop[n],"Native stencil pop material changed");
    for(int j=0;j<d.normal.Length;j++){
     var cur=d.src.GetMaterial(j);
     if(cur!=d.normal[j]&&cur!=d.silent[j])throw new InvalidOperationException("Native material changed; use stock: "+PathOf(d.graphic.transform));
    }
    var tint=d.src.GetColor();if(tint!=d.nativeTint){d.nativeTint=tint;d.dst.SetColor(tint);changed=true;tintChanges++;}
    var tex=d.normal[0].shader.name=="TextMeshPro/Mobile/Distance Field"?d.normal[0].GetTexture("_MainTex"):d.graphic.mainTexture;
    if(tex&&!(tex is Texture2D))throw new InvalidOperationException("Dynamic GPU texture needs native rendering");
    if(tex!=d.texture){d.texture=tex;d.dst.SetTexture(tex);changed=true;textureChanges++;}
    var update=tex?tex.updateCount:0;
    if(update!=d.textureUpdate){d.textureUpdate=update;changed=true;textureChanges++;}
    if(!d.dirty)continue;
    var original=d.src.GetMesh();
    Need(original&&original.vertexCount>0,"Native foreground mesh changed unexpectedly");
    var replacement=Own(Object.Instantiate(original));replacement.hideFlags=HideFlags.HideAndDontSave;
    d.dst.SetMesh(replacement);
    if(d.mesh){created.Remove(d.mesh);Object.Destroy(d.mesh);}
    d.mesh=replacement;
    d.dirty=false;MeshUpdates++;changed=true;
   }
   if(changed)Canvas.ForceUpdateCanvases();
   return changed;
  }
  void CheckRootOpacity(){
   // A group above the proxy subtree would be applied once to the composed result
   // instead of per native draw. Do not replace that native blend.
   for(var t=root.transform;t;t=t.parent){
    rootOpacityGroups.Clear();t.GetComponents(rootOpacityGroups);
    foreach(var group in rootOpacityGroups)
     Need(!group.isActiveAndEnabled||Mathf.Approximately(group.alpha,1f),"Canvas root/ancestor opacity needs native rendering");
   }
  }
  bool CopyClipping(Draw d, bool force){
   var culled=d.src.cull;
   var clipped=d.src.hasRectClipping;
   var rect=default(Rect);
   var softness=d.src.clippingSoftness;
   if(clipped){
    Need(d.graphic is IClippable,"Native rect clipping has no compatible Graphic source");
    var mask=MaskUtilities.GetRectMaskForClippable((IClippable)d.graphic);
    Need(mask&&mask.isActiveAndEnabled,"Cannot resolve the native RectMask2D");
    clipChain.Clear();
    MaskUtilities.GetRectMasksForClip(mask,clipChain);
    var valid=false;
    rect=Clipping.FindCullAndClipWorldRect(clipChain,out valid);
    Need(valid||culled,"Invalid native RectMask2D on a visible draw");
   }
   if(!force&&d.clips==clipped&&d.clipCull==culled&&d.clipRect==rect&&d.clipSoftness==softness)return false;
   d.clips=clipped;d.clipCull=culled;d.clipRect=rect;d.clipSoftness=softness;
   if(clipped)d.dst.EnableRectClipping(rect);else d.dst.DisableRectClipping();
   d.dst.clippingSoftness=softness;
   d.dst.cull=culled;
   return true;
  }
  void AddNativeIsland(RawImage graphic,CanvasRenderer renderer,RenderTexture texture){
   // When all other overlapping paints are below a live camera image, leave its
   // original draw there instead of sampling a one-frame-old preview or rerendering
   // another component's Camera. Arbitrary GPU buffers still fail closed.
   Need(graphic.GetType()==typeof(RawImage)&&graphic.isActiveAndEnabled&&
    renderer.materialCount==1&&!renderer.hasPopInstruction&&renderer.popMaterialCount==0&&
    renderer.GetMaterial(0)&&renderer.GetMaterial(0).shader.name=="UI/Default"&&
    texture.IsCreated()&&!texture.bindTextureMS&&texture.dimension==TextureDimension.Tex2D,
    "The dynamic image does not have an isolatable native draw: "+PathOf(graphic.transform));
   Camera camera=null;
   foreach(var candidate in Camera.allCameras){
    if(!candidate||!candidate.isActiveAndEnabled||candidate.targetTexture!=texture)continue;
    Need(!camera,"Multiple cameras produce an unknown dynamic image: "+PathOf(graphic.transform));
    camera=candidate;
   }
   Need(camera,"Dynamic GPU texture has no active native camera producer: "+PathOf(graphic.transform));
   nativeIslands.Add(renderer,new NativeIsland{graphic=graphic,target=texture,producer=camera,material=renderer.GetMaterial(0)});
  }
  static Rect ScreenBounds(Transform t,Bounds b){
   var low=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
   var high=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
   for(int n=0;n<8;n++){
    var p=new Vector3((n&1)==0?b.min.x:b.max.x,(n&2)==0?b.min.y:b.max.y,(n&4)==0?b.min.z:b.max.z);
    Vector2 screen=RectTransformUtility.WorldToScreenPoint(null,t.TransformPoint(p));
    low=Vector2.Min(low,screen);high=Vector2.Max(high,screen);
   }
   return Rect.MinMaxRect(low.x,low.y,high.x,high.y);
  }
  static bool VisibleColor(Draw d){
   for(int n=0;n<d.normal.Length;n++)
    if(d.normal[n]&&d.normal[n].GetInt("_ColorMask")!=0)return true;
   return false;
  }
  public bool NativeDepthAvailable(){
   if(!PresentationRenderer||PresentationRenderer.absoluteDepth<0)return false;
   foreach(var item in nativeIslands.Keys)
    if(!item||item.absoluteDepth<0)return false;
   return true;
  }
  public void PlaceBeforeNativeImage(RectTransform quad){
   Need(nativeIslands.Count==1,"Multiple live camera images require native ordering.");
   var image=nativeIslands.Values.First().graphic;
   Need(image&&image.transform.parent is RectTransform,"A live camera image has no compatible original parent.");
   var host=(RectTransform)image.transform.parent;
   var screen=(RectTransform)root.transform;
   for(Transform t=host;t&&t!=screen;t=t.parent){
    rootOpacityGroups.Clear();t.GetComponents(rootOpacityGroups);
    foreach(var group in rootOpacityGroups)
     Need(!group.isActiveAndEnabled||Mathf.Approximately(group.alpha,1f),"A live camera image's canvas group requires native ordering.");
   }
   var x=host.InverseTransformVector(screen.TransformVector(Vector3.right));
   var y=host.InverseTransformVector(screen.TransformVector(Vector3.up));
   Need(x.x>0&&y.y>0&&Mathf.Abs(x.y)<.0001f&&Mathf.Abs(x.z)<.0001f&&
    Mathf.Abs(y.x)<.0001f&&Mathf.Abs(y.z)<.0001f,"A live camera image has a rotated or reflected presentation parent.");
   if(quad.parent!=host)quad.SetParent(host,false);
   var islandIndex=image.transform.GetSiblingIndex();
   if(quad.GetSiblingIndex()>islandIndex)quad.SetSiblingIndex(islandIndex);
   if(quad.anchorMin!=host.pivot)quad.anchorMin=host.pivot;
   if(quad.anchorMax!=host.pivot)quad.anchorMax=host.pivot;
   if(quad.pivot!=screen.pivot)quad.pivot=screen.pivot;
   if(quad.sizeDelta!=screen.rect.size)quad.sizeDelta=screen.rect.size;
   var pos=host.InverseTransformPoint(screen.position);
   if(quad.localPosition!=pos)quad.localPosition=pos;
   var scale=new Vector3(x.x,y.y,1);
   if(quad.localScale!=scale)quad.localScale=scale;
   if(quad.localRotation!=Quaternion.identity)quad.localRotation=Quaternion.identity;
  }
  public void CheckNativeIslands(bool checkPresenter){
   if(!HasNativeIslands)return;
   foreach(var pair in nativeIslands){
    var renderer=pair.Key;var i=pair.Value;
    if(!renderer||!i.graphic||!i.graphic.isActiveAndEnabled||!i.producer||!i.producer.isActiveAndEnabled||
       !i.target||!i.target.IsCreated()||i.graphic.mainTexture!=i.target||i.producer.targetTexture!=i.target||
       renderer.materialCount!=1||renderer.GetMaterial(0)!=i.material)
     throw new InvalidOperationException("A live camera image changed its native paint or texture producer.");
    if(renderer.cull)continue;
    if(checkPresenter&&(!PresentationRenderer||PresentationRenderer.absoluteDepth<0||
       PresentationRenderer.absoluteDepth>=renderer.absoluteDepth))
     throw new InvalidOperationException("A live camera image would draw below the ViceUI presentation (presentation depth "+
      (PresentationRenderer?PresentationRenderer.absoluteDepth:-1)+", original depth "+renderer.absoluteDepth+").");
    var viewMesh=renderer.GetMesh();
    if(!viewMesh||viewMesh.vertexCount==0)throw new InvalidOperationException("A live camera image lost its native mesh.");
    var region=ScreenBounds(renderer.transform,viewMesh.bounds);
    foreach(var item in items){
     if(!item.src||item.src.cull||item.src.absoluteDepth<renderer.absoluteDepth||
        item.src.GetInheritedAlpha()<=0||item.src.GetAlpha()<=0||!VisibleColor(item))continue;
     var mesh=item.src.GetMesh();
     if(!mesh||mesh.vertexCount==0)continue;
     var other=ScreenBounds(item.src.transform,mesh.bounds);
     // Account for raster rounding at an otherwise touching edge.
     var expanded=Rect.MinMaxRect(other.xMin-.5f,other.yMin-.5f,other.xMax+.5f,other.yMax+.5f);
     if(expanded.Overlaps(region))throw new InvalidOperationException("A live camera image has overlapping ViceUI above it: "+PathOf(item.src.transform));
    }
   }
  }
  void ValidateRendererSet(){
   liveRenderers.Clear();root.GetComponentsInChildren(false,liveRenderers);
   foreach(var current in liveRenderers){
    if(IgnoreRoot&&current.transform.IsChildOf(IgnoreRoot))continue;
    Need(nativeRenderers.Contains(current),"An authored GameObject received a new renderer; use stock");
    if(current.materialCount>0&&!current.cull&&current.absoluteDepth>=0&&!copiedRenderers.Contains(current)&&!nativeIslands.ContainsKey(current)){
     var mesh=current.GetMesh();
     Need(!mesh||mesh.vertexCount==0,"A renderer became visible outside the captured draw set; use stock");
    }
   }
  }
  public void Bind(bool encoded){
   foreach(var d in items){
    var m=encoded?d.decoded:d.normal;var p=encoded?d.decodedPop:d.pop;
    d.dst.materialCount=m.Length;d.dst.popMaterialCount=p.Length;
    for(int j=0;j<m.Length;j++)d.dst.SetMaterial(m[j],j);
    for(int j=0;j<p.Length;j++)d.dst.SetPopMaterial(p[j],j);
    d.dst.SetTexture(d.texture);
   }
   Canvas.ForceUpdateCanvases();
  }
  public void Render(){
   var prev=GL.sRGBWrite;
   try{GL.sRGBWrite=false;cam.Render();}
   finally{GL.sRGBWrite=prev;}
  }
  void OnCanvas(){
   if(!muted)return;
   if(HasNativeIslands){
    try { CheckNativeIslands(true); }
    catch(Exception e){ColorRouteIssue=e.Message;OnInvalidating?.Invoke();SetMute(false);return;}
   }
   foreach(var d in items){
    if(!d.src||d.src.materialCount!=d.silent.Length){ColorRouteIssue="Native material count changed during the canvas update";break;}
    for(int idx=0;idx<d.silent.Length;idx++){
     var actual=d.src.GetMaterial(idx);
     if(actual!=d.normal[idx]&&actual!=d.silent[idx]){ColorRouteIssue="External material changed; keep the native layer: "+PathOf(d.src.transform);break;}
    }
    if(ColorRouteIssue!=null)break;
   }
   if(ColorRouteIssue!=null){OnInvalidating?.Invoke();SetMute(false);return;}
   foreach(var d in items)
    for(int idx=0;idx<d.silent.Length;idx++)if(d.src&&d.src.GetMaterial(idx)!=d.silent[idx])d.src.SetMaterial(d.silent[idx],idx);
  }
  public void SetMute(bool enabled){
   if(muted==enabled)return;
   muted=enabled;
   if(enabled){Canvas.willRenderCanvases+=OnCanvas;OnCanvas();}
   else {
    Canvas.willRenderCanvases-=OnCanvas;
    foreach(var d in items)
     for(int idx=0;idx<d.normal.Length;idx++)if(d.src&&idx<d.src.materialCount&&d.src.GetMaterial(idx)==d.silent[idx])
      d.src.SetMaterial(d.normal[idx],idx);
    foreach(var d in items)if(d.graphic)d.graphic.SetMaterialDirty();
   }
  }
  public void Dispose(){
   SetMute(false);
   if(watchingDirty)foreach(var d in items)if(d.graphic&&d.dirtyAction!=null){
    d.graphic.UnregisterDirtyVerticesCallback(d.dirtyAction);d.graphic.UnregisterDirtyMaterialCallback(d.dirtyAction);
   }
   watchingDirty=false;
   if(cam)cam.targetTexture=null;
   if(layer){layer.Release();layer=null;}
   // Destroy independent branch and CanvasRenderers before the snapshots they consume.
   if(mirror)mirror.gameObject.SetActive(false);
   for(int i=created.Count-1;i>=0;i--)if(created[i])Object.Destroy(created[i]);
   created.Clear();
  }
 }

 }
}
