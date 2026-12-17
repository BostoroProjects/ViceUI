# sRGB overlay

The sRGB renderer blends supported native uGUI draws in display sRGB, then presents the layer with ordinary Unity alpha blending at the original Canvas's HUD position. It is not a full-frame sRGB compositor. The original authored raycasters, focus targets, game UI Toolkit documents and event handlers stay in place.

## Automatic surface ownership (0.5 candidate)

A newly generated ViceUI root has a `ViceSrgbSurface`. It is enabled by default in this candidate. Existing generated `ViceUI_*` prefabs with the supported ViceUI lifecycle components register when instantiated in Play. A child ViceUI under an eligible outer ViceUI shares that surface; a child under an unrelated root Canvas does not take over that Canvas. Do not attach a ViceUI surface marker to a foreign or shared native HUD. Keep those canvases separate if they need reliably independent painting.

The marker drives the session late in the frame, disposes it on hide, recreates its target on real viewport changes and restores the stock renderer when it stops meeting its safeguards. `ViceSrgbSurface.UsesSrgb` reports an active real presentation, not a requested option. `RenderSize` gives the current pixel size, `Status` explains the effective state, and `UseSrgb=false` on the owning root is the immediate escape hatch. A nested surface follows its parent owner rather than creating a second layer.

On a project with a default URP asset and an unambiguous compatible installation of TMP Essentials under Assets, the Editor derives the TMP adapter and its reference in `Assets/ViceUI.Generated/Resources/ViceUI`. The package includes only its own UI/presentation shaders. It does not redistribute TMP shader source, overwrite a different local shader, or change the project's selected rendering pipeline. A missing or incompatible adapter leaves native drawing available. Explicitly review and regenerate the local adapter after a TMP upgrade; a locally modified generated file is not automatically replaced.

## Current test profile and safe fallback

Windows D3D12, Unity 6000.6, URP Linear, full Screen Space - Overlay primary viewport; package-level Play fixture verified at 1280x720 and 1920x1080. Stock uGUI and TMP Mobile materials, Texture2D atlases, nested stencil and rectangular clipping were exercised in that fixture. The verified package fixture is not evidence of universal authored-screen coverage, other pipeline/backends, custom shaders or standalone Player performance. Unsupported graphics, textures, camera and sorting conditions remain on native rendering; a fallback is not counted as using the new path. Check the actual view and its accepted resolution before changing release status.

## Advanced manual API

Call `ViceSrgbOverlay.TryEnable` with the existing native root, package UI and presentation shaders, compatible TMP adapter and a configuration action for the temporary URP camera (no shadows or post-processing). Do not replace, enable, retarget or repurpose this camera. Turn off the automatic surface before taking manual ownership; a concurrent session is rejected. Call `Tick` in LateUpdate and `Dispose` on close. `srgb:false` selects the diagnostic linear-control layer, not the normal renderer; call `Disable` for stock drawing.

A/B test against native output on the actual view, including live input and focus through the original EventSystem, translucent foreground and lower and upper HUD, hiding or resizing, and masks/scroll behavior. Warm before measuring and exclude screenshot readback from performance samples.
