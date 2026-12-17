# Changelog

## 0.5.0

- Generated native ViceUI overlay canvases automatically use display-sRGB blending where the installed pipeline, actual viewport, material and stacking are supported. This leaves native raycasting, focus and unrelated HUD unchanged. Disable the owning ViceSrgbSurface to get the native renderer.
- A compatible live Camera image, such as Character's preview, remains a native draw. The renderer does not reproduce another camera or sample its previous frame. Unsupported ordering, alpha or GPU inputs deliberately use the existing native renderer. The optional TMP adapter is generated locally when the compatible URP/TMP combination is available.
- Responsive 0.5 improvements include adaptive width/height matching, CSS states in fixed interactive pages, fractional captures and keyframes, anchored animation, and stable ordering of inline input content. Dialogs restore focus only to available controls; equivalent prefab rebuilds preserve child references.
- QA can use independent recursive Chrome references, optional software rendering for repeatable captures, and separate visual/input evidence for masks. Compiler/layout format remains 3, with version metadata now 0.5.0.

Validated in Unity 6000.6.9f1, Windows D3D12, Linear URP: all 23 normal Perushatnya screen cases at each of 1280x720 and 1920x1080, plus isolated fallback and mask checks. Warm Editor sampling showed typical +0.83/+0.32 ms median p50 delta (720p/1080p) over eight measured surfaces; moving Effects/Transforms can cost about 1.6 to 2.3 ms p50. This is an Editor observation, not standalone FPS. Other backends, display modes and a built/stripped Player were not tested.
