# ViceUI

Read [README.md](README.md) before making changes. Build commands, the sample screen, and Doctor diagnostics are documented in [AI.md](AI.md).

## Where to make changes

| Symptom or task | Files |
| --- | --- |
| HTML or CSS is converted incorrectly to JSON or an atlas | `Tools~/viceui.mjs` |
| Doctor misses an issue or reports a false positive | `Tools~/diagnostics.mjs`, `Tools~/doctor.mjs` |
| The JSON and atlas are correct but the prefab is built incorrectly | `Editor/ViceUIPrefabBuilder.cs` and the relevant module in `Editor/` |
| The prefab is built correctly but its layout breaks as the width changes | `Runtime/ViceLayout.cs`, `Runtime/ViceLayoutItem.cs`, `Runtime/ViceResponsive.cs` |
| Changes to the in-game Chip, its data, or its source HTML | Perushatnya project, `Tools/ViceUI/AI.md` |

## Compatibility

- Edit package files in a Git working copy. Preserve the `.meta` files and GUIDs when moving or renaming existing Unity components and assets.
- Preserve the HTML IDs and the `data-field` and `data-loc` keys used by project code. When changing the JSON format, verify the compiler and importer with both new and existing data.
- Keep the package installable in a clean Unity project. Connect game assets and behavior through the import settings and configuration callback in the consuming project.

## Verification

- For HTML or CSS changes, run Doctor in strict mode and rebuild a minimal example that demonstrates the change.
- For prefab generation changes, inspect the JSON or atlas and import the result into Unity. For runtime changes, reproduce the affected behavior in Unity.
- Report the scenario you tested, the result, and any checks you could not run.
