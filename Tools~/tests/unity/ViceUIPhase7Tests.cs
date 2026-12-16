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

// Phase 7 checks of graphics and CSS effects (Edit Mode, batch mode):
//   Unity -batchmode -projectPath <this> -executeMethod ViceUIPhase7Tests.Run -logFile Logs/run.log
// Input/phase7/refs.json holds (base64) Chrome's paintings of single boxes (Tools~/tests/boxshot.mjs) at the reference size
// and at twice the width and 1.5 times the height. Each box of the imported prefab is set to that size and drawn by
// the GPU (the meshes of the box and its decoration into a render texture, text left out), or its live background
// painted by ViceBackgroundPaint, and compared with Chrome pixel by pixel.
// Results: Output/phase7-results.json. Exits by itself.
static class ViceUIPhase7Tests
{
    const string Generated = "Assets/ViceUI/Generated";
    const string Output = "Output";

    [Serializable] class Check { public string name, detail; public bool ok; }
    [Serializable] class Report { public string unity, package, packageSource, colorSpace, started, finished; public List<Check> checks = new List<Check>(); public bool ok; }
    [Serializable] class Ref { public string screen, id, file, mode, png, sprite, text, action; public int w, h, x, y; public int[] pads; public float mean = 1.5f, share = .01f; }
    [Serializable] class Refs { public Ref[] refs; }

