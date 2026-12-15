# Working with ViceUI

Read [AGENTS.md](AGENTS.md) and [README.md](README.md) before making changes. This repository contains a standalone Unity package. `Runtime/` provides the uGUI and TextMesh Pro components, `Editor/` builds prefabs from JSON and atlases, and `Tools~/` contains the compiler and Doctor. The self-contained sample is `Samples~/Basic/Basic.html`.

## Editing a screen

1. Use trusted local HTML files. The browser runs their scripts during compilation. Keep an explicit `<head>`, a closing `</body>` tag, and one `<main>`. Give exported nodes unique IDs using Latin letters, digits, hyphens, and underscores. Preserve IDs and `data-field` or `data-loc` keys referenced by code.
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
