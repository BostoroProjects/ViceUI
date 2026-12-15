using UnityEngine;
using UnityEngine.UI;

namespace ViceEmporium.ViceUI
{
    // uGUI invokes the horizontal pass before measuring vertical content.
    // LayoutGroup marks changes dirty and excludes inactive rows.
    public sealed class ViceLayout : LayoutGroup
    {
        [System.Serializable] public struct Style
        {
            public string mode,align,justify;
            public float gapX,gapY,left,right,top,bottom,track,rowHeight;
            public int columns;
            public bool fraction,fit,wrap,ordered;
            // height:auto in CSS: a ContentSizeFitter on the container reads the preferred height.
            public bool autoHeight;
            // min-height of an auto-height container (a block with min-height), 0 when none.
            public float minHeight;
            // Block flow: vertical margins of neighbouring items collapse as in CSS (the larger positive one, the
            // smaller negative one, their sum when the signs differ) instead of adding up.
            public bool collapse;
            // flex-direction:row-reverse or column-reverse (mode keeps row or column): items are laid out from the
            // end in document order, justify-content mirrored.
            public bool reverse;
            // flex-wrap:wrap-reverse: lines stack from the bottom (the cross start), each line mirrored with them.
            public bool crossReverse;
            // Paddings (with the border) and gaps that follow the window or the parent (ViceCss text): left, right,
            // top, bottom, gapX, gapY; empty for a fixed value. Resolved before each layout pass with the screen's
            // CSS viewport (ViceResponsive) and the percentage base of each value.
            public string[] exprs;
            public string content;
            // Positive values are pixels, negative values are fr weights.
            public float[] tracks;
            // A placed grid: items carry their cell (ViceLayoutItem area) and rows are sized as tracks: positive values
            // are pixels, negative values fr weights, 0 auto (the tallest item of the row that spans only it).
            public bool placed;
            public float[] rowTracks;
            // grid-auto-flow of a placed grid: dense packs later items into earlier holes; column flow keeps the cells
            // Chrome resolved (no auto-placement at runtime).
            public bool dense,columnFlow;
        }
        [SerializeField] Style[] styles;
        int profile;
        // @container: this layout's rules in each state of the container above it (ViceContainer); state -1 uses the
        // profile's rules.
        public Style[] states;
        [System.NonSerialized] public int state=-1;
        ref Style Self
        {
            get
            {
                if(state>=0 && states!=null && state<states.Length) return ref states[state];
                return ref styles[profile];
            }
        }
        public void SetContainerState(int index){ if(state==index) return; state=index; SetDirty(); }
        Style Rule => Self;
        struct Cell
        {
            public ViceLayoutItem.Axis axis;
            public float size,grow,shrink;
            public bool frozen,line;
        }
        struct Row { public int first,end; public float height; }
        Row[] rows=System.Array.Empty<Row>();
        int rowCount;
        float[] edges=System.Array.Empty<float>();
        ViceLayoutItem.Style Item(int i)=>rectChildren[i].GetComponent<ViceLayoutItem>().At(profile);
        Cell[] cells=System.Array.Empty<Cell>();

        public void Configure(Style[] rules) { styles=rules; SetDirty(); }
        // The bottom padding (with the border) of the current profile, for boxes that keep inside it (ViceSticky).
        public float PaddingBottom=>styles!=null && profile<styles.Length?Self.bottom:0;
        public float PaddingLeft=>styles!=null && profile<styles.Length?Self.left:0;
        public float PaddingRight=>styles!=null && profile<styles.Length?Self.right:0;

        ViceResponsive responsive;
        bool listening;
        protected override void OnEnable()
        {
            base.OnEnable();
            if(!listening && Dynamic() && (responsive=GetComponentInParent<ViceResponsive>(true)))
            {
                responsive.Changed+=OnViewport;
                listening=true;
            }
        }
        protected override void OnDisable()
        {
            if(listening && responsive) responsive.Changed-=OnViewport;
            listening=false;
            base.OnDisable();
        }
        void OnViewport(ViceResponsive.Metrics m)=>SetDirty();
        bool Dynamic()
        {
            if(styles==null) return false;
            foreach(var s in styles) if(s.exprs!=null && s.exprs.Length>0) return true;
            foreach(Transform child in transform)
                if(child.TryGetComponent<ViceLayoutItem>(out var item) && item.styles!=null)
                    foreach(var s in item.styles) if(s.exprs!=null && s.exprs.Length>0) return true;
            return false;
        }

        // The CSS viewport of the screen: ViceResponsive's current metrics, else the root rectangle.
        Vector2 Viewport()
        {
            if(!responsive) responsive=GetComponentInParent<ViceResponsive>(true);
            if(responsive && responsive.Current.viewport.x>0) return responsive.Current.viewport;
            var root=responsive?responsive.Root:null;
            return root?root.rect.size:new Vector2(1920,1080);
        }