    static Report report;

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
            colorSpace = QualitySettings.activeColorSpace.ToString(),
            started = DateTime.Now.ToString("s"),
        };
        try
        {
            Sprites("Assets/ViceUITests");
            Try("deep child hierarchy retains mask gradient and sibling", DeepTree);
            var refs = JsonUtility.FromJson<Refs>(File.ReadAllText("Input/phase7/refs.json")).refs;
            foreach (var screen in refs.Select(r => r.screen).Distinct()) Screen(screen, refs.Where(r => r.screen == screen).ToArray());
        }
        catch (Exception e) { Add("run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        report.ok = report.checks.All(c => c.ok);
        report.finished = DateTime.Now.ToString("s");
        File.WriteAllText(Path.Combine(Output, "phase7-results.json"), JsonUtility.ToJson(report, true));
        EditorApplication.Exit(report.ok ? 0 : 1);
    }

    static string DeepTree()
    {
        // Keep the key string, quotes and braces in payloads distinct from the child array.
        string leaf = @"{""id"":""leaf"",""image"":"""",""text"":"""",""alpha"":1,""w"":64,""h"":64,""children"":[],""shape"":{""kind"":""box"",""leaf"":true,""gradient"":{""layers"":[{""type"":""linear"",""stops"":[{""c"":{""r"":1,""g"":0.5,""b"":0.25,""a"":1},""pct"":10}]}]}}}";
        for(int i=0;i<13;i++)
            leaf="{\"id\":\"group"+i+"\",\"image\":\"\",\"text\":\"\",\"alpha\":1,\"w\":64,\"h\":64,\"meta\":\"[\\\"children\\\"]}\",\"children\" : [ "+leaf+" ]}";
        string json="{\"format\":3,\"id\":\"root\",\"image\":\"\",\"text\":\"\",\"alpha\":1,\"w\":64,\"h\":64,\"children\":["+leaf+",{\"id\":\"sibling\",\"image\":\"\",\"text\":\"\",\"alpha\":1,\"w\":4,\"h\":4,\"children\":[]}]}";
        File.WriteAllText(Path.Combine(Output,"Deep.json"),json);
        var prefab=ViceUIPrefabBuilder.Build("Deep",Output,Generated,Legacy);
        var shape=prefab.GetComponentsInChildren<ViceShape>(true).Single(s=>s.name=="leaf");
        var stop=shape.gradient.layers.Single().stops.Single();
        if(stop.c!=new Color(1,.5f,.25f,1) || stop.pct!=10 || !prefab.transform.Find("root/sibling"))
            throw new Exception("Deep gradient, node or sibling lost");
        return "14 levels, colour and offset preserved";
    }

    static void Screen(string screen, Ref[] refs)
    {
        GameObject prefab = null;
        Try($"build {screen}.html", () =>
        {
            prefab = ViceUIPrefabBuilder.Build(screen, "Input", Generated, Legacy);
            var sliced = prefab.GetComponentsInChildren<ViceSlicedImage>(true).Select(s => (s.name == "Decoration" ? s.transform.parent.name : s.name)).ToArray();
            var live = prefab.GetComponentsInChildren<ViceBackground>(true).Select(b => b.name).ToArray();
            return $"nine-sliced: {string.Join(", ", sliced)}; live backgrounds: {string.Join(", ", live)}";
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var responsive = root.GetComponent<ViceResponsive>();
            if (responsive) responsive.Simulate(new Vector2(1920, 1080));
            foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
            // The boxes are sized by hand from here on: live layouts and text stay out of the pictures.
            if (refs.Any(r => r.mode != "screen"))
            {
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true)) l.enabled = false;
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) t.enabled = false;
            }
            RectTransform Find(string id) => root.GetComponentsInChildren<RectTransform>(true).First(t => t.name == id);
            Color32[] shot = null;
            var applied = new HashSet<string>();
            bool screenOnly = refs.All(r => r.mode == "screen");
            if (screenOnly)
            {
                // Screen pictures keep the layout and the text as built.
                foreach (var l in root.GetComponentsInChildren<ViceLayout>(true)) l.enabled = true;
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) t.enabled = true;
            }
            foreach (var r in refs)
                Try($"{screen} #{r.id} at {r.w}×{r.h}{(r.mode == "background" ? " (live background)" : "")}", () =>
                {
                    var box = Find(r.id);
                    var bindings = root.GetComponent<ViceBindings>();
                    ViceImage picture = box.TryGetComponent<ViceImage>(out var own) ? own : box.Find("Picture") is Transform inner && inner.TryGetComponent<ViceImage>(out var child) ? child : null;
                    // The game assigns another picture through the binding; the fit and the corners stay.
                    if (picture) picture.Sprite = AssetDatabase.LoadAssetAtPath<Sprite>(string.IsNullOrEmpty(r.sprite) ? AssetDatabase.GetAssetPath(picture.Sprite) : r.sprite);
                    if (!string.IsNullOrEmpty(r.sprite))
                    {
                        if (!bindings) throw new Exception("no ViceBindings");
                        bindings.Sprite(r.id, AssetDatabase.LoadAssetAtPath<Sprite>(r.sprite));
                        if (!picture || AssetDatabase.GetAssetPath(picture.Sprite) != r.sprite) throw new Exception("the binding did not reach the picture");
                    }
                    // Text pictures keep the label (and its text-shadow); a new value goes through the binding.
                    if (r.mode != "screen") foreach (var t in box.GetComponentsInChildren<TMP_Text>(true)) t.enabled = r.mode == "text";
                    if (!string.IsNullOrEmpty(r.text)) { bindings.Text(r.id, r.text); shot = null; }
                    // Runtime changes, in order and kept: text:<field>=<value>, loc:<key>=<value>|…, theme:<name>, hover:<button>.
                    foreach (var step in (r.action ?? "").Split(';').Where(x => x.Length > 0 && !applied.Contains(x)))
                    {
                        applied.Add(step); shot = null;
                        var kind = step.Substring(0, step.IndexOf(':')); var arg = step.Substring(step.IndexOf(':') + 1);
                        if (kind == "text") { var kv = arg.Split(new[] { '=' }, 2); bindings.Text(kv[0], kv[1]); }
                        else if (kind == "loc")
                        {
                            var map = arg.Split('|').Select(x => x.Split(new[] { '=' }, 2)).ToDictionary(x => x[0], x => x[1]);
                            foreach (var b in root.GetComponentsInChildren<ViceBindings>(true)) b.Localize(k => map.TryGetValue(k, out var v) ? v : null);
                        }
                        else if (kind == "theme") root.GetComponentInChildren<ViceTheme>(true).Set(arg);
                        else if (kind == "hover")
                        {
                            var button = Find(arg).GetComponent<ViceButton>();
                            var state = Enum.Parse(typeof(Selectable).GetNestedType("SelectionState", System.Reflection.BindingFlags.NonPublic), "Highlighted");
                            typeof(Selectable).GetMethod("DoStateTransition", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(button, new[] { state, (object)true });
                        }
                    }
                    if (r.mode != "screen")
                    {
                        box.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, r.w);
                        box.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, r.h);
                    }
                    var want = Load(r.png);
                    Color32[] got; int gw, gh;
                    string how;
                    if (r.mode == "screen")
                    {
                        // The whole screen drawn by a camera (stencil masks, RectMask2D, layers as in the game), cropped.
                        shot ??= Shoot(root, scene, 1920, 1080);
                        if (shot == null) return "no graphics device in this run: pixels not read";
                        gw = r.w; gh = r.h; got = new Color32[gw * gh];
                        for (int yy = 0; yy < gh; yy++) for (int xx = 0; xx < gw; xx++) got[yy * gw + xx] = shot[(1080 - (r.y + gh) + yy) * 1920 + r.x + xx];
                        how = "camera";
                    }
                    else if (r.mode == "background")
                    {
                        var live = box.GetComponent<ViceBackground>();
                        if (!live) throw new Exception("no ViceBackground on " + r.id);
                        got = ViceBackgroundPaint.Paint(live.spec, r.w, r.h, r.w, r.h); gw = r.w; gh = r.h;
                        how = "ViceBackgroundPaint";
                    }
                    else
                    {
                        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return "no graphics device in this run: pixels not read";
                        foreach (var shadow in box.GetComponentsInChildren<ViceTextShadow>(true)) shadow.Refresh();
                        got = Draw(box, out gw, out gh);
                        how = "GPU";
                    }
                    if (gw != want.width || gh != want.height) throw new Exception($"{how} {gw}×{gh}, Chrome {want.width}×{want.height}");
                    var w = want.GetPixels32();
                    double total = 0; int over = 0, worst = 0;
                    for (int i = 0; i < w.Length; i++)
                    {
                        var a = w[i]; var b = got[i];
                        int d = Math.Abs(a.a - b.a);
                        d = Math.Max(d, Math.Abs(a.r * a.a / 255 - b.r * b.a / 255));
                        d = Math.Max(d, Math.Abs(a.g * a.a / 255 - b.g * b.a / 255));
                        d = Math.Max(d, Math.Abs(a.b * a.a / 255 - b.b * b.a / 255));
                        total += d; worst = Math.Max(worst, d); if (d > 24) over++;
                    }
                    UnityEngine.Object.DestroyImmediate(want);
                    double mean = total / w.Length, share = (double)over / w.Length;
                    var detail = $"{how}: mean {mean:0.00}/255, {share * 100:0.000}% over 24, worst {worst}";
                    // Where the parts are (for a failed picture): every graphic under the box, in the box's space.
                    string Parts() => string.Join("; ", box.GetComponentsInChildren<Graphic>(true).Select(g =>
                    {
                        var m = box.worldToLocalMatrix * g.transform.localToWorldMatrix; var gr = g.rectTransform.rect;
                        Vector3 a0 = m.MultiplyPoint3x4(gr.min), a1 = m.MultiplyPoint3x4(gr.max);
                        return $"{g.name} {g.GetType().Name} ({a0.x:0},{a0.y:0})-({a1.x:0},{a1.y:0}) {(g.enabled ? "" : "off")}";
                    }));
                    if (mean > r.mean || share > r.share)
                    {
                        // Keep both pictures of a failed comparison for the report.
                        Directory.CreateDirectory(Path.Combine(Output, "phase7"));
                        var shot = new Texture2D(gw, gh, TextureFormat.RGBA32, false);
                        shot.SetPixels32(got); shot.Apply();
                        File.WriteAllBytes(Path.Combine(Output, "phase7", $"{screen}-{r.id}-{r.w}x{r.h}-unity.png"), shot.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(shot);
                        throw new Exception(detail + " | " + Parts());
                    }
                    return detail;
                });
            if (screen == "FilterLive")
                Try("FilterLive: the circle inside #gray as its mesh says (diagnostic)", () =>
                {
                    var g = Find("gray.i").GetComponent<Graphic>();
                    var vh = new VertexHelper();
                    typeof(Graphic).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null).Invoke(g, new object[] { vh });
                    var parts = new List<string>();
                    for (int i = 0; i < vh.currentVertCount; i++) { var v = new UIVertex(); vh.PopulateUIVertex(ref v, i); parts.Add($"({v.position.x:0.#},{v.position.y:0.#}) uv({v.uv0.x:0.###},{v.uv0.y:0.###})"); }
                    var rt = (RectTransform)g.transform;
                    // The layer of #gray drawn with the card's own graphic off: where does the circle land?
                    var card = Find("gray"); var cardGraphic = card.GetComponent<Graphic>(); cardGraphic.enabled = false;
                    var fl = card.GetComponent<ViceFlatten>(); fl.Render();
                    var t = fl.Texture; var copy = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
                    var was = RenderTexture.active; RenderTexture.active = t; copy.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); copy.Apply(); RenderTexture.active = was;
                    File.WriteAllBytes(Path.Combine(Output, "phase7", "layer-gray-circle-only.png"), copy.EncodeToPNG());
                    int minX = 9999, minY = 9999, maxX = -1, maxY = -1;
                    for (int y = 0; y < copy.height; y++) for (int x = 0; x < copy.width; x++) if (copy.GetPixel(x, y).a > .5f) { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
                    UnityEngine.Object.DestroyImmediate(copy); cardGraphic.enabled = true; fl.Render();
                    return $"circle alone in the layer {t.width}×{t.height}: x {minX}..{maxX}, y (from bottom) {minY}..{maxY}; texture {(g as RawImage)?.texture?.width}×{(g as RawImage)?.texture?.height}; " + $"{g.GetType().Name} rect {rt.rect} local {rt.localPosition} pivot {rt.pivot} anchors {rt.anchorMin}-{rt.anchorMax} scale {rt.localScale}; parent {((RectTransform)rt.parent).rect} pivot {((RectTransform)rt.parent).pivot}; verts {string.Join(" ", parts)}; uvRect {(g as RawImage)?.uvRect}";
                });
            if (screen == "Masks")
                Try("Masks: shapes cut hits as in Chrome (outside the shape a point reaches neither the box nor its children)", () =>
                {
                    string Check(string id, float x, float y, bool want)
                    {
                        var box = Find(id); var shape = box.GetComponent<ViceShape>();
                        if (!shape) throw new Exception("no ViceShape on " + id);
                        var r = box.rect;
                        bool got = shape.Inside(x, y, r.width, r.height);
                        if (got != want) throw new Exception($"{id} ({x}, {y}): inside {got}, Chrome {want}");
                        return $"{id} ({x},{y}) {(got ? "in" : "out")}";
                    }
                    var masks = string.Join(", ", new[] { "list", "poly", "round", "ell", "ins", "outer", "inner" }.Select(id => id + ":" + (Find(id).GetComponent<Mask>() ? "stencil" : Find(id).GetComponent<ViceFlatten>() ? "layer" : "none")));
                    if (!Find("fade").GetComponent<ViceFlatten>() || Find("fade").GetComponent<ViceFlatten>().mask == null) throw new Exception("fade: no soft mask layer");
                    var inner = Find("inner");
                    var parts = string.Join(", ", inner.GetComponentsInChildren<Graphic>(true).Select(g => $"{g.name}:{g.GetType().Name} on={g.isActiveAndEnabled} a={g.color.a:0.##} maskable={(g as MaskableGraphic)?.maskable} cull={g.canvasRenderer.cull} depth={g.depth} mat={g.materialForRendering?.shader?.name}/{g.materialForRendering?.GetFloat("_StencilComp")}/{g.materialForRendering?.GetFloat("_Stencil")}"));
                    masks += " | inner: " + parts;
                    return masks + "; " + string.Join("; ", Check("poly", 3, 3, false), Check("poly", 130, 80, true), Check("round", 5, 50, false), Check("round", 80, 80, true),
                        Check("ell", 5, 70, false), Check("ell", 110, 70, true), Check("ins", 15, 70, false), Check("ins", 30, 70, true), Check("list", 2, 2, false), Check("list", 150, 2, true));
                });
            // The live background follows the box: a new size paints a new texture.
            var any = root.GetComponentInChildren<ViceBackground>(true);
            if (any)
                Try($"{screen} #{any.name}: a new size paints the background again", () =>
                {
                    var rt = (RectTransform)any.transform;
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 300);
                    any.SendMessage("Refresh", SendMessageOptions.DontRequireReceiver);
                    int a = any.texture ? any.texture.width : 0;
                    rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 640);
                    any.SendMessage("Refresh", SendMessageOptions.DontRequireReceiver);
                    int b = any.texture ? any.texture.width : 0;
                    if (a != 300 || b != 640) throw new Exception($"texture widths {a}, {b}");
                    return $"texture {a} px → {b} px wide";
                });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // The screen through a camera into a render texture (with a stencil buffer), rows bottom-up.
    static Color32[] Shoot(GameObject root, UnityEngine.SceneManagement.Scene scene, int w, int h)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
        var go = new GameObject("phase7 camera", typeof(Camera));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        var cam = go.GetComponent<Camera>();
        cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.orthographic = true; cam.nearClipPlane = .1f; cam.farClipPlane = 100;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        var canvas = root.GetComponentInChildren<Canvas>(true);
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 10;
        var responsive = root.GetComponent<ViceResponsive>();
        if (responsive) responsive.Simulate(new Vector2(w, h));
        foreach (var l in root.GetComponentsInChildren<ViceLayout>(true).Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)l.transform);
        Canvas.ForceUpdateCanvases();
        foreach (var f in root.GetComponentsInChildren<ViceFlatten>(true))
        {
            f.Render();
            // The layer texture as drawn, for a report on a failed picture.
            var t = f.Texture; var copy = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false);
            var was = RenderTexture.active; RenderTexture.active = t; copy.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); copy.Apply(); RenderTexture.active = was;
            Directory.CreateDirectory(Path.Combine(Output, "phase7"));
            File.WriteAllBytes(Path.Combine(Output, "phase7", "layer-" + f.name + ".png"), copy.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(copy);
        }
        foreach (var t in root.GetComponentsInChildren<ViceTextShadow>(true)) t.Refresh();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, w, h), 0, 0); read.Apply(); RenderTexture.active = previous;
        var px = read.GetPixels32();
        UnityEngine.Object.DestroyImmediate(read); cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go);
        return px;
    }

    // The test pictures as the game imports them: sprites, uncompressed, no mipmaps, bilinear.
    static void Sprites(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType == TextureImporterType.Sprite && importer.textureCompression == TextureImporterCompression.Uncompressed && !importer.mipmapEnabled) continue;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }
    }

    static Texture2D Load(string base64)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(Convert.FromBase64String(base64));
        return t;
    }

    // The box and everything under it drawn into a texture (ViceFlatten's capture), rows from the top like the PNG.
    static Color32[] Draw(RectTransform box, out int w, out int h)
    {
        var flat = box.gameObject.AddComponent<ViceFlatten>();
        try
        {
            flat.Render();
            var rt = flat.Texture;
            w = rt.width; h = rt.height;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            RenderTexture.active = rt; read.ReadPixels(new Rect(0, 0, w, h), 0, 0); read.Apply(); RenderTexture.active = previous;
            var bottomUp = read.GetPixels32();
            // The layer holds premultiplied colours.
            for (int i = 0; i < bottomUp.Length; i++)
            {
                var c = bottomUp[i];
                if (c.a > 0 && c.a < 255) bottomUp[i] = new Color32((byte)Mathf.Min(255, c.r * 255 / c.a), (byte)Mathf.Min(255, c.g * 255 / c.a), (byte)Mathf.Min(255, c.b * 255 / c.a), c.a);
            }
            UnityEngine.Object.DestroyImmediate(read);
            // Texture rows start at the bottom; LoadImage puts the PNG's rows bottom-up too.
            return bottomUp;
        }
        finally
        {
            if (flat.Layer) UnityEngine.Object.DestroyImmediate(flat.Layer.gameObject);
            var group = box.GetComponent<CanvasGroup>();
            UnityEngine.Object.DestroyImmediate(flat);
            if (group) group.alpha = 1;
        }
    }

    static void Try(string name, Func<string> body)
    {
        try { Add(name, true, body()); }
        catch (Exception e) { Add(name, false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
    }
    static void Add(string name, bool ok, string detail) => report.checks.Add(new Check { name = name, ok = ok, detail = detail });
}
