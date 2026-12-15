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

## Window size, area and scale

Four sizes take part in fitting a screen to a window:

| Size | Meaning |
| --- | --- |
| Window | The canvas pixel rectangle: the game window, or a render texture for a camera canvas. |
| Area | The part of the window the screen may use: the whole window, the safe area with `data-safe-area`, or the parent rectangle for a nested canvas (in window pixels). |
| CSS viewport | The size of `<main>` in CSS pixels, the value `@media` rules and `%` lengths see. |
| Canvas scale | Window pixels per CSS pixel (`Canvas.scaleFactor`). |

The compiler, the importer and `ViceResponsive` use one formula, `ViceMedia.FitScale` in C# and `fitScale` in `Tools~/media.mjs`:

```text
scale    = clamp(min(area.w / reference.w, area.h / reference.h), minScale, maxScale)   // maxScale 0 = no limit
viewport = area / scale
```

Two calculations with the default `data-reference="1920x1080"` and `data-min-scale` of 2/3:

- 2560×1080 window: min(2560/1920, 1080/1080) = min(1.333, 1) = 1, so the scale is 1 and the CSS viewport is 2560×1080. The extra 640 px go to elements anchored to the sides.
- 1280×1024 window: min(1280/1920, 1024/1080) = min(0.667, 0.948) = 0.667, which equals the minimum, so the scale is 2/3 and the CSS viewport is 1920×1536. The page is laid out for 1536 CSS px of height, so rules such as `(min-height: 1300px)` apply.

`data-min-scale="0"` removes the lower limit (`data-max-scale="0"` removes the upper one). The scale is then the smaller of the two ratios, so the CSS viewport is never narrower or shorter than the reference: a 900×1200 window gets scale 0.469 and a 1920×2560 viewport. Use it for screens whose layout only ever grows from the approved reference design.

`<main>` chooses the mode:

- **Fixed** (default, 0.4 behavior): `<main>` keeps its CSS size, CanvasScaler scales it with *Expand*. With `data-widths`, profiles are 16:9 widths and the nearest one to `min(width, height × 16/9)` is used, exactly as in 0.4. Without `data-widths`, `@media` rules on width, height, aspect ratio and orientation are evaluated on the window size in pixels.
- **Adaptive**: `<main data-fit="adaptive" data-reference="1920x1080" [data-min-scale="0.667"] [data-max-scale="0"] [data-range="960x540 3840x2160"] [data-safe-area]>`. `<main>` fills the area. Absolute children with `px`, `%` or `calc(% ± px)` positions become anchors; `display`, font size, colours, opacity, grid and flex settings and decoration tiles change by profile. A profile is a region of viewport sizes where every `@media` condition has the same value; the compiler samples each threshold at −1, 0 and +1 px and checks every sample against Chrome.

The runtime evaluates `width`, `height`, `aspect-ratio`, `orientation` (and their `min-`/`max-`, range and `device-` forms). Other media features are evaluated by Chrome once at build time and reported as `VUI030`. Geometry that changes inside a profile without a runtime rule is `VUI031`; decoration stretched between profiles is `VUI032`; decoration hidden in the reference profile of a fixed screen is `VUI034`.

`node "<package>/Tools~/matrix.mjs" <screen-directory> <Screen|--all> [--size WxH] [--out dir]` lays a screen out in Chrome at the standard window matrix (4:3, 16:10, 16:9, 4K, ultrawide, odd sizes, and 900×1200 for adaptive screens), checks `innerWidth`, `innerHeight`, `devicePixelRatio`, the chosen profile and `@media` results, and writes `matrix.json`, `matrix.html` and frames. `ViceUIMatrix.Run` lays the imported prefab out at the same sizes in Unity, through the real canvas and through `ViceResponsive.Simulate`, and reports every element more than 1 px away from Chrome.

JSON format 2 adds `fit`, `reference`, `minScale`, `maxScale`, `safeArea`, `viewports`, `signatures`, `media` and per-profile node values. Format 3 adds the font chain, the full typography and Chrome's line boxes of every text node, inline runs and language fonts (see *Fonts and text*). The importer still reads formats 1 and 2 with their 0.4 text (automatic sizing); a newer format stops with a message to update the package.