        // Expressions of this profile become numbers for this pass: paddings against the containing block's width
        // (the parent's content box, the viewport for the screen root), gaps against the own content box, item
        // margins against this container's content width.
        void Resolve()
        {
            if(styles==null || profile>=styles.Length) return;
            var vp=Viewport();
            var e=Self.exprs;
            if(e!=null && e.Length==6)
            {
                float parent=vp.x;
                if(!(responsive && responsive.Root==rectTransform) && transform.parent is RectTransform pr)
                {
                    parent=pr.rect.width;
                    if(pr.TryGetComponent<ViceLayout>(out var up) && up.styles!=null && up.profile<up.styles.Length)
                        parent-=up.Self.left+up.Self.right;
                }
                var c=new ViceCss.Context(vp.x,vp.y,parent);
                if(ViceCss.TryEvaluate(e[0],c,out var v)) Self.left=v;
                if(ViceCss.TryEvaluate(e[1],c,out v)) Self.right=v;
                if(ViceCss.TryEvaluate(e[2],c,out v)) Self.top=v;
                if(ViceCss.TryEvaluate(e[3],c,out v)) Self.bottom=v;
                var s=Self;
                if(ViceCss.TryEvaluate(e[4],new ViceCss.Context(vp.x,vp.y,rectTransform.rect.width-s.left-s.right),out v)) Self.gapX=v;
                if(ViceCss.TryEvaluate(e[5],new ViceCss.Context(vp.x,vp.y,rectTransform.rect.height-s.top-s.bottom),out v)) Self.gapY=v;
            }
            float inner=rectTransform.rect.width-Self.left-Self.right;
            var ic=new ViceCss.Context(vp.x,vp.y,inner);
            foreach(var child in rectChildren)
            {
                if(!child.TryGetComponent<ViceLayoutItem>(out var item) || item.styles==null || profile>=item.styles.Length) continue;
                var x=item.At(profile).exprs;
                if(x==null || x.Length<4) continue;
                if(ViceCss.TryEvaluate(x[0],ic,out var v)) item.At(profile).x.before=v;
                if(ViceCss.TryEvaluate(x[1],ic,out v)) item.At(profile).x.after=v;
                if(ViceCss.TryEvaluate(x[2],ic,out v)) item.At(profile).y.before=v;
                if(ViceCss.TryEvaluate(x[3],ic,out v)) item.At(profile).y.after=v;
                // Sizes and limits: width, height, min-width, max-width, min-height, max-height (heights against the
                // content height of this container).
                if(x.Length<10) continue;
                var vc=new ViceCss.Context(vp.x,vp.y,rectTransform.rect.height-Self.top-Self.bottom);
                if(ViceCss.TryEvaluate(x[4],ic,out v)) item.At(profile).x.size=v;
                if(ViceCss.TryEvaluate(x[5],vc,out v)) item.At(profile).y.size=v;
                if(ViceCss.TryEvaluate(x[6],ic,out v)) item.At(profile).x.min=v;
                if(ViceCss.TryEvaluate(x[7],ic,out v)) item.At(profile).x.max=v;
                if(ViceCss.TryEvaluate(x[8],vc,out v)) item.At(profile).y.min=v;
                if(ViceCss.TryEvaluate(x[9],vc,out v)) item.At(profile).y.max=v;
            }
        }
        public void Apply(int index)
        {
            if(profile==index) return;
            profile=index;
            SetDirty();
        }
        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();
            Resolve();
            // The sibling order controls painting. Restore DOM order for layout only.
            if(Rule.ordered)
                for(int i=1;i<rectChildren.Count;i++)
                {
                    int k=i,key=Item(i).order;
                    var item=rectChildren[i];
                    while(k>0 && Item(k-1).order>key)
                    {
                        rectChildren[k]=rectChildren[k-1];
                        k--;
                    }
                    rectChildren[k]=item;
                }
            if(Rule.reverse) rectChildren.Reverse();
            if(Rule.mode=="grid" && Rule.placed) PlaceItems(Rule);
            // Flex lines report their content width, so a parent line can size a nested row with width:auto.
            float preferred=0;
            var r=Rule;
            if(r.mode!="grid" && rectChildren.Count>0)
            {
                float sum=0,max=0;
                for(int i=0;i<rectChildren.Count;i++)
                {
                    var a=Item(i).x;
                    float length=a.percent?0:Width(i,a,0)+a.before+a.after;
                    sum+=length;
                    max=Mathf.Max(max,length);
                }
                preferred=r.left+r.right+(r.mode=="row"&&!r.wrap?sum+(rectChildren.Count-1)*r.gapX:max);
            }
            // A grid of fixed tracks is as wide as its tracks (a grid wider than its scroll view).
            else if(r.mode=="grid")
            {
                if(r.tracks!=null && r.tracks.Length>0)
                {
                    float sum=0;
                    foreach(var t in r.tracks) if(t>0) sum+=t;
                    preferred=r.left+r.right+sum+(r.tracks.Length-1)*r.gapX;
                }
                else if(r.columns>0 && !r.fraction && r.track>0) preferred=r.left+r.right+r.columns*r.track+(r.columns-1)*r.gapX;
            }
            SetLayoutInputForAxis(0,-1,preferred,0,0);
        }
        public override void CalculateLayoutInputVertical()
        {
            var s=Rule;
            float preferred=0;
            if(s.mode=="grid" && s.placed) preferred=s.top+s.bottom+PlacedRows(s,true);
            else if(s.mode=="grid")
            {
                if(s.rowHeight<=0) preferred=s.top+s.bottom+MeasureGridRows(s,Columns(s));
                else
                {
                    int total=Grid(s,-1);
                    preferred=s.top+s.bottom+total*s.rowHeight+Mathf.Max(0,total-1)*s.gapY;
                }
            }
            else if(s.wrap && s.mode=="column") preferred=rectTransform.rect.height;
            else if(s.wrap) preferred=s.top+s.bottom+MeasureRows(s);
            else if(rectChildren.Count>0)
            {
                // Flex without wrapping: a column stacks its items, a row takes the tallest item.
                float sum=0,max=0,prevAfter=0;
                bool collapse=s.collapse && s.mode=="column",prevLine=false;
                for(int i=0;i<rectChildren.Count;i++)
                {
                    var a=Item(i).y;
                    bool line=Item(i).line;
                    var text=a.auto && !a.percent?TextOf(rectChildren[i]):null;
                    float length=a.ratio>0&&Ratio(i,out float rh)?rh:a.percent?0:a.auto&&rectChildren[i].TryGetComponent<ViceLayout>(out var sub)?sub.preferredHeight:
                        text?text.PreferredHeight(rectChildren[i].rect.width):a.size;
                    float lead=collapse && i>0 && !line && !prevLine?Collapse(prevAfter,a.before)-prevAfter:a.before;
                    length=Mathf.Clamp(length,a.min,a.max)+lead+a.after;
                    if(s.mode=="row" && (Item(i).align=="baseline" || Item(i).align=="auto" && s.align=="baseline")) length+=a.drop-BaselineTop(s);
                    prevAfter=a.after;prevLine=line;
                    sum+=length;
                    max=Mathf.Max(max,length);
                }
                preferred=s.top+s.bottom+(s.mode=="column"?sum+(rectChildren.Count-1)*s.gapY:max);
            }
            SetLayoutInputForAxis(0,-1,Mathf.Max(preferred,s.minHeight),0,1);
        }
        public override void SetLayoutHorizontal()=>Arrange(0);
        public override void SetLayoutVertical()=>Arrange(1);

