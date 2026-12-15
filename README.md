# ViceUI

ViceUI turns trusted local HTML and CSS into native Unity uGUI prefabs. The editor imports the compiler's JSON and texture atlases. The player uses uGUI, TextMesh Pro and the ViceUI runtime components.

## Install

In Unity Package Manager, use **Add package from git URL** with `https://github.com/BostoroProjects/ViceUI.git#v0.4.12`. Use `https://github.com/BostoroProjects/ViceUI.git#main` to follow the development branch. This version targets Unity 6000.6 and uses uGUI 2.6.0.

See [AI.md](AI.md) for the screen authoring and validation workflow.

## Build the sample

1. Import **Basic Screen** from the package's Samples tab and import TMP Essentials if needed.
2. Use Node.js and Chrome or Edge to compile the sample. On a machine with a different browser path, set `VICEUI_BROWSER` to the executable. Use the package's resolved directory for `<package>`.

   ```powershell
   node "<package>/Tools~/viceui.mjs" "Assets/Samples/ViceUI/0.4.12/Basic Screen/Basic.html" "Temp/ViceUI"
   ```

3. In Edit Mode, select **Tools → Vice UI → Import compiled screen…** and open `Temp/ViceUI/Basic.json`. ViceUI writes the prefab and atlas under `Assets/ViceUI/Generated`. Instantiate the prefab in a scene with a configured EventSystem to interact with it.

For automated imports, call `ViceEmporium.ViceUI.Editor.ViceUIPrefabBuilder.Build` with the screen name, compiler output directory and destination under `Assets`. Supply a TMP font resolver to map CSS families to your fonts and a configure callback to attach project behavior before the prefab is saved.

Run `node "<package>/Tools~/doctor.mjs" "<screen-directory>" --all --strict` to check a directory of screens. Browser-side preview scripts and styles can live alongside HTML. The compiler runs those scripts during authoring, so only use trusted source files.

## Changes for 0.4.13

- The compiler tests more atlas widths and exports the smallest layout it finds. Atlas tiles retain their original dimensions and two pixels of padding on each side. Rebuild a screen from HTML to update the JSON and PNG together.
- A live container with `data-clip` can use `overflow: clip` on both axes when all borders and `overflow-clip-margin` are zero. Unity clips its children using RectMask2D.
