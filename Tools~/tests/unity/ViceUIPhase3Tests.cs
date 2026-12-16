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

// Phase 3 checks (fonts and text layout) of the embedded ViceUI working copy, run in batch mode:
//   Unity -batchmode -projectPath <this> -executeMethod ViceUIPhase3Tests.Run -logFile Logs/run.log
// Edit Mode: build of the format 3 Fonts fixture, the font chain of every text, TMP lines,
// baselines and line widths against Chrome's line boxes, runtime values (white-space,
// text-transform, escaping, languages), missing glyphs and a frame for the zoomed pairs.
// Play Mode: the same values changed on a live instance. Results: Output/phase3-results.json,
// Output/phase3-texts.json, Output/Fonts-unity.png. Exits by itself.
[InitializeOnLoad]
static class ViceUIPhase3Tests
{
    const string Generated = "Assets/ViceUI/Generated";
    const string Output = "Output";

    [Serializable] class Check { public string name, phase, detail; public bool ok; }
    [Serializable] class Report
    {
        public string unity, package, packageSource, started, finished;
        public List<Check> checks = new List<Check>();
        public List<string> fontIssues = new List<string>();
        public bool ok;
    }
    [Serializable] class TextRow
    {
        public string id, expectedFont, font, chain, text;
        public string[] expectedLines, lines;
        public float expectedBaseline, baseline, fontSize, expectedSize;
        public float[] expectedWidths, widths, expectedLefts, lefts;
        public bool sameBreaks;
        public float maxWidthDelta, maxLeftDelta, baselineDelta;
    }
    [Serializable] class TextReport { public List<TextRow> texts = new List<TextRow>(); }

    static Report report;
    static IEnumerator play;
    static double deadline;