        int Columns(Style s)
        {
            if(s.columns>0) return s.columns;
            float space=rectTransform.rect.width-s.left-s.right;
            int count=Mathf.Max(1,Mathf.FloorToInt((space+s.gapX+.001f)/(s.track+s.gapX)));
            return s.fit?Mathf.Max(1,Mathf.Min(count,rectChildren.Count)):count;
        }

        int Grid(Style s,int axis)
        {
            int cols=Columns(s);
            if(axis==0)
            {
                float available=rectTransform.rect.width-s.left-s.right-(cols-1)*s.gapX;
                if(edges.Length<cols+1) edges=new float[cols+1];
                bool custom=s.tracks!=null && s.tracks.Length==cols;
                float weight=custom?0:cols;
                if(custom) foreach(float track in s.tracks)
                    if(track<0) weight-=track; else available-=track;
                float unit=weight>0?Mathf.Max(0,available/weight):0;
                edges[0]=s.left;
                for(int i=0;i<cols;i++)
                {
                    float width=custom?(s.tracks[i]<0?-unit*s.tracks[i]:s.tracks[i]):
                        s.fraction?Mathf.Max(s.track,unit):s.track;
                    edges[i+1]=edges[i]+width+s.gapX;
                }
            }
            int col=0,row=0;
            bool autoRows=s.rowHeight<=0;
            if(autoRows && axis!=0) MeasureGridRows(s,cols);
            float y=s.top;
            for(int i=0;i<rectChildren.Count;i++)
            {
                int span=rectChildren[i].TryGetComponent<ViceLayoutItem>(out var cell)?
                    Mathf.Clamp(cell.At(profile).span,1,cols):1;
                // Row heights are measured in the vertical pass; the horizontal pass only counts rows.
                if(col+span>cols){ if(axis==1) y+=(autoRows?rowHeights[row]:s.rowHeight)+s.gapY; row++;col=0; }
                if(axis==0) SetChildAlongAxis(rectChildren[i],0,edges[col],edges[col+span]-edges[col]-s.gapX);
                if(axis==1) SetChildAlongAxis(rectChildren[i],1,y,autoRows?rowHeights[row]:s.rowHeight);
                col+=span;
            }
            return col>0?row+1:0;
        }

