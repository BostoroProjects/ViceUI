using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ViceEmporium.ViceUI.Editor
{
    // Project settings for fonts. Create one with Tools → Vice UI → Font settings. Without it
    // ViceUI finds each @font-face file by its file name and keeps generated TMP font assets
    // in Assets/ViceUI/Fonts.
    public sealed class ViceUIFontSettings : ScriptableObject
    {
        [Serializable] public class Entry
        {
            [Tooltip("CSS family name, compared without case.")] public string family;
            [Tooltip("CSS weight 1–1000; 0 matches every weight.")] public int weight;
            public bool italic;
            [Tooltip("Use this TMP font asset as is.")] public TMP_FontAsset asset;
            [Tooltip("Or build a TMP font asset from this font file.")] public Font file;
        }
        [Tooltip("Folder for TMP font assets that ViceUI creates.")] public string folder="Assets/ViceUI/Fonts";
        public int samplingPointSize=64;
        public int padding=6;
        public int atlasSize=1024;
        public GlyphRenderMode renderMode=GlyphRenderMode.SDFAA;
        [Tooltip("Families without a usable @font-face, or faces to replace.")] public Entry[] fonts=Array.Empty<Entry>();

        public static ViceUIFontSettings Find()
        {
            var guid=AssetDatabase.FindAssets("t:"+nameof(ViceUIFontSettings)).OrderBy(g=>AssetDatabase.GUIDToAssetPath(g)).FirstOrDefault();
            return guid==null?null:AssetDatabase.LoadAssetAtPath<ViceUIFontSettings>(AssetDatabase.GUIDToAssetPath(guid));
        }

        [MenuItem("Tools/Vice UI/Font settings")]
        static void Open()
        {
            var settings=Find();
            if(!settings)
            {
                Directory.CreateDirectory("Assets/ViceUI");
                settings=CreateInstance<ViceUIFontSettings>();
                AssetDatabase.CreateAsset(settings,"Assets/ViceUI/ViceUIFontSettings.asset");
            }
            Selection.activeObject=settings;
        }
    }

}
