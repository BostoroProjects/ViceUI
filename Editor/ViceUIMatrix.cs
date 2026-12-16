using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ViceEmporium.ViceUI.Editor
{
    // Lays out a compiled screen at each window size of a Chrome matrix (Tools~/matrix.mjs)
    // and compares the rectangles of exported elements with Chrome in window pixels.
    //
    // Two paths per size: "canvas" renders a camera canvas into a texture of the window size, so
    // Canvas, CanvasScaler and ViceResponsive measure it themselves; "simulated" sets the window
    // size through ViceResponsive.Simulate. Both must agree with Chrome within the tolerance.
    // A live sequence resizes one instance to narrow, ultrawide and back and checks that
    // positions, a text value, the selected button and object identity are restored.
    public static class ViceUIMatrix
    {
#pragma warning disable CS0649
        [Serializable] class Summary { public ScreenEntry[] screens; }
        [Serializable] class ScreenEntry { public string screen, fit; public SizeEntry[] sizes; }
        [Serializable] class SizeEntry { public float[] window, viewport; public float scale; public int profile; public NodeEntry[] nodes; }
        [Serializable] class NodeEntry { public string id; public bool shown; public float[] px; }
#pragma warning restore CS0649

        [Serializable] public class Offender { public string id, path; public float[] chrome, unity; public float delta; public bool chromeShown, unityShown; }
        [Serializable] public class SizeResult
        {
            public float[] window; public string path;
            public int chromeProfile, unityProfile; public float chromeScale, unityScale, canvasScale;
            public float[] chromeViewport, unityViewport;
            public int compared; public float maxDelta; public bool ok;
            public string image; public Offender[] offenders; public string error;
        }
        [Serializable] public class LiveResult { public string[] steps; public float[] stepDelta; public bool restored, sameObjects, textKept, selectionKept; public Offender[] moved; }
        [Serializable] public class Result { public string screen, prefab, fit, created; public float tolerance; public bool ok; public SizeResult[] sizes; public LiveResult live; public string[] errors; }

        public static Result Run(string prefabPath,string chromeMatrixJson,string screen,string outputDirectory,float tolerance=1f,bool images=true)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Use Edit Mode");
            var summary=JsonUtility.FromJson<Summary>(File.ReadAllText(chromeMatrixJson));
            var chrome=summary.screens?.FirstOrDefault(s=>s.screen==screen) ?? throw new Exception(screen+" is not in "+chromeMatrixJson);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) ?? throw new Exception("Missing prefab "+prefabPath);
            Directory.CreateDirectory(outputDirectory);
            var result=new Result{screen=screen,prefab=prefabPath,fit=chrome.fit,created=DateTime.Now.ToString("s"),tolerance=tolerance};
            var sizes=new List<SizeResult>();
            var errors=new List<string>();
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                var canvas=instance.GetComponent<Canvas>();
                var responsive=instance.GetComponent<ViceResponsive>();
                var cam=new GameObject("Matrix Camera",typeof(Camera)).GetComponent<Camera>();
                SceneManager_Move(cam.gameObject,scene);
                cam.scene=scene;
                cam.enabled=false;
                cam.orthographic=true;
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(0,0,0,0);
                cam.transform.position=new Vector3(0,0,-10);
                canvas.renderMode=RenderMode.ScreenSpaceCamera;
                canvas.worldCamera=cam;
                canvas.planeDistance=5;
                var nodes=Index(instance.transform);
                foreach(var size in chrome.sizes)
                {
                    foreach(var path in new[]{"canvas","simulated"})
                    {
                        var r=new SizeResult{window=size.window,path=path,chromeProfile=size.profile,chromeScale=size.scale,chromeViewport=size.viewport};
                        int W=Mathf.RoundToInt(size.window[0]),H=Mathf.RoundToInt(size.window[1]);
                        var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32){name="Matrix "+W+"x"+H};
                        try
                        {
                            cam.targetTexture=target;
                            cam.aspect=(float)W/H;
                            cam.orthographicSize=H*.5f;
                            Layout(instance,canvas,responsive,new Vector2(W,H),path=="simulated");
                            r.canvasScale=canvas.scaleFactor;
                            if(responsive)
                            {
                                var m=responsive.Current;
                                r.unityProfile=m.profile; r.unityScale=m.scale; r.unityViewport=new[]{m.viewport.x,m.viewport.y};
                            }
                            else { r.unityProfile=0; r.unityScale=canvas.scaleFactor; }
                            var offenders=new List<Offender>();
                            float max=0; int compared=0;
                            foreach(var node in size.nodes)
                            {
                                if(!nodes.TryGetValue(node.id,out var rect)) { offenders.Add(new Offender{id=node.id,chrome=node.px,delta=float.PositiveInfinity,chromeShown=node.shown}); continue; }
                                bool shown=rect.gameObject.activeInHierarchy;
                                var unity=Pixels(rect,cam,H);
                                if(shown!=node.shown) { offenders.Add(new Offender{id=node.id,path=Path(rect),chrome=node.px,unity=unity,delta=float.PositiveInfinity,chromeShown=node.shown,unityShown=shown}); continue; }
                                if(!shown) continue;
                                compared++;
                                float d=0;
                                for(int k=0;k<4;k++) d=Mathf.Max(d,Mathf.Abs(unity[k]-node.px[k]));
                                max=Mathf.Max(max,d);
                                if(d>tolerance) offenders.Add(new Offender{id=node.id,path=Path(rect),chrome=node.px,unity=unity,delta=d,chromeShown=true,unityShown=true});
                            }
                            r.compared=compared;
                            r.maxDelta=max;
                            r.offenders=offenders.OrderByDescending(o=>o.delta).Take(40).ToArray();
                            r.ok=offenders.Count==0 && r.unityProfile==size.profile;
                            if(r.unityProfile!=size.profile) r.error=$"profile {r.unityProfile} in Unity, {size.profile} in Chrome";
                            if(images && path=="canvas")
                            {
                                cam.Render();
                                r.image=screen+"-"+W+"x"+H+"-unity.png";
                                Save(target,System.IO.Path.Combine(outputDirectory,r.image));
                            }
                        }
                        catch(Exception e){ r.ok=false; r.error=e.Message; }
                        finally{ cam.targetTexture=null; Object.DestroyImmediate(target); }
                        if(!r.ok) errors.Add($"{W}x{H} {path}: {r.error ?? r.offenders.Length+" elements differ by more than "+tolerance+" px, worst "+r.offenders.FirstOrDefault()?.id}");
                        sizes.Add(r);
                    }
                }
                if(responsive && responsive.Mode==ViceResponsive.Fit.Adaptive) result.live=Live(instance,canvas,responsive,cam,nodes,chrome.sizes,tolerance,errors);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            result.sizes=sizes.ToArray();
            result.errors=errors.ToArray();
            result.ok=errors.Count==0;
            File.WriteAllText(System.IO.Path.Combine(outputDirectory,screen+"-unity-matrix.json"),JsonUtility.ToJson(result,true));
            return result;
        }

        static void SceneManager_Move(GameObject go,UnityEngine.SceneManagement.Scene scene)=>UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);

        // Measures as the game would: the camera canvas takes the texture size, CanvasScaler
        // updates on enable, and ViceResponsive reads the canvas. The simulated path skips the canvas.
        static void Layout(GameObject instance,Canvas canvas,ViceResponsive responsive,Vector2 window,bool simulated)
        {
            var scaler=instance.GetComponent<CanvasScaler>();
            if(simulated && responsive) responsive.Simulate(window);
            else
            {
                Canvas.ForceUpdateCanvases();
                if(scaler){ scaler.enabled=false; scaler.enabled=true; }
                Canvas.ForceUpdateCanvases();
                if(responsive) responsive.Refresh(true);
            }
            for(int pass=0;pass<3;pass++)
            {
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)instance.transform);
            }
        }

        static Dictionary<string,RectTransform> Index(Transform root)
        {
            // Element ids are object names; the outermost object wins (affine nodes repeat the name).
            var map=new Dictionary<string,RectTransform>();
            var queue=new Queue<Transform>();
            queue.Enqueue(root);
            while(queue.Count>0)
            {
                var t=queue.Dequeue();
                if(t!=root && t is RectTransform r && !map.ContainsKey(t.name) && t.name!="Decoration" && !t.name.EndsWith("-text") && t.name!="@axis")
                    map[t.name]=r;
                foreach(Transform c in t) queue.Enqueue(c);
            }
            return map;
        }

        static float[] Pixels(RectTransform rect,Camera cam,int height)
        {
            var corners=new Vector3[4];
            rect.GetWorldCorners(corners);
            var a=cam.WorldToScreenPoint(corners[0]);
            var b=cam.WorldToScreenPoint(corners[2]);
            float x0=Mathf.Min(a.x,b.x),x1=Mathf.Max(a.x,b.x),y0=Mathf.Min(a.y,b.y),y1=Mathf.Max(a.y,b.y);
            return new[]{x0,height-y1,x1-x0,y1-y0};
        }

        static string Path(Transform t)
        {
            var parts=new List<string>();
            for(;t;t=t.parent) parts.Insert(0,t.name);
            return string.Join("/",parts);
        }

        static void Save(RenderTexture rt,string file)
        {
            var previous=RenderTexture.active;
            RenderTexture.active=rt;
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
            tex.Apply();
            RenderTexture.active=previous;
            File.WriteAllBytes(file,tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static LiveResult Live(GameObject instance,Canvas canvas,ViceResponsive responsive,Camera cam,Dictionary<string,RectTransform> nodes,SizeEntry[] chrome,float tolerance,List<string> errors)
        {
            var steps=new[]{new Vector2(1920,1080),new Vector2(1024,768),new Vector2(3840,1080),new Vector2(1920,1080)};
            var live=new LiveResult{steps=steps.Select(s=>s.x+"x"+s.y).ToArray(),stepDelta=new float[steps.Length]};
            var ids=nodes.Keys.ToArray();
            var objects=ids.ToDictionary(id=>id,id=>nodes[id]);
            var label=instance.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault();
            string text=label?"live-"+DateTime.Now.Ticks:null;
            Dictionary<string,float[]> first=null,last=null;
            var events=new GameObject("Matrix Events",typeof(EventSystem)).GetComponent<EventSystem>();
            SceneManager_Move(events.gameObject,instance.scene);
            var button=instance.GetComponentsInChildren<Selectable>(true).FirstOrDefault(s=>s.isActiveAndEnabled && s.IsInteractable());
            try
            {
                for(int i=0;i<steps.Length;i++)
                {
                    var rt=new RenderTexture((int)steps[i].x,(int)steps[i].y,24);
                    cam.targetTexture=rt;
                    cam.aspect=steps[i].x/steps[i].y;
                    cam.orthographicSize=steps[i].y*.5f;
                    Layout(instance,canvas,responsive,steps[i],false);
                    if(i==0)
                    {
                        if(label) label.text=text;
                        if(button) events.SetSelectedGameObject(button.gameObject);
                        Layout(instance,canvas,responsive,steps[i],false);
                    }
                    var state=ids.ToDictionary(id=>id,id=>nodes[id].gameObject.activeInHierarchy?Pixels(nodes[id],cam,(int)steps[i].y):null);
                    // Every step is also compared with Chrome at that window, when the matrix has it.
                    var entry=chrome.FirstOrDefault(c=>Mathf.RoundToInt(c.window[0])==(int)steps[i].x && Mathf.RoundToInt(c.window[1])==(int)steps[i].y);
                    if(entry!=null)
                    {
                        float worst=0; string worstId=null;
                        foreach(var node in entry.nodes)
                        {
                            if(!state.TryGetValue(node.id,out var px)) continue;
                            if((px!=null)!=node.shown){ worst=float.PositiveInfinity; worstId=node.id; break; }
                            if(px==null) continue;
                            for(int k=0;k<4;k++){ float d=Mathf.Abs(px[k]-node.px[k]); if(d>worst){ worst=d; worstId=node.id; } }
                        }
                        live.stepDelta[i]=worst;
                        if(worst>tolerance) errors.Add($"live step {i+1} ({live.steps[i]}): {worstId} is {worst:0.###} px away from Chrome");
                    }
                    else live.stepDelta[i]=-1;
                    if(i==0) first=state;
                    if(i==steps.Length-1) last=state;
                    cam.targetTexture=null;
                    Object.DestroyImmediate(rt);
                }
                var moved=new List<Offender>();
                foreach(var id in ids)
                {
                    var a=first[id]; var b=last[id];
                    if((a==null)!=(b==null)) { moved.Add(new Offender{id=id,chrome=a,unity=b,delta=float.PositiveInfinity}); continue; }
                    if(a==null) continue;
                    float d=0; for(int k=0;k<4;k++) d=Mathf.Max(d,Mathf.Abs(a[k]-b[k]));
                    if(d>.01f) moved.Add(new Offender{id=id,chrome=a,unity=b,delta=d});
                }
                live.moved=moved.ToArray();
                live.restored=moved.Count==0;
                var after=Index(instance.transform);
                live.sameObjects=ids.All(id=>after.TryGetValue(id,out var now) && ReferenceEquals(now,objects[id]));
                live.textKept=!label || label.text==text;
                live.selectionKept=!button || events.currentSelectedGameObject==button.gameObject;
            }
            finally { Object.DestroyImmediate(events.gameObject); }
            if(!live.restored) errors.Add("live resize moved "+string.Join(", ",live.moved.Select(m=>m.id).Take(10)));
            if(!live.sameObjects) errors.Add("live resize replaced objects");
            if(!live.textKept) errors.Add("live resize lost the text value");
            if(!live.selectionKept) errors.Add("live resize lost the selected button");
            return live;
        }
    }
}