    static ViceUIPhase3Tests()
    {
        if (!SessionState.GetBool("vui.phase3.play", false)) return;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    static TMP_FontAsset Legacy(string family, bool bold)
    {
        string key = family == "Russo" ? "Russo" : bold ? "Play Bold" : "Play";
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/ViceEmporium/Fonts/Play/ViceUI {key}.asset");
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
                started = DateTime.Now.ToString("s"),
            };
            Edit();
            Save();
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload;
            SessionState.SetBool("vui.phase3.play", true);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            deadline = EditorApplication.timeSinceStartup + 300;
            EditorApplication.update += Watchdog;
            EditorApplication.isPlaying = true;
        }
        catch (Exception e)
        {
            Fail("run", e);
            Finish();
        }
    }

    static void Edit()
    {
        GameObject prefab = null;
        Try("build Fonts (format 3)", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Fonts", "Input", Generated, Legacy);
            report.fontIssues = ViceUIFonts.Issues.Select(i => i.ToString()).ToList();
            var errors = ViceUIFonts.Issues.Where(i => i.error).ToList();
            if (errors.Count > 0) throw new Exception(string.Join("; ", errors));
            return AssetDatabase.GetAssetPath(prefab) + "; font notes: " + (ViceUIFonts.Issues.Count == 0 ? "none" : string.Join("; ", ViceUIFonts.Issues.Select(i => i.code + " " + i.family)));
        });
        if (!prefab) return;

        Try("relayout: a longer text moves its neighbours as in Chrome (no rebuild; end-aligned row with min-width, centred card with a wrapping name)", () => Relayout());
        Try("boxes sized by their text follow longer and shorter values (left, right, centre, flex items, auto height); data-shrink only when a value does not fit", () => TextFit());
        Try("format 2 JSON still imports with 0.4 text (automatic size, no ViceText)", () =>
        {
            var old = ViceUIPrefabBuilder.Build("Layout", "Input/format2", Generated + "/Format2", Legacy);
            var labels = old.GetComponentsInChildren<TMP_Text>(true);
            Expect(labels.Length > 0 && labels.All(t => t.enableAutoSizing) && !old.GetComponentInChildren<ViceText>(true), "format 2 labels changed");
            var adaptive = ViceUIPrefabBuilder.Build("Adaptive", "Input/format2", Generated + "/Format2", Legacy);
            Expect(!adaptive.GetComponentInChildren<ViceText>(true), "format 2 adaptive has ViceText");
            return $"{labels.Length} labels with 0.4 auto size; Adaptive format 2 builds";
        });

        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var cam = Camera(scene, root);
            Canvas.ForceUpdateCanvases();
            var rows = Rows(root);

            Try("every text uses the face Chrome used", () =>
            {
                var wrong = rows.Where(r => r.expectedFont != r.font).Select(r => $"{r.id}: {r.font} instead of {r.expectedFont}").ToList();
                if (wrong.Count > 0) throw new Exception(string.Join("; ", wrong));
                return rows.Count + " texts; chains: " + string.Join(", ", rows.Select(r => r.chain).Distinct());
            });
            Try("no automatic sizing: TMP size equals the CSS size", () =>
            {
                var wrong = rows.Where(r => Mathf.Abs(r.fontSize - r.expectedSize) > .001f).Select(r => $"{r.id} {r.fontSize}/{r.expectedSize}").ToList();
                if (wrong.Count > 0) throw new Exception(string.Join("; ", wrong));
                var auto = root.GetComponentsInChildren<TMP_Text>(true).Where(t => t.enableAutoSizing).Select(t => t.name).ToList();
                if (auto.Count > 0) throw new Exception("auto size on " + string.Join(", ", auto));
                return "all " + rows.Count;
            });
            Try("line breaks match Chrome", () =>
            {
                // Known: a word longer than the line overflows in CSS (overflow-wrap: normal) and is
                // broken in TMP, which then matches Chrome's overflow-wrap: anywhere (#anywhere).
                var known = rows.Single(r => r.id == "longWord");
                var anywhere = rows.Single(r => r.id == "anywhere");
                Expect(known.lines.SequenceEqual(anywhere.expectedLines), "longWord: " + string.Join(" | ", known.lines));
                var wrong = rows.Where(r => !r.sameBreaks && r.id != "longWord").Select(r => $"{r.id}: [{string.Join(" | ", r.lines)}] vs [{string.Join(" | ", r.expectedLines)}]").ToList();
                if (wrong.Count > 0) throw new Exception(string.Join("; ", wrong));
                return "all " + rows.Count;
            });
            Try("first baseline within 0.05 px of Chrome", () =>
            {
                var wrong = rows.Where(r => Mathf.Abs(r.baselineDelta) > .05f).Select(r => $"{r.id} {r.baseline:0.###}/{r.expectedBaseline:0.###}").ToList();
                if (wrong.Count > 0) throw new Exception(string.Join("; ", wrong));
                return "max " + rows.Max(r => Mathf.Abs(r.baselineDelta)).ToString("0.###") + " px";
            });
            Try("line widths and starts within 1 px of Chrome", () =>
            {
                var wrong = rows.Where(r => r.maxWidthDelta > 1 || r.maxLeftDelta > 1).Select(r => $"{r.id} Δw {r.maxWidthDelta:0.##} Δx {r.maxLeftDelta:0.##}").ToList();
                string summary = "max Δw " + rows.Max(r => r.maxWidthDelta).ToString("0.###") + ", max Δx " + rows.Max(r => r.maxLeftDelta).ToString("0.###");
                if (wrong.Count > 0) throw new Exception(summary + ": " + string.Join("; ", wrong));
                return summary;
            });
            File.WriteAllText(Path.Combine(Output, "phase3-texts.json"), JsonUtility.ToJson(new TextReport { texts = rows }, true));
            Try("frame Fonts-unity.png", () => Capture(cam, Path.Combine(Output, "Fonts-unity.png")));

            ViceText Text(string id) => root.GetComponentsInChildren<ViceText>(true).Single(t => t.Label.name == id + "-text");
            Try("text-transform on values: ß → SS, capitalize, lowercase Σ", () =>
            {
                var upper = Text("upper");
                upper.Set("Straße");
                Expect(upper.Label.text == "STRASSE", "uppercase " + upper.Label.text);
                var cap = Text("capital");
                cap.Set("über die brücke");
                Expect(cap.Label.text == "Über Die Brücke", "capitalize " + cap.Label.text);
                var lower = Text("lower");
                lower.Set("ΟΔΟΣ");
                Expect(lower.Label.text == "οδος".Substring(0, 3) + "ς", "lowercase " + lower.Label.text);
                return "STRASSE, Über Die Brücke, οδος";
            });
            Try("white-space on values", () =>
            {
                var normal = Text("play");
                normal.Set("  a \n  b\tc  ");
                Expect(normal.Label.text == "a b c", "normal [" + normal.Label.text + "]");
                var preLine = Text("preLine");
                preLine.Set("x   y\n  z  ");
                Expect(preLine.Label.text == "x y\nz", "pre-line [" + preLine.Label.text + "]");
                var pre = Text("pre");
                pre.Set("a   b");
                Expect(pre.Label.text == "a   b", "pre [" + pre.Label.text + "]");
                return "normal, pre-line and pre";
            });
            Try("inline bindings inherit white-space and preserve adjacent fields", () =>
            {
                var go=new GameObject("Bound whitespace",typeof(RectTransform));
                try
                {
                    go.SetActive(false);
                    var label=go.AddComponent<TextMeshProUGUI>();
                    var field=go.AddComponent<ViceText>();
                    foreach(var mode in new[]{"normal","nowrap","pre-line","pre","pre-wrap","break-spaces"})
                    {
                        var runs=new[]{new ViceText.Run{start=0,end=1,field="item"},new ViceText.Run{start=2,end=3,loc="unit"}};
                        field.Configure(label,Array.Empty<ViceText.Face>(),Array.Empty<ViceText.Box>(),"none",mode,
                            "top",false,FontStyles.Normal,"x/y",runs);
                        Expect(field.SetPart("item","a   b\n  c") && field.SetPart("unit","kg"),mode+" keys");
                        string expected=mode=="normal"||mode=="nowrap"?"a b c":mode=="pre-line"?"a b\nc":"a   b\n  c";
                        Expect(field.Source==expected+"/kg",mode+" ["+field.Source+"]");
                    }
                    var adjacent=new[]{new ViceText.Run{start=0,end=1,field="item"},new ViceText.Run{start=1,end=2,loc="unit"}};
                    field.Configure(label,Array.Empty<ViceText.Face>(),Array.Empty<ViceText.Box>(),"none","normal",
                        "top",false,FontStyles.Normal,"xy",adjacent);
                    Expect(!field.SetPart("","bad") && !field.SetPart(null,"bad"),"missing key");
                    Expect(field.SetPart("item","") && field.SetPart("unit","kg") && field.SetPart("item","12"),"adjacent keys");
                    Expect(field.Source=="12kg" && label.text=="12kg","repopulated ["+field.Source+"]");
                    Expect(field.SetPart("unit","") && field.SetPart("item","") && field.SetPart("unit","₽") &&
                        field.SetPart("item","50") && field.Source=="50₽" && label.text=="50₽","both empty");
                    const string value="Чип игрока 123";
                    Expect(ReferenceEquals(value,ViceText.Collapse(value,"normal")),"clean label reused");
                    return "six modes";
                }
                finally { Object.DestroyImmediate(go); }
            });
            Try("values are never TMP markup", () =>
            {
                var t = Text("play");
                t.Set("<b>x</b> <color=red>y</color>");
                t.Label.ForceMeshUpdate();
                int visible = t.Label.textInfo.characterCount;
                Expect(!t.Label.richText && visible == "<b>x</b> <color=red>y</color>".Length, "plain label shows " + visible + " characters");
                t.Label.richText = true;
                t.Set("<b>x</b>");
                t.Label.ForceMeshUpdate();
                string shown = new string(t.Label.textInfo.characterInfo.Take(t.Label.textInfo.characterCount).Select(c => c.character).ToArray());
                t.Label.richText = false;
                Expect(shown == "<b>x</b>", "rich label shows " + shown);
                return "plain and rich labels show the value literally";
            });
            Try("long and short values wrap without shrinking", () =>
            {
                var para = Text("para");
                float size = para.Label.fontSize;
                para.Set("Коротко");
                para.Label.ForceMeshUpdate();
                int shortLines = para.Label.textInfo.lineCount;
                para.Set(string.Join(" ", Enumerable.Repeat("очень длинный текст", 12)));
                para.Label.ForceMeshUpdate();
                int longLines = para.Label.textInfo.lineCount;
                Expect(shortLines == 1 && longLines > 3 && Mathf.Approximately(para.Label.fontSize, size), $"{shortLines}/{longLines} lines, size {para.Label.fontSize}");
                return $"1 line → {longLines} lines at {size}px";
            });
            Try("language fonts: :lang(ru) Play Bold, en and de Chakra Petch SemiBold", () =>
            {
                var t = Text("lang");
                string ru = t.Label.font.name;
                t.SetLanguage("en");
                string en = t.Label.font.name;
                t.SetLanguage("de-DE");
                string de = t.Label.font.name;
                t.SetLanguage("ru");
                Expect(ru.Contains("Play") && en.Contains("ChakraPetch-SemiBold") && de == en && t.Label.font.name == ru, $"ru {ru}, en {en}, de {de}");
                // A row cloned at run time (data-list) keeps the language of its template.
                t.SetLanguage("en");
                var copy = Object.Instantiate(t.transform.parent.gameObject, t.transform.parent.parent).GetComponentInChildren<ViceText>();
                copy.Set("Long value");
                string cloned = copy.Language + " " + copy.Label.font.name;
                Object.DestroyImmediate(copy.transform.parent.gameObject);
                t.SetLanguage("ru");
                Expect(cloned == "en " + en, "clone " + cloned);
                return $"ru {ru}; en/de {en}; clone {cloned}";
            });
            Try("inline formatting: strong, em, u, s, small, sub, sup in one label", () =>
            {
                var rich = Text("rich");
                Expect(rich.Rich && rich.Label.richText, "not a rich label");
                rich.Label.ForceMeshUpdate();
                var info = rich.Label.textInfo;
                string shown = new string(info.characterInfo.Take(info.characterCount).Select(c => c.character).ToArray());
                string source = rich.Source;
                Expect(shown == source, "shown [" + shown + "] vs source [" + source + "]");
                int strong = source.IndexOf("12 500");
                Expect(info.characterInfo[strong].fontAsset.name.Contains("Play-Bold") || info.characterInfo[strong].fontAsset.sourceFontFile?.name == "Play-Bold",
                    "strong uses " + info.characterInfo[strong].fontAsset.name);
                int sub = source.IndexOf("H2O") + 1, sup = source.IndexOf("x2") + 1;
                float baseLine = info.characterInfo[sub - 1].baseLine;
                Expect(info.characterInfo[sub].baseLine < baseLine && info.characterInfo[sup].baseLine > baseLine, "sub/sup baselines");
                Expect(info.characterInfo[sub].pointSize < 16, "sub size " + info.characterInfo[sub].pointSize);
                return $"{info.lineCount} lines; strong {info.characterInfo[strong].fontAsset.name}; sub {info.characterInfo[sub].baseLine - baseLine:0.##} px, sup {info.characterInfo[sup].baseLine - baseLine:0.##} px";
            });
            Try("bound parts of formatted text", () =>
            {
                var bindings = root.GetComponent<ViceBindings>();
                bindings.Text("count", "7");
                bindings.Localize(k => k == "ui.total" ? "<b>двадцати</b>" : k, "ru");
                var bound = Text("bound");
                bound.Label.ForceMeshUpdate();
                var info = bound.Label.textInfo;
                string shown = new string(info.characterInfo.Take(info.characterCount).Select(c => c.character).ToArray());
                Expect(shown == "Осталось 7 из <b>двадцати</b> попыток", "shown " + shown);
                int seven = shown.IndexOf('7');
                Expect(info.characterInfo[seven].fontAsset.name.Contains("Bold"), "bound part lost its bold face: " + info.characterInfo[seven].fontAsset.name);
                return shown;
            });
            Try("missing glyphs are found", () =>
            {
                var font = Text("play").Label.font;
                string missing = ViceUIFonts.MissingCharacters(font, "Gear ⏎ ✓");
                Expect(missing == "⏎✓", "missing " + missing);
                var chain = Text("mix").Label.font;
                Expect(ViceUIFonts.MissingCharacters(chain, "ЧИП / Gear") == "", "chain misses " + ViceUIFonts.MissingCharacters(chain, "ЧИП / Gear"));
                return "⏎ ✓ missing in Play; ЧИП found through the Chakra Petch → Play chain";
            });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Relayout.html and RelayoutLong.html differ only in two texts. The prefab is built from
    // the short one; its texts are changed at runtime and compared with Chrome's long layout.
    static string Relayout()
    {
        var prefab = ViceUIPrefabBuilder.Build("Relayout", "Input", Generated, Legacy);
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            ViceText Text(string id) => root.GetComponentsInChildren<ViceText>(true).Single(t => t.Label.name == id + "-text");
            string Compare(string json)
            {
                foreach (var id in new[] { "row", "column", "end", "card" }) LayoutRebuilder.ForceRebuildLayoutImmediate(Find(id));
                var data = JsonUtility.FromJson<Box>(File.ReadAllText(json));
                var boxes = new Dictionary<string, Box>();
                void Index(Box b) { boxes[b.id] = b; foreach (var c in b.children ?? Array.Empty<Box>()) Index(c); }
                Index(data);
                float worst = 0; string where = "";
                foreach (var id in new[] { "chipA", "chipB", "chipC", "desc", "after", "endA", "endB", "cardName", "cardSub" })
                {
                    var r = Find(id);
                    var parent = (RectTransform)r.parent;
                    // localPosition is the pivot in the parent's space; no world transforms involved.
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
                {
                    var detail = string.Join(", ", new[] { "row", "chipA", "chipB", "chipC", "column", "desc", "after", "end", "endA", "endB", "card", "cardName", "cardSub" }.Select(id =>
                    {
                        var r = Find(id);
                        var t = r.Find(id + "-text")?.GetComponent<ViceText>();
                        return $"{id} pos {r.anchoredPosition} size {r.rect.size} anchors {r.anchorMin}-{r.anchorMax} pivot {r.pivot}" + (t ? $" pref {t.PreferredWidth():0.##}×{t.PreferredHeight(r.rect.width):0.##}" : "");
                    }));
                    throw new Exception($"{Path.GetFileName(json)}: Δ {worst:0.##} px at {where}; {detail}");
                }
                return $"max Δ {worst:0.##} px";
            }
            string before = Compare("Input/Relayout.json");
            Text("chipA").Set("Очень длинная подпись кнопки");
            Text("desc").Set("Длинное описание, которое переносится на несколько строк внутри колонки шириной 360 пикселей и сдвигает следующий блок вниз.");
            Text("endA").Set("ВЫБРАТЬ ЛЮБОЕ ПРИЛОЖЕНИЕ");
            Text("cardName").Set("ПРОГРЕССИЯ МАНЬЯЧКА");
            string longer = Compare("Input/RelayoutLong.json");
            Text("chipA").Set("Коротко");
            Text("desc").Set("Короткое описание");
            Text("endA").Set("ВЫБРАТЬ");
            Text("cardName").Set("ПРОГРЕССИЯ");
            string after = Compare("Input/Relayout.json");
            return $"short {before}; long {longer}; short again {after}";
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
    // TextFit: shrink-to-fit labels anchored left, right and in the centre, flex items of a fixed
    // screen, a button, line-height: normal with a fallback glyph and an auto-height paragraph.
    // Boxes, lines and first baselines match Chrome for the original values, for longer values
    // (TextFitLong) set at runtime and again for the original values.
    static string TextFit()
    {
        var prefab = ViceUIPrefabBuilder.Build("TextFit", "Input", Generated, Legacy);
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Camera(scene, root);
            Canvas.ForceUpdateCanvases();
            var ids = new[] { "tag", "right", "mid", "rowA", "rowB", "btn", "arrow", "para" };
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            ViceText Text(string id) => root.GetComponentsInChildren<ViceText>(true).Single(t => t.Label.name == id + "-text");
            string Compare(string json)
            {
                Canvas.ForceUpdateCanvases();
                var data = JsonUtility.FromJson<Box>(File.ReadAllText(json));
                var boxes = new Dictionary<string, Box>();
                void Index(Box b) { boxes[b.id] = b; foreach (var c in b.children ?? Array.Empty<Box>()) Index(c); }
                Index(data);
                float worst = 0; string where = "";
                foreach (var id in ids)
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
                {
                    var detail = string.Join("; ", ids.Select(id =>
                    {
                        var r = Find(id);
                        var t = Text(id);
                        var b = boxes[id];
                        return $"{id} {r.rect.width:0.##}x{r.rect.height:0.##} (Chrome {b.w:0.##}x{b.h:0.##}) pref {t.PreferredWidth():0.##} margin {t.Label.margin} font {t.Label.font.name} {t.Label.fontSize} text «{t.Label.text}»";
                    }));
                    throw new Exception($"{Path.GetFileName(json)}: box Δ {worst:0.##} px at {where}; {detail}");
                }
                var texts = ViceUIPrefabBuilder.MeasureTexts(root, json);
                var breaks = texts.Where(m => m.lines.Length != m.expectedLines.Length || !m.lines.Zip(m.expectedLines, Same).All(x => x))
                    .Select(m => $"{m.id} [{string.Join("|", m.lines)}] ≠ [{string.Join("|", m.expectedLines)}]").ToList();
                if (breaks.Count > 0) throw new Exception($"{Path.GetFileName(json)}: lines {string.Join("; ", breaks)}");
                var baseline = texts.OrderByDescending(m => Mathf.Abs(m.baseline - m.expectedBaseline)).First();
                if (Mathf.Abs(baseline.baseline - baseline.expectedBaseline) > .05f)
                    throw new Exception($"{Path.GetFileName(json)}: {baseline.id} baseline {baseline.baseline:0.##}/{baseline.expectedBaseline:0.##}");
                return $"box Δ {worst:0.##}, baseline Δ {Mathf.Abs(baseline.baseline - baseline.expectedBaseline):0.##}";
            }
            string before = Compare("Input/TextFit.json");
            var longer = new Dictionary<string, string>
            {
                ["tag"] = "VICE UI   /   0.4.13 preview 3", ["right"] = "VICE UI   /   0.4.13 preview 3",
                ["mid"] = "ПОДКЛЮЧЕНО К СЕТИ КЛУБА", ["rowA"] = "НАСТРОЙКИ ЧИПА ИГРОКА", ["rowB"] = "VICE UI  /  0.4.13",
                ["arrow"] = "HTML   /   CSS   →   UNITY   →   UGUI",
                ["para"] = "Модули собираются на верстаке этажа −1. Детали лежат в сундуках −1 и −2, а схемы — у торговца.",
            };
            var original = longer.Keys.ToDictionary(k => k, k => Text(k).Source);
            foreach (var kv in longer) Text(kv.Key).Set(kv.Value);
            string afterLong = Compare("Input/TextFitLong.json");
            foreach (var kv in original) Text(kv.Key).Set(kv.Value);
            string again = Compare("Input/TextFit.json");
            // Overflow as CSS sees it: none of these boxes overflows; a fixed button with more
            // lines than it holds does, and stops when its value fits again.
            var over = ids.Where(id => Text(id).Overflows).ToList();
            Expect(over.Count == 0, "overflow reported for " + string.Join(", ", over));
            var button = Text("btn");
            string label = button.Source;
            button.Set("ЗАКРЕПИТЬ ЭТОТ МОДУЛЬ НА РАБОЧЕМ СТОЛЕ ЧИПА НАВСЕГДА");
            Expect(button.Overflows, "a button with four lines in a two-line box does not report overflow");
            button.Set(label);
            Expect(!button.Overflows, "overflow stays after the value fits again");
            // data-shrink only for a value that does not fit: a box as tall as the CSS line box keeps the CSS
            // size although TMP's automatic sizing would also shrink to fit its taller glyph extent.
            var link = Text("link");
            float css = link.CurrentBox.size;
            string Size() { link.Label.ForceMeshUpdate(); return $"automatic {link.Label.enableAutoSizing}, size {link.Label.fontSize:0.##}, preferred {link.PreferredWidth():0.##} in {link.Label.rectTransform.rect.width:0.##}"; }
            string own = Size();
            Expect(!link.Label.enableAutoSizing && Mathf.Abs(link.Label.fontSize - css) < .01f, "own value shrinks: " + own);
            string linkValue = link.Source;
            link.Set("СИНХРОНИЗАЦИЯ");
            string shrunk = Size();
            Expect(link.Label.enableAutoSizing && link.Label.fontSize < css - .5f && link.Label.fontSize >= css * .55f - .01f, "long value: " + shrunk);
            Expect(link.Overflows, "a value wider than the box at 55 % does not report overflow: " + shrunk);
            link.Set("СВЯЗЬ ЕСТЬ");
            string fitted = Size();
            Expect(link.Label.enableAutoSizing && !link.Overflows, "a value that fits after shrinking reports overflow: " + fitted);
            link.Set(linkValue);
            string restored = Size();
            Expect(!link.Label.enableAutoSizing && Mathf.Abs(link.Label.fontSize - css) < .01f, "restored: " + restored);
            return $"original {before}; longer {afterLong}; original again {again}; CSS overflow only for the overfull button; data-shrink: {own} → {shrunk} (overflows) → {fitted} (fits) → {restored}";
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

#pragma warning disable CS0649
    [Serializable] class Box { public string id; public float x, y, w, h; public Box[] children; }
#pragma warning restore CS0649

    static Camera Camera(UnityEngine.SceneManagement.Scene scene, GameObject root)
    {
        var cam = new GameObject("Camera").AddComponent<Camera>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
        cam.enabled = false;
        cam.scene = scene;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.02f, .02f, .03f);
        cam.orthographic = true;
        // The target first: a Screen Space - Camera canvas takes its size from the camera's pixel rect.
        cam.targetTexture = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 5;
        var scaler = root.GetComponent<CanvasScaler>();
        if (scaler) scaler.enabled = false;
        canvas.scaleFactor = 1;
        Canvas.ForceUpdateCanvases();
        return cam;
    }

    static string Capture(Camera cam, string path)
    {
        Canvas.ForceUpdateCanvases();
        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include)) t.ForceMeshUpdate();
        var rt = cam.targetTexture;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, cam.backgroundColor);
        cam.Render();
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = prev;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return path;
    }

    static List<TextRow> Rows(GameObject root)
    {
        var rows = new List<TextRow>();
        var json = JsonUtility.FromJson<Node>(File.ReadAllText("Input/Fonts.json"));
        var expected = new Dictionary<string, Node>();
        void Index(Node n) { expected[n.id] = n; foreach (var c in n.children ?? Array.Empty<Node>()) Index(c); }
        Index(json);
        foreach (var m in ViceUIPrefabBuilder.MeasureTexts(root, "Input/Fonts.json"))
        {
            var label = root.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == m.id + "-text");
            var n = expected[m.id];
            var chain = new List<string> { label.font.sourceFontFile ? label.font.sourceFontFile.name : label.font.name };
            chain.AddRange(label.font.fallbackFontAssetTable.Select(f => f.sourceFontFile ? f.sourceFontFile.name : f.name));
            int count = Mathf.Min(m.lines.Length, m.expectedLines.Length);
            var row = new TextRow
            {
                id = m.id, text = m.text, font = chain[0], chain = string.Join(" > ", chain),
                expectedFont = Path.GetFileNameWithoutExtension(n.font.faces.First(f => !string.IsNullOrEmpty(f.file)).file),
                expectedLines = m.expectedLines, lines = m.lines,
                expectedBaseline = m.expectedBaseline, baseline = m.baseline, baselineDelta = m.baseline - m.expectedBaseline,
                expectedWidths = m.expectedWidths, widths = m.widths, expectedLefts = m.expectedLefts, lefts = m.lefts,
                fontSize = label.fontSize, expectedSize = n.size,
            };
            // Clamped text shows fewer lines than the browser lays out under the clip.
            int shown = n.typeStyle.lines > 0 ? Mathf.Min(n.typeStyle.lines, m.expectedLines.Length) : m.expectedLines.Length;
            // Chrome lines hold DOM text; the label shows it after text-transform.
            var expectedShown = m.expectedLines.Select(l => ViceText.Transform(l, n.typeStyle.transform)).ToArray();
            row.sameBreaks = m.lines.Length == shown && m.lines.Take(shown).Zip(expectedShown.Take(shown), Same).All(x => x)
                || n.typeStyle.overflow == "ellipsis" && m.lines.Length == shown;
            for (int i = 0; i < count; i++)
            {
                if (n.typeStyle.overflow == "ellipsis" || n.typeStyle.overflow == "clip") break;
                row.maxWidthDelta = Mathf.Max(row.maxWidthDelta, Mathf.Abs(m.widths[i] - m.expectedWidths[i]));
                row.maxLeftDelta = Mathf.Max(row.maxLeftDelta, Mathf.Abs(m.lefts[i] - m.expectedLefts[i]));
            }
            rows.Add(row);
        }
        return rows;
    }

    static bool Same(string unity, string chrome) =>
        string.Equals(unity.Replace(" ", " ").Trim(), chrome.Replace(" ", " ").Trim(), StringComparison.OrdinalIgnoreCase);

    static void Expect(bool ok, string message) { if (!ok) throw new Exception(message); }