        // A placed grid: columns from the tracks (pixels and fr shares of the free width), rows from rowTracks; each item
        // covers its cell (column, span, row, span) and stretches over it.
        float[] rowEdges=System.Array.Empty<float>();
        int[] Area(int i)=>i<placedAreas.Count?placedAreas[i]:new[]{0,1,0,1};
        readonly System.Collections.Generic.List<int[]> placedAreas=new System.Collections.Generic.List<int[]>();
        // The column tracks of a placed grid: the authored ones, or as many as fit for repeat(auto-fill/auto-fit).
        float[] autoTracks=System.Array.Empty<float>();
        float[] PlacedTracks(Style s)
        {
            if(s.tracks!=null && s.tracks.Length>0 || !(s.track>0)) return s.tracks??System.Array.Empty<float>();
            float space=rectTransform.rect.width-s.left-s.right;
            int count=Mathf.Max(1,Mathf.FloorToInt((space+s.gapX+.001f)/(s.track+s.gapX)));
            if(autoTracks.Length!=count) autoTracks=new float[count];
            for(int i=0;i<count;i++) autoTracks[i]=s.fraction?-1:s.track;
            return autoTracks;
        }
        // CSS grid auto-placement (row flow) over the visible items: items with both lines given keep their cell, items
        // with a row only take the first free columns of that row, the others follow the cursor (sparse) or the first
        // hole that fits (dense). Spans and the explicit column count come from the cells Chrome resolved.
        void PlaceItems(Style s)
        {
            placedAreas.Clear();
            int n=rectChildren.Count,cols=PlacedTracks(s).Length;
            var source=new int[n][];var definite=new int[n];
            for(int i=0;i<n;i++)
            {
                var st=rectChildren[i].TryGetComponent<ViceLayoutItem>(out var item)?item.At(profile):default;
                source[i]=st.area!=null && st.area.Length==4?st.area:new[]{0,1,0,1};
                definite[i]=s.columnFlow?3:st.definite;
                cols=Mathf.Max(cols,(definite[i]&1)!=0?source[i][0]+source[i][1]:source[i][1]);
                placedAreas.Add(null);
            }
            var taken=new System.Collections.Generic.HashSet<long>();
            bool Free(int c,int r,int cs,int rs){ if(c<0||c+cs>cols) return false; for(int y=r;y<r+rs;y++) for(int x=c;x<c+cs;x++) if(taken.Contains((long)y*4096+x)) return false; return true; }
            void Take(int i,int c,int r){ var a=source[i]; placedAreas[i]=new[]{c,a[1],r,a[3]}; for(int y=r;y<r+a[3];y++) for(int x=c;x<c+a[1];x++) taken.Add((long)y*4096+x); }
            for(int i=0;i<n;i++) if(definite[i]==3) Take(i,source[i][0],source[i][2]);
            for(int i=0;i<n;i++)
            {
                if(definite[i]!=2) continue;
                int c=0;while(!Free(c,source[i][2],source[i][1],source[i][3]) && c<cols) c++;
                Take(i,Mathf.Min(c,Mathf.Max(0,cols-source[i][1])),source[i][2]);
            }
            int row=0,col=0;
            for(int i=0;i<n;i++)
            {
                if(definite[i]==3 || definite[i]==2) continue;
                int cs=Mathf.Min(source[i][1],cols),rs=source[i][3];
                if(s.dense){ row=0;col=0; }
                if((definite[i]&1)!=0)
                {
                    int c=source[i][0];
                    if(!s.dense && c<col) row++;
                    while(!Free(c,row,cs,rs)) row++;
                    Take(i,c,row);col=c+cs;
                    continue;
                }
                while(!Free(col,row,cs,rs)){ col++; if(col+cs>cols){ col=0;row++; } }
                Take(i,col,row);col+=cs;
            }
        }
        // The height an item asks of its rows: its own height when the CSS gives one, else its content (a nested
        // layout, a text), else the height Chrome gave it (content that is not laid out again).
        float ItemHeight(int i)
        {
            var child=rectChildren[i];
            var y=child.TryGetComponent<ViceLayoutItem>(out var item)?item.At(profile).y:default;
            if(item && !y.auto && y.size>0) return Mathf.Clamp(y.size,y.min,y.max);
            if(Ratio(i,out float ratioHeight)) return ratioHeight;
            float h=child.TryGetComponent<ViceLayout>(out var sub)?sub.preferredHeight:
                TextOf(child) is ViceText text?text.PreferredHeight(child.rect.width):item?y.size:child.rect.height;
            return item?Mathf.Clamp(h,y.min,y.max):h;
        }
        // An item with a size of its own keeps it at the start of its cell; one without stretches over the cell.
        void PlaceInCell(int i,int axis,float start,float length)
        {
            if(rectChildren[i].TryGetComponent<ViceLayoutItem>(out var item))
            {
                var a=axis==0?item.At(profile).x:item.At(profile).y;
                if(!a.auto && a.size>0 && a.max>0) length=Mathf.Clamp(a.size,a.min,a.max);
                else if(a.max>0) length=Mathf.Clamp(length,a.min,a.max);
            }
            SetChildAlongAxis(rectChildren[i],axis,start,length);
        }
        // Row sizes (into rowEdges); returns their sum with the gaps. content: fr rows take their content height (the
        // container's height follows them) instead of a share of the container's height.
        float PlacedRows(Style s,bool content)
        {
            int count=s.rowTracks?.Length??0;
            for(int i=0;i<rectChildren.Count;i++){ var a=Area(i); count=Mathf.Max(count,a[2]+a[3]); }
            if(rowHeights.Length<count) rowHeights=new float[count];
            float Track(int r)=>s.rowTracks!=null && r<s.rowTracks.Length?s.rowTracks[r]:s.rowHeight>0?s.rowHeight:0;
            float weight=0,fixedSum=0;
            for(int r=0;r<count;r++){ float t=Track(r); rowHeights[r]=t>0?t:0; if(t<0) weight-=t; }
            // Content of items that span one row sizes auto rows (and fr rows as their minimum).
            for(int i=0;i<rectChildren.Count;i++)
            {
                var a=Area(i);
                if(a[3]!=1 || Track(a[2])>0) continue;
                rowHeights[a[2]]=Mathf.Max(rowHeights[a[2]],ItemHeight(i));
            }
            // An item spanning rows that is taller than them grows the auto and fr rows it covers evenly.
            for(int i=0;i<rectChildren.Count;i++)
            {
                var a=Area(i);
                if(a[3]<2) continue;
                float sum=(a[3]-1)*s.gapY;int flexible=0;
                for(int r=a[2];r<a[2]+a[3];r++){ sum+=rowHeights[r]; if(Track(r)<=0) flexible++; }
                float need=ItemHeight(i);
                if(flexible>0 && need>sum)
                    for(int r=a[2];r<a[2]+a[3];r++) if(Track(r)<=0) rowHeights[r]+=(need-sum)/flexible;
            }
            if(weight>0 && !content && !s.autoHeight)
            {
                for(int r=0;r<count;r++) if(Track(r)>=0) fixedSum+=rowHeights[r];
                float free=rectTransform.rect.height-s.top-s.bottom-Mathf.Max(0,count-1)*s.gapY-fixedSum;
                float unit=Mathf.Max(0,free/weight);
                for(int r=0;r<count;r++) if(Track(r)<0) rowHeights[r]=Mathf.Max(rowHeights[r],-Track(r)*unit);
            }
            float total=Mathf.Max(0,count-1)*s.gapY;
            for(int r=0;r<count;r++) total+=rowHeights[r];
            // align-content:normal stretches auto rows to fill a container that is taller than its tracks (a card
            // stretched by the row of the grid around it), when no fr row takes the space.
            if(!content && !s.autoHeight && weight<=0)
            {
                int autos=0;
                for(int r=0;r<count;r++) if(Track(r)==0) autos++;
                float free=rectTransform.rect.height-s.top-s.bottom-total;
                if(autos>0 && free>.01f)
                {
                    for(int r=0;r<count;r++) if(Track(r)==0) rowHeights[r]+=free/autos;
                    total+=free;
                }
            }
            return total;
        }
        void Placed(Style s,int axis)
        {
            if(axis==0)
            {
                var tracks=PlacedTracks(s);
                int cols=tracks.Length;
                for(int i=0;i<rectChildren.Count;i++){ var a=Area(i); cols=Mathf.Max(cols,a[0]+a[1]); }
                if(edges.Length<cols+1) edges=new float[cols+1];
                float available=rectTransform.rect.width-s.left-s.right-Mathf.Max(0,cols-1)*s.gapX,weight=0;
                for(int c=0;c<cols;c++){ float t=c<tracks.Length?tracks[c]:0; if(t<0) weight-=t; else available-=t; }
                float unit=weight>0?Mathf.Max(0,available/weight):0;
                edges[0]=s.left;
                for(int c=0;c<cols;c++)
                {
                    float t=c<tracks.Length?tracks[c]:0;
                    edges[c+1]=edges[c]+(t<0?-t*unit:t)+s.gapX;
                }
                for(int i=0;i<rectChildren.Count;i++)
                {
                    var a=Area(i);
                    PlaceInCell(i,0,edges[a[0]],edges[a[0]+a[1]]-edges[a[0]]-s.gapX);
                }
                return;
            }
            PlacedRows(s,false);
            int rows=0;
            for(int i=0;i<rectChildren.Count;i++){ var a=Area(i); rows=Mathf.Max(rows,a[2]+a[3]); }
            rows=Mathf.Max(rows,s.rowTracks?.Length??0);
            if(rowEdges.Length<rows+1) rowEdges=new float[rows+1];
            rowEdges[0]=s.top;
            for(int r=0;r<rows;r++) rowEdges[r+1]=rowEdges[r]+rowHeights[r]+s.gapY;
            for(int i=0;i<rectChildren.Count;i++)
            {
                var a=Area(i);
                PlaceInCell(i,1,rowEdges[a[2]],rowEdges[a[2]+a[3]]-rowEdges[a[2]]-s.gapY);
            }
        }

