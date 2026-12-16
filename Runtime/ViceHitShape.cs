using UnityEngine;

namespace ViceEmporium.ViceUI
{
    // Cuts the hits of a box that keeps its own graphic (a button with states) to a CSS clip-path: the outline lives in
    // a hidden ViceShape child, stretched over the box.
    [DisallowMultipleComponent]
    public sealed class ViceHitShape : MonoBehaviour, ICanvasRaycastFilter
    {
        public ViceShape shape;
        public bool IsRaycastLocationValid(Vector2 screenPoint,Camera eventCamera)=>!shape || shape.IsRaycastLocationValid(screenPoint,eventCamera);
    }
}