#pragma warning disable CS0649
    [Serializable] class Node
    {
        public string id;
        public float size;
        public Node[] children;
        public ViceUIFonts.Spec font;
        public Style typeStyle;
    }
    [Serializable] class Style { public int lines; public string overflow, transform; }
#pragma warning restore CS0649

    // ---------------------------------------------------------------- Play Mode

    static void OnPlayMode(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            play = Play();
            EditorApplication.update += Step;
        }
        else if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("vui.phase3.play", false))
        {
            SessionState.SetBool("vui.phase3.play", false);
            Finish();
        }
    }

    static void Watchdog()
    {
        if (EditorApplication.timeSinceStartup < deadline) return;
        EditorApplication.update -= Watchdog;
        Add("play watchdog", "play", false, "Play Mode did not finish in 300 s");
        EditorApplication.isPlaying = false;
    }

    static void Step()
    {
        try { if (play != null && play.MoveNext()) return; }
        catch (Exception e) { Fail("play", e); }
        EditorApplication.update -= Step;
        play = null;
        EditorApplication.isPlaying = false;
    }

    static IEnumerator Play()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Generated + "/ViceUI_Fonts.prefab");
        var root = Object.Instantiate(prefab);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        yield return null;
        yield return null;
        ViceText Text(string id) => root.GetComponentsInChildren<ViceText>(true).Single(t => t.Label.name == id + "-text");
        string result = null;
        Exception error = null;
        try
        {
            var para = Text("para");
            float baseline0 = Baseline(para.Label);
            para.Set("Короткий");
            para.SetLanguage("en");
            para.SetLanguage("ru");
            result = "set value, switch languages";
            var lang = Text("lang");
            lang.SetLanguage("en");
            result += $"; #lang en {lang.Label.font.name}";
            lang.SetLanguage("ru");
            result += $", ru {lang.Label.font.name}";
            para.Set("Длинный абзац переносится по словам внутри блока шириной 420 пикселей, сохраняя интервал строк 26 пикселей и шрифт Play.");
            para.Label.ForceMeshUpdate();
            float baseline1 = Baseline(para.Label);
            Expect(para.Label.textInfo.lineCount == 3 && Mathf.Abs(baseline1 - baseline0) < .01f, $"restored text: {para.Label.textInfo.lineCount} lines, baseline {baseline0:0.###} → {baseline1:0.###}");
            result += $"; restored 3 lines, baseline {baseline1:0.###}";
        }
        catch (Exception e) { error = e; }
        if (error != null) Fail("Play Mode: change text and language on a live instance", error);
        else Add("Play Mode: change text and language on a live instance", "play", true, result);
        yield return null;
        Object.Destroy(root);
    }

    static float Baseline(TMP_Text label)
    {
        label.ForceMeshUpdate();
        var r = label.rectTransform.rect;
        return r.yMax - label.textInfo.lineInfo[0].baseline;
    }

    // ---------------------------------------------------------------- report

    static void Try(string name, Func<string> body)
    {
        try { Add(name, "edit", true, body()); }
        catch (Exception e) { Fail(name, e); }
    }
    static void Add(string name, string phase, bool ok, string detail) => report.checks.Add(new Check { name = name, phase = phase, ok = ok, detail = detail });
    static void Fail(string name, Exception e) => Add(name, EditorApplication.isPlaying ? "play" : "edit", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
    static void Save()
    {
        report.ok = report.checks.All(c => c.ok);
        report.finished = DateTime.Now.ToString("s");
        File.WriteAllText(Path.Combine(Output, "phase3-results.json"), JsonUtility.ToJson(report, true));
    }
    static void Finish()
    {
        EditorApplication.update -= Watchdog;
        Save();
        EditorApplication.Exit(report.ok ? 0 : 1);
    }
}
