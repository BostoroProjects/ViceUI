using System;
using UnityEngine;

namespace ViceEmporium.ViceUI
{
    /// <summary>Declares a root Canvas as one generated ViceUI rendering surface.</summary>
    /// <remarks>
    /// A surface owns the whole draw subtree. Input stays on the authored Canvas.
    /// Keep unrelated HUD on its own Canvas; do not attach this to its shared parent.
    /// </remarks>
    [AddComponentMenu("ViceUI/sRGB Surface")]
    [RequireComponent(typeof(Canvas))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30000)]
    public sealed class ViceSrgbSurface : MonoBehaviour
    {
        [SerializeField] bool useSrgb = true;
        ViceSrgbOverlay session;
        Canvas source;
        int retryFrame;
        Vector2Int lastSize;

        /// <summary>Emergency native-render switch for this authored surface.</summary>
        public bool UseSrgb
        {
            get => useSrgb;
            set
            {
                if (useSrgb == value) return;
                useSrgb = value;
                Stop(value ? "Waiting for a rendered canvas." : "Disabled on this ViceUI surface.");
                retryFrame = 0;
            }
        }

        /// <summary>
        /// Whether this surface, or its owning outer ViceUI surface, has a real presentation active.
        /// This reports the effective path, not merely the requested preference.
        /// </summary>
        public bool UsesSrgb
        {
            get
            {
                var owner = Owner;
                return owner && owner.session != null && owner.session.IsActive && owner.session.IsPresenting;
            }
        }

        public string Status
        {
            get
            {
                var owner = Owner;
                return owner && owner != this ? "Inherited from " + owner.name + ": " + owner.status : status;
            }
        }

        /// <summary>The actual pixel viewport of the active presentation, or 0 by 0 for stock drawing.</summary>
        public Vector2Int RenderSize
        {
            get
            {
                var owner = Owner;
                var target = owner ? owner.session?.LayerTexture : null;
                return target ? new Vector2Int(target.width, target.height) : default;
            }
        }

        string status = "Waiting for a rendered canvas.";

        ViceSrgbSurface Owner
        {
            get
            {
                if (!source) return null;
                var root = source.rootCanvas;
                return root == source ? this : (root ? root.GetComponent<ViceSrgbSurface>() : null);
            }
        }

        void OnEnable()
        {
            source = GetComponent<Canvas>();
            retryFrame = 0;
        }

        void OnDisable() => Stop("ViceUI surface is hidden.");

        void LateUpdate()
        {
            if (!Application.isPlaying || !source) return;
            if (!useSrgb)
            {
                Stop("Disabled on this ViceUI surface.");
                return;
            }
            // A nested ViceUI is painted by its outer ViceUI if eligible, never by taking
            // over a foreign parent Canvas. In particular this does not change a Raycaster.
            if (source.rootCanvas != source)
            {
                Stop("This mount is nested under a non-ViceUI Canvas; native ordering retained.");
                return;
            }
            if (session != null)
            {
                session.Tick();
                status = session.Status;
                if (session.IsActive) return;
                session.Dispose();
                session = null;
                retryFrame = Time.frameCount + 2;
            }
            if (!ViceSrgbOverlay.TryGetViewport(source, out var size))
            {
                status = "The root Canvas does not cover the supported primary viewport.";
                return;
            }
            if (size != lastSize)
            {
                lastSize = size;
                retryFrame = 0;
            }
            if (Time.frameCount < retryFrame) return;
            retryFrame = Time.frameCount + 60;

            if (!ViceSrgbShaderSet.TryResolve(out var ui, out var tmp, out var presentation))
            {
                status = "ViceUI shader resources or the locally generated TMP adapter are unavailable.";
                return;
            }
            // On supported hardware this owns only an isolated proxy camera. It never
            // reads or reconfigures one of the host cameras.
            var candidate = new ViceSrgbOverlay();
            var active = candidate.TryEnable(source, ui, tmp, presentation, ViceSrgbUrpCamera.Configure);
            status = candidate.Status;
            if (active) session = candidate;
            else candidate.Dispose();
        }

        void Stop(string reason)
        {
            session?.Dispose();
            session = null;
            status = reason;
        }

        // Legacy generated prefabs before the explicit marker register from their own
        // ViceUI controllers. A name alone is never searched globally or taken as proof.
        internal static void RegisterLegacy(Component evidence)
        {
            if (!Application.isPlaying || !evidence) return;
            for (var current = evidence.transform; current; current = current.parent)
            {
                if (!current.TryGetComponent<Canvas>(out _)) continue;
                if (!current.name.StartsWith("ViceUI_", StringComparison.Ordinal)) return;
                if (!current.TryGetComponent<ViceSrgbSurface>(out _)) current.gameObject.AddComponent<ViceSrgbSurface>();
                return;
            }
        }
    }
}
