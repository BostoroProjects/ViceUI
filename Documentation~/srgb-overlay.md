# Optional sRGB overlay

This is a narrow, explicit opt-in for a stable uGUI overlay Canvas. It blends the supported native drawing data inside the UI layer in display sRGB, then presents that layer with ordinary Unity alpha blending at the original Canvas's place in the HUD. It is **not** a full-frame sRGB compositor. Importing the package, authoring a prefab, or following a generated example does not turn it on.

## Verified profile and fallback

The first profile is Unity 6000.6, Windows D3D12, Linear, URP and a fixed 1920×1080 Game View, primary display. Use a Screen Space - Overlay root, one effective sorting stratum, stock UI/Default and TMP Mobile materials, Texture2D atlases, and no active Mask or RectMask2D. There's no required URP dependency in the package; the URP host configures the isolated secondary camera. Don't promise other graphics APIs, resolutions, custom materials, dynamic GPU textures, alternate sorting strata, masks, or Player performance from this profile.

The original Canvas, GraphicRaycasters, UI Toolkit panels, event handlers and uGUI input geometry stay in place. The visual result is a separate non-interactive draw layer. Geometry, source positions, textures and tint are observed; unchanged inner layers are reused. The native HUD and scene behind it blend normally every frame. The original drawing path remains in use by default and restores on ineligible state or unsupported material/viewport/hierarchy changes. If your app applies material uniforms in place or mutates generated hierarchy outside its normal update loop, keep the option off or explicitly disable/re-enable before replacing the view.

## Wire an eligible view

1. In the project, import TMP Essentials. Select the project's **TextMeshPro/Mobile/Distance Field** shader asset, then run **Tools > ViceUI > Optional sRGB Overlay > Generate adapter from selected TMP Mobile shader**. Save a new adapter .shader under Assets. The generator uses your installed shader and its local include, refuses unknown structure or a non-matching existing file, and does not change the stock shader. Regenerate deliberately after upgrading TMP. Keep the package-owned UI and presentation shaders and the generated project shader by reference, rather than relying on a runtime Shader.Find.
2. Explicitly create a **ViceSrgbOverlay** handle and call **TryEnable** only when your setting is on. Pass the original root Canvas, shaders **ViceSrgbOverlayUI.shader**, the generated TMP adapter, and **ViceSrgbOverlayPresentation.shader**, plus your host camera configuration. On URP, disable post-processing and shadows for the supplied secondary camera. Do not retarget the camera, enable it, change its culling mask, or otherwise repurpose it.
3. Call **Tick** in LateUpdate after your view has updated. Dispose or call **Disable** when the view closes or the option turns off. **Status** explains fallback. A second session on the same root declines without touching the first. The optional **srgb: false** argument is a like-for-like *diagnostic linear control*, not the way to disable normal rendering; call Disable for the native path.

Test in the actual view: compare stock vs the diagnostic linear control before looking for sRGB improvement, verify event targets and focus at fixed points, then toggle in motion and during a normal app transition. Measure Editor and Player separately; in Editor, warm before comparing off/on/off and keep screenshot readback out of the timed frames.

## Current Play evidence

The 1080p Perushatnya Game/Pockets integration exercised 110 original draws, live focus and the unchanged mixed UI Toolkit/uGUI ordering. On the independently checked scene the hybrid reduced strong RGB differences against Chrome mainly in the card interiors, while preserving lower and upper HUD order. No production prefab, camera configuration, default setting or package dependency changes to enable it automatically.