        // grid-auto-rows:auto: each row is as tall as its tallest item (a nested live container's content, a text's
        // lines, else the item's own height), and the items stretch to it, as in CSS grid with align-items:normal.
        float[] rowHeights=System.Array.Empty<float>();
        float MeasureGridRows(Style s,int cols)
        {
            if(rowHeights.Length<rectChildren.Count) rowHeights=new float[rectChildren.Count];
            int col=0,row=0;
            if(rectChildren.Count>0) rowHeights[0]=0;
            for(int i=0;i<rectChildren.Count;i++)
            {
                var child=rectChildren[i];
                int span=child.TryGetComponent<ViceLayoutItem>(out var cell)?Mathf.Clamp(cell.At(profile).span,1,cols):1;
                if(col+span>cols){ row++;col=0;rowHeights[row]=0; }
                float h=Ratio(i,out float rh)?rh:child.TryGetComponent<ViceLayout>(out var sub)?sub.preferredHeight:
                    TextOf(child) is ViceText text?text.PreferredHeight(child.rect.width):child.rect.height;
                rowHeights[row]=Mathf.Max(rowHeights[row],h);
                col+=span;
            }
            int count=col>0?row+1:0;
            float total=Mathf.Max(0,count-1)*s.gapY;
            for(int k=0;k<count;k++) total+=rowHeights[k];
            return total;
        }

