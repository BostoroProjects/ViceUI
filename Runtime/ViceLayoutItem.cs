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
        }
        public Style[] styles;
    }
}
