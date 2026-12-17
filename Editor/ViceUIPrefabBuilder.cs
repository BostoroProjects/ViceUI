using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using ViceEmporium.ViceUI;
using Object = UnityEngine.Object;

namespace ViceEmporium.ViceUI.Editor
{
    public static partial class ViceUIPrefabBuilder
    {
        // Unity matches children by name when overwriting a prefab. A second input, a
        // transform wrapper or another decoration can therefore steal the first one's ID.
        // If the shape is unchanged, match by the full hierarchy and component order.
        static GameObject SaveGeneratedPrefab(GameObject root, string path)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (!File.Exists(path) || root.GetComponentsInChildren<Transform>(true).All(t => names.Add(t.name)))
                return PrefabUtility.SaveAsPrefabAsset(root, path);

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var pairs = new Dictionary<Object, Object>();
            bool Pair(Transform source, Transform target)
            {
                if (source.childCount != target.childCount || (source.parent && source.name != target.name)) return false;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(target.gameObject)) return false;
                var a = source.GetComponents<Component>();
                var b = target.GetComponents<Component>();
                if (a.Length != b.Length) return false;
                pairs.Add(source.gameObject, target.gameObject);
                for (int i = 0; i < a.Length; i++)
                {
                    if (!a[i] || !b[i] || a[i].GetType() != b[i].GetType()) return false;
                    pairs.Add(a[i], b[i]);
                }
                for (int i = 0; i < source.childCount; i++)
                    if (!Pair(source.GetChild(i), target.GetChild(i))) return false;
                return true;
            }
            if (!asset || asset.name != root.name || PrefabUtility.GetPrefabAssetType(asset) != PrefabAssetType.Regular)
                return PrefabUtility.SaveAsPrefabAsset(root, path);

            // A live Canvas and its controls have driven positions and scales. Copying
            // their live values would bake the editor window size into the destination.
            string scratch = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(path).Replace('\\','/') +
                "/__ViceUIStage_" + Guid.NewGuid().ToString("N") + ".prefab");
            bool touched = false;
            try
            {
                var snapshot = PrefabUtility.SaveAsPrefabAsset(root, scratch);
                if (!snapshot) throw new InvalidOperationException("Cannot stage " + path);
                if (!Pair(snapshot.transform, asset.transform))
                    return PrefabUtility.SaveAsPrefabAsset(root, path);
                if (pairs.Values.Any(o => EditorUtility.IsDirty(o)))
                    throw new InvalidOperationException("Save pending changes to " + path + " before rebuilding.");
                foreach (var pair in pairs)
                {
                    using var source = new SerializedObject(pair.Key);
                    using var target = new SerializedObject(pair.Value);
                    var field = source.GetIterator();
                    while (field.Next(true))
                    {
                        if (field.propertyType == SerializedPropertyType.ManagedReference)
                            throw new NotSupportedException("Managed references in generated prefab " + path);
                        if (field.propertyType != SerializedPropertyType.ObjectReference || field.propertyPath == "m_PrefabAsset") continue;
                        var value = field.objectReferenceValue;
                        if (!value) continue;
                        if (pairs.TryGetValue(value, out var mapped)) field.objectReferenceValue = mapped;
                        else if (AssetDatabase.GetAssetPath(value) == scratch)
                            throw new InvalidOperationException("Unmapped prefab reference: " + field.propertyPath);
                    }
                    field = source.GetIterator();
                    bool enter = true;
                    while (field.Next(enter))
                    {
                        enter = false;
                        if (pair.Key == snapshot && field.name == "m_Name") continue;
                        switch (field.name)
                        {
                            case "m_CorrespondingSourceObject": case "m_PrefabInstance": case "m_PrefabAsset":
                            case "m_GameObject": case "m_Script": case "m_Component": case "m_Father": case "m_Children":
                                continue;
                        }
                        target.CopyFromSerializedPropertyIfDifferent(field);
                    }
                    if (!target.hasModifiedProperties) continue;
                    touched = true;
                    target.ApplyModifiedPropertiesWithoutUndo();
                }
                if (!touched) return asset;
                var saved = PrefabUtility.SavePrefabAsset(asset, out bool success);
                if (!success || !saved) throw new InvalidOperationException("Cannot update " + path);
                return saved;
            }
            catch
            {
                // Never reimport a user's dirty prefab rejected by the guard above.
                if (touched) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                throw;
            }
            finally
            {
                if (File.Exists(scratch) && !AssetDatabase.DeleteAsset(scratch))
                    Debug.LogWarning("Could not remove generated preview " + scratch);
            }
        }

