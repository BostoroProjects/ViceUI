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

static class ViceUIPhase9Tests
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
            GameObject Build()=>ViceUIPrefabBuilder.Build("CatalogLab","Input/phase9","Assets/ViceUI/Generated",Font);
            prefab=Build();
            string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
            // A prefab GUID by itself does not protect references to the nested
            // controls. Every serialized object must retain its local ID and path.
            List<long> LocalIds(GameObject root)
            {
                var ids=new List<long>();
                void Add(UnityEngine.Object obj)
                {
                    if(!obj || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string asset, out long local) ||
                        asset!=guid || local==0) throw new Exception("Invalid prefab reference: "+obj);
                    ids.Add(local);
                }
                foreach(var t in root.GetComponentsInChildren<Transform>(true))
                {
                    Add(t.gameObject);
                    foreach(var c in t.GetComponents<Component>()) Add(c);
                }
                return ids;
            }
            var before=LocalIds(prefab);
            prefab=Build();
            Check(guid.Length>0 && guid==AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab)),"rebuild preserves GUID");
            var after=LocalIds(prefab);
            Check(before.Count>0 && System.Linq.Enumerable.SequenceEqual(before,after),"rebuild preserves all local IDs in hierarchy order");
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
            var list=root.GetComponentInChildren<ViceList>();
            var page=root.GetComponent<ViceBindings>();
            var theme=root.GetComponent<ViceTheme>();
            var motion=root.GetComponentInChildren<ViceMotion>();
            var responsive=root.GetComponent<ViceResponsive>();
            var button=f["sort"].GetComponent<ViceButton>();
            Check(button.channels.Length==4 && Mathf.Abs(button.channels[0].At(.1f)-.5f)<.001f &&
                button.channels[3].At(.1f)==0 && button.channels[3].At(.3f)<.5f,"independent linear and delayed ease-in");
            motion.Pause();motion.Seek(.1f);
            Check(Mathf.Abs(motion.GetComponent<CanvasGroup>().alpha-.2f)<.001f,"opacity delayed backwards fill");
            motion.Seek(.5f);
            Check(Mathf.Abs(motion.GetComponent<CanvasGroup>().alpha-.8f)<.001f,"independent opacity duration");
            motion.Seek(.25f);
            Check(Mathf.Abs(motion.GetComponent<CanvasGroup>().alpha-.4f)<.001f &&
                Mathf.Abs(motion.GetComponent<ViceTransform>().Current.b-1)<.001f,"parallel fade and quarter turn");
            motion.Seek(1);
            Check(Mathf.Abs(motion.GetComponent<ViceTransform>().Current.a-1)<.001f,"full turn");
            ViceMotion.ReducedMotion=true;motion.Seek(.1f);
            Check(motion.GetComponent<CanvasGroup>().alpha==1,"reduced motion");ViceMotion.ReducedMotion=false;
            motion.Seek(.5f);
            Check(Mathf.Abs(motion.GetComponent<ViceTransform>().Current.a+1)<.001f,"rotation t50");
            motion.Seek(.75f);
            Check(Mathf.Abs(motion.GetComponent<ViceTransform>().Current.b+1)<.001f,"rotation t75");
            var probe=new GameObject("Cycle",typeof(RectTransform),typeof(CanvasGroup));
            var cycle=probe.AddComponent<ViceMotion>();
            var opacity=probe.GetComponent<CanvasGroup>();
            cycle.Configure(new ViceMotion.Track{seconds=2,delay=-.5f,repeats=2,lastCycle=.25f,alternate=true,forwards=true,
                frames=new[]{new ViceMotion.Frame{alpha=0},new ViceMotion.Frame{alpha=1}}},opacity);
            cycle.Seek(0);
            Check(cycle.Duration==2 && opacity.alpha==.25f,"fractional duration and negative delay");
            cycle.Seek(2);
            Check(opacity.alpha==.75f,"alternate fractional fill");
            UnityEngine.Object.Destroy(probe);
            page.Localize(k=>"Shop","en");
            Check(page["title"].text.text=="Shop","language");
            var title=page["title"].text;
            var original=title.font;
            motion.Seek(.25f);
            theme.Set("ice");
            Check(title.font!=original && Mathf.Abs(title.fontSize-50)<.1f,"theme font and size");
            Check(motion.Paused && motion.Duration==2 && motion.Position==.25f &&
                Mathf.Abs(motion.GetComponent<ViceTransform>().Current.b-.7071f)<.01f,"theme retimes paused animation");
            float Gap(){
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)list.transform);
                var first=(RectTransform)list[0].transform;
                var second=(RectTransform)list[1].transform;
                return second.localPosition.x+second.rect.xMin-first.localPosition.x-first.rect.xMax;
            }
            Check(theme.Current=="ice" && f["search"].edge.effectColor.g>.7f,"input theme");
            string[] ids={"a","b","c"};
            void Bind(params string[] values)=>list.Bind(values,v=>v,(row,v)=>{
                row.Text("name","Module "+v);
                row.Text("price",v=="b"?"210":"180");
            });
            int keyCalls=0;
            list.Bind(ids,v=>{keyCalls++;return v;},(row,v)=>{});
            Check(keyCalls==ids.Length,"key evaluated once per row");
            Bind(ids);
            Check(Mathf.Abs(Gap()-36)<.1f,"theme grid gap "+Gap());
            var b=list[1];
            b.Text("price","990");
            Check(b["price"].text.text=="990","live price");
            Bind("b","c","a");
            Check(list[0]==b && list[0].transform.GetSiblingIndex()<list[1].transform.GetSiblingIndex(),"keyed sort");
            Bind("b","a");
            Check(list.Count==2 && list[0]==b,"filter");
            f["search"].Set("Module b",true);
            Submit("second-buy");
            Check(f["buy"].gameObject.activeInHierarchy,"purchase dialog");
            ExecuteEvents.Execute(button.gameObject,new PointerEventData(es),ExecuteEvents.pointerEnterHandler);
            responsive.Simulate(new Vector2(2560,1080));
            Canvas.ForceUpdateCanvases();
            Check(f["search"].Value=="Module b" && f["buy"].gameObject.activeInHierarchy,"resize retains dialog and search");
            Check(Mathf.Abs(Gap()-36)<.1f,"theme survives resize");
            Submit("buy");
            Check(!f["buy"].gameObject.activeInHierarchy,"close purchase");
            theme.Set("neon");page.Localize(k=>"Магазин","ru");
            Check(title.font==original && title.fontSize==62 && Mathf.Abs(Gap()-24)<.1f && motion.Duration==1,"theme restores metrics");
            Check(theme.Current=="neon" && page["title"].text.text=="Магазин","restore theme and language");
            Bind();Check(list.Count==0,"empty");
            Bind("b");Check(list.Count==1 && list[0]==b,"one");
            Bind("d","e","b","a","c");Check(list.Count==5 && list[2]==b,"insert and grow");
            Bind();Check(list.Count==0,"empty again");
            var demo=UnityEngine.Object.Instantiate(prefab);
            ViceLabActions.Catalog(demo);
            f=demo.GetComponent<ViceForm>();
            list=demo.GetComponentInChildren<ViceList>();
            f["search"].Set("модуль",true);
            Check(list.Count==1 && list[0].Id=="c","search action");
            f["search"].Set("",true);Submit("filter");Submit("sort");
            Check(list.Count==2 && list[0].Id=="c","stock and price actions");
            Submit("third-buy");Submit("buy");
            Check(demo.GetComponent<ViceBindings>()["cart"].text.text.Contains("350"),"cart confirmation");
            Finish(null);
        }catch(Exception ex){Finish(ex);}
    }
    static void Finish(Exception ex){
        report.exception=ex?.ToString();
        report.ok=ex==null;
        Directory.CreateDirectory("Output");
        File.WriteAllText("Output/phase9-results.json",JsonUtility.ToJson(report,true));
        if(EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        EditorApplication.Exit(report.ok?0:2);
    }
}
