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
        try { Block(); }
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

    static void Try(string name, Func<string> body)
    {
        try { Add(name, true, body()); }
        catch (Exception e) { Add(name, false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
    }
    static void Add(string name, bool ok, string detail) => report.checks.Add(new Check { name = name, ok = ok, detail = detail });
}