        static float Length(ViceLayoutItem.Axis a,float space)=>Mathf.Clamp(a.percent?a.size*space:a.size,a.min,a.max);

        // Text items with width or height auto follow their current text, as in CSS.
        static ViceText TextOf(RectTransform child)
        {
            var label=child.Find(child.name+"-text");
            return label && label.TryGetComponent<ViceText>(out var text)?text:null;
        }
        float Width(int i,ViceLayoutItem.Axis a,float space)
        {
            if(!string.IsNullOrEmpty(a.content))
            {
                var text=TextOf(rectChildren[i]);
                float content=text?(a.content=="min"?text.MinContentWidth():text.PreferredWidth()):
                    rectChildren[i].TryGetComponent<ViceLayout>(out var box)?box.preferredWidth:a.size;
                if(a.content=="fit") content=Mathf.Min(content,space-a.before-a.after);
                return Mathf.Clamp(content,a.min,a.max);
            }
            if(a.auto && !a.percent)
            {
                var text=TextOf(rectChildren[i]);
                if(text) return Mathf.Clamp(text.PreferredWidth(),a.min,a.max);
                // a nested row with width:auto is as wide as its items
                if(rectChildren[i].TryGetComponent<ViceLayout>(out var sub) && sub.Rule.mode=="row" && !sub.Rule.wrap)
                    return Mathf.Clamp(sub.preferredWidth,a.min,a.max);
            }
            return Length(a,space);
        }

        void WrapHorizontal(Style s,float space)
        {
            if(rows.Length<rectChildren.Count) rows=new Row[rectChildren.Count];
            rowCount=0;
            int first=0;
            while(first<rectChildren.Count)
            {
                int end=first;
                float used=0,margins=0;
                while(end<rectChildren.Count)
                {
                    var item=Item(end);
                    var a=item.x;
                    float width=Width(end,a,space);
                    float extra=width+a.before+a.after+(end==first?0:s.gapX);
                    if(end>first && used+extra>space+.001f) break;
                    used+=extra;
                    margins+=a.before+a.after;
                    cells[end-first]=new Cell{axis=a,size=width,grow=item.grow,shrink=item.shrink*width};
                    end++;
                }
                rows[rowCount++]=new Row{first=first,end=end};
                PlaceLine(first,end-first,0,space-margins-(end-first-1)*s.gapX,s.left,s.gapX,s.justify);
                first=end;
            }
        }

        // flex-direction:column with flex-wrap: items fill a column down to the container's height, then start the next
        // column to the right; a column is as wide as its widest item (items stretch to it), align-content spreads the
        // columns, justify-content the items inside a column. The container's height must be its own.
        float[] lineWidths=System.Array.Empty<float>();
        void WrapColumns(Style s,int axis)
        {
            int count=rectChildren.Count;
            if(rows.Length<count) rows=new Row[count];
            if(lineWidths.Length<count) lineWidths=new float[count];
            float spaceX=Mathf.Max(0,rectTransform.rect.width-s.left-s.right),spaceY=Mathf.Max(0,rectTransform.rect.height-s.top-s.bottom);
            float Height(int i)
            {
                var a=Item(i).y;
                if(a.ratio>0) return Mathf.Clamp(rectChildren[i].rect.width/a.ratio,a.min,a.max);
                if(a.auto && !a.percent && rectChildren[i].TryGetComponent<ViceLayout>(out var sub)) return Mathf.Clamp(sub.preferredHeight,a.min,a.max);
                if(a.auto && !a.percent && TextOf(rectChildren[i]) is ViceText text) return Mathf.Clamp(text.PreferredHeight(rectChildren[i].rect.width),a.min,a.max);
                return Length(a,spaceY);
            }
            rowCount=0;
            for(int first=0;first<count;)
            {
                int end=first;float used=0,width=0;
                while(end<count)
                {
                    var a=Item(end).y;
                    float extra=Height(end)+a.before+a.after+(end==first?0:s.gapY);
                    if(end>first && used+extra>spaceY+.001f) break;
                    used+=extra;
                    var x=Item(end).x;
                    width=Mathf.Max(width,Width(end,x,spaceX)+x.before+x.after);
                    end++;
                }
                lineWidths[rowCount]=width;
                rows[rowCount++]=new Row{first=first,end=end,height=width};
                first=end;
            }
            if(axis==0)
            {
                float total=Mathf.Max(0,rowCount-1)*s.gapX;
                for(int k=0;k<rowCount;k++) total+=lineWidths[k];
                float free=spaceX-total,start=s.left,gap=s.gapX;
                Spread(s.content,rowCount,free,ref start,ref gap);
                float extra=s.content=="normal"||s.content=="stretch"?Mathf.Max(0,free)/Mathf.Max(1,rowCount):0;
                for(int k=0;k<rowCount;k++)
                {
                    float lineWidth=lineWidths[k]+extra;
                    for(int i=rows[k].first;i<rows[k].end;i++)
                    {
                        var item=Item(i);var a=item.x;
                        string align=item.align=="auto"?s.align:item.align;
                        float room=lineWidth-a.before-a.after;
                        float size=a.auto&&(align=="normal"||align=="stretch")?Mathf.Clamp(room,a.min,a.max):Width(i,a,spaceX);
                        float x=start+a.before+a.offset+Alignment(align)*(room-size);
                        if(s.crossReverse) x=s.left+s.left+spaceX-x-size;
                        SetChildAlongAxis(rectChildren[i],0,x,size);
                    }
                    start+=lineWidth+gap;
                }
                return;
            }
            for(int k=0;k<rowCount;k++)
            {
                int first=rows[k].first,n=rows[k].end-first;
                float margins=0;
                for(int i=0;i<n;i++)
                {
                    var item=Item(first+i);var a=item.y;float h=Height(first+i);
                    cells[i]=new Cell{axis=a,size=h,grow=item.grow,shrink=item.shrink*h};
                    margins+=a.before+a.after;
                }
                PlaceLine(first,n,1,spaceY-margins-(n-1)*s.gapY,s.top,s.gapY,s.justify);
            }
        }

