using System;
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

// Phase 6 checks of block flow (Edit Mode, batch mode):
//   Unity -batchmode -projectPath <this> -executeMethod ViceUIPhase6Tests.Run -logFile Logs/run.log
// Block.html is a plain page in normal block flow (a heading, a paragraph, a section with two boxes, a footer, margins
// that collapse). BlockLong.html has a longer paragraph, BlockHidden.html no section; all three are laid out by
// Chrome. The prefab is built from Block.json; the paragraph text is changed and the section hidden at runtime, and
// every box is compared with Chrome's layout of the matching file (±1 px), then everything is put back.
// Results: Output/phase6-results.json. Exits by itself.
static class ViceUIPhase6Tests
{
    const string Generated = "Assets/ViceUI/Generated";
    const string Output = "Output";

    [Serializable] class Check { public string name, detail; public bool ok; }
    [Serializable] class Report { public string unity, package, packageSource, started, finished; public List<Check> checks = new List<Check>(); public bool ok; }
    [Serializable] class Box { public string id; public float x, y, w, h; public Box[] children; }

    static Report report;
    const string Long = "Длинный абзац, который занимает несколько строк, потому что в нём много слов и он не помещается в ширину семисот пикселей ни при каком шрифте, который мы здесь используем для проверки.";

    static TMP_FontAsset Legacy(string family, bool bold) =>
        AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/ViceEmporium/Fonts/Play/ViceUI {(bold ? "Play Bold" : "Play")}.asset");