## Fonts and text

From JSON format 3 every text node is drawn as Chrome draws it, with no automatic sizing:

- **Fonts.** The compiler resolves `font-family`, the numeric `font-weight` and `font-style` with the CSS font matching rules against the page's `@font-face` rules and exports the chain of faces, including which face draws which characters. The importer finds each face's TTF or OTF file by its project path or, failing that, by its file name anywhere under `Assets`, and uses a dynamic TMP font asset built from it (an existing one with the same source file is reused). A chain of several fonts gets its own asset, `ViceUI <first> + <second>…`, whose fallbacks are the other faces in CSS order. A face Chrome synthesizes (bold or italic it lacks) is synthesized by TMP; a real bold or italic face is never emboldened again.
- **Project settings.** **Tools → Vice UI → Font settings** creates `ViceUIFontSettings`: the folder for generated font assets, their sampling size, padding, atlas size and render mode, and explicit entries (family, weight, italic → TMP font asset or font file) for families without a usable `@font-face`. A font resolver passed to `ViceUIPrefabBuilder.Build` is still used for format 1 and 2 files and for families Chrome drew with a system font.
- **Languages.** `<main data-langs="en de">` makes the compiler read the fonts under each language, so rules such as `:root:lang(ru){--font:Play}` work. `ViceBindings.Localize(translate, language)` or `ViceText.SetLanguage(root, language)` switches them at runtime; call it before binding list rows, which keep the language (and the profile) of the row they are cloned from. `ViceBindings.Localize(translate)` without a language changes the strings only.
- **Line box.** Font size, `line-height`, `letter-spacing`, `word-spacing`, padding and border become TMP settings that put the first baseline where Blink puts it (rounded ascent and descent, half the leading rounded down), also in flex or grid containers that centre or end-align the text and in `<button>` elements, which centre their content vertically. Labels whose glyphs come from fallback fonts or formatted parts are generated once more so the baseline stays there; with `line-height: normal` the fallback fonts' ascent and descent join the line box, as in Blink. The compiler's measuring probes ignore page rules such as `main *{position:absolute}`.
- **Boxes sized by their text.** An absolutely positioned element without a width, or a flex or grid item, whose box Chrome sizes by its text (shrink-to-fit width, auto height) keeps doing so: the compiler probes it with a short and a long text and exports the widest it may grow and the edges that move (left, right or both; up, down or both). `ViceText` resizes the box to each new value, so a longer translation grows the box instead of wrapping and a shorter one shrinks it. Inside a live container (`ViceLayout`) the container sizes its items instead.
- **Breaking and overflow.** `white-space` (`normal`, `nowrap`, `pre`, `pre-wrap`, `pre-line`), no-break spaces, `word-break: break-all`, `overflow-wrap`, `text-overflow: ellipsis`, `-webkit-line-clamp`, `text-align` and `text-decoration` (underline, line-through) are kept.
- **Values bound later.** `ViceText` applies CSS white-space processing and `text-transform` (with `ß` → `SS`, ligatures and final sigma) to values set through `ViceBindings`, and escapes them so a value is never read as TMP markup. A longer value lays its live container (`data-layout`) out again, as in the browser: a row aligned to the end grows towards the start, `min-width` keeps a label at least as wide as in the reference language, and a centred column moves its other items when a name wraps to a second line. Outside a live container the text box follows its value (see above) but its neighbours stay where Chrome put them.
- **Shrinking is opt-in.** `data-shrink="0.8"` on a text element lets TMP reduce its size down to 80 % when a value does not fit. Without it the size never changes.
- **Inline formatting.** A block whose children are only `span`, `strong`, `b`, `em`, `i`, `u`, `s`, `small`, `sub`, `sup`, `br` (and similar phrasing elements) without ids becomes one label with styled runs: font, size, colour, letter-spacing, decoration and the `sub`/`sup` offset. `data-field` or `data-loc` on such an element binds that part only.

