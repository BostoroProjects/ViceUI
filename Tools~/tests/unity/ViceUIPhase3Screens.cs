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
using Object = UnityEngine.Object;

// Phase 3 audit of real screens: every format 3 JSON in Input/project is built with the working
// copy, instantiated at its reference size and every text is measured against Chrome's line boxes
// (face chain, size, lines, first baseline, line widths and starts, the face TMP used for each
// character). Frames for zoomed pairs go to Output/screens/<name>-unity.png, measurements to
// Output/phase3-screens.json. Batch mode: -executeMethod ViceUIPhase3Screens.Run (exits by itself).
static class ViceUIPhase3Screens
{
    const string Input = "Input/project";
    const string Generated = "Assets/ViceUI/Generated/Project";
    const string Output = "Output/screens";

    [Serializable] class Row
    {
        public string screen, id, text, font, chain, expectedFont, used;
        public string[] lines, expectedLines;
        public float fontSize, expectedSize, baseline, expectedBaseline, baselineDelta, maxWidthDelta, maxLeftDelta;
        public float[] widths, expectedWidths, box;
        public bool sameBreaks, autoSize, truncated, clipped, shrink;
    }
    [Serializable] class Screen
    {
        public string name, error, frame, canvas;
        public int width, height, texts, hidden, breaks, baselines, widths, autoSized;
        public float maxBaseline, maxWidth;
        public List<string> fontIssues = new List<string>();
    }
    [Serializable] class Report
    {
        public string unity, package, packageSource, started, finished;
        public List<Screen> screens = new List<Screen>();
        public List<Row> rows = new List<Row>();
        public bool ok;
    }

#pragma warning disable CS0649
    [Serializable] class Node
    {
        public string id;
        public float size, w, h;
        public Node[] children;
        public ViceUIFonts.Spec font;
        public Style typeStyle;
    }
    [Serializable] class Style { public int lines; public string overflow, transform; public float shrink; }
#pragma warning restore CS0649

    static TMP_FontAsset Legacy(string family, bool bold)
    {
        string key = family == "Russo" ? "Russo" : bold ? "Play Bold" : "Play";
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/ViceEmporium/Fonts/Play/ViceUI {key}.asset");
    }

    public static void Run()
    {
        var report = new Report { unity = Application.unityVersion, started = DateTime.Now.ToString("s") };
        try
        {
            Directory.CreateDirectory(Output);
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.bostoroprojects.viceui");
            report.package = package?.version;
            report.packageSource = package == null ? "missing" : package.source + " " + package.resolvedPath;
            foreach (var json in Directory.GetFiles(Input, "*.json").OrderBy(f => f))
            {
                string name = Path.GetFileNameWithoutExtension(json);
                // Theme variants (Library-ice) are read by the build of their screen.
                int dash = name.LastIndexOf('-');
                if (dash > 0 && File.Exists(Path.Combine(Input, name.Substring(0, dash) + ".json"))) continue;
                report.screens.Add(Measure(name, report.rows));
            }
            report.ok = report.screens.All(s => s.error == null && s.autoSized == 0);
        }
        catch (Exception e)
        {
            report.screens.Add(new Screen { name = "run", error = e.ToString() });
        }
        report.finished = DateTime.Now.ToString("s");
        File.WriteAllText("Output/phase3-screens.json", JsonUtility.ToJson(report, true));
        EditorApplication.Exit(report.ok ? 0 : 1);
    }

