using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using ViceEmporium.ViceUI;
using ViceEmporium.ViceUI.Editor;

static class ViceUIPhase8Tests
{
    [Serializable] class Report {
        public string unity,source,exception;
        public List<string> passed=new List<string>();
        public bool ok;
    }
    static readonly Report report=new Report();
    static GameObject prefab;
    static void Check(bool ok,string label){
        if(!ok) throw new Exception(label);
        report.passed.Add(label);
    }
    public static void Run(){
        try {
            report.unity=Application.unityVersion;
            report.source=UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ViceForm).Assembly).resolvedPath;
            TMP_FontAsset Font(string family,bool bold)=>AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/ViceEmporium/Fonts/Play/ViceUI "+(family=="Russo"?"Russo":"Play")+".asset");
            GameObject Build()=>ViceUIPrefabBuilder.Build("FormLab","Input/phase8","Assets/ViceUI/Generated",Font);
            prefab=Build();
            string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            prefab=Build();
            Check(guid.Length>0 && guid==AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab)),"rebuild preserves GUID");
            EditorSettings.enterPlayModeOptionsEnabled=true;
            EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall+=Play;
            };
            EditorApplication.EnterPlaymode();
        }catch(Exception ex){Finish(ex);}
    }
    static void Play(){
        try {
            var es=new GameObject("Events").AddComponent<EventSystem>();
            var root=UnityEngine.Object.Instantiate(prefab);
            var f=root.GetComponent<ViceForm>();
            var data=new BaseEventData(es);
            void Submit(string id)=>ExecuteEvents.Execute(f[id].gameObject,data,ExecuteEvents.submitHandler);
            Check(root.GetComponent<Canvas>().vertexColorAlwaysGammaSpace,"preserve dark CSS vertex colors");
            Check(!f["offline"].Native.interactable && Mathf.Approximately(f["offline"].GetComponent<CanvasGroup>().alpha,.5f),"disabled CSS opacity on fixed page");
            Check(f["alias"].surface.rectTransform.offsetMin==Vector2.one*2,"inset CSS border");
            Check(!((Slider)f["gain"].Native).fillRect.GetComponent<Image>().enabled,"appearance none range");
            Check(!f["language"].transform.Find("Arrow").gameObject.activeSelf,"appearance none select");
            var control=f["alias"];
            int available=control.Available?1:0;
            long Heap()=>UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            long initial=Heap();
            var controlBytes=new byte[65536];
            long calibration=Heap()-initial;
            GC.KeepAlive(controlBytes);
            long start=Heap();
            for(int i=0;i<10000;i++) if(control.Available)available++;
            long delta=Heap()-start;
            Check(available==10001,"10000 availability checks, Mono heap delta "+delta+" B, 64 KiB calibration delta "+calibration+" B");
            Check(f["pin"].GetComponent<TMP_InputField>().inputType==TMP_InputField.InputType.Password,"password");
            Check(f["notes"].GetComponent<TMP_InputField>().multiLine && f["locked"].GetComponent<TMP_InputField>().readOnly,"textarea and readonly");
            Check(f["tags"].Value=="5" && f["language"].Value=="ru","multi and single select");
            f["tags"].Set("3"); f["language"].Set("de");
            Check(f["tags"].Value=="3"&&f["language"].Value=="de","change selections");
            ViceLabActions.Settings(root);
            Submit("apply");
            Check(!f["yes"].gameObject.activeInHierarchy,"invalid submission blocked");
            var focusLabel=f["alias"].captions[0];
            Check(focusLabel.color.g>.8f && focusLabel.color.b<.6f,"focus-within label");
            var caption=f["apply"].captions[0];
            var oldInk=caption.color;
            ExecuteEvents.Execute(f["apply"].gameObject,new PointerEventData(es),ExecuteEvents.pointerEnterHandler);
            Check(caption.color!=oldInk,"nested hover colour");
            ExecuteEvents.Execute(f["apply"].gameObject,new PointerEventData(es),ExecuteEvents.pointerExitHandler);
            Check(caption.color==oldInk,"nested colour restored");
            Submit("styleTab");Submit("palette");
            Check(root.GetComponent<ViceTheme>().Current=="ice" && !f["all"].gameObject.activeInHierarchy,"tab and theme");
            Submit("alertsTab");
            f["language"].Set("ru",true);
            Check(root.GetComponent<ViceBindings>()["heading"].text.text=="Настройки","language action");
            Submit("reset");
            Check(f["language"].Value=="de" && root.GetComponent<ViceTheme>().Current=="neon","settings cancel");
            int changes=0,clicks=0,cancels=0;
            f["alias"].Changed+=_=>changes++;
            f["apply"].Action+=_=>clicks++;
            f["yes"].Cancelled+=_=>cancels++;
            Check(!f.Validate()&&f["alias"].Error=="required","required");
            var invalid=f["alias"].edge.effectColor;
            f["alias"].Set("Ё");
            Check(changes==0 && f["alias"].Error=="minlength","silent bind");
            f["alias"].Set("Ёжик",true);
            Check(changes==1 && f.Validate(),"Cyrillic correction");
            Check(f["alias"].edge.effectColor!=invalid,"CSS invalid to valid");
            ExecuteEvents.Execute(f["sound"].gameObject,new PointerEventData(es),ExecuteEvents.pointerClickHandler);
            Check(f["sound"].Value=="false","checkbox pointer");
            f["notes"].Set("Привет\nЁжик");
            Check(f["notes"].Value.Contains("\n"),"multiline Cyrillic");
            f["gain"].Set("0.53");
            Check(Mathf.Abs(((Slider)f["gain"].Native).value-.55f)<.0001f,"range fractional step");
            Submit("some");
            Check(f["all"].Value=="false"&&f["some"].Value=="true","radio");
            var camera=new GameObject("Camera").AddComponent<Camera>();
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=camera;
            canvas.planeDistance=2;
            foreach(int width in new[]{1920,1280,2560}){
                var rt=new RenderTexture(width,width==1280?720:1080,24);
                camera.targetTexture=rt;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                Check(canvas.pixelRect.width==width,"canvas "+width);
                f["level"].Set("4.5");
                Check(f["level"].Error=="max","maximum");
                f["level"].Set("2.1");
                Check(!f.Validate()&&f["level"].Error=="step","invalid step");
                f["level"].Set("2.25");
                Check(f.Validate()&&f["alias"].Value=="Ёжик","corrected, value retained");
                f["apply"].Native.Select();
                Submit("apply");
                Check(es.currentSelectedGameObject==f["yes"].gameObject,"dialog focus");
                f.Tab(true);
                Check(es.currentSelectedGameObject==f["no"].gameObject,"reverse wrap");
                f.Tab();
                ExecuteEvents.Execute(f["yes"].gameObject,data,ExecuteEvents.cancelHandler);
                Check(!f["yes"].gameObject.activeInHierarchy&&es.currentSelectedGameObject==f["apply"].gameObject,"cancel and restore");
                root.SetActive(false);root.SetActive(true);
                camera.targetTexture=null;rt.Release();
            }
            Check(clicks==3 && cancels==3,"exactly once on reopen");
            var field=(TMP_InputField)f["alias"].Native;
            field.ForceLabelUpdate();
            field.textComponent.ForceMeshUpdate();
            field.selectionAnchorPosition=1;
            field.selectionFocusPosition=3;
            field.selectionStringAnchorPosition=1;
            field.selectionStringFocusPosition=3;
            Check(field.selectionStringFocusPosition==3 && field.selectionStringAnchorPosition==1,"TMP cursor and selection");
            var append=typeof(TMP_InputField).GetMethod("Append",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance,null,new[]{typeof(string)},null);
            append.Invoke(field,new object[]{"аб"});
            Check(field.text=="Ёабк" && field.stringPosition==3,"TMP Cyrillic replacement via paste path: "+field.text);
            Check(field.textViewport.offsetMin.x==20,"CSS input padding");
            Check(((Slider)f["gain"].Native).handleRect.sizeDelta.x==30,"CSS thumb width");
            f["yes"].gameObject.GetComponentInParent<ViceForm>(true);
            f["apply"].Native.Select();
            Submit("apply");
            var axis=new AxisEventData(es){moveDir=MoveDirection.Right,moveVector=Vector2.right};
            ExecuteEvents.Execute(f["yes"].gameObject,axis,ExecuteEvents.moveHandler);
            Check(es.currentSelectedGameObject==f["no"].gameObject,"gamepad move right in dialog");
            ExecuteEvents.Execute(es.currentSelectedGameObject,data,ExecuteEvents.cancelHandler);
            Check(es.currentSelectedGameObject==f["apply"].gameObject,"gamepad cancel");
            var pointer=new PointerEventData(es);
            var apply=f["apply"].gameObject;
            ExecuteEvents.Execute(apply,pointer,ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(apply,pointer,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(apply,pointer,ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(apply,pointer,ExecuteEvents.pointerUpHandler);
            Check(clicks==4,"release outside");
            // The opener can become unavailable while data changes behind a dialog.
            var opener=f["apply"];
            void Reopen(){
                opener.Native.Select();
                Submit("apply");
                Check(es.currentSelectedGameObject==f["yes"].gameObject,"reopened dialog focus");
            }
            void CancelWithFallback(string reason){
                ExecuteEvents.Execute(f["yes"].gameObject,data,ExecuteEvents.cancelHandler);
                var selected=es.currentSelectedGameObject;
                Check(selected && selected!=apply && selected.TryGetComponent<ViceControl>(out var next) &&
                    next.Available && next.spec.tab>=0,"focus skips "+reason+" opener");
            }
            Reopen();
            opener.Native.interactable=false;
            CancelWithFallback("non-interactable");
            opener.Native.interactable=true;
            Reopen();
            apply.SetActive(false);
            CancelWithFallback("hidden");
            apply.SetActive(true);
            Reopen();
            opener.Native.enabled=false;
            Check(!opener.Available,"disabled native selectable unavailable");
            CancelWithFallback("disabled native");
            opener.Native.enabled=true;
            Reopen();
            ExecuteEvents.Execute(f["yes"].gameObject,data,ExecuteEvents.cancelHandler);
            Check(es.currentSelectedGameObject==apply,"restored opener after re-enabling");
            var host=new GameObject("rows",typeof(RectTransform),typeof(Phase8Owner)).GetComponent<Phase8Owner>();
            var rect=(RectTransform)host.transform;
            ViceBindings Row(string id){
                var go=new GameObject(id,typeof(RectTransform),typeof(Button),typeof(ViceBindings),typeof(ViceDragTarget));
                go.transform.SetParent(rect,false);
                var r=go.GetComponent<ViceBindings>();
                r.Configure(Array.Empty<ViceBindings.Field>(),id);
                return r;
            }
            var source=Row("first");var dest=Row("second");
            pointer.pointerDrag=source.gameObject;
            void Begin()=>ExecuteEvents.Execute(source.gameObject,pointer,ExecuteEvents.beginDragHandler);
            void End()=>ExecuteEvents.Execute(source.gameObject,pointer,ExecuteEvents.endDragHandler);
            void Drop()=>ExecuteEvents.Execute(dest.gameObject,pointer,ExecuteEvents.dropHandler);
            Begin();pointer.pointerId=9;Drop();End();
            Check(host.ends==0,"ignore second pointer");
            pointer.pointerId=-1;Drop();End();
            Check(host.ends==1 && host.destination=="second","drop once");
            Begin();End();
            Check(host.ends==2 && host.destination==null,"release outside list");
            Begin();source.SetKey("new",null);Drop();End();
            Check(host.ends==3 && host.destination==null && host.source=="first","cancel before reuse");
            Begin();rect.sizeDelta+=Vector2.one;Drop();End();
            Check(host.ends==4 && host.destination==null,"resize cancels transfer");
            Begin();source.gameObject.SetActive(false);End();
            Check(host.ends==5 && host.destination==null,"removal cancels transfer");
            source.gameObject.SetActive(true);
            var scroll=host.gameObject.AddComponent<ScrollRect>();
            scroll.viewport=rect;scroll.content=(RectTransform)source.transform;
            scroll.content.sizeDelta=new Vector2(100,600);
            scroll.horizontal=false;
            pointer.position=new Vector2(2,40);
            Begin();End();
            Check(host.ends==5 && !pointer.eligibleForClick,"vertical swipe scrolls");
            scroll.verticalNormalizedPosition=.5f;
            pointer.position=new Vector2(12,0);Begin();
            pointer.position=new Vector2(0,-49);
            source.SendMessage("LateUpdate");
            Check(scroll.verticalNormalizedPosition<.5f,"stationary edge scroll");
            End();
            Finish(null);
        }catch(Exception ex){Finish(ex);}
    }
    static void Finish(Exception ex){
        report.exception=ex?.ToString();
        report.ok=ex==null;
        Directory.CreateDirectory("Output");
        File.WriteAllText("Output/phase8-results.json",JsonUtility.ToJson(report,true));
        if(EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        EditorApplication.Exit(report.ok?0:2);
    }
}

public class Phase8Owner : MonoBehaviour, IViceRowActions {
    public int ends;
    public string source,destination;
    public void Hover(ViceBindings row,bool inside){}
    public void Context(ViceBindings row,Vector2 position){}
    public void Drag(ViceBindings row,Vector2 position,bool begin){}
    public void FinishDrag(ViceBindings a,ViceBindings b){ends++;source=a.Id;destination=b?.Id;}
}
