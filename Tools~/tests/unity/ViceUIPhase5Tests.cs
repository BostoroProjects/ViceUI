using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ViceEmporium.ViceUI;
using ViceEmporium.ViceUI.Editor;

// Phase 5 acceptance of plain HTML (Edit Mode, batch mode):
//   Unity -batchmode -projectPath <this> -executeMethod ViceUIPhase5Tests.Run -logFile Logs/run.log
// Plain.html is the shop example of the task with one binding key (data-field="price" on the price) and no ids
// besides the two buttons; PlainTwo.html is the same page with a second card added in HTML only and a breakpoint a
// game window can reach. Both are compiled by Chrome (Tools~/viceui.mjs) into Input/. Checks: the prefab is built
// with generated names, the price is changed from C#, the buy button reacts to hover and press with the colours and
// pose of button:hover, the @media profile switches with the window width and back, the second card works.
// Results: Output/phase5-results.json. Exits by itself.
static class ViceUIPhase5Tests
{
    const string Generated = "Assets/ViceUI/Generated";
    const string Output = "Output";

    [Serializable] class Check { public string name, detail; public bool ok; }
    [Serializable] class Report { public string unity, package, packageSource, started, finished; public List<Check> checks = new List<Check>(); public bool ok; }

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
            started = DateTime.Now.ToString("s"),
        };
        try { Plain(); Second(); }
        catch (Exception e) { Add("run", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        report.ok = report.checks.All(c => c.ok);
        report.finished = DateTime.Now.ToString("s");
        File.WriteAllText(Path.Combine(Output, "phase5-results.json"), JsonUtility.ToJson(report, true));
        EditorApplication.Exit(report.ok ? 0 : 1);
    }

    static Transform Find(GameObject root, string id) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == id)
        ?? throw new Exception("no object " + id);

    static string Visible(GameObject root, string id)
    {
        var label = Find(root, id).GetComponentsInChildren<TMP_Text>(true).First();
        label.ForceMeshUpdate();
        return label.GetParsedText();
    }

    static void Plain()
    {
        GameObject prefab = null;
        Try("build Plain.html: no ids in the markup, generated names in Unity", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("Plain", "Input", Generated, Legacy);
            var names = new[] { "main", "main.header", "main.header.h1", "close", "main.section", "main.section.article", "main.section.article.h2", "main.section.article.p", "buy" };
            foreach (var n in names) Find(prefab, n);
            if (!Find(prefab, "buy").GetComponentInChildren<ViceButton>(true) || !Find(prefab, "close").GetComponentInChildren<ViceButton>(true))
                throw new Exception("buttons are not ViceButton");
            if (!Find(prefab, "main.header").GetComponent<ViceLayout>()) throw new Exception("header is not a live row (recognised flex)");
            return AssetDatabase.GetAssetPath(prefab) + ": " + string.Join(", ", names);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Try("price from C#: bindings.Text(\"price\", \"1 500\") changes the bold part of «Цена 120 монет»", () =>
            {
                var bindings = root.GetComponent<ViceBindings>() ?? throw new Exception("no page bindings");
                var before = Visible(root, "main.section.article.p");
                if (before != "Цена 120 монет") throw new Exception("compiled text: " + before);
                bindings.Text("price", "1 500");
                var after = Visible(root, "main.section.article.p");
                if (after != "Цена 1 500 монет") throw new Exception("after: " + after);
                var label = Find(root, "main.section.article.p").GetComponentsInChildren<TMP_Text>(true).First();
                if (!label.text.Contains("1 500")) throw new Exception("rich text lost the value: " + label.text);
                bindings.Text("price", "120");
                return before + " → " + after + " → " + Visible(root, "main.section.article.p");
            });
            Try("hover and press on buy: background #b32a78 and translateY(-2px) from button:hover, back on exit", () =>
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(go, scene);
                var button = Find(root, "buy").GetComponentInChildren<ViceButton>(true);
                var raw = button.targetGraphic as RawImage ?? throw new Exception("buy draws no atlas tile");
                var affine = new SerializedObject(button).FindProperty("affine").objectReferenceValue as ViceTransform
                    ?? throw new Exception("buy has no transform for translateY");
                string State() => $"uv {raw.uvRect.x:0.####},{raw.uvRect.y:0.####} ty {affine.Current.ty:0.##}";
                var ev = new PointerEventData(go.GetComponent<EventSystem>()) { button = PointerEventData.InputButton.Left };
                var rest = State(); var restUv = raw.uvRect; var restTy = affine.Current.ty;
                button.OnPointerEnter(ev);
                var hover = State(); var hoverUv = raw.uvRect; var hoverTy = affine.Current.ty;
                button.OnPointerDown(ev);
                var pressed = State();
                button.OnPointerUp(ev);
                button.OnPointerExit(ev);
                var back = State();
                var looks = new SerializedObject(button).FindProperty("looks");
                string Look(int i) { var l = looks.GetArrayElementAtIndex(i); var bg = l.FindPropertyRelative("bg").colorValue; return "#" + ColorUtility.ToHtmlStringRGB(bg) + " ty " + l.FindPropertyRelative("pose").FindPropertyRelative("ty").floatValue; }
                var exported = Look(0) + " / hover " + Look(1);
                var hoverLook = looks.GetArrayElementAtIndex(1);
                if (ColorUtility.ToHtmlStringRGB(hoverLook.FindPropertyRelative("bg").colorValue) != "B32A78" ||
                    Mathf.Abs(Mathf.Abs(hoverLook.FindPropertyRelative("pose").FindPropertyRelative("ty").floatValue) - 2) > .01f)
                    throw new Exception("hover look exported as " + Look(1));
                if (hoverUv == restUv) throw new Exception("hover shows the rest tile: " + rest + " / " + hover);
                if (Mathf.Abs(Mathf.Abs(hoverTy - restTy) - 2) > .01f) throw new Exception("hover moved by " + (hoverTy - restTy) + " instead of 2 px: " + rest + " / " + hover);
                if (back != rest) throw new Exception("not back after exit: " + rest + " / " + back);
                return $"looks {exported}; rest {rest}, hover {hover}, pressed {pressed}, after exit {back}";
            });
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void Second()
    {
        GameObject prefab = null;
        Try("a second card added in HTML only (PlainTwo.html): two cards, two buy buttons, two price keys", () =>
        {
            prefab = ViceUIPrefabBuilder.Build("PlainTwo", "Input", Generated, Legacy);
            foreach (var n in new[] { "main.section.article", "main.section.article-2", "buy", "buy2", "main.section.article-2.p" }) Find(prefab, n);
            return "built " + AssetDatabase.GetAssetPath(prefab);
        });
        if (!prefab) return;
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Try("second card's price from C# leaves the first one as it is", () =>
            {
                var bindings = root.GetComponent<ViceBindings>();
                bindings.Text("price2", "95");
                var a = Visible(root, "main.section.article.p"); var b = Visible(root, "main.section.article-2.p");
                if (a != "Цена 120 монет" || b != "Цена 95 монет") throw new Exception(a + " | " + b);
                return a + " | " + b;
            });
            Try("window width: @media (max-width:1600px) applies at 1000×1080 (card moves, gap 40px) and switches back at 1920×1080", () =>
            {
                var responsive = root.GetComponent<ViceResponsive>() ?? throw new Exception("no ViceResponsive");
                var card = (RectTransform)Find(root, "main.section.article-2");
                var m1 = responsive.Simulate(new Vector2(1920, 1080)); Canvas.ForceUpdateCanvases();
                var wide = card.anchoredPosition;
                var m2 = responsive.Simulate(new Vector2(1000, 1080)); Canvas.ForceUpdateCanvases();
                var narrow = card.anchoredPosition;
                var m3 = responsive.Simulate(new Vector2(1920, 1080)); Canvas.ForceUpdateCanvases();
                var back = card.anchoredPosition;
                if (m1.profile != 0 || m2.profile != 1 || m3.profile != 0) throw new Exception($"profiles {m1.profile} {m2.profile} {m3.profile}");
                if ((wide - narrow).magnitude < 1) throw new Exception("card did not move: " + wide + " " + narrow);
                if ((wide - back).magnitude > .01f) throw new Exception("not restored: " + wide + " → " + back);
                return $"profile {m1.profile} {wide} → profile {m2.profile} (viewport {m2.viewport}) {narrow} → profile {m3.profile} {back}";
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