| Code | Severity | Meaning |
| --- | --- | --- |
| VUI040 | error | An `@font-face` file is missing or Chrome cannot load it |
| VUI041 | warning | A family has no `@font-face`: Chrome used a system font, Unity uses the settings entry, the project resolver or TMP's default font |
| VUI042 | error | WOFF, WOFF2 or a collection: Unity imports TTF and OTF |
| VUI043 | error | No font of the chain has a character of the text |
| VUI044 | warning | Bold or italic is synthesized because the face is missing |
| VUI045 | warning | The font file is outside a Unity project |
| VUI046 | warning | A text property is not exported (`text-indent`, `font-variant-caps`, `font-feature-settings`, `font-stretch`, unsupported `white-space` values) |
| VUI047 | warning | A word is longer than its line: Chrome lets it overflow, TMP breaks it |
| VUI050–VUI054 | importer | Font file not in the project, system family substituted, synthesized face, missing glyph, new chain asset (`ViceUIFonts.Issues` after a build) |

Known differences that remain: TMP does not join `fi`/`fl` ligatures, it breaks a word longer than the line (VUI047), it synthesizes bold and italic in its own way (VUI044), and a line that holds `sub` or `sup` or glyphs from a fallback font with other metrics can sit up to a few pixels from Chrome's line box.

## Live rows and pixel comparison

Live containers (`data-layout`) lay their items out again when a text, the language or the container width changes:

- **Auto margins.** `margin-left:auto` (or right, top, bottom along the main axis of a flex line) takes an equal share of the free space of the line, as in the browser: the item and everything after it keep to the end of the line, and `justify-content` has nothing left to spread. The compiler reads the keyword through the typed OM (`getComputedStyle` reports the used length) and exports `autoBefore` / `autoAfter`; JSON without these fields imports as before.
- **Nested rows.** A live row with `width:auto` inside another line is as wide as its items, and a nested live container with `height:auto` is as tall as its content. A header whose left part is a row of texts and whose right part keeps to the edge, or a subtitle row in a column, follows a longer translation without fixed widths.
- **Heights by font.** A text box with `line-height:normal` takes the line height of its current font (Chrome: rounded ascent plus descent), so with `data-langs` a language drawn with a taller font makes the box and the content below move, as a UI Toolkit label does.

`Tools~/compare.mjs <run.json> [--before <report.json>] [--require-exact]` compares rendered frame pairs (a reference such as an original UI Toolkit screen and its ViceUI copy) without resizing, blurring or shifting them: frames of different sizes stop with an error. For the whole frame and each zone (from the real bounds of both renders) it reports changed pixels without a threshold, the largest and mean channel difference, the share above 24/255, the offsets of the element boxes and of the visible content (and its weighted centre), alpha separately. It writes `report.json`, `report.md` and `index.html`: a filter *only differences*, an overlay slider, plain and amplified difference, zoomed zones and the command that reproduces each frame. **1:1** is reported only for a pair with no changed pixel at all; *layout matches* means the visible content of every zone is within one pixel. `labels` in `run.json` name both sides (by default *Оригинал* and *ViceUI*), `pairs` describes them.

To compare the page itself with its Unity copy, `Tools~/matrix.mjs <dir> <Screen> --size WxH --background #rrggbb --fit-shots` shoots the page on an opaque window colour (the colour the Unity frame was captured on) with `<main>` of a fixed screen fitted into the window as Unity shows it, scale `min(W/w, H/h)`, centred, under the @media profile of that window. Finite animations are paused at their end before measuring and shooting; measurements in `matrix.json` stay those of the unscaled page.

## Plain HTML

A screen is the one `<main>` of the document; nothing outside it is exported. A document without `<main>` stops with VUI001, which names the element that looks like the root (`<div class="app">` → change the tag to `main`; selectors by class and id keep working) or says how many top-level elements there are. Two `<main>` elements also stop with VUI001.

