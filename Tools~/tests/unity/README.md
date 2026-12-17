# Phase 1 · isolated Unity check of the ViceUI working copy

- `Packages/com.bostoroprojects.viceui` — copy of the working copy (branch `claude/viceui-tz`, commit 80dfff7 + test fixture), embedded so Unity compiles exactly this code.
- `Input/` — JSON and atlases compiled by the new `Tools~/viceui.mjs` (Chrome 158, Linux) and Chrome matrices from `Tools~/matrix.mjs`; `Input/format1` — 0.4 JSON (format 1); `Input/future` — the same JSON marked format 99.
- `Assets/Editor/ViceUIPhase1Tests.cs` — Edit Mode and Play Mode checks; results in `Output/phase1-results.json`, matrices in `Output/*-unity-matrix.json`, frames `Output/*-unity.png`.
- Fonts and TMP Essentials are copied from `output/ViceUI/home-render-project` (Play — SIL OFL 1.1, Russo One — OFL).

Run (from the main project, through `Temp/ve_viceui_command.txt`): `run output/ViceUI/phase1-unity/project ViceUIPhase1Tests.Run`
or by hand: `Unity.exe -batchmode -projectPath <this folder> -executeMethod ViceUIPhase1Tests.Run -logFile Logs/run.log`

For phases 3, 4 and 6 copy `ViceUIChromeBox.cs` alongside the respective check in `Assets/Editor`. It reads the Chrome reference independently of the importer via the framework's `DataContractJsonSerializer`: Unity's `JsonUtility` can truncate recursive fields. Phase 4 also checks a 16-level branch, its leaf width and the following sibling.

## Phase 3 · fonts and text

`ViceUIPhase3Tests.cs` builds `Fonts.json` (format 3) and checks the font chain of every text, automatic sizing, line breaks, the first baseline (±0.05 px) and line widths (±1 px) against Chrome's line boxes in the JSON; then runtime values (white-space, text-transform, escaping), language fonts, inline formatting and bound parts, missing glyphs, `Relayout.json` against `RelayoutLong.json` after a text change (a flex row, a column, an end-aligned row whose labels keep a minimum width and a centred card whose name wraps), a row cloned after a language change, `TextFit.json` against `TextFitLong.json` (boxes sized by their text: left, right and centre anchored labels, flex items of a fixed screen, a button, `line-height: normal` with a fallback glyph, an auto-height paragraph; boxes ±1 px, lines and baselines) and a format 2 import. Copy `Tools~/tests/fixtures/fonts/*.ttf` under `Assets` first.

`run output/ViceUI/phase1-unity/project ViceUIPhase3Tests.Run` — results in `Output/phase3-results.json`, the per-text table in `Output/phase3-texts.json`, the frame in `Output/Fonts-unity.png`.

`ViceUIPhase3Screens.cs` builds every format 3 JSON in `Input/project` (the real screens, compiled with the working copy; their game sprites copied under `Assets` with their `.meta`) at its reference size and measures every visible text against Chrome: face chain, size, lines, first baseline, line widths and starts, the face TMP used for each character, automatic sizing. `run output/ViceUI/phase1-unity/project ViceUIPhase3Screens.Run` — `Output/phase3-screens.json` and `Output/screens/<name>-unity.png` for zoomed pairs with the `-browser.png` frames.

## Phase 4 · live rows

`ViceUIPhase4Tests.cs` builds `Flex.json` (Tools~/tests/fixtures/Flex.html) and compares every box with Chrome (±1 px) as built, after longer texts are set at runtime (`FlexLong.json`), after switching to English (`FlexEn.json`, Chakra Petch lines are taller) and back: `margin-left:auto` in a live row, a nested row whose width follows its texts, a nested row whose height follows its text. It also imports `Relayout.json`, compiled before auto margins existed, and checks that no item gets one. `run output/ViceUI/phase1-unity/project ViceUIPhase4Tests.Run` — `Output/phase4-results.json`.

Node checks of the comparison tools (no Unity): `node "Tools~/tests/compare.test.mjs"` (1:1 only at zero difference, offsets, a tint without a shift, size mismatch, labels) and `node "Tools~/tests/matrix.test.mjs"` (window colour, `<main>` fitted at 1280×720, 1920×1080 and 2560×1080, an opening animation shot at its end, invalid colour).

## Phase 5 · plain HTML

`ViceUIPhase5Tests.cs` builds `Plain.json` (Tools~/tests/fixtures/Plain.html, the shop example of the task with `data-field="price"` and no other ids than the two buttons) and `PlainTwo.json` (the same page with a second card added in HTML only and a breakpoint a game window can reach), both compiled by Chrome into `Input/`. It checks the generated object names, the recognised live header and button states, the price changed from C# through `ViceBindings.Text("price", …)`, hover and press of the buy button (`button:hover` colour and `translateY(-2px)`), the second card's own price key and the switch of the `@media (max-width:1600px)` profile at 1000×1080 and back at 1920×1080. `run output/ViceUI/phase1-unity/project ViceUIPhase5Tests.Run` — `Output/phase5-results.json`.

## Phase 6 · block flow

`ViceUIPhase6Tests.cs` builds `Block.json` (Tools~/tests/fixtures/Block.html: a heading, a paragraph, a section with two boxes and a footer in normal block flow with collapsing margins) and compares every box with Chrome (±1 px) as built, after a longer paragraph is set at runtime (`BlockLong.json`), with the section hidden (`BlockHidden.json`: the footer's and the paragraph's margins collapse) and after both are put back. `run output/ViceUI/phase1-unity/project ViceUIPhase6Tests.Run` — `Output/phase6-results.json`.

`ViceUIPhase6Tests.cs` also builds `Plain.json`, whose main has `padding:clamp(12px, 3vw, 64px)` carried as an expression, and checks the header at windows whose CSS viewport is 1920, 2000 and 2560 px wide and back: 57.6, 60, 64 (the upper limit), 57.6 px.
It then compares every box of the whole page with Chrome at 1920×1080, 2000×1080 and 2560×1080 windows (`Plain-2000x1080.json`, `Plain-2560x1080.json` from `Tools~/tests/reference.mjs`): the live header, the grid whose rows follow the cards, the cards in block flow with the button alone on its line, the fluid padding.
`Flow.json` (row-reverse, column-reverse, CSS order) is compared as built, with a longer first item of the reversed row (`FlowLong.json`) and back.

For the data-match check, run `node Tools~/viceui.mjs Tools~/tests/fixtures/Match.html <isolated-project>/Input build` before phase 1. The coverage generator requires this result. The phase 8 Mono heap delta is diagnostic only. It includes other runtime activity and is not an allocation count.

## Standalone Basic sample

Use a **separate** empty project matching the package's Unity version, with uGUI and TMP Essentials. Embed the package, copy `Samples~/Basic` to `Assets/Samples/Basic` and `Tools~/tests/unity/ViceBasicCheck.cs` to `Assets/Editor`. From the new project run:

```
node Packages/com.bostoroprojects.viceui/Tools~/viceui.mjs Assets/Samples/Basic/Basic.html Input build
Unity -batchmode -projectPath . -executeMethod ViceBasicCheck.Run -logFile Logs/basic.log
```

Inspect `basic-result.txt` and the log. This Edit Mode check builds and instantiates the prefab without game resources, binds two rows, invokes a test listener on the Refresh button's onClick event, and checks keyed reuse, order, text, growth and hiding of spare rows. It does not simulate a pointer or test a Player build.
