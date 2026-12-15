using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // Stored on the item so pooled rows and new clones carry all width profiles.
    public sealed class ViceLayoutItem : MonoBehaviour
    {
        [System.Serializable] public struct Axis
        {
            public float size,min,max,before,after,offset;
            public bool percent,auto;
            // margin:auto along the main axis of a flex line: takes an equal share of the free space.
            public bool autoBefore,autoAfter;
            // width/height: min-content, max-content or fit-content (the content's size, never stretched); empty for others.
            public string content;
            // aspect-ratio on the height axis: width / height, the height follows the width; 0 when none.
            public float ratio;
            // align-items/align-self baseline in a flex row: the item's offset from the line top in Chrome; items are
            // shifted by their offset minus the smallest one, so their first baselines meet as they did.
            public float drop;
        }
        [System.Serializable] public struct Style
        {
            public Axis x,y;
            public float grow,shrink;
            public string align;
            public int span,order;
            // Margins that follow the window or the parent (ViceCss text): x.before, x.after, y.before, y.after;
            // empty for a fixed value. Resolved by the parent ViceLayout before each layout pass.
            public string[] exprs;
            // An inline-level box alone on its line in block flow (a button under a paragraph): its margins do not
            // collapse with the neighbours', the line box keeps them apart.
            public bool line;
            // A placed grid item (grid-template-areas, lines, spans across rows, dense or column flow): column, column
            // span, row, row span, 0-based, as Chrome resolved them.
            public int[] area;
            // Which of the cell's lines the CSS gives (1: column, 2: row); the others come from auto-placement and are
            // found again when items are hidden, shown or added.
            public int definite;
        }
        public Style[] styles;
        // @container: this item's rules in each state of the container above it (ViceContainer); state -1 uses the
        // profile's rules.
        public Style[] states;
        [System.NonSerialized] public int state=-1;
        public ref Style At(int profile)
        {
            if(state>=0 && states!=null && state<states.Length) return ref states[state];
            return ref styles[profile];
        }
    }
}
