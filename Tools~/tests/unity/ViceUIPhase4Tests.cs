using System;
using System.Collections.Generic;
using System.IO;
using Box = ViceUIChromeBox;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using ViceEmporium.ViceUI;
using ViceEmporium.ViceUI.Editor;

// Phase 4 checks of the embedded ViceUI working copy (Edit Mode, batch mode):
//   Unity -batchmode -projectPath <this> -executeMethod ViceUIPhase4Tests.Run -logFile Logs/run.log
// Flex.html, FlexLong.html and FlexEn.html (Tools~/tests/fixtures) are one screen with different texts and
// languages, compiled by Chrome. The prefab is built from Flex.json once; its texts and language are changed
// at runtime and every box is compared with Chrome's layout of the matching file (±1 px):
// margin-left:auto in a live row, a nested row whose width follows its texts, a nested row whose height
// follows its text, text boxes with line-height:normal whose height follows the font of the language.
// Also: older format 3 JSON without the auto-margin fields still imports (no auto margins).
// Results: Output/phase4-results.json. Exits by itself.
static class ViceUIPhase4Tests
{
    const string Generated = "Assets/ViceUI/Generated";
    const string Output = "Output";

    [Serializable] class Check { public string name, detail; public bool ok; }
    [Serializable] class Report { public string unity, package, packageSource, started, finished; public List<Check> checks = new List<Check>(); public bool ok; }

    static Report report;
    static readonly string[] Ids = { "head", "logo", "lead", "title", "crumb", "bars", "link", "close", "col", "heading", "sub", "slash", "subtitle", "rule", "block" };

    static TMP_FontAsset Legacy(string family, bool bold)
    {
        string key = family == "Russo" ? "Russo" : bold ? "Play Bold" : "Play";
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/ViceEmporium/Fonts/Play/ViceUI {key}.asset");
    }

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
        Try("Chrome reference keeps all 16 levels of descendants and the adjacent sibling", () =>
        {
            string json = "{\"id\":\"leaf\",\"w\":31.5}";
            for (int i = 0; i < 16; i++) json = "{\"children\":[" + json + "]}";
            json = "{\"children\":[" + json + ",{\"id\":\"next\"}]}";
            using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)))
            {
                var root = Box.Read(stream);
                var node = root.children[0];
                for (int i = 0; i < 16; i++) node = node.children.Single();
                if (node.id != "leaf" || node.w != 31.5f || root.children[1].id != "next")
                    throw new InvalidDataException("Chrome reference lost a box or its width");
                return node.id + ", " + root.children[1].id;
            }
        });
        try { Flex(); }
        catch (Exception e) { Add("run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        Try("format 3 JSON compiled before auto margins imports unchanged (Relayout.json: no auto margins)", () =>
        {
            var old = ViceUIPrefabBuilder.Build("Relayout", "Input", Generated, Legacy);
            var items = old.GetComponentsInChildren<ViceLayoutItem>(true);
            if (items.Length == 0) throw new Exception("no layout items");
            if (items.Any(i => i.styles.Any(s => s.x.autoBefore || s.x.autoAfter || s.y.autoBefore || s.y.autoAfter)))
                throw new Exception("auto margin set from JSON without the fields");
            return items.Length + " items, no auto margins";
        });
        report.ok = report.checks.All(c => c.ok);
        report.finished = DateTime.Now.ToString("s");
        File.WriteAllText(Path.Combine(Output, "phase4-results.json"), JsonUtility.ToJson(report, true));
        EditorApplication.Exit(report.ok ? 0 : 1);
    }

    static void Flex()
    {
        GameObject prefab = null;
        Try("build Flex (auto margins exported)", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Flex", "Input", Generated, Legacy);
            var bars = prefab.GetComponentsInChildren<ViceLayoutItem>(true).Single(i => i.name == "bars");
            if (!bars.styles[0].x.autoBefore || bars.styles[0].x.before != 0) throw new Exception("bars: margin-left:auto not exported");
            return AssetDatabase.GetAssetPath(prefab);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            ViceText Text(string id) => root.GetComponentsInChildren<ViceText>(true).Single(t => t.Label.name == id + "-text");
            string Compare(string json)
            {
                foreach (var id in new[] { "lead", "sub", "head", "col" }) LayoutRebuilder.ForceRebuildLayoutImmediate(Find(id));
                Canvas.ForceUpdateCanvases();
                var data = Box.Load(json);
                var boxes = new Dictionary<string, Box>();
                void Index(Box b) { boxes[b.id] = b; foreach (var c in b.children ?? Array.Empty<Box>()) Index(c); }
                Index(data);
                float worst = 0; string where = "";
                foreach (var id in Ids)
                {
                    var r = Find(id);
                    var parent = (RectTransform)r.parent;
                    var p = (Vector2)r.localPosition + new Vector2(r.rect.xMin, r.rect.yMax);
                    var got = new[] { p.x - parent.rect.xMin, parent.rect.yMax - p.y, r.rect.width, r.rect.height };
                    var b = boxes[id];
                    var want = new[] { b.x, b.y, b.w, b.h };
                    for (int k = 0; k < 4; k++)
                    {
                        float d = Mathf.Abs(got[k] - want[k]);
                        if (d > worst) { worst = d; where = $"{id}.{"xywh"[k]} {got[k]:0.##}/{want[k]:0.##}"; }
                    }
                }
                if (worst > 1)
                    throw new Exception($"{Path.GetFileName(json)}: Δ {worst:0.##} px at {where}; " + string.Join(", ", Ids.Select(id =>
                    {
                        var r = Find(id);
                        return $"{id} {r.anchoredPosition} {r.rect.size}";
                    })));
                return $"max Δ {worst:0.##} px ({where})";
            }
            void Texts(string title, string crumb, string link, string heading, string subtitle)
            {
                Text("title").Set(title);
                Text("crumb").Set(crumb);
                Text("link").Set(link);
                Text("heading").Set(heading);
                Text("subtitle").Set(subtitle);
            }
            string before = null, longer = null, english = null, back = null;
            Try("Flex.json as built: header line, nested rows and column match Chrome", () => before = Compare("Input/Flex.json"));
            Try("longer texts at runtime: the nested row widens, the bars keep to the link (margin-left:auto), the rule shrinks (FlexLong.json)", () =>
            {
                Texts("ЧИП ИГРОКА", "ВСЕ ПРИЛОЖЕНИЯ ЧИПА", "СВЯЗЬ ПОТЕРЯНА", "ПРИЛОЖЕНИЯ", "Установленные модули и приложения");
                return longer = Compare("Input/FlexLong.json");
            });
            Try("English at runtime: Chakra Petch lines are taller, the nested row and the column grow (FlexEn.json)", () =>
            {
                ViceText.SetLanguage(root, "en");
                Texts("CHIP", "APPS", "LINK", "APPLICATIONS", "Installed modules");
                return english = Compare("Input/FlexEn.json");
            });
            Try("back to Russian and the original texts: the layout returns to Flex.json", () =>
            {
                ViceText.SetLanguage(root, "ru");
                Texts("ЧИП", "ПРИЛОЖЕНИЯ", "СВЯЗЬ", "ПРИЛОЖЕНИЯ", "Установленные модули");
                return back = Compare("Input/Flex.json");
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
