using System;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // CSS text on a TextMesh Pro label: the font chain for each language, the CSS line box and
    // baseline, text-transform, white-space and word-break for values bound at runtime, and
    // escaping so a bound value is never read as TMP markup.
    [DisallowMultipleComponent,ExecuteAlways]
    public sealed class ViceText : MonoBehaviour
    {
        [Serializable] public class Face
        {
            public string lang;
            public TMP_FontAsset font;
            // Chrome synthesizes these because the face lacks the weight or the slope.
            public bool bold,italic;
            // Values that this language changes; NaN keeps the profile value.
            public float size=float.NaN,line=float.NaN,spacing=float.NaN;
        }
        [Serializable] public class Box
        {
            public float size,line,spacing,word;
            // Padding plus border: left, top, right, bottom.
            public Vector4 insets;
            // A box sized by its text: the widest it may grow to (the available width in CSS),
            // 0 for a fixed width; and whether its height follows the lines.
            public float fitWidth;
            public bool fitHeight;
        }

        // A styled stretch of the text (span, strong, em, u, s, small, sub, sup), in characters
        // of the processed source. Sizes, spacing and offsets are relative to the label's own,
        // so @media profiles scale them as CSS does.
        [Serializable] public class Run
        {
            public int start,end;
            public TMP_FontAsset font;
            public bool bold,italic;
            public float size=1,spacing,shift;
            public bool colored;
            public Color color;
            public FontStyles lines;
            public string transform="",field="",loc="";
        }

        [SerializeField] TMP_Text label;
        [SerializeField] Run[] runs=Array.Empty<Run>();
        [SerializeField] Face[] faces=Array.Empty<Face>();
        [SerializeField] Box[] boxes=Array.Empty<Box>();
        [SerializeField] string textTransform="none";
        [SerializeField] string whiteSpace="normal";
        [SerializeField] string verticalAlign="top";
        [SerializeField] bool breakAll;
        // data-shrink: the smallest size, as a ratio, TMP may use when a value does not fit.
        [SerializeField] float shrink=1;
        [SerializeField] FontStyles decoration;
        [SerializeField] string source="";
        // Edges that move when the box follows its text: left, right or both; up, down or both.
        [SerializeField] string growX="right",growY="down";
        // Serialized so that rows cloned at run time keep the profile and language of their template.
        [SerializeField] int profile;
        [SerializeField] string language="";

        public TMP_Text Label=>label;
        public string Source=>source;
        public string Language=>language;
        public int Profile=>profile;
        public string TextTransform=>textTransform;
        public string WhiteSpace=>whiteSpace;
        public float Shrink { get=>shrink; set { shrink=Mathf.Clamp(value,.01f,1); Apply(); FitShrink(); } }

        // Whether the value needs more room than its box has, as CSS sees it: a line wider than
        // the box when lines do not wrap, or more lines than the box height holds. Glyphs that
        // reach a little past a tight line box (TMP's isTextOverflowing) are not overflow, as in
        // the browser; an ellipsis or a clip is the box's own answer.
        public bool Overflows
        {
            get
            {
                var b=CurrentBox;
                if(!label || b==null || label.overflowMode==TextOverflowModes.Ellipsis) return false;
                label.ForceMeshUpdate();
                var r=label.rectTransform.rect;
                bool wraps=label.textWrappingMode==TextWrappingModes.Normal || label.textWrappingMode==TextWrappingModes.PreserveWhitespace;
                // data-shrink: the value overflows only if it does not fit at the smallest size allowed.
                if(label.enableAutoSizing)
                    return wraps ? label.isTextOverflowing && label.fontSize<=label.fontSizeMin+.01f : WidthAt(label.fontSizeMin)>r.width+1;
                if(!wraps && PreferredWidth()>r.width+1) return true;
                int lines=Mathf.Max(1,label.textInfo.lineCount);
                float room=r.height-b.insets.y-b.insets.w;
                int fit=Mathf.Max(1,Mathf.FloorToInt((room+1)/Mathf.Max(1e-3f,lineBox)));
                return lines>fit && !b.fitHeight;
            }
        }

        float WidthAt(float size)
        {
            bool auto=label.enableAutoSizing;
            float current=label.fontSize;
            label.enableAutoSizing=false;
            label.fontSize=size;
            float width=PreferredWidth();
            label.fontSize=current;
            label.enableAutoSizing=auto;
            return width;
        }

        // Which edges of a box sized by its text move (from where Chrome grew it).
        public void SetGrowth(string horizontal,string vertical)
        {
            growX=string.IsNullOrEmpty(horizontal)?"right":horizontal;
            growY=string.IsNullOrEmpty(vertical)?"down":vertical;
            if(label) ShowText();
        }

        public void Configure(TMP_Text target,Face[] fonts,Box[] profiles,string transformValue,string space,
            string valign,bool breakEverywhere,FontStyles lines,string text,Run[] parts=null)
        {
            label=target;
            faces=fonts;
            boxes=profiles;
            textTransform=transformValue??"none";
            whiteSpace=space??"normal";
            verticalAlign=valign??"top";
            breakAll=breakEverywhere;
            decoration=lines;
            source=text??"";
            runs=parts??Array.Empty<Run>();
            label.richText=runs.Length>0;
            Register();
            Apply();
            Show();
        }

        public bool Rich=>runs!=null && runs.Length>0;
        public Run[] Runs=>runs;

        void OnEnable()
        {
            Register();
            ViceSrgbSurface.RegisterLegacy(this);
        }

        // TMP finds the fonts of <font="…"> tags through MaterialReferenceManager.
        void Register()
        {
            if(runs==null) return;
            foreach(var run in runs)
            {
                if(!run.font || MaterialReferenceManager.TryGetFontAsset(run.font.hashCode,out _)) continue;
                // Fonts built from the same file can share a material hash; the font itself is
                // registered before TMP adds the material.
                try { MaterialReferenceManager.AddFontAsset(run.font); }
                catch(ArgumentException) { }
            }
        }

        // The value as CSS would draw it: white-space processing, text-transform, break-all
        // opportunities and, for rich labels, markup escaping. A whole value replaces the
        // formatted parts.
        public void Set(string value)
        {
            source=Collapse(value??"",whiteSpace);
            if(runs!=null && runs.Length>0)
            {
                runs=Array.Empty<Run>();
                label.richText=false;
            }
            Show();
        }

        // A bound part of a formatted text (data-field or data-loc on an inline element).
        public bool SetPart(string key,string value)
        {
            if(runs==null || string.IsNullOrEmpty(key)) return false;
            int index=0;
            while(index<runs.Length && runs[index].field!=key && runs[index].loc!=key) index++;
            if(index==runs.Length) return false;
            var run=runs[index];
            string text=Collapse(value??"",whiteSpace);
            int delta=text.Length-(run.end-run.start);
            source=source.Substring(0,run.start)+text+source.Substring(run.end);
            run.end+=delta;
            // Runs follow DOM order. An emptied field and its successor can share a start;
            // updating the successor must not move the empty field past it.
            for(int i=index+1;i<runs.Length;i++)
            {
                runs[i].start+=delta;
                runs[i].end+=delta;
            }
            Show();
            return true;
        }

        // CSS sizes of the text box (content plus padding and border) for flex items with
        // width or height auto, so a longer value moves its neighbours as in the browser.
        public float PreferredWidth()
        {
            if(!label) return 0;
            var m=label.margin;
            // TMP adds only positive margins to its preferred size.
            return label.GetPreferredValues(1e6f,1e6f).x-Mathf.Max(0,m.x)-Mathf.Max(0,m.z)+m.x+m.z;
        }

        // CSS min-content: the widest unbreakable piece of the text (its longest word) plus padding and border.
        public float MinContentWidth()
        {
            if(!label) return 0;
            var m=label.margin;
            float widest=0;
            foreach(var word in (label.text??"").Split(new[]{' ','\n','\t','\u200B'},System.StringSplitOptions.RemoveEmptyEntries))
                widest=Mathf.Max(widest,label.GetPreferredValues(word,1e6f,1e6f).x);
            // TMP adds only positive margins to its preferred size.
            return widest-Mathf.Max(0,m.x)-Mathf.Max(0,m.z)+m.x+m.z;
        }

        public float PreferredHeight(float width)
        {
            var face=CurrentFace;
            var box=CurrentBox;
            if(!label || face==null || !face.font || box==null) return 0;
            float size=float.IsNaN(face.size)?box.size:face.size;
            float line=float.IsNaN(face.line)?box.line:face.line;
            Metrics(face.font,size,out float asc,out float desc,out _);
            CssBaseline(face.font,size,line,out float height);
            var m=label.margin;
            float text=label.GetPreferredValues(Mathf.Max(1,width-m.x-m.z),1e6f).y-Mathf.Max(0,m.y)-Mathf.Max(0,m.w);
            int lines=string.IsNullOrEmpty(label.text)?1:Mathf.Max(1,Mathf.RoundToInt((text-asc-desc)/Mathf.Max(1e-3f,height))+1);
            float first=height;
            if(!(line>0) && !string.IsNullOrEmpty(label.text))
            {
                label.ForceMeshUpdate();
                if(label.textInfo.lineCount>0)
                {
                    float b=CssBaseline(face.font,size,0,out _),top=b,bottom=height-b;
                    UniteLine(label.textInfo,0,face.font,size,ref top,ref bottom);
                    first=top+bottom;
                }
            }
            return box.insets.y+box.insets.w+first+(lines-1)*height;
        }

        // line-height: normal unites the metrics of every font that draws glyphs on a line
        // (Blink adds the fallback fonts' ascent and descent to the line box).
        static void UniteLine(TMP_TextInfo info,int line,TMP_FontAsset primary,float size,ref float top,ref float bottom)
        {
            var li=info.lineInfo[line];
            var seen=new System.Collections.Generic.HashSet<TMP_FontAsset>{primary};
            for(int c=li.firstCharacterIndex;c<=li.lastCharacterIndex && c<info.characterCount;c++)
            {
                var font=info.characterInfo[c].fontAsset;
                if(!font || !seen.Add(font)) continue;
                float b=CssBaseline(font,size,0,out float h);
                top=Mathf.Max(top,b);
                bottom=Mathf.Max(bottom,h-b);
            }
        }

        // A label inside a ViceLayout item: the container lays its items out again.
        void Relayout()
        {
            var item=label.transform.parent;
            if(item && item.parent && item.parent.TryGetComponent<ViceLayout>(out var layout))
                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild((RectTransform)layout.transform);
        }

        void Show()
        {
            if(!label) return;
            ShowText();
            Relayout();
        }

        void ShowText()
        {
            ShowRaw();
            FitBox();
            FitShrink();
            Settle();
        }

        // data-shrink lets TMP reduce the size only when the value does not fit at the CSS size. A value
        // that Chrome fits exactly may be a fraction of a pixel wider in TMP: it keeps the CSS size and,
        // as in Chrome, may touch the edge of its box.
        void FitShrink()
        {
            var face=CurrentFace;
            var box=CurrentBox;
            if(!label || shrink>=1 || face==null || box==null) return;
            label.enableAutoSizing=false;
            label.fontSize=float.IsNaN(face.size)?box.size:face.size;
            var r=label.rectTransform.rect;
            bool wraps=label.textWrappingMode==TextWrappingModes.Normal || label.textWrappingMode==TextWrappingModes.PreserveWhitespace;
            bool over=!string.IsNullOrEmpty(label.text) && (wraps ? PreferredHeight(r.width)>r.height+1f : PreferredWidth()>r.width+1f);
            label.enableAutoSizing=over;
        }

        // A box that CSS sizes by its text (an absolutely positioned label without a width, a
        // flex item in a fixed screen) takes the width and height of the current text, as the
        // browser would; a live container (ViceLayout) sizes its own items.
        void FitBox()
        {
            var b=CurrentBox;
            if(!label || b==null || b.fitWidth<=0 && !b.fitHeight) return;
            if(!(label.transform.parent is RectTransform box) || box.parent && box.parent.GetComponent<ViceLayout>()) return;
            if(b.fitWidth>0)
            {
                label.margin=baseMargin;
                // A hair more than the line needs: TMP wraps a line that only just fits.
                Resize(box,0,Mathf.Min(PreferredWidth()+.01f,b.fitWidth),growX=="left"?-1:growX=="both"?0:1);
            }
            if(b.fitHeight) Resize(box,1,PreferredHeight(box.rect.width),growY=="up"?1:growY=="both"?0:-1);
        }

        // Moves one edge (or both) of the box so that its size on this axis becomes size.
        static void Resize(RectTransform box,int axis,float size,int edge)
        {
            float delta=size-box.rect.size[axis];
            if(Mathf.Abs(delta)<1e-3f) return;
            Vector2 min=box.offsetMin,max=box.offsetMax;
            if(edge>0) max[axis]+=delta;
            else if(edge<0) min[axis]-=delta;
            else { min[axis]-=delta/2f; max[axis]+=delta/2f; }
            box.offsetMin=min;
            box.offsetMax=max;
        }

        void ShowRaw()
        {
            if(runs==null || runs.Length==0) { label.text=Format(source,textTransform); return; }
            var sb=new StringBuilder(source.Length*2);
            var baseFont=CurrentFace?.font;
            int pos=0;
            foreach(var run in runs)
            {
                if(run.start<pos || run.end>source.Length) continue;
                sb.Append(Format(source.Substring(pos,run.start-pos),textTransform));
                var close=new StringBuilder();
                void Tag(string open,string end){ sb.Append(open); close.Insert(0,end); }
                if(run.font && run.font!=baseFont) Tag("<font=\""+run.font.name+"\">","</font>");
                if(!Mathf.Approximately(run.size,1)) Tag("<size="+(run.size*100f).ToString("0.###",CultureInfo.InvariantCulture)+"%>","</size>");
                if(run.colored) Tag("<color=#"+ColorUtility.ToHtmlStringRGBA(run.color)+">","</color>");
                if(Mathf.Abs(run.spacing)>1e-4f) Tag("<cspace="+run.spacing.ToString("0.####",CultureInfo.InvariantCulture)+"em>","</cspace>");
                if(Mathf.Abs(run.shift)>1e-4f) Tag("<voffset="+run.shift.ToString("0.####",CultureInfo.InvariantCulture)+"em>","</voffset>");
                if(run.bold) Tag("<b>","</b>");
                if(run.italic) Tag("<i>","</i>");
                if((run.lines&FontStyles.Underline)!=0) Tag("<u>","</u>");
                if((run.lines&FontStyles.Strikethrough)!=0) Tag("<s>","</s>");
                sb.Append(Format(source.Substring(run.start,run.end-run.start),string.IsNullOrEmpty(run.transform)?textTransform:run.transform));
                sb.Append(close);
                pos=run.end;
            }
            sb.Append(Format(source.Substring(pos),textTransform));
            label.text=sb.ToString();
        }

        public void SetLanguage(string lang)
        {
            language=lang??"";
            Apply();
            Show();
        }

        public void SetProfile(int index)
        {
            profile=index;
            Apply();
            if(!label) return;
            FitBox();
            FitShrink();
            Settle();
            Relayout();
        }

        public static void SetLanguage(GameObject root,string lang)
        {
            if(!root) return;
            foreach(var text in root.GetComponentsInChildren<ViceText>(true)) text.SetLanguage(lang);
        }

        Face themeFace;
        public void SetThemeFace(Face value){
            themeFace=value;
            Apply();
            FitShrink();
        }
        public Face CurrentFace
        {
            get
            {
                if(faces==null || faces.Length==0) return null;
                if(!string.IsNullOrEmpty(language))
                {
                    string primary=language.Split('-','_')[0];
                    for(int i=1;i<faces.Length;i++)
                        if(string.Equals(faces[i].lang,language,StringComparison.OrdinalIgnoreCase)) return faces[i];
                    for(int i=1;i<faces.Length;i++)
                        if(string.Equals(faces[i].lang,primary,StringComparison.OrdinalIgnoreCase)) return faces[i];
                }
                return themeFace??faces[0];
            }
        }

        public Box CurrentBox=>boxes==null || boxes.Length==0 ? null : boxes[Mathf.Clamp(profile,0,boxes.Length-1)];

        // The first baseline below the content top in CSS: rounded ascent and descent, and half
        // the leading rounded down (Blink's NGLineHeightMetrics::AddLeading).
        public static float CssBaseline(TMP_FontAsset font,float size,float line,out float lineHeight)
        {
            Metrics(font,size,out float asc,out float desc,out float gap);
            float a=Mathf.Round(asc),d=Mathf.Round(desc);
            lineHeight=line>0?line:a+d+Mathf.Round(gap);
            return a+Mathf.Floor((lineHeight-a-d)/2f+1e-4f);
        }

        // TMP's ascender, descender and line gap in pixels at this size.
        public static void Metrics(TMP_FontAsset font,float size,out float ascender,out float descender,out float gap)
        {
            var face=font.faceInfo;
            float scale=size/face.pointSize*face.scale;
            ascender=face.ascentLine*scale;
            descender=-face.descentLine*scale;
            gap=face.lineHeight*scale-ascender-descender;
        }

        public void Apply()
        {
            var face=CurrentFace;
            var box=CurrentBox;
            if(!label || face==null || !face.font || box==null) return;
            float size=float.IsNaN(face.size)?box.size:face.size;
            float line=float.IsNaN(face.line)?box.line:face.line;
            float spacing=float.IsNaN(face.spacing)?box.spacing:face.spacing;
            label.font=face.font;
            label.fontSharedMaterial=face.font.material;
            var style=decoration;
            if(face.bold) style|=FontStyles.Bold;
            if(face.italic) style|=FontStyles.Italic;
            label.fontStyle=style;
            label.fontWeight=FontWeight.Regular;
            // data-shrink: FitShrink turns automatic sizing on only for a value that does not fit.
            label.enableAutoSizing=false;
            label.fontSizeMax=size;
            label.fontSizeMin=size*Mathf.Clamp01(shrink);
            label.fontSize=size;
            label.characterSpacing=spacing*100f/size;
            label.wordSpacing=box.word*100f/size;
            Metrics(face.font,size,out float asc,out float desc,out float gap);
            float baseline=CssBaseline(face.font,size,line,out float height);
            label.lineSpacing=(height-(asc+desc+gap))*100f/size;
            var m=new Vector4(box.insets.x,box.insets.y,box.insets.z,box.insets.w);
            // TMP measures the line from its own ascender; CSS from the rounded line box.
            switch(verticalAlign)
            {
                case "center":
                {
                    float k=baseline-(height+asc-desc)/2f;
                    m.y+=k;
                    m.w-=k;
                    label.verticalAlignment=VerticalAlignmentOptions.Middle;
                    break;
                }
                case "bottom":
                    m.w+=height-baseline-desc;
                    label.verticalAlignment=VerticalAlignmentOptions.Bottom;
                    break;
                default:
                    m.y+=baseline-asc;
                    label.verticalAlignment=VerticalAlignmentOptions.Top;
                    break;
            }
            // Chrome keeps letter-spacing after the last glyph of a line; TMP drops it when it
            // aligns and wraps. Narrowing the line by one spacing matches both.
            m.z+=spacing;
            baseMargin=m;
            lineBox=height;
            firstBaseline=baseline;
            label.margin=m;
        }

        // Margins and line box of the current face and profile, kept with the label so that a
        // value set on a fresh instance starts from them.
        [SerializeField] Vector4 baseMargin;
        [SerializeField] float lineBox,firstBaseline;

        // TMP places lines by the ascender and descender of each glyph's own font, CSS by the
        // first available font. When fallback fonts or formatted parts draw some glyphs, the
        // label is generated once more with the margins that put the baseline where CSS has it.
        void Settle()
        {
            if(!label || !label.gameObject.activeInHierarchy || lineBox<=0) return;
            bool mixed=Rich || label.font && label.font.fallbackFontAssetTable!=null && label.font.fallbackFontAssetTable.Count>0;
            if(!mixed) return;
            var box=CurrentBox;
            if(box==null) return;
            label.margin=baseMargin;
            label.ForceMeshUpdate();
            var info=label.textInfo;
            if(info.lineCount==0) return;
            var rect=label.rectTransform.rect;
            float actual=rect.yMax-info.lineInfo[0].baseline;
            float lines=info.lineCount;
            float first=firstBaseline,height=lineBox;
            var face=CurrentFace;
            float line=face==null || float.IsNaN(face.line)?box.line:face.line;
            if(!(line>0) && face!=null && face.font)
            {
                float size=float.IsNaN(face.size)?box.size:face.size;
                float top=first,bottom=lineBox-firstBaseline;
                UniteLine(info,0,face.font,size,ref top,ref bottom);
                first=top;
                if(info.lineCount==1) height=top+bottom;
            }
            float desired=verticalAlign=="center"?box.insets.y+(rect.height-box.insets.y-box.insets.w-lines*height)/2f+first:
                verticalAlign=="bottom"?rect.height-box.insets.w-lines*height+first:box.insets.y+first;
            float d=desired-actual;
            if(Mathf.Abs(d)<.01f) return;
            var m=baseMargin;
            if(verticalAlign=="bottom") m.w-=d;
            else
            {
                m.y+=d;
                if(verticalAlign=="center") m.w-=d;
            }
            label.margin=m;
            label.ForceMeshUpdate();
        }

        // Processed source text → TMP text: text-transform, break-all and escaping.
        string Format(string value,string mode)
        {
            if(string.IsNullOrEmpty(value)) return "";
            string text=Transform(value,mode);
            if(breakAll) text=BreakAll(text);
            if(label && label.richText) text=Escape(text);
            return text;
        }

        // A raw value as this label shows it.
        public string Format(string value)=>Format(Collapse(value??"",whiteSpace),textTransform);

        // CSS white-space processing for values bound at runtime.
        public static string Collapse(string value,string space)
        {
            // Most bound labels are already a single CSS line. Reuse the string in that case.
            if(string.IsNullOrEmpty(value)) return "";
            if(space=="pre" || space=="pre-wrap" || space=="break-spaces")
                return value.Replace("\r\n","\n");
            bool clean=value[0]!=' ' && value[value.Length-1]!=' ';
            for(int i=0;clean && i<value.Length;i++)
            {
                char c=value[i];
                clean=c!='\t' && c!='\n' && c!='\r' && !(c==' ' && i>0 && value[i-1]==' ');
            }
            if(clean) return value;
            switch(space)
            {
                case "pre-line":
                {
                    var lines=value.Replace("\r\n","\n").Split('\n');
                    for(int i=0;i<lines.Length;i++) lines[i]=CollapseSpaces(lines[i],false).Trim(' ');
                    return string.Join("\n",lines);
                }
                default:
                {
                    // A bound value has no <br>; newlines are spaces in normal white-space.
                    return CollapseSpaces(value,true).Trim(' ');
                }
            }
        }

        static string CollapseSpaces(string value,bool newlines)
        {
            var sb=new StringBuilder(value.Length);
            bool space=false;
            foreach(char c in value)
            {
                bool ws=c==' ' || c=='\t' || (newlines && (c=='\n' || c=='\r'));
                if(ws){ if(!space) sb.Append(' '); space=true; }
                else { sb.Append(c); space=false; }
            }
            return sb.ToString();
        }

        // CSS text-transform with the Unicode special casings CSS applies (ß → SS, ligatures,
        // final sigma).
        public static string Transform(string value,string mode)
        {
            switch(mode)
            {
                case "uppercase": return Upper(value);
                case "lowercase": return Lower(value);
                case "capitalize":
                {
                    var sb=new StringBuilder(value.Length);
                    bool start=true;
                    for(int i=0;i<value.Length;i++)
                    {
                        char c=value[i];
                        if(start && char.IsLetterOrDigit(c))
                        {
                            sb.Append(char.IsLetter(c)?Upper(c.ToString()):c.ToString());
                            start=false;
                        }
                        else
                        {
                            sb.Append(c);
                            if(char.IsWhiteSpace(c) || c=='\u00A0') start=true;
                            else if(char.IsLetterOrDigit(c)) start=false;
                        }
                    }
                    return sb.ToString();
                }
                default: return value;
            }
        }

        static string Upper(string value)
        {
            var sb=new StringBuilder(value.Length+4);
            foreach(char c in value)
            {
                switch(c)
                {
                    case 'ß': sb.Append("SS"); break;
                    case 'ﬀ': sb.Append("FF"); break;
                    case 'ﬁ': sb.Append("FI"); break;
                    case 'ﬂ': sb.Append("FL"); break;
                    case 'ﬃ': sb.Append("FFI"); break;
                    case 'ﬄ': sb.Append("FFL"); break;
                    case 'ﬅ': case 'ﬆ': sb.Append("ST"); break;
                    case 'ŉ': sb.Append("ʼN"); break;
                    default: sb.Append(char.ToUpperInvariant(c)); break;
                }
            }
            return sb.ToString();
        }

        static string Lower(string value)
        {
            var lower=value.ToLowerInvariant().ToCharArray();
            for(int i=0;i<lower.Length;i++)
                if(value[i]=='Σ')
                {
                    // Final sigma: after a letter and not before one.
                    bool after=i>0 && char.IsLetter(value[i-1]);
                    bool before=i+1<value.Length && char.IsLetter(value[i+1]);
                    lower[i]=after && !before?'ς':'σ';
                }
            return new string(lower);
        }

        // word-break: break-all lets a line end between any two letters.
        static string BreakAll(string value)
        {
            var sb=new StringBuilder(value.Length*2);
            for(int i=0;i<value.Length;i++)
            {
                char c=value[i];
                sb.Append(c);
                if(char.IsHighSurrogate(c) && i+1<value.Length) { sb.Append(value[++i]); c='a'; }
                if(i+1<value.Length && char.IsLetterOrDigit(c) && char.IsLetterOrDigit(value,i+1)) sb.Append('\u200B');
            }
            return sb.ToString();
        }

        // Inside <noparse> TMP only looks for </noparse>; a lone '<' wrapped this way is literal.
        public static string Escape(string value)=>value.IndexOf('<')<0?value:value.Replace("<","<noparse><</noparse>");
    }
}
