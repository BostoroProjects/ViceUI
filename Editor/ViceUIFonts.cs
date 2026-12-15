using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace ViceEmporium.ViceUI.Editor
{
    // One reported font problem. Codes: VUI050 font file not in the project, VUI051 family
    // without @font-face or registration, VUI052 synthesized weight or slope, VUI053 a
    // character no font of the chain has, VUI054 new chain asset.
    public sealed class ViceFontIssue
    {
        public string code,id,family,message;
        public bool error;
        public override string ToString()=>$"{code} {(error?"error":"warning")} {id}: {message}";
    }

    public static class ViceUIFonts
    {
#pragma warning disable CS0649
        [Serializable] public class Face
        {
            public string family,file,asset,postScript,familyName,styleName,style;
            public float[] weight;
            public bool system,generic,synthBold,synthItalic;
        }
        [Serializable] public class Spec
        {
            public string[] families;
            public float weight=400;
            public string style="normal";
            public Face[] faces;
            public string missing,kerning;
        }
#pragma warning restore CS0649

        public sealed class Resolved
        {
            public TMP_FontAsset font;
            public bool bold,italic;
            public TMP_FontAsset[] chain;
        }

        static readonly Dictionary<string,TMP_FontAsset> assets=new Dictionary<string,TMP_FontAsset>();
        public static readonly List<ViceFontIssue> Issues=new List<ViceFontIssue>();

        public static void Begin(){ assets.Clear(); Issues.Clear(); }

        static void Report(string code,bool error,string id,string family,string message)
        {
            if(Issues.Any(i=>i.code==code && i.family==family && i.message==message)) return;
            var issue=new ViceFontIssue{code=code,error=error,id=id,family=family,message=message};
            Issues.Add(issue);
            if(error) Debug.LogError("[ViceUI] "+issue);
            else Debug.LogWarning("[ViceUI] "+issue);
        }

        // The TMP font for a node's font chain. The first face draws the text; the others are
        // its fallbacks, in CSS order. Returns null when the first face cannot be found.
        public static Resolved Resolve(Spec spec,string id,Func<string,bool,TMP_FontAsset> legacy)
        {
            var settings=ViceUIFontSettings.Find();
            var chain=new List<TMP_FontAsset>();
            bool bold=false,italic=false;
            for(int i=0;i<spec.faces.Length;i++)
            {
                var face=spec.faces[i];
                var asset=FaceAsset(face,spec,settings,id,legacy,i==0);
                if(!asset) continue;
                if(chain.Count==0)
                {
                    bold=face.synthBold;
                    italic=face.synthItalic;
                    if(face.synthBold) Report("VUI052",false,id,face.family,$"\"{face.family}\" has no face for weight {spec.weight}; TMP synthesizes bold");
                    if(face.synthItalic) Report("VUI052",false,id,face.family,$"\"{face.family}\" has no italic face; TMP slants it");
                }
                if(!chain.Contains(asset)) chain.Add(asset);
            }
            if(chain.Count==0) return null;
            return new Resolved{font=ChainAsset(chain,settings,id),bold=bold,italic=italic,chain=chain.ToArray()};
        }

        static TMP_FontAsset FaceAsset(Face face,Spec spec,ViceUIFontSettings settings,string id,Func<string,bool,TMP_FontAsset> legacy,bool primary)
        {
            bool wantItalic=face.style!=null && face.style!="normal" || spec.style!="normal";
            int weight=Mathf.RoundToInt(spec.weight);
            var entry=settings?.fonts?.Where(e=>string.Equals(e.family?.Trim(),face.family,StringComparison.OrdinalIgnoreCase)
                && (e.weight==0 || e.weight==weight) && e.italic==wantItalic).OrderByDescending(e=>e.weight).FirstOrDefault();
            if(entry!=null)
            {
                if(entry.asset) return entry.asset;
                if(entry.file) return FontAsset(entry.file,settings);
            }
            if(face.system)
            {
                // Chrome used a system font here. The project resolver, then TMP's default font,
                // stands in for it, and the substitution is reported.
                if(!primary) return null;
                var fallback=legacy?.Invoke(face.family,spec.weight>=600);
                string by="the project's font resolver";
                if(!fallback){ fallback=TMP_Settings.defaultFontAsset; by="TMP's default font"; }
                if(fallback)
                {
                    Report("VUI051",false,id,face.family,$"\"{face.family}\" has no @font-face or entry in ViceUI font settings; {by} gives {fallback.name}");
                    return fallback;
                }
                Report("VUI051",true,id,face.family,$"\"{face.family}\" has no @font-face, no entry in ViceUI font settings and no TMP default font");
                return null;
            }
            var file=FindFont(face,id);
            if(!file) return primary?legacy?.Invoke(face.family,spec.weight>=600):null;
            return FontAsset(file,settings);
        }

        // The font file: the exported project path, else a unique file with the same name.
        static Font FindFont(Face face,string id)
        {
            if(!string.IsNullOrEmpty(face.asset))
            {
                var direct=AssetDatabase.LoadAssetAtPath<Font>(face.asset);
                if(direct) return direct;
            }
            if(string.IsNullOrEmpty(face.file))
            {
                Report("VUI050",true,id,face.family,$"\"{face.family}\" has no font file");
                return null;
            }
            var found=AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(face.file)+" t:Font")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p=>string.Equals(Path.GetFileName(p),face.file,StringComparison.OrdinalIgnoreCase)).OrderBy(p=>p).ToArray();
            if(found.Length==0)
            {
                Report("VUI050",true,id,face.family,$"{face.file} for \"{face.family}\" is not in the project. Copy it under Assets");
                return null;
            }
            if(found.Length>1)
                Report("VUI050",false,id,face.family,$"{face.file} is in the project {found.Length} times; using {found[0]}. Set the path in ViceUI font settings to choose another");
            return AssetDatabase.LoadAssetAtPath<Font>(found[0]);
        }

        // A dynamic TMP font asset made from this file: an existing one when the project has it,
        // else a new one in the settings folder.
        public static TMP_FontAsset FontAsset(Font file,ViceUIFontSettings settings=null)
        {
            string key=AssetDatabase.GetAssetPath(file);
            if(assets.TryGetValue(key,out var cached) && cached) return cached;
            settings??=ViceUIFontSettings.Find();
            string folder=settings?settings.folder.TrimEnd('/'):"Assets/ViceUI/Fonts";
            var candidates=AssetDatabase.FindAssets("t:TMP_FontAsset").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>)
                .Where(a=>a && a.sourceFontFile==file && (a.fallbackFontAssetTable==null || a.fallbackFontAssetTable.Count==0) && !a.name.Contains(" + "))
                .OrderByDescending(a=>AssetDatabase.GetAssetPath(a).StartsWith(folder+"/",StringComparison.Ordinal))
                .ThenByDescending(a=>a.name.StartsWith("ViceUI",StringComparison.Ordinal))
                .ThenBy(a=>AssetDatabase.GetAssetPath(a)).ToArray();
            var font=candidates.FirstOrDefault(a=>a.atlasPopulationMode==AtlasPopulationMode.Dynamic) ?? candidates.FirstOrDefault();
            if(!font) font=Create(file,null,"ViceUI "+Name(file),settings,folder);
            assets[key]=font;
            return font;
        }

        // Chains of more than one font share no fallback table with other chains: each gets its
        // own dynamic asset built from the first font, with the rest as its fallbacks.
        static TMP_FontAsset ChainAsset(List<TMP_FontAsset> chain,ViceUIFontSettings settings,string id)
        {
            if(chain.Count==1) return chain[0];
            string key=string.Join("|",chain.Select(a=>AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(a))));
            if(assets.TryGetValue(key,out var cached) && cached) return cached;
            var source=chain[0].sourceFontFile;
            string folder=settings?settings.folder.TrimEnd('/'):"Assets/ViceUI/Fonts";
            string name="ViceUI "+string.Join(" + ",chain.Select(a=>a.sourceFontFile?Name(a.sourceFontFile):a.name));
            var path=folder+"/"+name+".asset";
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if(!font)
            {
                if(!source)
                {
                    Report("VUI054",false,id,chain[0].name,$"{chain[0].name} has no source font; its own fallback table is used");
                    return chain[0];
                }
                font=Create(source,chain[0],name,settings,folder);
                Report("VUI054",false,id,chain[0].name,$"created {path} for the chain {string.Join(", ",chain.Select(a=>a.name))}");
            }
            var rest=chain.Skip(1).ToList();
            if(font.fallbackFontAssetTable==null || !font.fallbackFontAssetTable.SequenceEqual(rest))
            {
                font.fallbackFontAssetTable=rest;
                EditorUtility.SetDirty(font);
                AssetDatabase.SaveAssetIfDirty(font);
            }
            assets[key]=font;
            return font;
        }

        static string Name(Font file)=>Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(file));

        static TMP_FontAsset Create(Font source,TMP_FontAsset like,string name,ViceUIFontSettings settings,string folder)
        {
            Directory.CreateDirectory(folder);
            if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.Refresh();
            int sampling=like?Mathf.RoundToInt(like.faceInfo.pointSize):settings?settings.samplingPointSize:64;
            int padding=like?like.atlasPadding:settings?settings.padding:6;
            int atlas=like?like.atlasWidth:settings?settings.atlasSize:1024;
            var mode=like?like.atlasRenderMode:settings?settings.renderMode:GlyphRenderMode.SDFAA;
            var font=TMP_FontAsset.CreateFontAsset(source,sampling,padding,mode,atlas,atlas);
            if(!font) throw new Exception("Cannot build a TMP font asset from "+AssetDatabase.GetAssetPath(source));
            font.name=name;
            string path=folder+"/"+name+".asset";
            AssetDatabase.CreateAsset(font,path);
            font.atlasTexture.name=name+" Atlas";
            font.material.name=name+" Material";
            AssetDatabase.AddObjectToAsset(font.atlasTexture,font);
            AssetDatabase.AddObjectToAsset(font.material,font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssetIfDirty(font);
            return font;
        }

        // Characters of this text that neither the font nor its fallbacks can draw.
        public static string MissingCharacters(TMP_FontAsset font,string text)=>string.Concat(Missing(font,text));

        static List<string> Missing(TMP_FontAsset font,string text)
        {
            if(!font || string.IsNullOrEmpty(text)) return new List<string>();
            var missing=new List<string>();
            for(int i=0;i<text.Length;i++)
            {
                uint cp=text[i];
                string ch=text[i].ToString();
                if(char.IsHighSurrogate(text[i]) && i+1<text.Length){ cp=(uint)char.ConvertToUtf32(text[i],text[i+1]); ch=text.Substring(i,2); i++; }
                if(cp=='\n' || cp=='\r' || cp=='\t' || cp==0x200B || cp==0xAD) continue;
                if(missing.Contains(ch)) continue;
                if(TMP_FontAssetUtilities.GetCharacterFromFontAsset(cp,font,true,FontStyles.Normal,FontWeight.Regular,out _)==null)
                    missing.Add(ch);
            }
            return missing;
        }

        public static void CheckGlyphs(TMP_FontAsset font,string text,string id,string what)
        {
            var missing=Missing(font,text);
            if(missing.Count>0)
                Report("VUI053",true,id,font.name,$"{font.name} and its fallbacks have no {string.Join(" ",missing.Select(c=>$"'{c}' U+{char.ConvertToUtf32(c,0):X4}"))} in {what}");
        }
    }
}