Elements need no id of their own. Before validation and export every unnamed element gets one from its place in the structure: the nearest explicit id above it (or `main`), then the tag path below it, a tag counted among its siblings from the second on — `main.header.h1`, `cards.article-2.p`. The same document gives the same names at every window size and in every theme; inline parts of a text block (`strong`, `em`, `span`…) and the insides of controls and `data-static` stay unnamed. Generated names contain dots, author ids cannot (VUI002), so the two never collide; nodes with a generated name carry `"auto": true` in the JSON. Give an explicit, stable id to whatever the game refers to — a button action, a `data-field`, a list row — and leave the rest unnamed. When a rebuild into the same folder no longer produces generated ids of the previous build, VUI060 lists the missing and the new ones (`renamed` in the `--json` report of a build).

Loose text next to boxes (`<li>Item<ul>…</ul></li>`, `<div>Price <b>12</b><button>Buy</button></div>`) becomes its own text node: each run of text and inline formatting (`span`, `b`, `strong`, `em`, `a`…) is wrapped in a span with a generated name. List markers are drawn by Chrome outside the element tree, so each visible `::marker` becomes a real text node with the same text, font and colour, measured where Chrome put it: for `list-style-position:outside` the item's box grows to the left by the marker width (an item with its own background, border, shadow or outline keeps no outside marker, VUI062), for `inside` on one line the same box, on several lines a run at the start of the text. `disc`, `circle`, `square`, `decimal`, `decimal-leading-zero`, latin letters, roman numerals and string markers are written; other styles are reported with VUI062. `h1`–`h6`, `p`, `ul`/`ol`/`li` (with `start`, `reversed`, `value`), `dl`/`dt`/`dd`, `figure`/`figcaption`, `pre`, `hr`, `blockquote` and tables (`thead`, `tbody`, `tr`, `th`, `td`, `colspan`) are exported as boxes and texts where Chrome laid them out.