    static Screen Measure(string name, List<Row> rows)
    {
        var result = new Screen { name = name };
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            string path = Path.Combine(Input, name + ".json");
            var data = JsonUtility.FromJson<Node>(File.ReadAllText(path));
            result.width = Mathf.RoundToInt(data.w);
            result.height = Mathf.RoundToInt(data.h);
            var nodes = new Dictionary<string, Node>();
            void Index(Node n) { nodes[n.id] = n; foreach (var c in n.children ?? Array.Empty<Node>()) Index(c); }
            Index(data);

            var prefab = ViceUIPrefabBuilder.Build(name, Input, Generated, Legacy);
            result.fontIssues = ViceUIFonts.Issues.Select(i => i.ToString()).ToList();
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var cam = Camera(scene, root, result.width, result.height);
            Canvas.ForceUpdateCanvases();
            var size = ((RectTransform)root.transform).rect.size;
            result.canvas = size.x.ToString("0") + "x" + size.y.ToString("0");
            if (Mathf.Abs(size.x - result.width) > .5f || Mathf.Abs(size.y - result.height) > .5f)
                throw new Exception("canvas " + result.canvas + " is not the screen size " + result.width + "x" + result.height);
            // Pixels of the captured frame (top left origin): the same place in the Chrome frame.
            float[] Box(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector3 a = cam.WorldToScreenPoint(c[1]), b = cam.WorldToScreenPoint(c[3]);
                float h = cam.targetTexture.height;
                return new[] { a.x, h - a.y, b.x - a.x, a.y - b.y };
            }

            foreach (var m in ViceUIPrefabBuilder.MeasureTexts(root, path))
            {
                var n = nodes[m.id];
                var label = root.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == m.id + "-text");
                // Closed popups (tooltip, context menu) are not on screen in Chrome's frame either.
                if (!label.gameObject.activeInHierarchy) { result.hidden++; continue; }
                var chain = new List<string> { FontName(label.font) };
                chain.AddRange((label.font.fallbackFontAssetTable ?? new List<TMP_FontAsset>()).Where(f => f).Select(FontName));
                var used = new List<string>();
                var info = label.textInfo;
                foreach (var group in Enumerable.Range(0, info.characterCount).Select(i => info.characterInfo[i])
                             .Where(c => c.isVisible && c.fontAsset)
                             .GroupBy(c => FontName(c.fontAsset)))
                    used.Add(group.Key + ": " + new string(group.Select(c => c.character).Distinct().ToArray()));
                var vt = label.GetComponent<ViceText>();
                var row = new Row
                {
                    screen = name, id = m.id, text = m.text, font = chain[0], chain = string.Join(" > ", chain),
                    expectedFont = n.font?.faces == null ? null : Path.GetFileNameWithoutExtension(n.font.faces.FirstOrDefault(f => !string.IsNullOrEmpty(f.file))?.file ?? ""),
                    used = string.Join(" | ", used),
                    lines = m.lines, expectedLines = m.expectedLines, widths = m.widths, expectedWidths = m.expectedWidths,
                    fontSize = label.fontSize, expectedSize = n.size,
                    baseline = m.baseline, expectedBaseline = m.expectedBaseline, baselineDelta = m.baseline - m.expectedBaseline,
                    autoSize = label.enableAutoSizing && !(vt && vt.Shrink < 1), shrink = vt && vt.Shrink < 1,
                    truncated = m.truncated, clipped = n.typeStyle != null && (n.typeStyle.overflow == "ellipsis" || n.typeStyle.overflow == "clip"),
                    box = Box((RectTransform)label.transform.parent),
                };
                int shown = n.typeStyle != null && n.typeStyle.lines > 0 ? Mathf.Min(n.typeStyle.lines, m.expectedLines.Length) : m.expectedLines.Length;
                var expectedShown = m.expectedLines.Select(l => ViceText.Transform(l, n.typeStyle?.transform)).ToArray();
                row.sameBreaks = m.lines.Length == shown && m.lines.Take(shown).Zip(expectedShown.Take(shown), Same).All(x => x)
                    || row.clipped && m.lines.Length == shown;
                if (!row.clipped)
                    for (int i = 0; i < Mathf.Min(m.lines.Length, m.expectedLines.Length); i++)
                    {
                        row.maxWidthDelta = Mathf.Max(row.maxWidthDelta, Mathf.Abs(m.widths[i] - m.expectedWidths[i]));
                        row.maxLeftDelta = Mathf.Max(row.maxLeftDelta, Mathf.Abs(m.lefts[i] - m.expectedLefts[i]));
                    }
                rows.Add(row);
                result.texts++;
                if (!row.sameBreaks) result.breaks++;
                if (Mathf.Abs(row.baselineDelta) > .05f) result.baselines++;
                if (row.maxWidthDelta > 1 || row.maxLeftDelta > 1) result.widths++;
                if (row.autoSize) result.autoSized++;
                result.maxBaseline = Mathf.Max(result.maxBaseline, Mathf.Abs(row.baselineDelta));
                result.maxWidth = Mathf.Max(result.maxWidth, Mathf.Max(row.maxWidthDelta, row.maxLeftDelta));
            }
            result.frame = Capture(cam, Path.Combine(Output, name + "-unity.png"));
            RenderTexture.ReleaseTemporary(cam.targetTexture);
        }
        catch (Exception e)
        {
            result.error = e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        return result;
    }

    static string FontName(TMP_FontAsset f) => f.sourceFontFile ? f.sourceFontFile.name : f.name;

    static bool Same(string unity, string chrome) =>
        string.Equals(unity.Replace(" ", " ").Trim(), chrome.Replace(" ", " ").Trim(), StringComparison.OrdinalIgnoreCase);

    static Camera Camera(UnityEngine.SceneManagement.Scene scene, GameObject root, int width, int height)
    {
        var cam = new GameObject("Camera").AddComponent<Camera>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cam.gameObject, scene);
        cam.enabled = false;
        cam.scene = scene;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.02f, .02f, .03f);
        cam.orthographic = true;
        // The target first: a Screen Space - Camera canvas takes its size from the camera's pixel rect.
        cam.targetTexture = RenderTexture.GetTemporary(width > 0 ? width : 1920, height > 0 ? height : 1080, 24, RenderTextureFormat.ARGB32);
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
}