    public static void Run()
    {
        Directory.CreateDirectory(Output);
        var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.bostoroprojects.viceui");
        report = new Report
        {
            unity = Application.unityVersion,
            package = package?.version,
            packageSource = package == null ? "missing" : package.source + " " + package.resolvedPath,
            started = DateTime.Now.ToString("s"),
        };
        try { Block(); Fluid(); Flow(); Scroll(); Layers(); Scrolls(); Table(); Grid(); Wrap(); Accept(); Sizes(); Inline(); Dense(); Container(); Fade(); }
        catch (Exception e) { Add("run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        report.ok = report.checks.All(c => c.ok);
        report.finished = DateTime.Now.ToString("s");
        File.WriteAllText(Path.Combine(Output, "phase6-results.json"), JsonUtility.ToJson(report, true));
        EditorApplication.Exit(report.ok ? 0 : 1);
    }

    static void Block()
    {
        GameObject prefab = null;
        Try("build Block.html: main and the section are live columns with collapsing margins", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Block", "Input", Generated, Legacy);
            var columns = prefab.GetComponentsInChildren<ViceLayout>(true).Select(l => l.name).ToArray();
            if (!columns.Contains("main") || !columns.Contains("box")) throw new Exception("live columns: " + string.Join(", ", columns));
            return AssetDatabase.GetAssetPath(prefab) + ": " + string.Join(", ", columns);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            // The adaptive root takes the reference window first, as the game does when the screen opens.
            var responsive = root.GetComponent<ViceResponsive>();
            string Compare(string json)
            {
                if (responsive) responsive.Simulate(new Vector2(1920, 1080));
                foreach (var id in new[] { "box", "main" }) LayoutRebuilder.ForceRebuildLayoutImmediate(Find(id));
                Canvas.ForceUpdateCanvases();
                var data = JsonUtility.FromJson<Box>(File.ReadAllText(json));
                float worst = 0; string where = ""; int count = 0;
                void Visit(Box b, bool top)
                {
                    if (!top)
                    {
                        var r = Find(b.id);
                        var parent = (RectTransform)r.parent;
                        var p = (Vector2)r.localPosition + new Vector2(r.rect.xMin, r.rect.yMax);
                        var got = new[] { p.x - parent.rect.xMin, parent.rect.yMax - p.y, r.rect.width, r.rect.height };
                        var want = new[] { b.x, b.y, b.w, b.h };
                        for (int k = 0; k < 4; k++)
                        {
                            float d = Mathf.Abs(got[k] - want[k]);
                            if (d > worst) { worst = d; where = $"{b.id}.{"xywh"[k]} {got[k]:0.##}/{want[k]:0.##}"; }
                        }
                        count++;
                    }
                    foreach (var c in b.children ?? Array.Empty<Box>()) Visit(c, false);
                }
                Visit(data, true);
                if (worst > 1) throw new Exception($"{Path.GetFileName(json)}: Δ {worst:0.##} px at {where}");
                return $"{count} boxes, max Δ {worst:0.##} px ({where})";
            }
            var text = root.GetComponentsInChildren<ViceText>(true).Single(t => t.Label.name == "text-text");
            Try("Block.json as built", () => Compare("Input/Block.json"));
            Try("a longer paragraph at runtime moves the section and the footer down (BlockLong.json)", () =>
            {
                text.Set(Long);
                return Compare("Input/BlockLong.json");
            });
            Try("hiding the section: the footer takes its place with the paragraph's and footer's margins collapsed (BlockHidden.json)", () =>
            {
                text.Set("Короткий абзац.");
                Find("box").gameObject.SetActive(false);
                return Compare("Input/BlockHidden.json");
            });
            Try("showing the section again: back to Block.json", () =>
            {
                Find("box").gameObject.SetActive(true);
                return Compare("Input/Block.json");
            });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Plain.html: main has padding:clamp(12px, 3vw, 64px). The expression is carried, so the header and the cards move
    // with the window inside one @media profile as in Chrome: 57.6 px at a 1920 px wide viewport, 60 at 2000, 64 (the
    // upper limit) at 2560, and back.
    static void Fluid()
    {
        GameObject prefab = null;
        Try("build Plain.json with the carried padding expression", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Plain", "Input", Generated, Legacy);
            var main = prefab.GetComponentsInChildren<ViceLayout>(true).First(l => l.name == "main");
            var style = new SerializedObject(main).FindProperty("styles").GetArrayElementAtIndex(0).FindPropertyRelative("exprs");
            if (style.arraySize != 6 || style.GetArrayElementAtIndex(0).stringValue != "clamp(12px, 3vw, 64px)")
                throw new Exception("exprs not imported: " + style.arraySize);
            return "main exprs[0] = " + style.GetArrayElementAtIndex(0).stringValue;
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            string At(Vector2 window)
            {
                var m = responsive.Simulate(window);
                LayoutRebuilder.ForceRebuildLayoutImmediate(Find("main"));
                Canvas.ForceUpdateCanvases();
                var header = Find("main.header");
                var parent = (RectTransform)header.parent;
                float x = header.localPosition.x + header.rect.xMin - parent.rect.xMin;
                float y = parent.rect.yMax - (header.localPosition.y + header.rect.yMax);
                float want = Mathf.Clamp(.03f * m.viewport.x, 12, 64);
                if (Mathf.Abs(x - want) > .05f || Mathf.Abs(y - want) > .05f || Mathf.Abs(header.rect.width - (m.viewport.x - 2 * want)) > .05f)
                    throw new Exception($"viewport {m.viewport}: header at {x:0.##},{y:0.##} width {header.rect.width:0.##}, expected padding {want:0.##}");
                return $"{m.viewport.x:0}: {x:0.##}";
            }
            Try("padding clamp(12px, 3vw, 64px) follows the window inside one profile and returns", () =>
                string.Join(" → ", new[] { new Vector2(1920, 1080), new Vector2(2000, 1080), new Vector2(2560, 1080), new Vector2(1920, 1080) }.Select(At)));
            // The whole page against Chrome at the same CSS viewports (Tools~/tests/reference.mjs): the live header,
            // the live grid whose rows follow the cards (grid-auto-rows:auto), the cards in block flow with the
            // button alone on its line.
            foreach (var (window, json) in new[] { (new Vector2(1920, 1080), "Input/Plain.json"), (new Vector2(2000, 1080), "Input/Plain-2000x1080.json"),
                (new Vector2(2560, 1080), "Input/Plain-2560x1080.json"), (new Vector2(1920, 1080), "Input/Plain.json") })
                Try($"Plain at a {window.x:0}×{window.y:0} window equals Chrome ({Path.GetFileName(json)})", () =>
                {
                    responsive.Simulate(window);
                    return Tree(root, json);
                });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Flow.html: flex-direction:row-reverse (items from the right in document order), column-reverse and CSS order.
    // A longer first item at runtime pushes the others to the left as in Chrome (FlowLong.json), and back.
    static void Flow()
    {
        GameObject prefab = null;
        Try("build Flow.html: row-reverse, column-reverse and order", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Flow", "Input", Generated, Legacy);
            return AssetDatabase.GetAssetPath(prefab);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            if (responsive) responsive.Simulate(new Vector2(1920, 1080));
            var a1 = root.GetComponentsInChildren<ViceText>(true).Single(t => t.Label.name == "a1-text");
            Try("Flow.json as built", () => Tree(root, "Input/Flow.json"));
            Try("a longer first item in the reversed row (FlowLong.json)", () => { a1.Set("Один очень длинный"); return Tree(root, "Input/FlowLong.json"); });
            Try("back to Flow.json", () => { a1.Set("Один"); return Tree(root, "Input/Flow.json"); });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Every box of the reference tree against the prefab (±1 px), positions relative to the parent box.
    static string Tree(GameObject root, string json, Action settle = null)
    {
        foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
        Canvas.ForceUpdateCanvases();
        settle?.Invoke();
        var all = root.GetComponentsInChildren<RectTransform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var data = JsonUtility.FromJson<Box>(File.ReadAllText(json));
        float worst = 0; string where = ""; int count = 0;
        var corners = new Vector3[4];
        void Visit(Box b, Box up)
        {
            if (up != null)
            {
                if (!all.TryGetValue(b.id, out var r)) throw new Exception("no object " + b.id);
                // The frame of the JSON parent: an ancestor with that name (scroll views put Viewport/Content between).
                var direct = (RectTransform)r.parent;
                if (direct.name.StartsWith("@")) direct = (RectTransform)direct.parent;
                var parent = direct;
                while (parent.name != up.id && parent.parent is RectTransform next) parent = next;
                Vector2 p;
                if (parent == direct) p = (Vector2)r.localPosition + new Vector2(r.rect.xMin, r.rect.yMax);
                else
                {
                    // Through Viewport/Content: the top-left corner carried up by the local transforms (world space is
                    // empty in a preview scene, the canvas has no scale there).
                    p = (Vector2)r.localPosition + new Vector2(r.rect.xMin, r.rect.yMax);
                    for (var t = direct; t != parent; t = (RectTransform)t.parent) p = (Vector2)t.localPosition + Vector2.Scale(p, t.localScale);
                }
                var got = new[] { p.x - parent.rect.xMin, parent.rect.yMax - p.y, r.rect.width, r.rect.height };
                var want = new[] { b.x, b.y, b.w, b.h };
                for (int k = 0; k < 4; k++)
                {
                    float d = Mathf.Abs(got[k] - want[k]);
                    if (d > worst) { worst = d; where = $"{b.id}.{"xywh"[k]} {got[k]:0.##}/{want[k]:0.##}"; }
                }
                count++;
            }
            foreach (var c in b.children ?? Array.Empty<Box>()) Visit(c, b);
        }
        Visit(data, null);
        if (worst > 1) throw new Exception($"{Path.GetFileName(json)}: Δ {worst:0.##} px at {where}; " + Debug(root));
        return $"{count} boxes, max Δ {worst:0.##} px ({where})";
    }

    static string Debug(GameObject root) => string.Join(" | ", root.GetComponentsInChildren<RectTransform>(true).Take(12).Select(t =>
        $"{t.name} p={t.parent?.name} lp={(Vector2)t.localPosition} r={t.rect} s={t.lossyScale.x:0.###}"));

    // Scroll.html: a block that scrolls (overflow-y:auto) with a sticky header (position:sticky; top:0). The content
    // is as tall as Chrome's scroll area; scrolled by 150 px and to the end the rows move under the header, which
    // stays at the top of the view, as Chrome lays them out with scrollTop 150 and 245 (the end).
    static void Scroll()
    {
        GameObject prefab = null;
        Try("build Scroll.html: a scroll view with a sticky header", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Scroll", "Input", Generated, Legacy);
            var panel = prefab.GetComponentsInChildren<ScrollRect>(true).Single();
            if (panel.name != "panel" || panel.horizontal || !panel.vertical) throw new Exception("scroll rect " + panel.name + " h " + panel.horizontal);
            var stickies = prefab.GetComponentsInChildren<ViceSticky>(true);
            if (stickies.Length != 1 || stickies[0].name != "head") throw new Exception("sticky: " + string.Join(",", stickies.Select(s => s.name)));
            return AssetDatabase.GetAssetPath(prefab);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            if (responsive) responsive.Simulate(new Vector2(1920, 1080));
            var scroll = root.GetComponentInChildren<ScrollRect>(true);
            var sticky = root.GetComponentInChildren<ViceSticky>(true);
            string At(float offset, string json)
            {
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
                Canvas.ForceUpdateCanvases();
                float max = Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height);
                scroll.content.anchoredPosition = new Vector2(0, Mathf.Min(offset, max));
                string tree;
                try { tree = Tree(root, json, sticky.Apply); }
                catch (Exception e)
                {
                    var head = (RectTransform)sticky.transform;
                    throw new Exception($"sticky shift {sticky.Shift:0.##}, head {head.anchoredPosition} parent {head.parent.name} content {scroll.content.anchoredPosition} {scroll.content.localPosition} view {scroll.viewport.rect} — " + e.Message.Split(';')[0]);
                }
                return $"content {scroll.content.rect.height:0.##} px, scrolled {scroll.content.anchoredPosition.y:0.##}: " + tree;
            }
            Try("content as tall as Chrome's scroll area (545 px)", () =>
            {
                At(0, "Input/Scroll-0.json");
                if (Mathf.Abs(scroll.content.rect.height - 545) > 1) throw new Exception("content height " + scroll.content.rect.height);
                return "content " + scroll.content.rect.height;
            });
            Try("not scrolled: equals Chrome (Scroll-0.json)", () => At(0, "Input/Scroll-0.json"));
            Try("scrolled 150 px: rows under the header, header at the top (Scroll-150.json)", () => At(150, "Input/Scroll-150.json"));
            Try("scrolled to the end (245 px): (Scroll-400.json)", () => At(400, "Input/Scroll-400.json"));
            Try("back to the top: equals Chrome (Scroll-0.json)", () => At(0, "Input/Scroll-0.json"));
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Layers.html: a menu out of the header over the cards, overlapping cards by z-index (equal z in document order),
    // a stacking context that keeps z-index 100 under a sibling with 2, a glass that lets clicks through, a label and a
    // dialog that take them, a button with pointer-events:none. At each probe the graphic drawn last and the control a
    // raycast reaches must be the ones Chrome paints and hits (Layers-hits.json from Tools~/tests/hits.mjs).
    [Serializable] class Probe { public float x, y; public string hit, paint; }
    [Serializable] class Probes { public Probe[] probes; }
    static void Layers()
    {
        GameObject prefab = null;
        Try("build Layers.html: z-index, stacking contexts and click areas", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Layers", "Input", Generated, Legacy);
            var order = string.Join(",", prefab.transform.Find("main").Cast<Transform>().Select(t => t.name));
            if (!order.EndsWith("cards,bar,dialog")) throw new Exception("main children " + order);
            return "main: " + order;
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            if (responsive) responsive.Simulate(new Vector2(1920, 1080));
            foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
            Canvas.ForceUpdateCanvases();
            var main = (RectTransform)root.transform.Find("main");
            var ids = new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText("Input/Layers.json"), @"""id"":\s*""([^""]+)""").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value));
            // A graphic's rectangle in page pixels of main (y down), through the local transforms.
            Rect Page(RectTransform t)
            {
                Vector2 a = new Vector2(t.rect.xMin, t.rect.yMin), b = new Vector2(t.rect.xMax, t.rect.yMax);
                for (var u = t; u != main; u = (RectTransform)u.parent)
                {
                    a = (Vector2)u.localPosition + Vector2.Scale(a, u.localScale);
                    b = (Vector2)u.localPosition + Vector2.Scale(b, u.localScale);
                }
                return Rect.MinMaxRect(a.x - main.rect.xMin, main.rect.yMax - b.y, b.x - main.rect.xMin, main.rect.yMax - a.y);
            }
            string Id(Transform t) { while (t && !ids.Contains(t.name)) t = t.parent; return t ? t.name : "?"; }
            float Alpha(Graphic g) { float a = g.color.a; for (var t = g.transform; t; t = t.parent) if (t.TryGetComponent<CanvasGroup>(out var c)) a *= c.alpha; return a; }
            var graphics = main.GetComponentsInChildren<Graphic>(false).Where(g => g.enabled && g.gameObject.activeInHierarchy).ToArray();
            var data = JsonUtility.FromJson<Probes>(File.ReadAllText("Input/Layers-hits.json"));
            Try($"{data.probes.Length} probes: painted on top and clicked as in Chrome (Layers-hits.json)", () =>
            {
                var bad = new List<string>();
                foreach (var p in data.probes)
                {
                    var at = new Vector2(p.x, p.y);
                    var paint = graphics.LastOrDefault(g => !(g is TMP_Text) && Alpha(g) > .01f && Page(g.rectTransform).Contains(at));
                    var ray = graphics.LastOrDefault(g => g.raycastTarget && Page(g.rectTransform).Contains(at));
                    var control = ray ? ray.GetComponentInParent<Selectable>() : null;
                    string painted = paint ? Id(paint.transform) : "", hit = control && control.interactable ? control.name : "";
                    if (painted != p.paint || hit != p.hit) bad.Add($"({p.x},{p.y}) paint {painted}/{p.paint} hit {hit}/{p.hit} (ray {(ray ? ray.name : "-")})");
                }
                if (bad.Count > 0) throw new Exception(string.Join("; ", bad));
                return string.Join(", ", data.probes.Select(p => p.paint + (p.hit != "" ? "→" + p.hit : "")));
            });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Scrolls.html: a vertical list (outer) with a strip that scrolls sideways inside it, and a grid wider and taller
    // than its box. Content sizes equal Chrome's scroll areas; a vertical wheel turn over the strip scrolls the list,
    // a sideways one the strip; focusing a control brings it into view as Chrome's focus() does (Scrolls-<id>.json).
    static void Scrolls()
    {
        GameObject prefab = null;
        Try("build Scrolls.html: nested scroll views, both axes", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Scrolls", "Input", Generated, Legacy);
            var views = prefab.GetComponentsInChildren<ViceScroll>(true).ToDictionary(v => v.name);
            string Axes(string id) => (views[id].horizontal ? "x" : "") + (views[id].vertical ? "y" : "");
            var axes = $"outer {Axes("outer")}, strip {Axes("strip")}, grid {Axes("grid")}";
            if (axes != "outer y, strip x, grid xy") throw new Exception(axes);
            return axes;
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            if (responsive) responsive.Simulate(new Vector2(1920, 1080));
            var views = root.GetComponentsInChildren<ViceScroll>(true).ToDictionary(v => v.name);
            void Settle()
            {
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
                foreach (var v in views.Values) LayoutRebuilder.ForceRebuildLayoutImmediate(v.content);
                Canvas.ForceUpdateCanvases();
            }
            Settle();
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            string Pos() => string.Join(", ", views.Values.Select(v => $"{v.name} {-v.content.anchoredPosition.x:0.##}/{v.content.anchoredPosition.y:0.##}"));
            Try("content sizes equal Chrome's scroll areas (outer 600×670, strip 950×120, grid 1250×320)", () =>
            {
                string Size(string id) => $"{views[id].content.rect.width:0.##}×{views[id].content.rect.height:0.##}";
                var got = $"outer {Size("outer")}, strip {Size("strip")}, grid {Size("grid")}";
                if (got != "outer 580×670, strip 950×120, grid 1250×320" && got != "outer 600×670, strip 950×120, grid 1250×320") throw new Exception(got);
                return got + "; " + Tree(root, "Input/Scrolls-0.json");
            });
            Try("wheel over the strip: a vertical turn scrolls the list, a sideways one the strip", () =>
            {
                var e = new UnityEngine.EventSystems.PointerEventData(null) { scrollDelta = new Vector2(0, -1) };
                views["strip"].OnScroll(e);
                float list = views["outer"].content.anchoredPosition.y, strip = views["strip"].content.anchoredPosition.x;
                if (Mathf.Abs(list - 38) > .01f || Mathf.Abs(strip) > .01f) throw new Exception("after a vertical turn " + Pos());
                e.scrollDelta = new Vector2(-1, 0);
                views["strip"].OnScroll(e);
                if (Mathf.Abs(views["strip"].content.anchoredPosition.x + 38) > .01f || Mathf.Abs(views["outer"].content.anchoredPosition.y - 38) > .01f) throw new Exception("after a sideways turn " + Pos());
                // At its start the strip passes a turn back towards the start on to nobody: it stays.
                e.scrollDelta = new Vector2(1, 0); views["strip"].OnScroll(e); views["strip"].OnScroll(e);
                if (Mathf.Abs(views["strip"].content.anchoredPosition.x) > .01f) throw new Exception("back to the start " + Pos());
                string result = Pos();
                views["outer"].content.anchoredPosition = Vector2.zero; views["strip"].content.anchoredPosition = Vector2.zero;
                return result;
            });
            Try("overlay scroll bars: thin and coloured on the list, default on the strip and the grid", () =>
            {
                string Bars(string id) => (views[id].barX ? "x" : "") + (views[id].barY ? "y" : "");
                var bar = views["outer"].barY;
                var got = $"outer {Bars("outer")} {bar.GetComponent<RectTransform>().sizeDelta.x}px, strip {Bars("strip")}, grid {Bars("grid")}";
                if (got != "outer y 6px, strip x, grid xy" || ((Image)bar.targetGraphic).color.r < .6f) throw new Exception(got);
                // The bar follows the list (scrolled 135 of 270: half way) and moves it (value 0: the end).
                views["outer"].content.anchoredPosition = new Vector2(0, 135);
                views["outer"].SyncBars();
                float shown = bar.value, size = bar.size;
                bar.value = 0;
                float moved = views["outer"].content.anchoredPosition.y;
                views["outer"].content.anchoredPosition = Vector2.zero; views["outer"].SyncBars();
                got += $"; at 135: value {shown:0.###}, size {size:0.###}; value 0 → {moved:0.##}";
                if (Mathf.Abs(shown - .5f) > .01f || Mathf.Abs(size - 400f / 670f) > .01f || Mathf.Abs(moved - 270) > .5f) throw new Exception(got);
                return got;
            });
            Try("dragging: the list follows the pointer and stops at its ends; a vertical drag over the strip moves the list", () =>
            {
                var e = new UnityEngine.EventSystems.PointerEventData(null) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left, pressPosition = new Vector2(100, 100), position = new Vector2(100, 105), delta = new Vector2(0, 5) };
                views["outer"].OnBeginDrag(e);
                e.position = new Vector2(100, 160); views["outer"].OnDrag(e);
                float afterUp = views["outer"].content.anchoredPosition.y;
                e.position = new Vector2(100, 900); views["outer"].OnDrag(e);
                float atEnd = views["outer"].content.anchoredPosition.y;
                views["outer"].OnEndDrag(e);
                views["outer"].content.anchoredPosition = Vector2.zero;
                e.pressPosition = new Vector2(300, 300); e.position = new Vector2(300, 308); e.delta = new Vector2(0, 8);
                views["strip"].OnBeginDrag(e);
                bool routed = views["strip"].RoutesDrag;
                e.position = new Vector2(300, 340); views["strip"].OnDrag(e);
                float list = views["outer"].content.anchoredPosition.y, strip = views["strip"].content.anchoredPosition.x;
                views["strip"].OnEndDrag(e);
                views["outer"].content.anchoredPosition = Vector2.zero;
                float ppu = views["outer"].PixelsPerUnit().y;
                var got = $"up 60 px → {afterUp:0.##} ({60 / ppu:0.##} at {ppu:0.###} px per unit), far → {atEnd:0.##} (end 270), over the strip: routed {routed}, list {list:0.##}, strip {strip:0.##}";
                if (Mathf.Abs(afterUp - 60 / ppu) > .01f || Mathf.Abs(atEnd - 270) > .5f || !routed || Mathf.Abs(strip) > .01f || list <= 0) throw new Exception(got);
                return got;
            });
            foreach (var (id, json) in new[] { ("b8", "Scrolls-b8.json"), ("b1", "Scrolls-b1.json"), ("b5", "Scrolls-b5.json") })
                Try($"focus {id}: the list scrolls as Chrome's focus() ({json})", () =>
                {
                    views["outer"].Reveal(Find(id));
                    return Pos() + "; " + Tree(root, "Input/" + json);
                });
            Try("focus g18 in the grid: both axes (Scrolls-g18.json)", () =>
            {
                views["outer"].content.anchoredPosition = Vector2.zero;
                views["grid"].Reveal(Find("g18"));
                return Pos() + "; " + Tree(root, "Input/Scrolls-g18.json");
            });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Table.html: a live table in a scroll view, its header cells sticky (they stay inside the table), its body a
    // data list. Scrolled, with a longer name, with fewer and with more rows the boxes equal Chrome's (Table-*.json).
    static void Table()
    {
        GameObject prefab = null;
        Try("build Table.html: live table, sticky header cells, list body", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Table", "Input", Generated, Legacy);
            var stickies = prefab.GetComponentsInChildren<ViceSticky>(true);
            var order = string.Join(",", prefab.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "prices").Cast<Transform>().Select(t => t.name));
            var info = $"sticky {string.Join(",", stickies.Select(x => x.name + "→" + x.limit))}; table children {order}; list {prefab.GetComponentInChildren<ViceList>(true)?.Id}";
            if (stickies.Length != 2 || stickies.Any(x => x.limit != "prices") || !order.EndsWith("prices.thead") || prefab.GetComponentInChildren<ViceList>(true)?.Id != "rows") throw new Exception(info);
            return info;
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            if (responsive) responsive.Simulate(new Vector2(1920, 1080));
            var scroll = root.GetComponentInChildren<ViceScroll>(true);
            var stickies = root.GetComponentsInChildren<ViceSticky>(true);
            var list = root.GetComponentInChildren<ViceList>(true);
            var items = new List<(string name, string price)> { ("Куртка", "120"), ("Шляпа", "45"), ("Перчатки", "30"), ("Ботинки", "210"), ("Шарф", "25"), ("Очки", "80") };
            void Bind(IReadOnlyList<(string name, string price)> rows) => list.Bind(rows, r => r.name, (b, r) => { b.Text("name", r.name); b.Text("price", r.price); });
            string At(float offset, string json)
            {
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                Canvas.ForceUpdateCanvases();
                float max = Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height);
                scroll.content.anchoredPosition = new Vector2(0, Mathf.Min(offset, max));
                return $"content {scroll.content.rect.height:0.##}, scrolled {scroll.content.anchoredPosition.y:0.##}: " + Tree(root, "Input/" + json, () => { foreach (var s in stickies) s.Apply(); });
            }
            Try("as built (Table-0.json)", () => At(0, "Table-0.json"));
            Try("scrolled 60 px: the header row stays at the top (Table-60.json)", () => At(60, "Table-60.json"));
            Try("scrolled to the end (Table-end.json)", () => At(1000, "Table-end.json"));
            Try("a longer name wraps and moves the rows below (Table-long.json)", () =>
            {
                var rows = items.ToList();
                rows[0] = ("Очень длинное название товара, которое не помещается в одну строку таблицы", "120");
                Bind(rows);
                return At(0, "Table-long.json");
            });
            Try("three rows: the table gets shorter, nothing to scroll (Table-3.json)", () => { Bind(items.Take(3).ToList()); return At(0, "Table-3.json"); });
            Try("seven rows, scrolled to the end (Table-7.json)", () =>
            {
                var rows = items.ToList(); rows.Add(("Ремень", "60"));
                Bind(rows);
                return At(1000, "Table-7.json");
            });
            Try("back to six rows (Table-0.json)", () => { Bind(items); return At(0, "Table-0.json"); });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Grid.html: a page grid with areas (header and footer across, sidebar and body between, the body row 1fr), a
    // catalog of auto-filled columns whose cards are grids with areas of their own. A wider window, a longer heading,
    // a longer card name and a removed card give Chrome's boxes (Grid-*.json).
    static void Grid()
    {
        GameObject prefab = null;
        Try("build Grid.html: placed grids with areas, fr rows, nested grids", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Grid", "Input", Generated, Legacy);
            return AssetDatabase.GetAssetPath(prefab);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            responsive.Simulate(new Vector2(1920, 1080));
            var list = root.GetComponentInChildren<ViceList>(true);
            var title = root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "title");
            var items = new List<(string name, string price)> { ("Куртка", "120 ¢"), ("Шляпа", "45 ¢"), ("Перчатки", "30 ¢"), ("Ботинки", "210 ¢"), ("Шарф", "25 ¢") };
            void Bind(IReadOnlyList<(string name, string price)> rows) => list.Bind(rows, r => r.name, (b, r) => { b.Text("name", r.name); b.Text("price", r.price); });
            void Title(string text) => ViceBindings.Field.Show(title.GetComponentInChildren<TMP_Text>(true), text);
            Try("as built (Grid-0.json)", () => Tree(root, "Input/Grid-0.json"));
            Try("a 2560×1080 window: the 1fr column and the catalog columns grow (Grid-2560.json)", () => { responsive.Simulate(new Vector2(2560, 1080)); return Tree(root, "Input/Grid-2560.json"); });
            Try("back to 1920×1080 (Grid-0.json)", () => { responsive.Simulate(new Vector2(1920, 1080)); return Tree(root, "Input/Grid-0.json"); });
            Try("a longer heading: the header row grows, the 1fr row shrinks (Grid-title.json)", () =>
            {
                Title("Лавка старьёвщика у старого моста: куртки, шляпы, перчатки, ботинки, шарфы и всё, что осталось от прошлых владельцев этого района");
                return Tree(root, "Input/Grid-title.json");
            });
            Try("a longer card name: the card's row and the catalog row grow (Grid-name.json)", () =>
            {
                Title("Лавка");
                var rows = items.ToList(); rows[1] = ("Шляпа с широкими полями и пером", "45 ¢");
                Bind(rows);
                return Tree(root, "Input/Grid-name.json");
            });
            Try("four cards (Grid-4.json)", () => { Bind(items.Take(4).ToList()); return Tree(root, "Input/Grid-4.json"); });
            Try("back to five cards (Grid-0.json)", () => { Bind(items); return Tree(root, "Input/Grid-0.json"); });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Wrap.html: tags that wrap onto lines (flex basis 160 px, grow) centred in a fixed-height box, and blocks that
    // wrap from the bottom up (wrap-reverse). A wider window and a longer tag give Chrome's boxes (Wrap-*.json).
    static void Wrap()
    {
        GameObject prefab = null;
        Try("build Wrap.html: wrapping rows, align-content, wrap-reverse", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Wrap", "Input", Generated, Legacy);
            return AssetDatabase.GetAssetPath(prefab);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            responsive.Simulate(new Vector2(1920, 1080));
            var t4 = root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "t4").GetComponentInChildren<TMP_Text>(true);
            Try("as built (Wrap-0.json)", () => Tree(root, "Input/Wrap-0.json"));
            Try("a 2560×1080 window: all tags on one line, the stack on two (Wrap-2560.json)", () => { responsive.Simulate(new Vector2(2560, 1080)); return Tree(root, "Input/Wrap-2560.json"); });
            Try("back to 1920×1080 (Wrap-0.json)", () => { responsive.Simulate(new Vector2(1920, 1080)); return Tree(root, "Input/Wrap-0.json"); });
            Try("a longer tag wraps inside its box and grows its line (Wrap-long.json)", () => { ViceBindings.Field.Show(t4, "Перчатки из тонкой кожи с подкладкой"); return Tree(root, "Input/Wrap-long.json"); });
            Try("the tag back (Wrap-0.json)", () => { ViceBindings.Field.Show(t4, "Перчатки"); return Tree(root, "Input/Wrap-0.json"); });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Paint and click at Chrome's probe points (hits.mjs): the graphic drawn last and the control a raycast reaches.
    static string PaintAndClicks(GameObject root, string idsJson, string hitsJson)
    {
        var main = (RectTransform)root.transform.Find("main");
        var ids = new HashSet<string>(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(idsJson), @"""id"":\s*""([^""]+)""").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value));
        Rect Page(RectTransform t)
        {
            Vector2 a = new Vector2(t.rect.xMin, t.rect.yMin), b = new Vector2(t.rect.xMax, t.rect.yMax);
            for (var u = t; u != main; u = (RectTransform)u.parent)
            {
                a = (Vector2)u.localPosition + Vector2.Scale(a, u.localScale);
                b = (Vector2)u.localPosition + Vector2.Scale(b, u.localScale);
            }
            return Rect.MinMaxRect(a.x - main.rect.xMin, main.rect.yMax - b.y, b.x - main.rect.xMin, main.rect.yMax - a.y);
        }
        string Id(Transform t) { while (t && !ids.Contains(t.name)) t = t.parent; return t ? t.name : "?"; }
        float Alpha(Graphic g) { float a = g.color.a; for (var t = g.transform; t; t = t.parent) if (t.TryGetComponent<CanvasGroup>(out var c)) a *= c.alpha; return a; }
        var graphics = main.GetComponentsInChildren<Graphic>(false).Where(g => g.enabled && g.gameObject.activeInHierarchy).ToArray();
        var data = JsonUtility.FromJson<Probes>(File.ReadAllText(hitsJson));
        var bad = new List<string>();
        foreach (var p in data.probes)
        {
            var at = new Vector2(p.x, p.y);
            var paint = graphics.LastOrDefault(g => !(g is TMP_Text) && Alpha(g) > .01f && Page(g.rectTransform).Contains(at));
            var ray = graphics.LastOrDefault(g => g.raycastTarget && Page(g.rectTransform).Contains(at));
            var control = ray ? ray.GetComponentInParent<Selectable>() : null;
            string painted = paint ? Id(paint.transform) : "", hit = control && control.interactable ? control.name : "";
            if (painted != p.paint || hit != p.hit) bad.Add($"({p.x},{p.y}) paint {painted}/{p.paint} hit {hit}/{p.hit} (ray {(ray ? ray.name : "-")})");
        }
        if (bad.Count > 0) throw new Exception(string.Join("; ", bad));
        return string.Join(", ", data.probes.Select(p => p.paint + (p.hit != "" ? "→" + p.hit : "")));
    }

    // Accept.html, the phase 6 acceptance screen: a page grid (sidebar, body, header, footer), a catalog of auto-filled
    // cards that are grids themselves, a table in a scroll view with a sticky header row, lists in both. Rows added and
    // removed, a hidden block, German texts, a wider window and the table scrolled to its end equal Chrome's boxes.
    static void Accept()
    {
        GameObject prefab = null;
        Try("build Accept.html: sidebar, catalog, nested grid, table, sticky row", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Accept", "Input", Generated, Legacy);
            return AssetDatabase.GetAssetPath(prefab);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            responsive.Simulate(new Vector2(1920, 1080));
            var lists = root.GetComponentsInChildren<ViceList>(true).ToDictionary(l => l.Id);
            var page = root.GetComponent<ViceBindings>();
            var scroll = root.GetComponentInChildren<ViceScroll>(true);
            var stickies = root.GetComponentsInChildren<ViceSticky>(true);
            var filters = root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "filters").gameObject;
            var cards = new List<(string name, string price)> { ("Куртка", "120 ¢"), ("Шляпа", "45 ¢"), ("Перчатки", "30 ¢"), ("Ботинки", "210 ¢"), ("Шарф", "25 ¢"), ("Очки", "80 ¢") };
            var rows = new List<(string name, string price)> { ("Куртка", "120"), ("Шляпа", "45"), ("Перчатки", "30"), ("Ботинки", "210"), ("Шарф", "25"), ("Очки", "80"), ("Ремень", "60") };
            void Bind(int c, int r)
            {
                lists["cards"].Bind(cards.Take(c).ToList(), x => x.name, (b, x) => { b.Text("name", x.name); b.Text("price", x.price); });
                lists["rows"].Bind(rows.Take(r).ToList(), x => x.name, (b, x) => { b.Text("name", x.name); b.Text("price", x.price); });
            }
            var ru = new Dictionary<string, string> { ["shop.title"] = "Лавка", ["nav.all"] = "Все товары", ["nav.hats"] = "Шляпы", ["nav.shoes"] = "Обувь", ["filter.cheap"] = "Дешевле 50", ["filter.new"] = "Новинки", ["prices.title"] = "Прайс", ["prices.item"] = "Товар", ["prices.price"] = "Цена", ["shop.note"] = "Цены в монетах клуба" };
            var de = new Dictionary<string, string> { ["shop.title"] = "Trödelladen am alten Hafen", ["nav.all"] = "Alle Waren im Sortiment", ["nav.hats"] = "Hüte und Mützen", ["nav.shoes"] = "Schuhe und Stiefel", ["filter.cheap"] = "Günstiger als 50 Münzen", ["filter.new"] = "Neuheiten der Woche", ["prices.title"] = "Preisliste", ["prices.item"] = "Artikelbezeichnung", ["prices.price"] = "Preis in Münzen", ["shop.note"] = "Alle Preise in Clubmünzen, ohne Gewähr" };
            string At(string json, float offset = 0)
            {
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                Canvas.ForceUpdateCanvases();
                float max = Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height);
                scroll.content.anchoredPosition = new Vector2(0, Mathf.Min(offset, max));
                return $"table area {scroll.content.rect.height:0.##}, scrolled {scroll.content.anchoredPosition.y:0.##}: " + Tree(root, "Input/" + json, () => { foreach (var s in stickies) s.Apply(); });
            }
            Bind(5, 6);
            Try("as built (Accept-0.json)", () => At("Accept-0.json"));
            Try("painting and click areas at 9 points as in Chrome (Accept-hits.json)", () => PaintAndClicks(root, "Input/Accept.json", "Input/Accept-hits.json"));
            Try("a 2560×1080 window: the body column, the catalog and the table widen (Accept-2560.json)", () => { responsive.Simulate(new Vector2(2560, 1080)); return At("Accept-2560.json"); });
            Try("back to 1920×1080 (Accept-0.json)", () => { responsive.Simulate(new Vector2(1920, 1080)); return At("Accept-0.json"); });
            Try("a card and a row added (Accept-add.json)", () => { Bind(6, 7); return At("Accept-add.json"); });
            Try("cards and rows removed: three of each (Accept-remove.json)", () => { Bind(3, 3); return At("Accept-remove.json"); });
            Try("back to five cards and six rows (Accept-0.json)", () => { Bind(5, 6); return At("Accept-0.json"); });
            Try("the filters block hidden (Accept-hide.json)", () => { filters.SetActive(false); return At("Accept-hide.json"); });
            Try("the filters block shown again (Accept-0.json)", () => { filters.SetActive(true); return At("Accept-0.json"); });
            Try("German texts (Accept-de.json)", () => { page.Localize(k => de.TryGetValue(k, out var v) ? v : k, "de"); return At("Accept-de.json"); });
            Try("Russian texts again (Accept-0.json)", () => { page.Localize(k => ru.TryGetValue(k, out var v) ? v : k, "ru"); return At("Accept-0.json"); });
            Try("the table scrolled to its end under the sticky header row (Accept-end.json)", () => At("Accept-end.json", 1000));
            Try("back to the top (Accept-0.json)", () => At("Accept-0.json"));
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Sizes.html: widths and heights in vw, min() and clamp(); max-, fit- and min-content boxes in a block; an
    // aspect-ratio box; a wrapping flex column with a visibility:hidden item that keeps its place; a toast with
    // position:fixed inside a list that scrolls. Wider window, longer texts, a hidden item and the list scrolled to
    // its end give Chrome's boxes (Sizes-*.json).
    static void Sizes()
    {
        GameObject prefab = null;
        Try("build Sizes.html: fluid and content sizes, aspect-ratio, column wrap, visibility, fixed", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Sizes", "Input", Generated, Legacy);
            var k3 = prefab.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "k3").GetComponent<CanvasGroup>();
            if (!k3 || k3.alpha != 0 || k3.blocksRaycasts) throw new Exception("k3 is not hidden by a CanvasGroup");
            if (!prefab.GetComponentsInChildren<ViceFixed>(true).Any(f => f.name == "toast")) throw new Exception("no ViceFixed on the toast");
            return "k3 hidden in place, toast fixed";
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            responsive.Simulate(new Vector2(1920, 1080));
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            var list = root.GetComponentsInChildren<ViceScroll>(true).First(v => v.name == "list");
            var fixeds = root.GetComponentsInChildren<ViceFixed>(true);
            string At(string json)
            {
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
                LayoutRebuilder.ForceRebuildLayoutImmediate(list.content);
                Canvas.ForceUpdateCanvases();
                return Tree(root, "Input/" + json, () => { foreach (var f in fixeds) f.Apply(); });
            }
            void Text(string id, string value) => ViceBindings.Field.Show(Find(id).GetComponentInChildren<TMP_Text>(true), value);
            Try("as built (Sizes-0.json)", () => At("Sizes-0.json"));
            Try("a 2560×1080 window: 30vw and clamp() follow, the toast keeps to the corner (Sizes-2560.json)", () => { responsive.Simulate(new Vector2(2560, 1080)); return At("Sizes-2560.json"); });
            Try("back to 1920×1080 (Sizes-0.json)", () => { responsive.Simulate(new Vector2(1920, 1080)); return At("Sizes-0.json"); });
            Try("longer texts: max-content widens, fit-content wraps at the block, min-content takes the longest word (Sizes-text.json)", () =>
            {
                Text("max", "Ширина по тексту, который стал длиннее");
                Text("fit", "Подходящая ширина для очень длинной подписи, которая не влезает в строку");
                Text("min", "Короткие слова тут");
                return At("Sizes-text.json");
            });
            Try("texts back (Sizes-0.json)", () => { Text("max", "Ширина по тексту"); Text("fit", "Подходящая ширина"); Text("min", "Самое узкое слово"); return At("Sizes-0.json"); });
            Try("the list scrolled to its end: the fixed toast stays (Sizes-scroll.json)", () =>
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(list.content);
                list.content.anchoredPosition = new Vector2(0, Mathf.Max(0, list.content.rect.height - list.viewport.rect.height));
                return At("Sizes-scroll.json");
            });
            Try("the list back to the top (Sizes-0.json)", () => { list.content.anchoredPosition = Vector2.zero; return At("Sizes-0.json"); });
            Try("k1 hidden: the column refills (Sizes-hide.json)", () => { Find("k1").gameObject.SetActive(false); return At("Sizes-hide.json"); });
            Try("k1 shown again (Sizes-0.json)", () => { Find("k1").gameObject.SetActive(true); return At("Sizes-0.json"); });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Inline.html: a label, a big number and a unit on one baseline (align-items:baseline), and a row whose middle
    // items sit in a display:contents wrapper. A longer number and a longer tag give Chrome's boxes (Inline-*.json).
    static void Inline()
    {
        GameObject prefab = null;
        Try("build Inline.html: baseline row, display:contents", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Inline", "Input", Generated, Legacy);
            var b = prefab.GetComponentsInChildren<RectTransform>(true).First(t => t.name == "b");
            if (b.parent.name != "tags") throw new Exception("b is under " + b.parent.name);
            return "b is an item of tags";
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            root.GetComponent<ViceResponsive>().Simulate(new Vector2(1920, 1080));
            void Text(string id, string value) => ViceBindings.Field.Show(root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id).GetComponentInChildren<TMP_Text>(true), value);
            Try("as built (Inline-0.json)", () => Tree(root, "Input/Inline-0.json"));
            Try("a longer number and tag (Inline-value.json)", () => { Text("value", "1 234 567"); Text("b", "Шляпы и кепки"); return Tree(root, "Input/Inline-value.json"); });
            Try("back (Inline-0.json)", () => { Text("value", "12 450"); Text("b", "Шляпы"); return Tree(root, "Input/Inline-0.json"); });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Dense.html: placed grids with repeat(auto-fill), wide and tall tiles, dense flow and one tile fixed at the top
    // left. A wider window and hidden tiles place the tiles again as Chrome does (Dense-*.json).
    static void Dense()
    {
        GameObject prefab = null;
        Try("build Dense.html: dense auto-placement with spans", () => { prefab = ViceUIPrefabBuilder.Build("Dense", "Input", Generated, Legacy); return AssetDatabase.GetAssetPath(prefab); });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            responsive.Simulate(new Vector2(1920, 1080));
            GameObject Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id).gameObject;
            Try("as built (Dense-0.json)", () => Tree(root, "Input/Dense-0.json"));
            Try("a 2560×1080 window: more columns, tiles placed again (Dense-2560.json)", () => { responsive.Simulate(new Vector2(2560, 1080)); return Tree(root, "Input/Dense-2560.json"); });
            Try("back to 1920×1080 (Dense-0.json)", () => { responsive.Simulate(new Vector2(1920, 1080)); return Tree(root, "Input/Dense-0.json"); });
            Try("tiles hidden: the others move into the holes (Dense-hide.json)", () => { foreach (var id in new[] { "g3", "v3", "g1" }) Find(id).SetActive(false); return Tree(root, "Input/Dense-hide.json"); });
            Try("tiles shown again (Dense-0.json)", () => { foreach (var id in new[] { "g3", "v3", "g1" }) Find(id).SetActive(true); return Tree(root, "Input/Dense-0.json"); });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Container.html: a panel half the page wide is a size container; at 1100 px of content its cards go from a
    // column to a row and its hint disappears (@container (min-width: 1100px)). The window changes the panel's width;
    // the container switches its descendants' rules (Container-*.json).
    static void Container()
    {
        GameObject prefab = null;
        Try("build Container.html: @container states", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Container", "Input", Generated, Legacy);
            var c = prefab.GetComponentInChildren<ViceContainer>(true);
            if (!c || c.name != "panel" || c.bounds.Length != 1 || c.layouts.Length != 1 || c.targets.Length != 1) throw new Exception("container " + (c ? c.name + " " + c.bounds.Length + " " + c.layouts.Length + " " + c.items.Length + " " + c.targets.Length : "none"));
            return $"panel: edge {c.bounds[0]} px, {c.layouts.Length} layout, {c.items.Length} items, {c.targets.Length} hidden in a state";
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            var container = root.GetComponentInChildren<ViceContainer>(true);
            string At(Vector2 window, string json)
            {
                responsive.Simulate(window);
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
                container.Apply();
                return $"state {container.State}: " + Tree(root, "Input/" + json);
            }
            Try("1920×1080: the panel is 900 px inside, cards in a column, the hint shown (Container-0.json)", () => At(new Vector2(1920, 1080), "Container-0.json"));
            Try("2560×1080: 1220 px inside, cards in a row, the hint gone (Container-2560.json)", () => At(new Vector2(2560, 1080), "Container-2560.json"));
            Try("back to 1920×1080 (Container-0.json)", () => At(new Vector2(1920, 1080), "Container-0.json"));
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Fade.html: a red card with opacity .5 and a blue badge over it. The card is drawn into a texture and faded as
    // one layer: in the texture the badge is pure blue over pure red (no red through the badge), the layer shows it at
    // half opacity right after the card, the card itself draws nothing and still takes input.
    static void Fade()
    {
        GameObject prefab = null;
        Try("build Fade.html: group opacity drawn as one layer", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Fade", "Input", Generated, Legacy);
            var f = prefab.GetComponentInChildren<ViceFlatten>(true);
            if (!f || f.name != "card" || Mathf.Abs(f.alpha - .5f) > .001f) throw new Exception("flatten " + (f ? f.name + " " + f.alpha : "none"));
            return "card: ViceFlatten, alpha " + f.alpha;
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            root.GetComponent<ViceResponsive>().Simulate(new Vector2(1920, 1080));
            foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
            var flatten = root.GetComponentInChildren<ViceFlatten>(true);
            Try("the layer: after the card, half opacity, the card hidden but taking input", () =>
            {
                flatten.Render();
                var layer = flatten.Layer;
                var group = flatten.GetComponent<CanvasGroup>();
                var got = $"layer {layer.name} at {layer.transform.GetSiblingIndex()} (card {flatten.transform.GetSiblingIndex()}), alpha {layer.color.a}, texture {flatten.Texture.width}×{flatten.Texture.height}, card alpha {group.alpha}, raycasts {group.blocksRaycasts}";
                if (layer.transform.GetSiblingIndex() != flatten.transform.GetSiblingIndex() + 1 || Mathf.Abs(layer.color.a - .5f) > .001f || group.alpha != 0 || !group.blocksRaycasts
                    || Mathf.Abs(layer.rectTransform.rect.width - 400) > .5f || Mathf.Abs(layer.rectTransform.rect.height - 200) > .5f) throw new Exception(got);
                return got;
            });
            Try("the texture: the badge covers the card (blue, not purple)", () =>
            {
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return "no graphics device in this run: pixels not read";
                flatten.Render();
                var rt = flatten.Texture;
                var read = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                var previous = RenderTexture.active;
                RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); read.Apply(); RenderTexture.active = previous;
                Color badge = read.GetPixelBilinear(.5f, .5f), card = read.GetPixelBilinear(.1f, .1f);
                UnityEngine.Object.DestroyImmediate(read);
                var got = $"badge {badge}, card {card}";
                if (badge.b < .95f || badge.r > .05f || badge.a < .95f || card.r < .95f || card.b > .05f) throw new Exception(got);
                return got;
            });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void Try(string name, Func<string> body)
    {
        try { Add(name, true, body()); }
        catch (Exception e) { Add(name, false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
    }
    static void Add(string name, bool ok, string detail) => report.checks.Add(new Check { name = name, ok = ok, detail = detail });
}