#pragma warning disable CS0649
        [Serializable] class Node
        {
            public string id, text, image, align, family;
            public ViceBackgroundPaint.Spec background;
            public Picture picture;
            public ViceTextShadow.Shadow[] textShadow;
            public Shape shape;
            public Filter filter;
            public Tile over;
            public float alpha,spacing;
            public bool typography;
            public TextStyle typeStyle;
            // Format 3: font chain, the browser's line boxes and per-language and per-profile values.
            public ViceUIFonts.Spec font;
            public TextLayout textLayout;
            public TextLayout[] textLayouts;
            public LangType[] langs;
            public TextRun[] runs;
            public TextStyle[] typeStyles;
            public float[] spacings;
            public string[] languages;
            public bool wrap;
            public int tiles,atlasWidth,atlasHeight;
            public Tile tile;
            public Tile unfiltered;
            public string filterButton;
            public bool button, bold;
            public float x,y,w,h,size;
            public Color ink,bg;
            [NonSerialized] public Node[] children;
            public int[] widths;
            public ViceResponsive.Box[] boxes;
            public ViceResponsive.Box pin;
            public ViceLayout.Style[] layouts;
            public ViceLayoutItem.Style[] items;
            public State[] states;
            public Tile[] paintFrames,hoverFrames;
            public bool clip;
            public bool affine;
            public ViceTransform.Pose pose;
            public float duration,gapX,gapY,min,max,step;
            public ViceMotion.Track track;
            public bool timeline,paused,toggle,latched,replay;
            public string[] themes;
            public bool nextTheme;
            public float transitionDelay;
            public ViceButton.Channel[] transitions;
            public string flow,control,value,placeholder,binding;
            public ViceControl.Spec spec;
            public bool interaction;
            public string[] dialogs;
            public string repeat,row,field,loc;
            public bool upper,hidden,drag;
            public string[] options;
            public int index;
            public bool list,disabled,@checked;
            // A live container that scrolls (y, x or both) and Chrome's scroll area; position:sticky with a top offset.
            public string scroll;
            public float[] scrollSize;
            public Sticky sticky;
            [Serializable] public class Bar { public float width; public Color thumb,track; }
            // The view's overlay scroll bar (null or width 0: none).
            public Bar scrollbar;
            // Chrome hits this box over a control (a label, a dialog) or it is an overlay above the page: it takes the
            // clicks in Unity too. inert: a control with pointer-events:none lets them through.
            public bool block,inert;
            // visibility:hidden: keeps its place in the layout, drawn with no alpha and no input (CanvasGroup).
            public bool invisible;
            // opacity on a group whose parts overlap: drawn into a texture and faded as one layer (ViceFlatten).
            public bool flatten;
            // @container: the state edges of a size container, and each descendant's rules in every state.
            [Serializable] public class Container { public float[] bounds; public int natural; }
            [Serializable] public class ContainerState { public ViceLayout.Style layoutRule; public ViceLayoutItem.Style itemRule; public bool hidden; }
            public Container container;
            public ContainerState[] cq;
            // Format 2 (0.4.13-preview.2): window fit, profiles from @media and per-profile values.
            public int format;
            public string fit;
            public bool legacy,safeArea;
            public Size reference;
            public float minScale,maxScale,match;
            public bool useMatch,linearMatch;
            public Size[] viewports;
            public string[] signatures;
            public ViceMediaRule[] media;
            public bool[] shown;
            public float[] sizes,alphas;
            public Color[] inks,bgs;
            public Tile[] profileTiles;
        }
        [Serializable] class Size { public float w,h; }
        public const int Format=3;
        static int buildFormat;
        [Serializable] class State
        {
            public Tile tile;
            public float sx,sy,alpha;
            public ViceTransform.Pose pose;
            public Color bg,ink;
        }
        // An <img> drawn by ViceImage: object-fit, object-position, content-box insets (top, right, bottom, left) and the
        // content box's corner radii.
        // The shape that clips a box (ViceShape): kind box, polygon, circle, ellipse or inset; leaf when only hits are cut.
        [Serializable] class Shape { public string kind, extent; public float[] reference; public ViceBackgroundPaint.Len[] radii, inset; public ViceShape.Point[] points; public ViceBackgroundPaint.Len rx, ry; public ViceShape.Point at; public ViceBackgroundPaint.Spec gradient; public bool soft, leaf; }
        // A CSS filter over live contents: colour matrices (20 numbers each) and a blur in CSS px.
        [Serializable] class Filter { public float[] matrices; public float blur; public ViceTextShadow.Shadow[] shadows; }
        [Serializable] class Picture { public string fit; public ViceBackgroundPaint.Len x, y; public float[] inset; public ViceBackgroundPaint.Len[] radii; }
        [Serializable] class Tile { public int x,y,w,h,pad,slice; public int[] border,pads; public bool repeat; public Color backdrop; public string key; }