On plain pages (below) what a 0.4 screen marks by hand is read from the HTML and CSS: a `button` that has its own `:hover`, `:focus`, `:focus-visible`, `:active` or `:disabled` rule gets `data-states`; a flex or grid container that Unity can lay out again gets `data-layout` (rows or a non-wrapping column, supported alignments, grid columns in px, fr or `repeat(…, minmax(Npx, 1fr))` and rows in px). A container that stays where Chrome put it is reported with VUI061 and the reason. A block whose children are boxes stacked one under another (block, flex, grid, list items, wrapped loose text; no floats, no inline content) is laid out again as a column: each box keeps its own margins and neighbouring vertical margins collapse at runtime as in CSS, the first and last take the space Chrome measured to the parent's content edge, boxes keep their height. A longer text, a hidden section or a removed row moves what follows (`layouts[].collapse`, `layouts[].minHeight` for an auto-height block with min-height). An inline-level box alone on its line between blocks (a button under a paragraph) is an item too: it keeps its width, takes its place in the line from `text-align`, and the spaces next to it add up instead of collapsing (`items[].line`). Flex lines also take `flex-direction:row-reverse` and `column-reverse` without wrapping (items laid out from the end in document order, `layouts[].reverse`) and CSS `order` (layout order by order, then document order; painting keeps the document order). A grid with `grid-auto-rows:auto` is live: each row is as tall as its tallest item (a nested live container's content, a text's lines) and the items stretch to it (`rowHeight` 0 in the JSON). `node "Tools~/tests/reference.mjs" page.html WxH out.json` writes Chrome's layout at a CSS viewport with the compiler's ids, for Unity tests after a resize. Paddings, gaps and item margins of live layouts that follow the window or the parent are carried as expressions on adaptive screens: the authored value is read with Chrome's own cascade (`CSS.getMatchedStylesForNode`), `var()` is substituted, `em` and `rem` become px, and the result — `calc()`, `min()`, `max()`, `clamp()`, `+ - * /` over px, `%`, `vw`, `vh`, `vmin`, `vmax` — is checked against Chrome's computed value and stored in `layouts[].exprs` (left, right, top, bottom with the border, gapX, gapY) and `items[].exprs` (x.before, x.after, y.before, y.after). `Runtime/ViceCss.cs` evaluates the same text before each layout pass with the screen's CSS viewport and the percentage base (the containing block's width for paddings and margins, the own content box for gaps); `Tools~/cssmath.mjs` is the JavaScript twin, `node "Tools~/tests/cssmath.test.mjs"` compares it with Chrome. A value that does not reproduce Chrome stays the profile's number and drifts are still reported with VUI065. A box with `overflow:hidden` (or a borderless `overflow:clip`) gets `data-clip` (its children may reach beyond it, Unity masks them), a live container (block column, flex or grid) with `overflow:auto` or `scroll` becomes a scroll view (`data-vice-scroll` = `y`, `x` or `both`; `auto` scrolls only along an axis whose content really overflows, and vertically when neither does): a ScrollRect with a masked `Viewport` and a `Content` that holds the live layout and is as large as Chrome's scroll area (`scroll`, `scrollSize` in the JSON), so rows added or hidden at runtime change what can be scrolled. A child with `position:sticky` and a `top` inside such a view stays in its place in the layout and, while the view scrolls past it, is drawn `top` px below the top of the view without leaving its parent's content box (`Runtime/ViceSticky.cs`, `sticky` in the JSON; it paints above the rows that scroll under it, as in Chrome). Hand-marked `data-flow` + `data-scroll` lists stay as before. `node "Tools~/tests/reference.mjs" page.html WxH out.json panel=150` scrolls the element `panel` by 150 px before measuring (scroll containers carry `sw`, `sh`, `st` there). Other overflow that would show in Unity is reported with VUI064. Explicit attributes win; `<main data-auto>` turns recognition on for a page with a fixed canvas. State rules inside `@media`, `@supports`, `@layer` and nested rules apply too. Linked stylesheets (`<link rel="stylesheet">`, `@import`) are read like inline ones; relative URLs in them resolve from the stylesheet.

A page whose `<main>` follows the window — no `data-fit`, no `data-widths`, no width or height in px from the author's CSS — is laid out as `data-fit="adaptive"`: at 1920×1080 reference pixels, scaled to the window (`data-vice-fit` marks the choice). A canvas drawn at a fixed size keeps the fixed mode, as before. In this mode the CSS viewport is the window divided by a scale of at least `data-min-scale` (2/3), so it is never narrower than 1440 px for the smallest window of the default range; an @media rule whose result is the same for every window of the range never changes the layout in Unity and is reported with VUI063 (the task's `max-width: 700px` breakpoint is one). `node "Tools~/tests/plain.test.mjs"` checks the example from `Tools~/tests/fixtures/Plain.html`.

## Changes for 0.4.13

- The compiler tests more atlas widths and exports the smallest layout it finds. Atlas tiles retain their original dimensions and two pixels of padding on each side. Rebuild a screen from HTML to update the JSON and PNG together.
- A live container with `data-clip` can use `overflow: clip` on both axes when all borders and `overflow-clip-margin` are zero. Unity clips its children using RectMask2D.
- Preview 4: flex auto margins, nested live rows sized by their content, `Tools~/compare.mjs` (pixel comparison of frame pairs), `Tools~/tests/fixtures/Flex*.html` and `ViceUIPhase4Tests`.
- Preview 3: exact text and fonts (JSON format 3, see *Fonts and text*), `ViceText`, content-sized flex items and auto-height containers in fixed screens, boxes sized by their text, vertically centred button text, font diagnostics VUI040–VUI047, `Tools~/tests/text.test.mjs`. Rows cloned at runtime keep their template's language and profile. The compiler accepts `flow-start`/`flow-end`, which some Chrome builds report for `flex-start`/`flex-end`.
- Preview 2: independent window width and height, `@media` profiles, the adaptive mode, the window matrix and JSON format 2 (see *Window size, area and scale*). The compiler drives Chrome over the DevTools protocol with an exact viewport instead of `--dump-dom`, which reported a viewport 200 px shorter than requested.
