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
        }
        [System.Serializable] public struct Style
        {
            public Axis x,y;
            public float grow,shrink;
            public string align;
            public int span,order;
        }
        public Style[] styles;
    }
}
