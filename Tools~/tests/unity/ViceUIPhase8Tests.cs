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
