using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ViceEmporium.ViceUI.Editor
{
    static class ViceUIImportMenu
    {
        [MenuItem("Tools/Vice UI/Import compiled screen…", true)]
        static bool CanImport() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Tools/Vice UI/Import compiled screen…")]
        static void Import()
        {
            var source = EditorUtility.OpenFilePanel("Import compiled ViceUI screen", "", "json");
            if (string.IsNullOrEmpty(source)) return;

            try
            {
                var prefab = ViceUIPrefabBuilder.Build(Path.GetFileNameWithoutExtension(source),
                    Path.GetDirectoryName(source), "Assets/ViceUI/Generated");
                Selection.activeObject = prefab;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }
    }
}
