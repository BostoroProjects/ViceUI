using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using ViceEmporium.ViceUI;
using ViceEmporium.ViceUI.Editor;

static class ViceBasicCheck
{
    static void CheckRefresh(GameObject prefab)
    {
        var view = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var list = view.GetComponentsInChildren<ViceList>().Single(l => l.Id == "entries");
            var refresh = view.GetComponentsInChildren<Button>().Single(b => b.name == "refresh");
            if (list.Capacity != 2 || !refresh.IsInteractable()) throw new Exception("Expected two rows and an enabled refresh button");
            list.Keyed = true;
            void Bind(params string[] keys) => list.Bind(keys, key => key, (row, key) => row.Text("title", "Item " + key));
            Bind("alpha", "beta");
            var beta = list[1];
            var next = new[] { "beta", "gamma", "alpha" };
            int clicks = 0;
            refresh.onClick.AddListener(() => { clicks++; Bind(next); });
            refresh.onClick.Invoke();
            if (clicks != 1 || list.Count != 3 || list.Capacity != 3 || list[0] != beta)
                throw new Exception("Refresh did not reorder and grow the keyed list");
            for (int i = 0; i < next.Length; i++)
            {
                string key = next[i];
                var label = list[i]["title"].text;
                if (!list[i].gameObject.activeSelf || list[i].Id != key || !label || !label.text.Contains("Item " + key))
                    throw new Exception($"Unexpected visible row {i}: {list[i].Id} / {label?.text}");
            }
            Bind("beta");
            if (list.Count != 1 || list[0] != beta || list.Capacity != 3 ||
                list[1].gameObject.activeSelf || list[2].gameObject.activeSelf)
                throw new Exception("Shrinking a list lost its surviving row or pool");
        }
        finally { UnityEngine.Object.DestroyImmediate(view); }
    }

    public static void Run()
    {
        try
        {
            if (Directory.Exists("Assets/ViceEmporium")) throw new Exception("Project resources present");
            var prefab = ViceUIPrefabBuilder.Build("Basic", "Input", "Assets/Generated");
            CheckRefresh(prefab);
            File.WriteAllText("basic-result.txt", "OK " + Application.unityVersion + " two rows, refresh callback, keyed reorder, grow and shrink, no game assets");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            File.WriteAllText("basic-result.txt", e.ToString());
            EditorApplication.Exit(1);
        }
    }
}
