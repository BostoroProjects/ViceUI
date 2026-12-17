using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ViceEmporium.ViceUI;
using ViceEmporium.ViceUI.Editor;
using Object = UnityEngine.Object;

// Phase 1 checks of the working copy of the ViceUI package (embedded in Packages/), run in batch mode:
//   Unity -batchmode -projectPath <this> -executeMethod ViceUIPhase1Tests.Run -logFile Logs/run.log
// Edit Mode: import of format 2 and format 1 JSON, the error for a future format, a repeated build,
// the Chrome matrix (ViceUIMatrix) for Adaptive, ViewportFixed and Layout.
// Play Mode: live resize through the real canvas, safe area, nested canvas, empty area, reopening,
// CanvasScaler against ViceResponsive.Simulate. Results: Output/phase1-results.json. Exits by itself.
[InitializeOnLoad]
static class ViceUIPhase1Tests
{
    const string Generated = "Assets/ViceUI/Generated";
    const string Output = "Output";
    const float Tolerance = 1f;

    [Serializable] class Check { public string name, phase, detail; public bool ok; public float seconds; }
    [Serializable] class Report
    {
        public string unity, package, packageSource, colorSpace, graphics, started, finished;
        public int screenW, screenH;
        public List<Check> checks = new List<Check>();
        public bool ok;
    }
    [Serializable] class PackageJson { public string name, version; }

#pragma warning disable CS0649
    [Serializable] class Summary { public ScreenEntry[] screens; }
    [Serializable] class ScreenEntry { public string screen, fit; public SizeEntry[] sizes; }
    [Serializable] class SizeEntry { public float[] window, viewport; public float scale; public int profile; public NodeEntry[] nodes; }
    [Serializable] class NodeEntry { public string id; public bool shown; public float[] px; }
#pragma warning restore CS0649

    static Report report;
    static IEnumerator play;
    static double playDeadline;

    static ViceUIPhase1Tests()
    {
        if (!SessionState.GetBool("vui.phase1.play", false)) return;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Output);
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.bostoroprojects.viceui");
            report = new Report
            {
                unity = Application.unityVersion,
                package = package?.version,
                packageSource = package == null ? "missing" : package.source + " " + package.resolvedPath,
                colorSpace = PlayerSettings.colorSpace.ToString(),
                graphics = SystemInfo.graphicsDeviceType.ToString(),
                started = DateTime.Now.ToString("s"),
            };
            if (package == null || package.source != UnityEditor.PackageManager.PackageSource.Embedded)
                Add("package", "edit", false, "ViceUI is not the embedded working copy: " + report.packageSource);

            Edit();
            Save();