        // The smallest line-top offset among the baseline-aligned items of a row (they keep Chrome's offsets relative to
        // each other); 0 when none.
        float BaselineTop(Style s)
        {
            if(s.mode!="row") return 0;
            float min=float.MaxValue;
            for(int i=0;i<rectChildren.Count;i++)
            {
                var item=Item(i);
                if(item.align=="baseline" || item.align=="auto" && s.align=="baseline") min=Mathf.Min(min,item.y.drop);
            }
            return min==float.MaxValue?0:min;
        }

        // aspect-ratio: the height follows the box's width.
        bool Ratio(int i,out float height)
        {
            var a=rectChildren[i].TryGetComponent<ViceLayoutItem>(out var item)?item.At(profile).y:default;
            height=a.ratio>0?Mathf.Clamp(rectChildren[i].rect.width/a.ratio,a.min,a.max):0;
            return a.ratio>0;
        }
        float CrossHeight(int i,ViceLayoutItem.Axis a,float space)
        {
            if(a.ratio>0) return Mathf.Clamp(rectChildren[i].rect.width/a.ratio,a.min,a.max);
            // a nested container with height:auto is as tall as its content (grid, wrapped or single line)
            if(a.auto && !a.percent && rectChildren[i].TryGetComponent<ViceLayout>(out var sub))return Mathf.Clamp(sub.preferredHeight,a.min,a.max);
            if(a.auto && !a.percent) { var text=TextOf(rectChildren[i]); if(text) return Mathf.Clamp(text.PreferredHeight(rectChildren[i].rect.width),a.min,a.max); }
            return Length(a,space);
        }

        float MeasureRows(Style s)
        {
            float total=Mathf.Max(0,rowCount-1)*s.gapY;
            for(int k=0;k<rowCount;k++)
            {
                ref var line=ref rows[k];
                line.height=0;
                for(int i=line.first;i<line.end;i++)
                {
                    var a=Item(i).y;
                    line.height=Mathf.Max(line.height,CrossHeight(i,a,rectTransform.rect.height)+a.before+a.after);
                }
                total+=line.height;
            }
            return total;
        }

        void WrapVertical(Style s,float space)
        {
            if(rowCount==0)return;
            float free=space-MeasureRows(s),start=s.top,gap=s.gapY;
            Spread(s.content,rowCount,free,ref start,ref gap);
            float extra=s.content=="normal"||s.content=="stretch"?Mathf.Max(0,free)/rowCount:0;
            for(int k=0;k<rowCount;k++)
            {
                var line=rows[k];
                float height=line.height+extra;
                for(int i=line.first;i<line.end;i++)
                {
                    var item=Item(i);
                    var a=item.y;
                    string align=item.align=="auto"?s.align:item.align;
                    float room=height-a.before-a.after;
                    float size=a.auto&&(align=="normal"||align=="stretch")?
                        Mathf.Clamp(room,a.min,a.max):CrossHeight(i,a,space);
                    float y=start+a.before+a.offset+Alignment(align)*(room-size);
                    if(s.crossReverse) y=s.top+s.top+space-y-size;
                    SetChildAlongAxis(rectChildren[i],1,y,size);
                }
                start+=height+gap;
            }
        }