#pragma warning restore CS0649
        // JsonUtility truncates a recursive Node graph at its serialization depth limit.
        // Read the compiler's children arrays separately so each node gets the full depth
        // budget for its own styles, gradients and tracks. All values still use JsonUtility.
        static Node ReadNode(string json)
        {
            int pos=0;
            void SkipSpace()
            {
                while(pos<json.Length && char.IsWhiteSpace(json[pos])) pos++;
            }
            bool Take(char c)
            {
                SkipSpace();
                if(pos>=json.Length || json[pos]!=c) return false;
                pos++;
                return true;
            }
            Exception Invalid()=>new FormatException($"Invalid ViceUI node or children at character {pos}.");
            Node Read(int depth)
            {
                if(depth>128) throw new FormatException("ViceUI layout exceeds 128 nested levels.");
                if(!Take('{')) throw Invalid();
                int start=pos-1,nesting=1,cut=-1,resume=-1;
                Node[] children=Array.Empty<Node>();
                const string key="\"children\"";
                while(pos<json.Length && nesting>0)
                {
                    char c=json[pos++];
                    if(c=='{' || c=='[') nesting++;
                    else if(c=='}' || c==']') nesting--;
                    else if(c=='"')
                    {
                        // Skip complete strings, including escaped quotes, brackets and braces in text.
                        int token=pos-1;
                        while(pos<json.Length && json[pos]!='"')
                        {
                            if(json[pos]=='\\') pos++;
                            pos++;
                        }
                        if(pos>=json.Length) throw Invalid();
                        pos++;
                        if(nesting!=1 || pos-token!=key.Length || string.CompareOrdinal(json,token,key,0,key.Length)!=0 || !Take(':')) continue;
                        if(cut>=0 || !Take('[')) throw Invalid();
                        cut=pos;
                        if(!Take(']'))
                        {
                            var list=new List<Node>();
                            do { list.Add(Read(depth+1)); } while(Take(','));
                            if(!Take(']')) throw Invalid();
                            children=list.ToArray();
                        }
                        resume=pos-1;
                    }
                }
                if(nesting!=0) throw Invalid();
                string body=children.Length==0 ? json.Substring(start,pos-start)
                    : json.Substring(start,cut-start)+json.Substring(resume,pos-resume);
                var node=JsonUtility.FromJson<Node>(body);
                node.children=children;
                return node;
            }
            var root=Read(0);
            SkipSpace();
            if(pos!=json.Length) throw Invalid();
            return root;
        }

        static RectTransform Rect(string name, Transform parent, Scene scene)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            if (parent) obj.transform.SetParent(parent, false);
            else SceneManager.MoveGameObjectToScene(obj, scene);
            return (RectTransform)obj.transform;
        }

        static IEnumerable<Tile> GlowTiles(Node node)
        {
            if (node.tile != null && node.tile.pad > 0 && node.tile.backdrop.a >= 1f)
                yield return node.tile;
            foreach(var tile in (node.paintFrames??Array.Empty<Tile>()).Concat(node.hoverFrames??Array.Empty<Tile>())
                .Concat((node.states??Array.Empty<State>()).Select(state=>state.tile)))
                if(tile!=null && tile.pad>0 && tile.backdrop.a>=1f) yield return tile;
            foreach (var child in node.children)
                foreach (var tile in GlowTiles(child)) yield return tile;
        }

        // Chrome blends CSS shadows in sRGB. Solve for the source RGB that gives
        // the same result after linear blending, keeping the original coverage.
        static byte GlowChannel(byte channel, float bg, float alpha)
        {
            float target = Mathf.GammaToLinearSpace(Mathf.Lerp(bg, channel / 255f, alpha));
            float emission = (target - (1f-alpha)*Mathf.GammaToLinearSpace(bg))/alpha;
            return (byte)Mathf.RoundToInt(255f*Mathf.LinearToGammaSpace(Mathf.Clamp01(emission)));
        }

        static byte[] PrepareAtlas(byte[] png, Node data)
        {
            if (PlayerSettings.colorSpace != ColorSpace.Linear) return png;
            var tiles = GlowTiles(data).GroupBy(t=>(t.x,t.y)).Select(g=>g.First()).ToList();
            if (tiles.Count==0) return png;
            var tex = new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                if (!tex.LoadImage(png) || tex.width!=data.atlasWidth || tex.height!=data.atlasHeight)
                    throw new Exception("Invalid Vice UI source atlas");
                var pixels=tex.GetPixels32();
                foreach (var t in tiles)
                {
                    for (int y=t.y; y<t.y+t.h; y++)
                    for (int x=t.x; x<t.x+t.w; x++)
                    {
                        int i=(tex.height-1-y)*tex.width+x;
                        var p=pixels[i];
                        if (p.a==0 || p.a==255) continue;
                        float a=p.a/255f;
                        pixels[i]=new Color32(GlowChannel(p.r,t.backdrop.r,a),
                            GlowChannel(p.g,t.backdrop.g,a),GlowChannel(p.b,t.backdrop.b,a),p.a);
                    }
                }
                tex.SetPixels32(pixels);
                return tex.EncodeToPNG();
            }
            finally { Object.DestroyImmediate(tex); }
        }

        static Texture2D ImportAtlas(string name,Node data,string inputDirectory,string outputDirectory)
        {
            if (data.tiles==0) return null;
            var source = Path.Combine(inputDirectory,$"{name}-atlas.png");
            var dest = $"{outputDirectory}/ViceUI_{name}_Atlas.png";
            var bytes=PrepareAtlas(File.ReadAllBytes(source),data);
            if (!File.Exists(dest) || !bytes.SequenceEqual(File.ReadAllBytes(dest)))
            {
                File.WriteAllBytes(dest,bytes);
                AssetDatabase.ImportAsset(dest,ImportAssetOptions.ForceSynchronousImport);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(dest);
            if (importer.mipmapEnabled || importer.npotScale!=TextureImporterNPOTScale.None ||
                importer.textureCompression!=TextureImporterCompression.Uncompressed || !importer.alphaIsTransparency)
            {
                importer.mipmapEnabled=false;
                importer.npotScale=TextureImporterNPOTScale.None;
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency=true;
                importer.wrapMode=TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(dest);
            if (!atlas || atlas.width!=data.atlasWidth || atlas.height!=data.atlasHeight)
                throw new Exception("Invalid Vice UI atlas dimensions");
            return atlas;
        }

        // JsonUtility fills every class field, so a node without position:sticky gets one too: `on` tells them apart.
        [Serializable] public class Sticky { public bool on; public float top; public string limit; }

        // The node's children live in Viewport/Content for scroll lists (data-scroll) and scroll views (scroll).
        static Transform Inner(Node n,Transform t)=>n.list||!string.IsNullOrEmpty(n.scroll)?t.Find("Viewport/Content"):t;

        // A live container that scrolls: ScrollRect on the box, a masked viewport, a content box as large as the
        // scroll area that carries the layout and follows its preferred size.
        // A thin bar over the view's edge (it takes no room, as overlay scroll bars do): a track and a thumb.
        static Scrollbar Bar(string name,RectTransform r,Node.Bar style,Scrollbar.Direction direction)
        {
            bool vertical=direction==Scrollbar.Direction.BottomToTop;
            var bar=Rect(name,r,r.gameObject.scene);
            bar.anchorMin=vertical?new Vector2(1,0):new Vector2(0,0);
            bar.anchorMax=vertical?new Vector2(1,1):new Vector2(1,0);
            bar.pivot=vertical?new Vector2(1,.5f):new Vector2(.5f,0);
            bar.sizeDelta=vertical?new Vector2(style.width,0):new Vector2(0,style.width);
            bar.anchoredPosition=Vector2.zero;
            var track=bar.gameObject.AddComponent<Image>();
            track.color=style.track;
            var area=Rect("Sliding Area",bar,r.gameObject.scene);
            Stretch(area);
            var handle=Rect("Handle",area,r.gameObject.scene);
            Stretch(handle);
            var thumb=handle.gameObject.AddComponent<Image>();
            thumb.color=style.thumb;
            var scrollbar=bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect=handle;
            scrollbar.targetGraphic=thumb;
            scrollbar.direction=direction;
            var nav=scrollbar.navigation;nav.mode=Navigation.Mode.None;scrollbar.navigation=nav;
            return scrollbar;
        }

        static RectTransform ScrollView(Node n,RectTransform r)
        {
            bool y=n.scroll!="x",x=n.scroll!="y";
            var scroll=r.gameObject.AddComponent<ViceScroll>();
            scroll.vertical=y;
            scroll.horizontal=x;
            scroll.movementType=ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity=38;
            var viewport=Rect("Viewport",r,r.gameObject.scene);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            // The view takes wheel and drag over its empty parts too.
            var hit=viewport.gameObject.AddComponent<Image>();
            hit.color=Color.clear;
            hit.canvasRenderer.cullTransparentMesh=true;
            var content=Rect("Content",viewport,r.gameObject.scene);
            content.pivot=new Vector2(0,1);
            // y only: as wide as the view; x only: as tall as the view; both: the scroll area.
            content.anchorMin=new Vector2(0,x&&!y?0:1);
            content.anchorMax=new Vector2(y&&!x?1:0,1);
            float w=n.scrollSize?.Length==2?n.scrollSize[0]:n.w,h=n.scrollSize?.Length==2?n.scrollSize[1]:n.h;
            content.sizeDelta=new Vector2(y&&!x?0:w,x&&!y?0:h);
            content.anchoredPosition=Vector2.zero;
            var fit=content.gameObject.AddComponent<ContentSizeFitter>();
            if(y) fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            if(x) fit.horizontalFit=ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport=viewport;
            scroll.content=content;
            if(n.scrollbar!=null && n.scrollbar.width>0)
            {
                // ViceScroll keeps them in step itself (ScrollRect's own bars work through world space).
                if(y) scroll.barY=Bar("Scrollbar Vertical",r,n.scrollbar,Scrollbar.Direction.BottomToTop);
                if(x) scroll.barX=Bar("Scrollbar Horizontal",r,n.scrollbar,Scrollbar.Direction.LeftToRight);
            }
            return content;
        }

        // A size container: its descendants with rules per container state (cq) are collected for ViceContainer.
        static void Container(Node n,RectTransform r)
        {
            var c=r.gameObject.AddComponent<ViceContainer>();
            c.bounds=n.container.bounds;
            c.natural=n.container.natural;
            var byName=r.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
            var layouts=new List<ViceLayout>();var items=new List<ViceLayoutItem>();var targets=new List<ViceContainer.Target>();
            void Walk(Node node)
            {
                foreach(var child in node.children)
                {
                    if(child.cq?.Length>0 && byName.TryGetValue(child.id,out var t))
                    {
                        var inner=Inner(child,t);
                        if(inner && inner.TryGetComponent<ViceLayout>(out var l) && l.states?.Length>0) layouts.Add(l);
                        if(t.TryGetComponent<ViceLayoutItem>(out var i) && i.states?.Length>0) items.Add(i);
                        if(child.cq.Any(s=>s.hidden)) targets.Add(new ViceContainer.Target{target=t.gameObject,hidden=child.cq.Select(s=>s.hidden).ToArray()});
                    }
                    Walk(child);
                }
            }
            Walk(n);
            c.layouts=layouts.ToArray();c.items=items.ToArray();c.targets=targets.ToArray();
        }

        static void Emit(Node n, Transform parent, Func<string,bool,TMP_FontAsset> resolveFont, Texture2D atlas)
        {
            if(string.IsNullOrEmpty(n.spec?.id)) n.spec=null; // JsonUtility materializes absent nested classes.
            var r = Rect(n.id,parent,parent.gameObject.scene);
            r.pivot = new Vector2(0,1);
            r.anchorMin = r.anchorMax = parent.GetComponent<Canvas>() ? Vector2.one * .5f : r.pivot;
            r.anchoredPosition = parent.GetComponent<Canvas>() ? new Vector2(-n.w/2,n.h/2) : new Vector2(n.x,-n.y);
            r.sizeDelta = new Vector2(n.w,n.h);
            var layoutSlot=r;
            if(n.pin.pinned) r.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            if(n.items?.Length>0)
            {
                var item=r.gameObject.AddComponent<ViceLayoutItem>();
                item.styles=n.items;
                if(n.cq?.Length>0) item.states=n.cq.Select(c=>c.itemRule).ToArray();
            }
            if(n.affine)
            {
                var axis=Rect("@axis",r,r.gameObject.scene);
                Stretch(axis);
                r=Rect(n.id,axis,axis.gameObject.scene);
                Stretch(r);
                r.gameObject.AddComponent<ViceTransform>().Configure(axis,n.pose);
            }
            RectTransform scrollContent=null;
            if(n.layouts?.Length>0)
            {
                if(!string.IsNullOrEmpty(n.scroll)) scrollContent=ScrollView(n,r);
                var live=(scrollContent??r).gameObject.AddComponent<ViceLayout>();
                live.Configure(n.layouts);
                if(n.cq?.Length>0) live.states=n.cq.Select(c=>c.layoutRule).ToArray();
                if(!scrollContent && n.layouts[0].autoHeight) r.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            }
            if(n.sticky!=null && n.sticky.on) { var st=layoutSlot.gameObject.AddComponent<ViceSticky>(); st.top=n.sticky.top; st.limit=n.sticky.limit; }
            bool interactive=n.states!=null && n.states.Length>=5;
            bool animated=n.track?.frames!=null && n.track.frames.Length>1;
            if (!n.affine && (interactive || animated))
            {
                r.pivot=Vector2.one*.5f;
                r.anchoredPosition+=new Vector2(n.w/2,-n.h/2);
            }
            if(n.pin.pinned && n.pin.screen)
            {
                var boxes=n.boxes?.Length>0?n.boxes:new[]{n.pin};
                layoutSlot.gameObject.AddComponent<ViceFixed>().boxes=boxes;
            }
            else if(n.pin.pinned) n.pin.Place(layoutSlot);
            CanvasGroup opacity=null;
            if (n.alpha<1 || interactive || animated)
            {
                opacity=r.gameObject.AddComponent<CanvasGroup>();
                opacity.alpha=n.alpha;
            }
            if (n.invisible)
            {
                if(!r.TryGetComponent<CanvasGroup>(out var hidden)) hidden=r.gameObject.AddComponent<CanvasGroup>();
                hidden.alpha=0;hidden.interactable=false;hidden.blocksRaycasts=false;
            }
            if (n.flatten && !animated) r.gameObject.AddComponent<ViceFlatten>().alpha=n.alpha;
            if (n.filter!=null && (n.filter.matrices?.Length>=20 || n.filter.blur>0 || n.filter.shadows?.Length>0))
            {
                // filter over live contents: the box is drawn as one layer through the filter.
                if(!r.TryGetComponent<ViceFlatten>(out var layerFilter)) { layerFilter=r.gameObject.AddComponent<ViceFlatten>(); layerFilter.alpha=n.alpha; }
                layerFilter.matrices=n.filter.matrices;layerFilter.blur=n.filter.blur;layerFilter.shadows=n.filter.shadows;
            }
            if (animated) r.gameObject.AddComponent<ViceMotion>().Configure(n.track,opacity);
            if (n.clip) r.gameObject.AddComponent<RectMask2D>();
            if (!string.IsNullOrEmpty(n.binding))
            {
                var link=r.gameObject.AddComponent<ViceLabel>();
                link.target=n.binding;
                n.block=true;
            }
            if (!string.IsNullOrEmpty(n.control)) { Control(n,r,resolveFont(n.family,n.bold)); return; }
            Graphic graphic=null;
            // Gradients painted at the runtime size; the baked tile (borders, shadows, outline) is an overlay above them.
            bool painted=n.background!=null && n.background.layers!=null && n.background.layers.Length>0;
            // A clipping shape takes the box's graphic slot (stencil and hits): the box's own painting moves to children.
            bool shaped=n.shape!=null && !string.IsNullOrEmpty(n.shape.kind);
            // A button keeps its own graphic (its states swap it); only a plain box hands its graphic slot to the shape.
            bool shapeOwnsGraphic=shaped && !(n.button || n.states!=null && n.states.Length>0);
            if (painted)
            {
                var host=r;
                if (shapeOwnsGraphic)
                {
                    host=Rect("Background",r,r.gameObject.scene);
                    host.SetAsFirstSibling();
                    host.anchorMin=Vector2.zero;host.anchorMax=Vector2.one;host.offsetMin=host.offsetMax=Vector2.zero;
                    host.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                }
                var surface=host.gameObject.AddComponent<ViceBackground>();
                surface.Configure(n.background);
                if (host==r) graphic=surface; else surface.raycastTarget=false;
            }
            if (n.tile!=null && n.tile.w>0)
            {
                var a=n.tile;
                var layer=r;
                if (a.pad>0 || painted || shapeOwnsGraphic)
                {
                    // Paint beyond the box (shadows, outline, glow), per side: top, right, bottom, left.
                    var p=a.pads!=null && a.pads.Length==4 ? a.pads : new[]{a.pad,a.pad,a.pad,a.pad};
                    layer=Rect("Decoration",r,r.gameObject.scene);
                    layer.SetSiblingIndex(r.Find("Background") ? 1 : 0);
                    layer.anchorMin=Vector2.zero;
                    layer.anchorMax=Vector2.one;
                    layer.offsetMin=new Vector2(-p[3],-p[2]);
                    layer.offsetMax=new Vector2(p[1],p[0]);
                    // Not an item of a live layout; not cut by the box's own overflow clip (its shadow is outside it).
                    layer.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                }
                RawImage raw;
                if(a.border!=null && a.border.Length==4 && a.border.Any(v=>v>0))
                {
                    // CSS border-image: top, right, bottom, left → left, bottom, right, top.
                    var sliced=layer.gameObject.AddComponent<ViceSlicedImage>();
                    sliced.border=new Vector4(a.border[3],a.border[2],a.border[1],a.border[0]);
                    raw=sliced;
                }
                else if(a.repeat)
                    raw=layer.gameObject.AddComponent<ViceTiledImage>();
                else if(a.slice>0)
                {
                    var sliced=layer.gameObject.AddComponent<ViceSlicedImage>();
                    sliced.inset=a.slice;
                    raw=sliced;
                }
                else raw=layer.gameObject.AddComponent<RawImage>();
                // The box's own border and shadow lie outside its overflow clip (CSS clip-path cuts them too).
                // Only a decoration that reaches outside the padding box (border, shadow, outline) needs this; a plain
                // background stays maskable, so a clipping box inside another one is cut by both.
                bool outside=a.pad>0 || n.shape!=null && n.shape.reference!=null && n.shape.reference.Any(v=>v>0);
                if(layer!=r && (n.clip || shaped) && !(shaped && n.shape.kind!="box") && outside) raw.maskable=false;
                raw.texture=atlas;
                raw.uvRect=new Rect((float)a.x/atlas.width,1f-(float)(a.y+a.h)/atlas.height,
                    (float)a.w/atlas.width,(float)a.h/atlas.height);
                if (painted) raw.raycastTarget=false;
                else graphic=raw;
                if (a.pad>0 && n.button)
                {
                    raw.raycastTarget=false;
                    var target=r.gameObject.AddComponent<Image>();
                    target.color=Color.clear;
                    target.raycastTarget=true;
                }
            }
            bool picture=n.image.Length>0 && n.picture!=null && !string.IsNullOrEmpty(n.picture.fit);
            if (picture)
            {
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/"+n.image);
                if (!sprite) throw new Exception(n.id+": expected a Sprite at Assets/"+n.image);
                // Under a baked box (background, border, shadow) or inside a border or padding, the picture is a child
                // laid over the content box.
                var host=r;
                var inset=n.picture.inset!=null && n.picture.inset.Length==4 ? n.picture.inset : new float[4];
                if (graphic || shapeOwnsGraphic || inset.Any(v=>v!=0))
                {
                    host=Rect("Picture",r,r.gameObject.scene);
                    host.anchorMin=Vector2.zero;host.anchorMax=Vector2.one;
                    host.offsetMin=new Vector2(inset[3],inset[2]);host.offsetMax=new Vector2(-inset[1],-inset[0]);
                    host.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                }
                var pic=host.gameObject.AddComponent<ViceImage>();
                pic.Sprite=sprite;
                pic.fit=n.picture.fit;pic.posX=n.picture.x;pic.posY=n.picture.y;
                pic.radii=n.picture.radii!=null && n.picture.radii.Length==8 ? n.picture.radii : null;
                if (host==r) graphic=pic; else pic.raycastTarget=false;
            }
            else if (graphic==null && !painted && !shapeOwnsGraphic && (n.button || n.bg.a>0 || n.image.Length>0))
            {
                var img=r.gameObject.AddComponent<Image>();
                graphic=img;
                img.color=n.bg;
                if (n.image.Length>0)
                {
                    img.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/"+n.image);
                    if (!img.sprite) throw new Exception("Expected Sprite: "+n.image);
                    img.color=Color.white;
                    img.preserveAspect=true;
                }
            }
            // A button keeps its graphic for its states: its clip-path cuts only its hits (a hidden ViceShape child).
            bool hitOnly=shaped && !shapeOwnsGraphic;
            if (shaped)
            {
                var shapeHost=r;
                if (hitOnly)
                {
                    shapeHost=Rect("@shape",r,r.gameObject.scene);
                    shapeHost.anchorMin=Vector2.zero;shapeHost.anchorMax=Vector2.one;shapeHost.offsetMin=shapeHost.offsetMax=Vector2.zero;
                    shapeHost.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                }
                var sh=shapeHost.gameObject.AddComponent<ViceShape>();
                var d=n.shape;
                sh.kind=d.kind;sh.reference=d.reference;sh.radii=d.radii!=null&&d.radii.Length==8?d.radii:null;sh.points=d.points;
                sh.rx=d.rx;sh.ry=d.ry;sh.at=d.at;sh.extent=d.extent??"";sh.inset=d.inset;sh.soft=d.soft;
                sh.gradient=d.gradient!=null&&d.gradient.layers!=null&&d.gradient.layers.Length>0?d.gradient:null;
                if (d.leaf || d.soft || hitOnly) sh.color=new Color(1,1,1,0);
                else r.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                if (hitOnly)
                {
                    sh.raycastTarget=false;
                    r.gameObject.AddComponent<ViceHitShape>().shape=sh;
                }
                if (d.soft && !d.leaf)
                {
                    // A soft mask (mask-image): the box is drawn as one layer and faded by the mask.
                    if(!r.TryGetComponent<ViceFlatten>(out var layerEffect)) { layerEffect=r.gameObject.AddComponent<ViceFlatten>(); layerEffect.alpha=n.alpha; }
                    layerEffect.mask=sh;
                }
                if (!hitOnly)
                {
                    if (graphic && graphic!=(Graphic)sh) graphic.raycastTarget=false;
                    graphic=sh;
                }
            }
            if (graphic) graphic.raycastTarget=n.button && graphic.transform==r;
            if (n.block)
            {
                if (graphic && graphic.transform==r) graphic.raycastTarget=true;
                else if (!r.GetComponent<Graphic>())
                {
                    var hit=r.gameObject.AddComponent<Image>();
                    hit.color=Color.clear;
                    hit.canvasRenderer.cullTransparentMesh=true;
                }
            }
            if (n.inert) foreach (var g in r.GetComponents<Graphic>()) g.raycastTarget=false;
            if (n.button)
            {
                Button btn=interactive ? r.gameObject.AddComponent<ViceButton>() : r.gameObject.AddComponent<Button>();
                btn.interactable=!n.disabled;
                if(n.spec!=null) btn.gameObject.AddComponent<ViceControl>().spec=n.spec;
                if(n.drag) r.gameObject.AddComponent<ViceDragTarget>();
                btn.targetGraphic=graphic;
                var c=btn.colors;
                c.colorMultiplier=2;
                c.normalColor=new Color(.5f,.5f,.5f,1);
                c.selectedColor=c.highlightedColor=new Color(1,.69f,.65f,1);
                c.pressedColor=new Color(.44f,.39f,.4f,1);
                btn.colors=c;
            }
            if (n.text.Length > 0)
            {
                var t = Rect(n.id+"-text",r,r.gameObject.scene);
                t.anchorMin = Vector2.zero;
                t.anchorMax = Vector2.one;
                t.offsetMin = t.offsetMax = Vector2.zero;
                var label = t.gameObject.AddComponent<TextMeshProUGUI>();
                label.color = n.ink;
                label.raycastTarget = false;
                if(IsExact(n)) ApplyExactText(n,label,r,resolveFont);
                else
                {
                    // Formats 1 and 2: 0.4 behaviour, including automatic sizing.
                    label.font = resolveFont(n.family,n.bold);
                    label.characterSpacing = n.spacing*100f/n.size;
                    label.text = n.text;
                    label.fontSize = n.size;
                    label.richText = false;
                    label.fontStyle = FontStyles.Normal;
                    label.textWrappingMode = n.wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                    label.alignment = n.align == "center" ? TextAlignmentOptions.Center :
                        n.align == "right" ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = n.size*(string.IsNullOrEmpty(n.loc) && string.IsNullOrEmpty(n.field) ? .72f : .55f);
                    label.fontSizeMax = n.size;
                    if(n.typography) ApplyTypography(n,label,r);
                }
                // text-shadow: blurred copies of the glyphs behind the label, redrawn with every new text.
                if(n.textShadow!=null && n.textShadow.Length>0)
                    t.gameObject.AddComponent<ViceTextShadow>().shadows=n.textShadow;
            }
            Rect UV(Tile t)=>new Rect((float)t.x/atlas.width,1f-(float)(t.y+t.h)/atlas.height,
                (float)t.w/atlas.width,(float)t.h/atlas.height);
            if(n.paintFrames?.Length>1)
                r.GetComponent<ViceMotion>().ConfigurePaint((RawImage)graphic,n.paintFrames.Select(UV).ToArray());
            if (interactive)
            {
                var looks=n.states.Select(st=>new ViceButton.Look {
                    sx=st.sx,sy=st.sy,alpha=st.alpha,bg=st.bg,ink=st.ink,pose=st.pose,
                    uv=st.tile==null || st.tile.w==0 ? default : new Rect((float)st.tile.x/atlas.width,
                        1f-(float)(st.tile.y+st.tile.h)/atlas.height,(float)st.tile.w/atlas.width,(float)st.tile.h/atlas.height)
                }).ToArray();
                var button=r.GetComponent<ViceButton>();
                button.channels=n.transitions;
                button.Configure(looks,n.duration,opacity,r.GetComponentInChildren<TMP_Text>(),n.transitionDelay,n.latched);
                if(n.toggle) WireAction(button,button.ToggleLatched);
                if(n.hoverFrames?.Length>1)
                    r.GetComponent<ViceButton>().ConfigureHover(n.hoverFrames.Select(UV).ToArray());
            }
            var container=scrollContent??Flow(n,r);
            foreach (var child in n.children) Emit(child,container,resolveFont,atlas);
            if (n.over!=null && n.over.w>0)
            {
                // Positioned ::before / ::after: a layer over the children (no input, outside live layouts).
                var o=n.over;
                var p=o.pads!=null && o.pads.Length==4 ? o.pads : new[]{o.pad,o.pad,o.pad,o.pad};
                var over=Rect("Over",r,r.gameObject.scene);
                over.SetAsLastSibling();
                over.anchorMin=Vector2.zero;over.anchorMax=Vector2.one;
                over.offsetMin=new Vector2(-p[3],-p[2]);over.offsetMax=new Vector2(p[1],p[0]);
                over.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
                RawImage image;
                if(o.border!=null && o.border.Length==4 && o.border.Any(v=>v>0))
                {
                    var sliced=over.gameObject.AddComponent<ViceSlicedImage>();
                    sliced.border=new Vector4(o.border[3],o.border[2],o.border[1],o.border[0]);
                    image=sliced;
                }
                else image=over.gameObject.AddComponent<RawImage>();
                image.texture=atlas;
                image.uvRect=new Rect((float)o.x/atlas.width,1f-(float)(o.y+o.h)/atlas.height,(float)o.w/atlas.width,(float)o.h/atlas.height);
                image.raycastTarget=false;
            }
            if(n.container?.bounds?.Length>0) Container(n,r);
            if(n.timeline)
            {
                var motions=r.GetComponentsInChildren<ViceMotion>(true);
                if(motions.Length==0 || motions.Any(m=>float.IsInfinity(m.Duration)))
                    throw new Exception(n.id+": timeline requires finite animations");
                var timeline=r.gameObject.AddComponent<ViceTimeline>();
                timeline.Configure(motions,n.paused);
                foreach(var child in n.children.Where(c=>c.replay))
                    WireAction(r.GetComponentsInChildren<Button>(true).Single(b=>b.name==child.id),timeline.Play);
            }
            if(n.unfiltered!=null && n.unfiltered.w>0)
            {
                var composite=r.gameObject.AddComponent<ViceComposite>();
                composite.Configure((RawImage)graphic,UV(n.unfiltered));
                var toggle=r.GetComponentsInChildren<Button>(true).Single(b=>b.name==n.filterButton);
                UnityEditor.Events.UnityEventTools.AddPersistentListener(toggle.onClick,composite.Toggle);
                toggle.onClick.SetPersistentListenerState(
                    toggle.onClick.GetPersistentEventCount()-1,UnityEngine.Events.UnityEventCallState.EditorAndRuntime);
            }
        }

        static void WireAction(Button button,UnityEngine.Events.UnityAction action)
        {
            UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,action);
            button.onClick.SetPersistentListenerState(button.onClick.GetPersistentEventCount()-1,
                UnityEngine.Events.UnityEventCallState.EditorAndRuntime);
        }

        public static GameObject Build(string name, string inputDirectory, string outputDirectory,
            Func<string,bool,TMP_FontAsset> resolveFont = null, Action<GameObject> configure = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Use Edit Mode");
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z]\w*$")) throw new ArgumentException(name);
            outputDirectory = outputDirectory.TrimEnd('/');
            if (!outputDirectory.StartsWith("Assets/", StringComparison.Ordinal) &&
                !string.Equals(outputDirectory,"Assets",StringComparison.Ordinal))
                throw new ArgumentException("Output directory must be inside Assets.",nameof(outputDirectory));
            var assetRoot = Path.GetFullPath("Assets");
            var destination = Path.GetFullPath(outputDirectory);
            if (destination != assetRoot && !destination.StartsWith(assetRoot + Path.DirectorySeparatorChar,StringComparison.Ordinal))
                throw new ArgumentException("Output directory must be inside Assets.",nameof(outputDirectory));
            Directory.CreateDirectory(destination);
            if (!AssetDatabase.IsValidFolder(outputDirectory)) AssetDatabase.Refresh();
            resolveFont ??= (_,_) => TMP_Settings.defaultFontAsset
                ? TMP_Settings.defaultFontAsset
                : throw new InvalidOperationException("Import TMP Essentials or supply a TMP font resolver.");
            var data = ReadNode(File.ReadAllText(Path.Combine(inputDirectory,name+".json")));
            if (data.format>Format)
                throw new Exception($"{name}.json uses Vice UI format {data.format}; this importer reads formats 1–{Format}. Update the ViceUI package.");
            buildFormat=data.format;
            ViceUIFonts.Begin();
            bool adaptive = data.fit=="adaptive";
            if (!string.IsNullOrEmpty(data.fit) && !adaptive && data.fit!="fixed")
                throw new Exception($"{name}.json: unknown fit \"{data.fit}\"");
            var atlas = ImportAtlas(name,data,inputDirectory,outputDirectory);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = Rect("ViceUI_"+name,null,scene);
                var canvas = root.gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect=!adaptive && data.widths?.Length>1;
                var scaler = root.gameObject.AddComponent<CanvasScaler>();
                if (adaptive)
                {
                    // ViceResponsive sets the scale from the area; see ViceMedia.FitScale.
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = 1;
                }
                else
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(data.w,data.h);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                }
                root.gameObject.AddComponent<GraphicRaycaster>();
                root.gameObject.AddComponent<ViceSrgbSurface>();
                Emit(data,root,resolveFont,atlas);
                if(data.interaction) root.gameObject.AddComponent<ViceForm>().dialogs=data.dialogs??Array.Empty<string>();
                var main=(RectTransform)root.Find(data.id);
                if (adaptive) { main.pivot=Vector2.one*.5f; Stretch(main); }
                // Keep dark CSS fills in sRGB until the UI shader converts them. Linear
                // Color32 vertices otherwise collapse multiple dark tones into one.
                // Custom layer capture shaders still expect the legacy vertex encoding.
                if(data.interaction && !root.GetComponentInChildren<ViceFlatten>(true))
                    foreach(var uiCanvas in root.GetComponentsInChildren<Canvas>(true))
                        uiCanvas.vertexColorAlwaysGammaSpace=true;
                TMP_Text[] labels=null;
                foreach(var control in root.GetComponentsInChildren<ViceControl>(true)){
                    if(control.spec.labels==null || control.spec.labels.Length==0) continue;
                    labels??=root.GetComponentsInChildren<TMP_Text>(true);
                    control.captions=control.spec.labels.Select(target=>labels.FirstOrDefault(t=>t.name==target.id+"-text")).ToArray();
                    control.Paint();
                }
                BindFields(root,data);
                if(data.interaction) foreach(var list in root.GetComponentsInChildren<ViceList>(true)) list.Keyed=true;
                if(data.themes?.Length>1) BindThemes(name,root,data,atlas,inputDirectory,outputDirectory,resolveFont);
                int profiles=data.viewports?.Length>0?data.viewports.Length:data.widths?.Length??0;
                if(profiles>1 || adaptive) Responsive(data,root,main,atlas,adaptive);
                configure?.Invoke(root.gameObject);
                string path = $"{outputDirectory}/ViceUI_{name}.prefab";
                var prefab = SaveGeneratedPrefab(root.gameObject,path);
                if (!prefab) throw new Exception("Could not save "+path);
                return prefab;
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }


        // Bindings for everything that changes between profiles: geometry, display:none,
        // font size, colours, opacity and decoration tiles.
        static void Responsive(Node data,Transform root,RectTransform main,Texture2D atlas,bool adaptive)
        {
            int profiles=data.viewports?.Length>0?data.viewports.Length:data.widths.Length;
            var targets=new List<ViceResponsive.Binding>();
            Rect UV(Tile t)=>new Rect((float)t.x/atlas.width,1f-(float)(t.y+t.h)/atlas.height,(float)t.w/atlas.width,(float)t.h/atlas.height);
            void Check(Array values,string what,string id)
            {
                if(values!=null && values.Length!=profiles) throw new Exception($"{id}: {what} has {values.Length} entries for {profiles} profiles");
            }
            void Collect(Node node,Transform parent)
            {
                var child=parent.Find(node.id);
                if(!child) throw new Exception("Missing responsive node "+node.id);
                var slot=child;
                if(node.affine) child=child.Find("@axis/"+node.id);
                Check(node.boxes,"boxes",node.id); Check(node.shown,"shown",node.id); Check(node.sizes,"sizes",node.id);
                Check(node.inks,"inks",node.id); Check(node.bgs,"bgs",node.id); Check(node.alphas,"alphas",node.id); Check(node.profileTiles,"profileTiles",node.id);
                var binding=new ViceResponsive.Binding { rect=(RectTransform)slot };
                bool used=false;
                if(node.boxes?.Length>1 && !node.pin.screen)
                {
                    binding.boxes=node.boxes;
                    binding.grid=child.GetComponent<GridLayoutGroup>();
                    binding.column=child.GetComponent<VerticalLayoutGroup>();
                    used=true;
                }
                binding.layout=Inner(node,child).GetComponent<ViceLayout>();
                if(binding.layout && (node.layouts?.Length>1)) used=true;
                if(node.layouts?.Length>0 && node.layouts[0].autoHeight && !child.GetComponent<ContentSizeFitter>())
                    child.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
                if(node.shown?.Length>0)
                {
                    var gate=slot.gameObject.AddComponent<ViceProfileGate>();
                    gate.Configure(!node.hidden,node.shown[0]);
                    binding.gate=gate;
                    binding.shown=node.shown;
                    used=true;
                }
                var text=child.Find(node.id+"-text")?.GetComponent<TMP_Text>();
                if(text && (node.sizes?.Length>0 || text.GetComponent<ViceText>() && (node.typeStyles?.Length>0 || node.spacings?.Length>0)))
                {
                    binding.text=text;
                    binding.sizes=node.sizes;
                    binding.minRatio=text.enableAutoSizing?text.fontSizeMin/Mathf.Max(1e-3f,text.fontSizeMax):1;
                    used=true;
                }
                if(text && node.inks?.Length>0 && !node.button)
                {
                    binding.text=text;
                    binding.inks=node.inks;
                    used=true;
                }
                if(node.bgs?.Length>0 && !node.button && child.TryGetComponent<Image>(out var fill))
                {
                    binding.fill=fill;
                    binding.fills=node.bgs;
                    used=true;
                }
                if(node.alphas?.Length>0 && !node.invisible && !node.flatten)
                {
                    if(!child.TryGetComponent<CanvasGroup>(out var group)) group=child.gameObject.AddComponent<CanvasGroup>();
                    binding.alphas=node.alphas;
                    binding.group=group;
                    used=true;
                }
                if(node.profileTiles?.Length>0)
                {
                    var layer=node.tile!=null && child.Find("Decoration") is Transform deco?deco:child;
                    binding.art=layer.GetComponent<RawImage>();
                    if(!binding.art) throw new Exception(node.id+": decoration tiles per profile need a RawImage");
                    binding.uvs=node.profileTiles.Select(UV).ToArray();
                    used=true;
                }
                if(used) targets.Add(binding);
                foreach(var c in node.children) Collect(c,Inner(node,child));
            }
            foreach(var c in data.children) Collect(c,main);
            var widths=data.legacy || data.format<2 ? data.widths : new[]{ (int)data.w };
            var viewports=data.viewports?.Length>0 ? data.viewports.Select(v=>new Vector2(v.w,v.h)).ToArray()
                : data.widths.Select(w=>new Vector2(w,Mathf.Round(w*9f/16f))).ToArray();
            var reference=data.reference!=null && data.reference.w>0 ? new Vector2(data.reference.w,data.reference.h) : new Vector2(data.w,data.h);
            var responsive=root.gameObject.AddComponent<ViceResponsive>();
            responsive.Configure(adaptive?ViceResponsive.Fit.Adaptive:ViceResponsive.Fit.Fixed,main,reference,
                data.minScale,data.maxScale,data.safeArea,widths,viewports,data.signatures,data.media,targets.ToArray(),data.useMatch?data.match:-1,data.linearMatch);
            responsive.ApplyProfile(0);
        }
    }
}
