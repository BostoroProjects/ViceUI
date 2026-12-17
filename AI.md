# Working with ViceUI

Read [AGENTS.md](AGENTS.md) and [README.md](README.md) before making changes. This repository contains a standalone Unity package. `Runtime/` provides the uGUI and TextMesh Pro components, `Editor/` builds prefabs from JSON and atlases, and `Tools~/` contains the compiler and Doctor. The self-contained sample is `Samples~/Basic/Basic.html`.

## Editing a screen

1. Use trusted local HTML files. The browser runs their scripts during compilation. Keep an explicit `<head>`, a closing `</body>` tag, and one `<main>`. Give actions and game bindings stable explicit IDs. Other nodes can use generated IDs. Write explicit IDs using Latin letters, digits, hyphens, and underscores. Preserve IDs and `data-field` or `data-loc` keys referenced by code.
2. Run Doctor on the screen. When changing the compiler, shared components, or styles, use `--all` to check every screen in the source directory. Set `VICEUI_BROWSER` to the Chrome or Edge executable if it is installed in a different location.
3. Compile the screen to JSON and an atlas, then import it in Unity through **Tools → Vice UI → Import compiled screen…**. Verify the result in a scene with an EventSystem. For runtime changes, check the affected bindings, input behavior, and layout in Unity.

Run these commands from the repository root:

```powershell
node "Tools~/doctor.mjs" "Samples~/Basic" Basic --strict --json
node "Tools~/doctor.mjs" "Samples~/Basic" --all --strict
node "Tools~/viceui.mjs" "Samples~/Basic/Basic.html" "output/ViceUI"
node "Tools~/matrix.mjs" "Samples~/Adaptive" Adaptive --out "output/ViceUI/matrix"
node "Tools~/tests/media.test.mjs"
node "Tools~/tests/text.test.mjs"
```

For a package installed through Package Manager, run the scripts from the resolved package directory and pass paths to your project's HTML files or screen directory. See the README for the sample import path. Make package source changes in a Git working copy.

## Checks by change type

| Change | What to verify |
| --- | --- |
| New HTML attribute or CSS property | Create a minimal screen, run strict Doctor, check the expected JSON property or atlas output, and inspect the resulting element on the imported prefab. |
| Prefab generation | Import newly compiled output. If the format changed, also import saved data from the previous version. |
| Runtime layout | Test the same prefab in a wide and a narrow container. Check positions and sizes, then restore the original width. |
| Window size, `@media`, `data-fit` | Run `Tools~/matrix.mjs` on the screen, then `ViceUIMatrix.Run` on the imported prefab with that `matrix.json`. Check thresholds at −1, 0 and +1 px, a live resize (1920×1080 → narrow → ultrawide → back) and the 0.4 `data-widths` choice. |
| Fonts or text | Run `Tools~/tests/text.test.mjs`, then import `Fonts.json` and compare `ViceUIPrefabBuilder.MeasureTexts` (lines, first baseline, line widths) with the JSON line boxes. Check `ViceUIFonts.Issues` after the build and set a long and a short value through `ViceText`. |
| List binding or input | Bind new data or perform the interaction in a scene with an EventSystem, then check the resulting state. |

If cards stop wrapping, start with a minimal HTML screen at the working and failing widths. Compare the browser layout, the JSON values, the prefab's initial layout, and how it changes when narrowed in Unity. Fix the layer where the actual behavior first diverges from the expected behavior.

## Diagnostics

Doctor exits with `0` on success, `1` when a check fails, and `2` for invalid arguments. With `--strict`, warnings affect the overall result. `screens[].ok` indicates whether an individual screen compiled successfully.

In `screens[].issues`, read `code`, `severity`, and `message`. When available, `width`, `theme`, `id`, `property`, and `line` help locate the issue. Line numbers are approximate. For generated nodes, inspect the source template. `VUI100` indicates a compiler error and `VUI101` indicates a failure to run the compiler or retrieve its report.

Doctor checks structure and supported HTML and CSS properties. Verify visual fidelity, game bindings, and performance separately in Unity.

## Development preview

Use one main, for example `<main data-interaction><button id="ok">OK</button><p data-field="price">120</p></main>`. Include a local font and style the full screen. Anonymous wrappers get structural names. For named slots use `<template data-component="panel"><div><slot name="title">Default</slot></div></template>`, `<vice-use id="panel" data-component="panel"><span slot="title">Shop</span></vice-use>` and templates.js. The compiler expands templates automatically. Add the game action once per instance in C#.

```csharp
var form=screen.GetComponent<ViceForm>();
form["ok"].Action+=_=>screen.GetComponent<ViceBindings>().Text("price","150");
```

Run `node Tools~/doctor.mjs Samples~/Basic Basic --strict --json`. Read ok and screens[].issues[]. VUI090 flags a discarded embedded or inline declaration. VUI091 reports a same-block fallback. VUI092 flags an unknown element, VUI093 a binding inside static artwork. VUI094 compares keys to the previous JSON on build. A null line means no unambiguous location. Inspect the generated prefab, keyboard focus and rendered frames even when strict mode passes.

COVERAGE.md and coverage.json are produced by `node Tools~/coverage.mjs <results> <screen-directory>` from phaseN-results.json and the HTML inventory. The project integration tests for phases 8–10 use FormLab, CatalogLab, HudLab and the editor-only ViceLabActions.cs supplied by the consuming project. Copy these to the isolated project as in its check-labs.ps1. The package and Basic sample have no game dependencies.

## Adaptive scaling and motion

Use `<main data-fit="adaptive" data-match="0.5">` to match Unity's logarithmic width/height blend. Zero follows width, one follows height. Without this attribute the smaller scale wins as before. The min/max scale limits apply after blending. Check pinned controls at both narrow and wide aspect ratios. Fixed screens cannot use data-match.

Positive fractional CSS iteration counts are supported up to 100000. For example, `animation: fade 2s linear -.5s 1.25 alternate both` finishes at 75% of the forward curve after two seconds. Independent opacity and transform animations still require disjoint properties and the same play state.

On fixed pages with data-interaction, button pseudo-states are inferred from CSS. For appearance:none, range omits the automatic fill and select omits the chevron. Multi-select remains a TMP dropdown.

For UI Toolkit reference panels use `data-match="0.5" data-match-mode="linear"`. The arithmetic blend reproduces PanelSettings. The default logarithmic mode reproduces CanvasScaler. Pinned keyframes animate inside a separate layout slot. Use pixel translations for these tracks.

For a static opaque solid background that shifts colour in a linear Unity project, `data-slice="1"` stores the CSS fill in a 4×4 sRGB atlas tile. Leave it off fills that need runtime tinting.

For a box-shadow inside a clear positioning wrapper the compiler can now retain an opaque ancestor colour for linear-space compensation. Do not rely on a single baked tint over changing or intersecting content. Compare a full frame as well as the halo at the target resolution.

Use a nonempty data-field or data-loc key on an inline element with fallback text. A single bound span may contain preserved line breaks. Clearing and refilling adjacent values keeps DOM order. Run ranges use UTF-16 units, as in JavaScript slice and C# Substring; this does not imply a glyph exists in the selected font.

The editor reads nested children separately from node styles so a deep wrapper does not silently truncate a gradient or a subtree. The importer rejects malformed children arrays and nesting beyond 128 levels; the dedicated Phase 7 fixture exercises 14 levels.