        void Arrange(int axis)
        {
            var s=Rule;
            bool x=axis==0;
            float start=x?s.left:s.top;
            float space=Mathf.Max(0,rectTransform.rect.size[axis]-start-(x?s.right:s.bottom));
            float gap=x?s.gapX:s.gapY;
            int count=rectChildren.Count;
            if(s.mode=="grid" && s.placed){ Placed(s,axis);return; }
            if(s.mode=="grid"){ Grid(s,axis);return; }
            if(cells.Length<count) cells=new Cell[count];
            if(s.wrap && s.mode=="column")
            {
                WrapColumns(s,axis);
                return;
            }
            if(s.wrap)
            {
                if(x) WrapHorizontal(s,space); else WrapVertical(s,space);
                return;
            }
            if(count==0)return;
            bool main=x==(s.mode=="row");
            float available=space-(count-1)*gap;
            float minDrop=BaselineTop(s);
            for(int i=0;i<count;i++)
            {
                var child=rectChildren[i];
                var item=child.GetComponent<ViceLayoutItem>().At(profile);
                var a=x?item.x:item.y;
                var align=item.align=="auto"?s.align:item.align;
                float length=x?Width(i,a,space):CrossHeight(i,a,space);
                float room=space-a.before-a.after;
                if(!main && a.auto && string.IsNullOrEmpty(a.content) && !(a.ratio>0) && (align=="stretch" || align=="normal")) length=room;
                length=Mathf.Clamp(length,a.min,a.max);
                if(!main)
                {
                    float shift=align=="baseline"&&!x?a.drop-minDrop:Alignment(align)*(room-length);
                    SetChildAlongAxis(child,axis,start+a.before+a.offset+shift,length);
                    continue;
                }
                cells[i]=new Cell{axis=a,size=length,grow=item.grow,shrink=item.shrink*length,line=item.line};
                available-=a.before+a.after;
            }
            if(!main) return;
            PlaceLine(0,count,axis,available,start,gap,s.reverse?Mirror(s.justify):s.justify);
        }

        static void Spread(string mode,int count,float free,ref float start,ref float gap)
        {
            start+=Alignment(mode)*free;
            if(free<=0)return;
            if(mode=="space-between"&&count>1)gap+=free/(count-1);
            if(mode=="space-around"){start+=free/(2*count);gap+=free/count;}
            if(mode=="space-evenly"){start+=free/(count+1);gap+=free/(count+1);}
        }
        void PlaceLine(int first,int count,int axis,float available,float start,float gap,string justify)
        {
            float free=Distribute(count,available);
            // Auto margins take the positive free space in equal shares; justify-content then has nothing to spread.
            int autos=0;
            for(int i=0;i<count;i++) autos+=(cells[i].axis.autoBefore?1:0)+(cells[i].axis.autoAfter?1:0);
            float share=autos>0 && free>0?free/autos:0;
            if(autos>0) free=Mathf.Min(free,0);
            Spread(justify,count,free,ref start,ref gap);
            bool collapse=axis==1 && Rule.collapse;
            float prevAfter=0;
            for(int i=0;i<count;i++)
            {
                var c=cells[i];
                // Collapsing margins: the space between two items is Collapse(after, before), not their sum.
                if(collapse && i>0 && !c.line && !cells[i-1].line) start+=Collapse(prevAfter,c.axis.before)-prevAfter-c.axis.before;
                start+=c.axis.before+(c.axis.autoBefore?share:0);
                SetChildAlongAxis(rectChildren[first+i],axis,start+c.axis.offset,c.size);
                start+=c.size+c.axis.after+(c.axis.autoAfter?share:0)+gap;
                prevAfter=c.axis.after;
            }
        }

        static float Collapse(float a,float b)=>a>=0&&b>=0?Mathf.Max(a,b):a<0&&b<0?Mathf.Min(a,b):a+b;

        static string Mirror(string justify)=>justify=="flex-start"||justify=="start"||justify=="normal"?"flex-end":justify=="flex-end"||justify=="end"?"flex-start":justify;

        static float Alignment(string value)=>value=="center"?.5f:value=="flex-end"||value=="end"?1:0;

        // Freeze clamped items, then redistribute the remainder among siblings.
        float Distribute(int count,float available)
        {
            float free=available;
            for(int i=0;i<count;i++) free-=cells[i].size;
            bool grow=free>0;
            for(int pass=0;pass<count && Mathf.Abs(free)>.001f;pass++)
            {
                float weight=0;
                for(int i=0;i<count;i++)
                    if(!cells[i].frozen) weight+=grow?cells[i].grow:cells[i].shrink;
                if(weight<=0) break;
                bool clamped=false;
                float unit=free/weight;
                for(int i=0;i<count;i++)
                {
                    ref var c=ref cells[i];
                    if(c.frozen) continue;
                    float desired=c.size+unit*(grow?c.grow:c.shrink);
                    float next=Mathf.Clamp(desired,c.axis.min,c.axis.max);
                    if(next!=desired) { c.frozen=true; clamped=true; }
                    free-=next-c.size;
                    c.size=next;
                }
                if(!clamped) break;
            }
            return free;
        }
    }
}
