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
        }
        public Style[] styles;
    }
}