            // Play Mode keeps this domain, so the run continues in OnPlayMode.
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            SessionState.SetBool("vui.phase1.play", true);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            playDeadline = EditorApplication.timeSinceStartup + 600;
            EditorApplication.update += Watchdog;
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e)
        {
            Fail("run", e);
            Finish();
        }
    }

    // ---------- Edit Mode ----------

    static void Edit()
    {
        TMP_FontAsset Font(string family, bool bold)
        {
            string key = family == "Russo" ? "Russo" : bold ? "Play Bold" : "Play";
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/ViceEmporium/Fonts/Play/ViceUI {key}.asset")
                   ?? throw new Exception("Missing font " + key);
        }

        foreach (var name in new[] { "Adaptive", "AdaptiveSafe", "ViewportFixed", "Layout", "ViewportProbe", "BorderImage", "Patterns" })
            Try($"build {name} (format 2)", () =>
            {
                var prefab = ViceUIPrefabBuilder.Build(name, "Input", Generated, Font);
                var r = prefab.GetComponent<ViceResponsive>();
                return r ? $"{AssetDatabase.GetAssetPath(prefab)}; {r.Mode}, {r.ProfileCount} profiles" : AssetDatabase.GetAssetPath(prefab) + "; one profile";
            });

        if(File.Exists("Input/Match.json")) Try("data-match .5 wide, tall and reference", () =>
        {
            var prefab=ViceUIPrefabBuilder.Build("Match","Input",Generated,Font);
            var scene=EditorSceneManager.NewPreviewScene();
            try {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                var responsive=go.GetComponent<ViceResponsive>();
                foreach(var size in new[]{new Vector2(3840,1080),new Vector2(960,1080),new Vector2(1920,1080)}){
                    var m=responsive.Simulate(size);
                    float want=Mathf.Sqrt(size.x/1920f*size.y/1080f);
                    var motion=go.GetComponentInChildren<ViceMotion>();
                    var slot=(RectTransform)motion.transform.parent.parent;
                    var before=slot.anchoredPosition;
                    motion.Seek(.5f);
                    var pose=motion.GetComponent<ViceTransform>().Current;
                    bool narrow=m.viewport.x<=1500;
                    if(Mathf.Abs(pose.a-.75f)>.001f || !Mathf.Approximately(motion.GetComponent<CanvasGroup>().alpha,.5f)
                        || slot.anchoredPosition!=before || Mathf.Abs(slot.rect.width-(narrow?90:60))>.01f
                        || Mathf.Abs(slot.offsetMax.x-(narrow?-12:0))>.01f)
                        throw new Exception("Anchored motion at "+size+" "+slot.rect+" "+slot.offsetMax+" "+pose.a);
                    if(Mathf.Abs(m.scale-want)>.0001f || (m.viewport-size/want).magnitude>.01f)
                        throw new Exception(size+" scale "+m.scale);
                }
                return "3840x1080, 960x1080, 1920x1080";
            } finally { EditorSceneManager.ClosePreviewScene(scene); }
        });

        Try("build Layout (format 1, 0.4 JSON)", () => AssetDatabase.GetAssetPath(ViceUIPrefabBuilder.Build("Layout", "Input/format1", Generated + "/Format1", Font)));
        Try("build ViewportProbe (format 1, 0.4 compiler)", () => AssetDatabase.GetAssetPath(ViceUIPrefabBuilder.Build("ViewportProbe", "Input/format1", Generated + "/Format1", Font)));

        Try("format 99 is refused with a clear error", () =>
        {
            try { ViceUIPrefabBuilder.Build("Layout", "Input/future", Generated + "/Future", Font); }
            catch (Exception e)
            {
                if (e.Message.Contains("format 99") && e.Message.Contains("Update the ViceUI package")) return e.Message;
                throw new Exception("Unexpected error: " + e.Message);
            }
            throw new Exception("format 99 was imported");
        });

        Try("repeated build keeps GUIDs", () =>
        {
            string path = Generated + "/ViceUI_Adaptive.prefab";
            string guid = AssetDatabase.AssetPathToGUID(path);
            var atlas = AssetDatabase.GetDependencies(path, false).FirstOrDefault(p => p.EndsWith(".png"));
            string atlasGuid = atlas == null ? null : AssetDatabase.AssetPathToGUID(atlas);
            string before = File.ReadAllText(path);
            ViceUIPrefabBuilder.Build("Adaptive", "Input", Generated, Font);
            if (AssetDatabase.AssetPathToGUID(path) != guid) throw new Exception("prefab GUID changed");
            if (atlas != null && AssetDatabase.AssetPathToGUID(atlas) != atlasGuid) throw new Exception("atlas GUID changed");
            return $"prefab {guid}, atlas {atlasGuid}; prefab file {(before == File.ReadAllText(path) ? "identical" : "rewritten with other fileIDs")}";
        });

        // The 0.4 compiler saw innerHeight 880 at 1920x1080, so its ViewportProbe JSON has another #panel:
        // only the profile choice is compared there. Layout JSON geometry is the same in both formats.
        Try("format 1 and format 2 choose the same legacy profile (ViewportProbe, data-widths)", () => SameLayout(
            Generated + "/Format1/ViceUI_ViewportProbe.prefab", Generated + "/ViceUI_ViewportProbe.prefab", false));
        Try("format 1 and format 2 lay out the same (Layout)", () => SameLayout(
            Generated + "/Format1/ViceUI_Layout.prefab", Generated + "/ViceUI_Layout.prefab", true));

        foreach (var name in new[] { "Adaptive", "ViewportFixed", "Layout", "BorderImage", "Patterns" })
        {
            var started = DateTime.Now;
            try
            {
                var result = ViceUIMatrix.Run($"{Generated}/ViceUI_{name}.prefab", $"Input/{name}-matrix.json", name, Output, Tolerance);
                float canvasMax = result.sizes.Where(s => s.path == "canvas").Select(s => s.maxDelta).DefaultIfEmpty().Max();
                float simMax = result.sizes.Where(s => s.path == "simulated").Select(s => s.maxDelta).DefaultIfEmpty().Max();
                int passed = result.sizes.Count(s => s.ok);
                string detail = $"{passed}/{result.sizes.Length} size×path OK; max Δ canvas {canvasMax:0.###} px, simulated {simMax:0.###} px";
                if (result.live != null) detail += $"; live restored {result.live.restored}, same objects {result.live.sameObjects}, text {result.live.textKept}, selection {result.live.selectionKept}";
                if (!result.ok) detail += "; " + string.Join("; ", result.errors.Take(8));
                Add($"matrix {name} (Chrome vs Unity, tolerance {Tolerance} px)", "edit", result.ok, detail, started);
            }
            catch (Exception e) { Fail($"matrix {name}", e, started); }
        }
    }

    // Lays both prefabs out at the same window sizes and compares profile and rectangles.
    static string SameLayout(string oldPath, string newPath, bool rects)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var a = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(oldPath), scene);
            var b = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(newPath), scene);
            var ra = a.GetComponent<ViceResponsive>();
            var rb = b.GetComponent<ViceResponsive>();
            if ((ra == null) != (rb == null)) throw new Exception("ViceResponsive present in only one prefab");
            var sizes = new[] { new Vector2(1280, 720), new Vector2(1280, 1024), new Vector2(1600, 900), new Vector2(1920, 1080), new Vector2(2560, 1080), new Vector2(2560, 1440), new Vector2(3840, 2160) };
            var ia = Index(a.transform); var ib = Index(b.transform);
            int compared = 0; float max = 0;
            foreach (var size in sizes)
            {
                if (ra)
                {
                    var ma = ra.Simulate(size); var mb = rb.Simulate(size);
                    if (ma.profile != mb.profile) throw new Exception($"{size}: profile {ma.profile} (format 1) vs {mb.profile} (format 2)");
                }
                Canvas.ForceUpdateCanvases();
                if (!rects) { compared++; continue; }
                foreach (var pair in ia)
                {
                    if (!ib.TryGetValue(pair.Key, out var other)) throw new Exception("missing " + pair.Key + " in format 2");
                    if (pair.Value.gameObject.activeInHierarchy != other.gameObject.activeInHierarchy) throw new Exception($"{size}: {pair.Key} shown differs");
                    var p = Local(pair.Value, a.transform); var q = Local(other, b.transform);
                    float d = Mathf.Max(Mathf.Max(Mathf.Abs(p.x - q.x), Mathf.Abs(p.y - q.y)), Mathf.Max(Mathf.Abs(p.width - q.width), Mathf.Abs(p.height - q.height)));
                    max = Mathf.Max(max, d); compared++;
                    if (d > .01f) throw new Exception($"{size}: {pair.Key} differs by {d:0.###}");
                }
                if (!ra) break;
            }
            if (ib.Count != ia.Count) throw new Exception($"{ia.Count} elements in format 1, {ib.Count} in format 2");
            if (!rects) return $"same profile at {compared} window sizes";
            return $"{compared} rectangles, max Δ {max:0.####}" + (ra ? $", {sizes.Length} window sizes" : ", one profile");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static Rect Local(RectTransform r, Transform root)
    {
        var c = new Vector3[4];
        r.GetWorldCorners(c);
        Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
        return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
    }

    // ---------- Play Mode ----------

    static void OnPlayMode(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.EnteredPlayMode || play != null) return;
        if (report == null && File.Exists(Path.Combine(Output, "phase1-results.json")))
            report = JsonUtility.FromJson<Report>(File.ReadAllText(Path.Combine(Output, "phase1-results.json")));
        if (report == null) report = new Report { started = DateTime.Now.ToString("s") };
        report.screenW = Screen.width; report.screenH = Screen.height;
        play = Play();
        EditorApplication.update += Step;
    }

    static void Watchdog()
    {
        if (EditorApplication.timeSinceStartup < playDeadline) return;
        EditorApplication.update -= Watchdog;
        Add("play mode", "play", false, "Play Mode did not finish within 10 minutes");
        Finish();
    }

    static void Step()
    {
        bool more;
        try { more = play.MoveNext(); }
        catch (Exception e) { Fail("play mode", e); more = false; }
        if (more) return;
        EditorApplication.update -= Step;
        Finish();
    }

    static IEnumerator Play()
    {
        var chrome = JsonUtility.FromJson<Summary>(File.ReadAllText("Input/Adaptive-matrix.json")).screens[0];
        var fixedChrome = JsonUtility.FromJson<Summary>(File.ReadAllText("Input/ViewportFixed-matrix.json")).screens[0];
        var cam = new GameObject("Phase1 Camera", typeof(Camera)).GetComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.transform.position = new Vector3(0, 0, -10);
        RenderTexture target = null;
        void Window(int w, int h)
        {
            cam.targetTexture = null;
            if (target) Object.Destroy(target);
            target = new RenderTexture(w, h, 24) { name = $"Phase1 {w}x{h}" };
            cam.targetTexture = target;
            cam.aspect = (float)w / h;
            cam.orthographicSize = h * .5f;
        }
        GameObject Spawn(string name, Transform parent = null)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Generated}/ViceUI_{name}.prefab"), parent);
            var canvas = go.GetComponent<Canvas>();
            if (!parent) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 5; }
            return go;
        }

        // 1. Live resize without reloading: ViceResponsive reacts by itself in LateUpdate.
        {
            var started = DateTime.Now;
            Window(1920, 1080);
            var go = Spawn("Adaptive");
            var r = go.GetComponent<ViceResponsive>();
            yield return null; yield return null;
            var nodes = Index(go.transform);
            var label = go.GetComponentsInChildren<TMP_Text>(true).First();
            label.text = "Phase 1 live";
            var events = new GameObject("Events", typeof(UnityEngine.EventSystems.EventSystem)).GetComponent<UnityEngine.EventSystems.EventSystem>();
            var button = go.GetComponentsInChildren<Selectable>(true).First(s => s.isActiveAndEnabled && s.IsInteractable());
            events.SetSelectedGameObject(button.gameObject);
            var first = Snapshot(nodes, cam, 1080);
            var log = new List<string>();
            int failures = 0;
            foreach (var size in new[] { new Vector2Int(1024, 768), new Vector2Int(3840, 1080), new Vector2Int(900, 1200), new Vector2Int(1920, 1080) })
            {
                Window(size.x, size.y);
                yield return null; yield return null;
                var entry = chrome.sizes.FirstOrDefault(s => Mathf.RoundToInt(s.window[0]) == size.x && Mathf.RoundToInt(s.window[1]) == size.y);
                var m = r.Current;
                string compare = "";
                if (entry != null)
                {
                    var (count, max, worst) = Compare(entry, nodes, cam, size.y);
                    bool ok = max <= Tolerance && m.profile == entry.profile;
                    if (!ok) failures++;
                    compare = $" vs Chrome: {count} elements, max Δ {max:0.###} px{(max > Tolerance ? " (" + worst + ")" : "")}, profile {m.profile}/{entry.profile}";
                }
                log.Add($"{size.x}x{size.y}: scale {m.scale:0.####}, viewport {m.viewport.x:0.#}x{m.viewport.y:0.#}{compare}");
            }
            var last = Snapshot(nodes, cam, 1080);
            float moved = Diff(first, last, out string movedId);
            bool same = Index(go.transform).All(p => nodes.TryGetValue(p.Key, out var o) && ReferenceEquals(o, p.Value));
            bool textKept = label.text == "Phase 1 live";
            bool selected = events.currentSelectedGameObject == button.gameObject;
            bool okAll = failures == 0 && moved <= .01f && same && textKept && selected;
            Add("live resize 1920×1080 → 1024×768 → 3840×1080 → 900×1200 → 1920×1080 (real canvas, LateUpdate)", "play", okAll,
                string.Join("; ", log) + $"; back at 1920×1080 max shift {moved:0.####} px{(moved > .01f ? " (" + movedId + ")" : "")}, same objects {same}, text kept {textKept}, selection kept {selected}", started);

            // 2. CanvasScaler path against the manual scale (Simulate) at the same window.
            started = DateTime.Now;
            var diffs = new List<string>(); float worstDiff = 0;
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1280, 1024), new Vector2Int(2560, 1080), new Vector2Int(5120, 1440), new Vector2Int(1437, 891) })
            {
                Window(size.x, size.y);
                yield return null; yield return null;
                var real = Snapshot(nodes, cam, size.y);
                var realMetrics = r.Current;
                var sim = r.Simulate(new Vector2(size.x, size.y));
                Canvas.ForceUpdateCanvases();
                var manual = Snapshot(nodes, cam, size.y);
                float d = Diff(real, manual, out string id);
                worstDiff = Mathf.Max(worstDiff, d);
                diffs.Add($"{size.x}x{size.y}: canvas scale {go.GetComponent<Canvas>().scaleFactor:0.####} vs {sim.scale:0.####}, profile {realMetrics.profile}/{sim.profile}, Δ {d:0.###} px");
                r.Refresh(true);
            }
            Add("CanvasScaler + canvas against ViceResponsive.Simulate (Adaptive)", "play", worstDiff <= .01f, string.Join("; ", diffs), started);

            // 3. Reopening: disable, resize while hidden, enable; destroy and spawn again.
            started = DateTime.Now;
            Window(1920, 1080);
            yield return null; yield return null;
            var reference = Snapshot(nodes, cam, 1080);
            go.SetActive(false);
            Window(3840, 1080);
            yield return null;
            go.SetActive(true);
            yield return null; yield return null;
            var reopened = r.Current;
            var entry3840 = chrome.sizes.First(s => s.window[0] == 3840 && s.window[1] == 1080);
            var (c1, d1, w1) = Compare(entry3840, Index(go.transform), cam, 1080);
            Object.Destroy(go); Object.Destroy(events.gameObject);
            Window(1920, 1080);
            yield return null;
            var again = Spawn("Adaptive");
            yield return null; yield return null;
            float d2 = Diff(reference, Snapshot(Index(again.transform), cam, 1080), out string w2);
            Add("reopen: hidden resize, enable, destroy and spawn again", "play", d1 <= Tolerance && reopened.profile == entry3840.profile && d2 <= .01f,
                $"enabled after resize to 3840×1080: profile {reopened.profile}/{entry3840.profile}, {c1} elements max Δ {d1:0.###} px vs Chrome{(d1 > Tolerance ? " (" + w1 + ")" : "")}; new instance at 1920×1080 vs first: max Δ {d2:0.####} px{(d2 > .01f ? " (" + w2 + ")" : "")}", started);
            Object.Destroy(again);
            yield return null;
        }

        // 4. Safe area: the screen fills the safe rectangle, scale follows the safe size.
        {
            var started = DateTime.Now;
            Window(1920, 1080);
            var go = Spawn("AdaptiveSafe");
            var r = go.GetComponent<ViceResponsive>();
            var safe = new Rect(120, 40, 1680, 1000);
            r.OverrideSafeArea(safe);
            yield return null; yield return null;
            var m = r.Current;
            var main = r.Root;
            var px = Pixels(main, cam, 1080);
            double s = ViceMedia.FitScale(safe.width, safe.height, 1920, 1080, 2.0 / 3, 0);
            // Chrome y grows down; the safe rect is in window pixels with y up.
            float d = Mathf.Max(Mathf.Max(Mathf.Abs(px[0] - safe.x), Mathf.Abs(px[1] - (1080 - safe.yMax))), Mathf.Max(Mathf.Abs(px[2] - safe.width), Mathf.Abs(px[3] - safe.height)));
            bool ok = d <= Tolerance && Mathf.Abs(m.scale - (float)s) < 1e-4f && Mathf.Abs(m.viewport.x - safe.width / (float)s) < .01f;
            r.OverrideSafeArea(null);
            yield return null; yield return null;
            var full = Pixels(main, cam, 1080);
            bool restored = Mathf.Abs(full[2] - 1920) <= Tolerance && Mathf.Abs(full[3] - 1080) <= Tolerance;
            Add("safe area (data-safe-area): main fills the safe rectangle", "play", ok && restored,
                $"safe {safe}; main px [{px[0]:0.#},{px[1]:0.#},{px[2]:0.#},{px[3]:0.#}], Δ {d:0.###}; scale {m.scale:0.####} (formula {s:0.####}), viewport {m.viewport.x:0.#}x{m.viewport.y:0.#}; without override {full[2]:0.#}x{full[3]:0.#}", started);
            Object.Destroy(go);
            yield return null;
        }

        // 5. Nested canvas: the parent rectangle is the area; an empty area keeps the last state.
        {
            var started = DateTime.Now;
            Window(1920, 1080);
            var host = new GameObject("Host", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var hostCanvas = host.GetComponent<Canvas>();
            hostCanvas.renderMode = RenderMode.ScreenSpaceCamera; hostCanvas.worldCamera = cam; hostCanvas.planeDistance = 5;
            var panel = new GameObject("Panel", typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(host.transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(1280, 720);
            var go = Spawn("Adaptive", panel);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; rt.localScale = Vector3.one;
            var r = go.GetComponent<ViceResponsive>();
            yield return null; yield return null;
            var m1 = r.Current;
            var px = Pixels(r.Root, cam, 1080);
            bool fits = Mathf.Abs(px[0] - 320) <= Tolerance && Mathf.Abs(px[1] - 180) <= Tolerance && Mathf.Abs(px[2] - 1280) <= Tolerance && Mathf.Abs(px[3] - 720) <= Tolerance;
            bool scale1 = Mathf.Abs(m1.scale - 2f / 3) < 1e-4f && Mathf.Abs(m1.viewport.x - 1920) < .01f && Mathf.Abs(m1.viewport.y - 1080) < .01f;
            panel.sizeDelta = Vector2.zero;
            yield return null; yield return null;
            bool refreshed = r.Refresh(false);
            var m2 = r.Current;
            bool kept = !refreshed && m2.profile == m1.profile && m2.viewport == m1.viewport && go.activeSelf;
            panel.sizeDelta = new Vector2(900, 1200);
            yield return null; yield return null;
            var m3 = r.Current;
            double s3 = ViceMedia.FitScale(900, 1200, 1920, 1080, 2.0 / 3, 0);
            bool tall = Mathf.Abs(m3.scale - (float)s3) < 1e-4f && Mathf.Abs(m3.viewport.x - 900 / (float)s3) < .01f && Mathf.Abs(m3.viewport.y - 1200 / (float)s3) < .01f;
            Add("nested canvas 1280×720 inside 1920×1080, empty area, 900×1200 panel", "play", fits && scale1 && kept && tall,
                $"1280×720 panel: main px [{px[0]:0.#},{px[1]:0.#},{px[2]:0.#},{px[3]:0.#}], scale {m1.scale:0.####}, viewport {m1.viewport.x:0.#}x{m1.viewport.y:0.#}; 0×0 panel: Refresh {refreshed}, state kept {kept}; 900×1200 panel: scale {m3.scale:0.####} (formula {s3:0.####}), viewport {m3.viewport.x:0.#}x{m3.viewport.y:0.#}, profile {m3.profile}", started);
            Object.Destroy(host);
            yield return null;
        }

        // 6. Fixed composition with @media: the real CanvasScaler (Expand) and the profile chosen by window size.
        {
            var started = DateTime.Now;
            var go = Spawn("ViewportFixed");
            var nodes = Index(go.transform);
            var r = go.GetComponent<ViceResponsive>();
            var log = new List<string>();
            int failures = 0;
            foreach (var size in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 1024), new Vector2Int(2560, 1080), new Vector2Int(1600, 1200), new Vector2Int(3440, 1440), new Vector2Int(1280, 720) })
            {
                Window(size.x, size.y);
                yield return null; yield return null;
                var entry = fixedChrome.sizes.First(s => Mathf.RoundToInt(s.window[0]) == size.x && Mathf.RoundToInt(s.window[1]) == size.y);
                var (count, max, worst) = Compare(entry, nodes, cam, size.y);
                var m = r.Current;
                bool ok = max <= Tolerance && m.profile == entry.profile;
                if (!ok) failures++;
                log.Add($"{size.x}x{size.y}: canvas scale {go.GetComponent<Canvas>().scaleFactor:0.####} (Chrome {entry.scale:0.####}), profile {m.profile}/{entry.profile}, max Δ {max:0.###} px{(max > Tolerance ? " (" + worst + ")" : "")}");
            }
            Add("fixed composition with width/height @media (real CanvasScaler)", "play", failures == 0, string.Join("; ", log), started);
            Object.Destroy(go);
            yield return null;
        }

        if (target) Object.Destroy(target);
        Add("full-screen switch", "play", false, "not run: batch mode has no window to switch; needs a player build or the editor with a Game view");
    }

    static Dictionary<string, RectTransform> Index(Transform root)
    {
        var map = new Dictionary<string, RectTransform>();
        var queue = new Queue<Transform>();
        queue.Enqueue(root);
        while (queue.Count > 0)
        {
            var t = queue.Dequeue();
            if (t != root && t is RectTransform r && !map.ContainsKey(t.name) && t.name != "Decoration" && !t.name.EndsWith("-text") && t.name != "@axis")
                map[t.name] = r;
            foreach (Transform c in t) queue.Enqueue(c);
        }
        return map;
    }

    static float[] Pixels(RectTransform rect, Camera cam, int height)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        var a = cam.WorldToScreenPoint(corners[0]);
        var b = cam.WorldToScreenPoint(corners[2]);
        float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
        return new[] { x0, height - y1, x1 - x0, y1 - y0 };
    }

    static Dictionary<string, float[]> Snapshot(Dictionary<string, RectTransform> nodes, Camera cam, int height)
    {
        Canvas.ForceUpdateCanvases();
        return nodes.ToDictionary(p => p.Key, p => p.Value.gameObject.activeInHierarchy ? Pixels(p.Value, cam, height) : null);
    }

    static float Diff(Dictionary<string, float[]> a, Dictionary<string, float[]> b, out string worst)
    {
        float max = 0; worst = null;
        foreach (var p in a)
        {
            var q = b.TryGetValue(p.Key, out var v) ? v : null;
            if ((p.Value == null) != (q == null)) { worst = p.Key + " shown"; return float.PositiveInfinity; }
            if (p.Value == null) continue;
            for (int k = 0; k < 4; k++)
            {
                float d = Mathf.Abs(p.Value[k] - q[k]);
                if (d > max) { max = d; worst = p.Key; }
            }
        }
        return max;
    }

    static (int count, float max, string worst) Compare(SizeEntry entry, Dictionary<string, RectTransform> nodes, Camera cam, int height)
    {
        Canvas.ForceUpdateCanvases();
        int count = 0; float max = 0; string worst = null;
        foreach (var node in entry.nodes)
        {
            if (!nodes.TryGetValue(node.id, out var rect)) return (count, float.PositiveInfinity, node.id + " missing");
            bool shown = rect.gameObject.activeInHierarchy;
            if (shown != node.shown) return (count, float.PositiveInfinity, node.id + (node.shown ? " hidden in Unity" : " shown in Unity"));
            if (!shown) continue;
            var px = Pixels(rect, cam, height);
            count++;
            for (int k = 0; k < 4; k++)
            {
                float d = Mathf.Abs(px[k] - node.px[k]);
                if (d > max) { max = d; worst = node.id; }
            }
        }
        return (count, max, worst);
    }

    // ---------- Report ----------

    static void Try(string name, Func<string> body)
    {
        var started = DateTime.Now;
        try { Add(name, "edit", true, body(), started); }
        catch (Exception e) { Fail(name, e, started); }
    }

    static void Add(string name, string phase, bool ok, string detail, DateTime? started = null)
    {
        report.checks.Add(new Check { name = name, phase = phase, ok = ok, detail = detail, seconds = started.HasValue ? (float)(DateTime.Now - started.Value).TotalSeconds : 0 });
        Debug.Log($"[Phase1] {(ok ? "OK  " : "FAIL")} {name}: {detail}");
    }

    static void Fail(string name, Exception e, DateTime? started = null)
    {
        if (report == null) report = new Report { started = DateTime.Now.ToString("s") };
        Add(name, EditorApplication.isPlaying ? "play" : "edit", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace, started);
    }

    static void Save()
    {
        report.ok = report.checks.All(c => c.ok || c.name == "full-screen switch");
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "phase1-results.json"), JsonUtility.ToJson(report, true));
    }

    static void Finish()
    {
        EditorApplication.update -= Watchdog;
        SessionState.EraseBool("vui.phase1.play");
        report.finished = DateTime.Now.ToString("s");
        Save();
        if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
        EditorApplication.Exit(report.ok ? 0 : 2);
    }
}
