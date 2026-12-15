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
        try { Block(); Fluid(); Flow(); }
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
    static string Tree(GameObject root, string json)
    {
        foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
        Canvas.ForceUpdateCanvases();
        var all = root.GetComponentsInChildren<RectTransform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        var data = JsonUtility.FromJson<Box>(File.ReadAllText(json));
        float worst = 0; string where = ""; int count = 0;
        void Visit(Box b, bool top)
        {
            if (!top)
            {
                if (!all.TryGetValue(b.id, out var r)) throw new Exception("no object " + b.id);
                var parent = (RectTransform)r.parent;
                if (parent.name.StartsWith("@")) parent = (RectTransform)parent.parent;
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

    static void Try(string name, Func<string> body)
    {
        try { Add(name, true, body()); }
        catch (Exception e) { Add(name, false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
    }
    static void Add(string name, bool ok, string detail) => report.checks.Add(new Check { name = name, ok = ok, detail = detail });
}
