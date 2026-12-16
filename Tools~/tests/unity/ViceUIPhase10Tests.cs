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

static class ViceUIPhase10Tests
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
            GameObject Build()=>ViceUIPrefabBuilder.Build("HudLab","Input/phase10","Assets/ViceUI/Generated",Font);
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
            var page=root.GetComponent<ViceBindings>();
            var responsive=root.GetComponent<ViceResponsive>();
            page.Text("amount","32 / 100");
            page.Value("charge","32");
            Check(page["amount"].text.text=="32 / 100" && f["charge"].Value=="32","HUD data");
            page.Text("notice","Новый маршрут");
            var motion=root.GetComponentInChildren<ViceMotion>();
            motion.Seek(.25f);
            Submit("show");
            Check(f.Find("drawer").gameObject.activeInHierarchy,"panel open");
            foreach(int width in new[]{1280,2560,1920}){
                responsive.Simulate(new Vector2(width,1080));
                Canvas.ForceUpdateCanvases();
                Check(f.Find("drawer").gameObject.activeInHierarchy && f["charge"].Value=="32","HUD resize "+width);
            }
            motion.Seek(.5f);
            Check(page["notice"].text.text=="Новый маршрут" && motion.GetComponent<CanvasGroup>().alpha>.99f,"notice end");
            Submit("show");
            Check(!f.Find("drawer").gameObject.activeInHierarchy,"panel close");
            Finish(null);
        }catch(Exception ex){Finish(ex);}
    }
    static void Finish(Exception ex){
        report.exception=ex?.ToString();
        report.ok=ex==null;
        Directory.CreateDirectory("Output");
        File.WriteAllText("Output/phase10-results.json",JsonUtility.ToJson(report,true));
        if(EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        EditorApplication.Exit(report.ok?0:2);
    }
}
