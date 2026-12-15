using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI.Editor
{
    public static partial class ViceUIPrefabBuilder
    {
#pragma warning disable CS0649
        [Serializable] class TextStyle
        {
            public float line,word,left,right,top,bottom,indent,shrink,fitWidth;
            public bool fitHeight;
            public string overflow,space,decoration,transform,align,valign,wordBreak,overflowWrap,hyphens,growX,growY;
            public int lines;
            public bool italic;
        }
        [Serializable] class TextLine { public string text; public float x,w,top,h; }
        [Serializable] class TextLayout { public float baseline; public TextLine[] lines; }
        [Serializable] class LangType { public string lang; public ViceUIFonts.Spec font; public float spacing,line,size; }
        [Serializable] class TextRun
        {
            public int start,end;
            public string tag,color,decoration,transform,field,loc;
            public ViceUIFonts.Spec font;
            public float size,spacing,shift;
        }

        static Color CssColor(string value,Color fallback)
        {
            var m=System.Text.RegularExpressions.Regex.Match(value??"",@"rgba?\(([\d.]+),\s*([\d.]+),\s*([\d.]+)(?:,\s*([\d.]+))?\)");
            if(!m.Success) return fallback;
            float F(int i)=>float.Parse(m.Groups[i].Value,System.Globalization.CultureInfo.InvariantCulture);
            return new Color(F(1)/255f,F(2)/255f,F(3)/255f,m.Groups[4].Success?F(4):1);
        }
#pragma warning restore CS0649

        // Format 0.4 typography (data-type in format 1 and 2 files).
        static void ApplyTypography(Node node,TextMeshProUGUI label,RectTransform box)
        {
            var css=node.typeStyle;
            label.enableAutoSizing=false;
            label.parseCtrlCharacters=false;
            var face=label.font.faceInfo;
            float scale=node.size*face.scale/face.pointSize;
            float natural=face.lineHeight*scale;
            float height=css.line>0?css.line:natural;
            label.lineSpacing=(height-natural)*100/node.size;
            label.wordSpacing=css.word*100/node.size;
            label.verticalAlignment=VerticalAlignmentOptions.Top;
            float inset=(height-(face.ascentLine-face.descentLine)*scale)*.5f;
            label.margin=new Vector4(css.left,css.top+inset,css.right,css.bottom);
            if(css.space=="pre") label.textWrappingMode=TextWrappingModes.PreserveWhitespaceNoWrap;
            if(css.space=="pre-wrap") label.textWrappingMode=TextWrappingModes.PreserveWhitespace;
            if(css.italic) label.fontStyle|=FontStyles.Italic;
            if(css.decoration.Contains("underline")) label.fontStyle|=FontStyles.Underline;
            if(css.decoration.Contains("line-through")) label.fontStyle|=FontStyles.Strikethrough;
            if(css.transform=="uppercase") label.fontStyle|=FontStyles.UpperCase;
            if(css.transform=="lowercase") label.fontStyle|=FontStyles.LowerCase;
            if(css.lines>0)
            {
                var t=label.rectTransform;
                t.anchorMin=Vector2.up;
                t.anchorMax=Vector2.one;
                t.pivot=Vector2.up;
                t.anchoredPosition=Vector2.zero;
                t.sizeDelta=new Vector2(0,css.top+height*css.lines+css.bottom);
            }
            if(css.overflow=="ellipsis") label.overflowMode=TextOverflowModes.Ellipsis;
            if(css.overflow=="clip" && !box.GetComponent<RectMask2D>()) box.gameObject.AddComponent<RectMask2D>();
        }

        static bool IsExact(Node n)=>buildFormat>=3 && n.font!=null && n.font.faces!=null && n.font.faces.Length>0 && n.typeStyle!=null;

        // Format 3: the browser's font chain, size, spacing and line box, without automatic
        // sizing. ViceText keeps these for values, languages and profiles that change later.
        static void ApplyExactText(Node n,TextMeshProUGUI label,RectTransform box,Func<string,bool,TMP_FontAsset> legacy)
        {
            var css=n.typeStyle;
            var faces=new List<ViceText.Face>();
            ViceText.Face FaceFor(ViceUIFonts.Spec spec,string lang)
            {
                var resolved=ViceUIFonts.Resolve(spec,n.id,legacy);
                if(resolved==null) return null;
                return new ViceText.Face{lang=lang,font=resolved.font,bold=resolved.bold,italic=resolved.italic};
            }
            var main=FaceFor(n.font,"");
            if(main==null)
            {
                var fallback=legacy?.Invoke(n.family,n.bold) ?? TMP_Settings.defaultFontAsset;
                if(!fallback) throw new Exception(n.id+": no font for "+string.Join(", ",n.font.families));
                main=new ViceText.Face{lang="",font=fallback,bold=n.font.weight>=600,italic=n.font.style!="normal"};
            }
            faces.Add(main);
            foreach(var v in n.langs??Array.Empty<LangType>())
            {
                if(v.font?.faces==null || v.font.faces.Length==0) continue;
                var face=FaceFor(v.font,v.lang) ?? new ViceText.Face{lang=v.lang,font=main.font,bold=main.bold,italic=main.italic};
                if(!Mathf.Approximately(v.size,n.size)) face.size=v.size;
                if(!Mathf.Approximately(v.spacing,n.spacing)) face.spacing=v.spacing;
                if(!Mathf.Approximately(v.line,css.line)) face.line=v.line;
                faces.Add(face);
            }
            var styles=n.typeStyles?.Length>0?n.typeStyles:new[]{css};
            var sizes=n.sizes?.Length>0?n.sizes:new[]{n.size};
            var spacings=n.spacings?.Length>0?n.spacings:new[]{n.spacing};
            int profiles=Mathf.Max(styles.Length,Mathf.Max(sizes.Length,spacings.Length));
            var boxes=new ViceText.Box[profiles];
            for(int i=0;i<profiles;i++)
            {
                var s=styles[Mathf.Min(i,styles.Length-1)];
                boxes[i]=new ViceText.Box{size=sizes[Mathf.Min(i,sizes.Length-1)],line=s.line,
                    spacing=spacings[Mathf.Min(i,spacings.Length-1)],word=s.word,insets=new Vector4(s.left,s.top,s.right,s.bottom),
                    fitWidth=s.fitWidth,fitHeight=s.fitHeight};
            }
            label.richText=false;
            label.parseCtrlCharacters=false;
            label.enableAutoSizing=false;
            label.fontSizeMin=label.fontSizeMax=n.size;
            label.textWrappingMode=css.space=="nowrap"?TextWrappingModes.NoWrap:
                css.space=="pre"?TextWrappingModes.PreserveWhitespaceNoWrap:
                // pre-wrap keeps spaces but, as in CSS, a wrapped line does not start with them.
                TextWrappingModes.Normal;
            string align=string.IsNullOrEmpty(css.align)?n.align:css.align;
            label.horizontalAlignment=align=="center"?HorizontalAlignmentOptions.Center:
                align=="right"?HorizontalAlignmentOptions.Right:HorizontalAlignmentOptions.Left;
            var lines=FontStyles.Normal;
            if(css.decoration!=null && css.decoration.Contains("underline")) lines|=FontStyles.Underline;
            if(css.decoration!=null && css.decoration.Contains("line-through")) lines|=FontStyles.Strikethrough;
            bool kerning=n.font.kerning!="none";
            label.fontFeatures=kerning
                ?new List<UnityEngine.TextCore.OTL_FeatureTag>{UnityEngine.TextCore.OTL_FeatureTag.kern,UnityEngine.TextCore.OTL_FeatureTag.mark,UnityEngine.TextCore.OTL_FeatureTag.mkmk}
                :new List<UnityEngine.TextCore.OTL_FeatureTag>{UnityEngine.TextCore.OTL_FeatureTag.mark,UnityEngine.TextCore.OTL_FeatureTag.mkmk};
            label.overflowMode=css.overflow=="ellipsis"?TextOverflowModes.Ellipsis:TextOverflowModes.Overflow;
            if(css.overflow=="clip" && !box.GetComponent<RectMask2D>()) box.gameObject.AddComponent<RectMask2D>();
            if(css.lines>0)
            {
                var t=label.rectTransform;
                float height=css.line>0?css.line:n.size*1.2f;
                t.anchorMin=Vector2.up;
                t.anchorMax=Vector2.one;
                t.pivot=Vector2.up;
                t.anchoredPosition=Vector2.zero;
                t.sizeDelta=new Vector2(0,css.top+height*css.lines+css.bottom);
            }
            var parts=new List<ViceText.Run>();
            foreach(var run in n.runs??Array.Empty<TextRun>())
            {
                var resolved=run.font?.faces?.Length>0?ViceUIFonts.Resolve(run.font,n.id,legacy):null;
                var color=CssColor(run.color,n.ink);
                var part=new ViceText.Run{start=run.start,end=run.end,font=resolved?.font??main.font,
                    bold=resolved!=null?resolved.bold:main.bold,italic=resolved!=null?resolved.italic:main.italic,
                    size=run.size/n.size,spacing=(run.spacing-n.spacing)/Mathf.Max(1e-3f,run.size),shift=run.shift/Mathf.Max(1e-3f,run.size),
                    colored=(color-n.ink).maxColorComponent>1e-3f || (n.ink-color).maxColorComponent>1e-3f,color=color,
                    transform=run.transform==css.transform?"":run.transform,field=run.field??"",loc=run.loc??""};
                if(run.decoration!=null && run.decoration.Contains("underline")) part.lines|=FontStyles.Underline;
                if(run.decoration!=null && run.decoration.Contains("line-through")) part.lines|=FontStyles.Strikethrough;
                parts.Add(part);
            }
            var text=label.gameObject.AddComponent<ViceText>();
            if(css.shrink>0 && css.shrink<1) text.Shrink=css.shrink;
            text.SetGrowth(css.growX,css.growY);
            text.Configure(label,faces.ToArray(),boxes,css.transform,css.space,css.valign,css.wordBreak=="break-all",lines,n.text,parts.ToArray());
            foreach(var face in faces) ViceUIFonts.CheckGlyphs(face.font,text.Format(n.text),n.id,string.IsNullOrEmpty(face.lang)?"its text":"its text ("+face.lang+")");
        }

        // Where TMP put each line and its baseline, in CSS pixels from the element's top left.
        public sealed class TextMeasure
        {
            public string id,text,font;
            public float baseline,expectedBaseline;
            public string[] lines,expectedLines;
            public float[] widths,expectedWidths,lefts,expectedLefts;
            public bool truncated;
        }

        public static List<TextMeasure> MeasureTexts(GameObject root,string jsonPath)
        {
            var data=JsonUtility.FromJson<Node>(System.IO.File.ReadAllText(jsonPath));
            var nodes=new Dictionary<string,Node>();
            void Index(Node n){ nodes[n.id]=n; foreach(var c in n.children??Array.Empty<Node>()) Index(c); }
            Index(data);
            var result=new List<TextMeasure>();
            foreach(var vt in root.GetComponentsInChildren<ViceText>(true))
            {
                var label=vt.Label;
                string id=label.name.EndsWith("-text",StringComparison.Ordinal)?label.name.Substring(0,label.name.Length-5):label.name;
                if(!nodes.TryGetValue(id,out var n) || n.textLayout==null) continue;
                label.ForceMeshUpdate(true,true);
                var info=label.textInfo;
                var box=(RectTransform)label.transform.parent;
                var corners=new Vector3[4];
                box.GetWorldCorners(corners);
                Vector2 Local(Vector3 world)
                {
                    var p=box.InverseTransformPoint(world);
                    return new Vector2(p.x-box.rect.xMin,box.rect.yMax-p.y);
                }
                var m=new TextMeasure{id=id,text=label.text,font=label.font.name,truncated=label.isTextTruncated,
                    expectedBaseline=n.textLayout.baseline,
                    expectedLines=n.textLayout.lines.Select(l=>l.text).ToArray(),
                    expectedWidths=n.textLayout.lines.Select(l=>l.w).ToArray(),
                    expectedLefts=n.textLayout.lines.Select(l=>l.x).ToArray()};
                var lines=new List<string>();
                var widths=new List<float>();
                var lefts=new List<float>();
                for(int i=0;i<info.lineCount;i++)
                {
                    var li=info.lineInfo[i];
                    if(li.characterCount==0) continue;
                    var sb=new System.Text.StringBuilder();
                    float left=float.MaxValue,right=float.MinValue;
                    for(int c=li.firstCharacterIndex;c<=li.lastCharacterIndex && c<info.characterCount;c++)
                    {
                        var ch=info.characterInfo[c];
                        if(ch.character==0x200B) continue;
                        sb.Append(ch.character);
                        if(char.IsWhiteSpace(ch.character)) continue;
                        // Advance box: origin to origin plus advance, as the browser's glyph boxes.
                        var a=Local(label.transform.TransformPoint(new Vector3(ch.origin,ch.baseLine,0)));
                        var b=Local(label.transform.TransformPoint(new Vector3(ch.xAdvance,ch.baseLine,0)));
                        left=Mathf.Min(left,a.x);
                        right=Mathf.Max(right,b.x);
                    }
                    lines.Add(System.Text.RegularExpressions.Regex.Replace(sb.ToString(),@"\s+"," ").Trim());
                    widths.Add(right-left);
                    lefts.Add(left);
                    if(i==0) m.baseline=Local(label.transform.TransformPoint(new Vector3(0,li.baseline,0))).y;
                }
                m.lines=lines.ToArray();
                m.widths=widths.ToArray();
                m.lefts=lefts.ToArray();
                result.Add(m);
            }
            return result;
        }
    }
}
