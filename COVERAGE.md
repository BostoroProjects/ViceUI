# ViceUI coverage

Run Tools~/coverage.mjs with the Unity results folder and the HTML directory. Evidence paths use that results folder. Unverified inventory is a lexical scan of HTML and embedded CSS. Each check covers only the stated scenario.

| status | feature | example | build | runtime | limit | test | evidence |
|---|---|---|---|---|---|---|---|
| ✅ | data-match | &lt;main data-fit="adaptive" data-match="0.5"> | Chrome → JSON → uGUI | three viewport sizes |  | data-match .5 wide, tall and reference | phase1-results.json |
| ✅ | :disabled | button:disabled{opacity:.5} | Chrome → JSON → uGUI | fixed interactive screen |  | disabled CSS opacity on fixed page | phase8-results.json |
| ✅ | border-width | border:2px solid | Chrome → JSON → uGUI | input box |  | inset CSS border | phase8-results.json |
| ✅ | appearance | appearance:none | Chrome → JSON → uGUI | hide slider fill |  | appearance none range | phase8-results.json |
| ✅ | appearance | appearance:none | Chrome → JSON → uGUI | hide dropdown arrow |  | appearance none select | phase8-results.json |
| ✅ | animation-iteration-count | 1.25 alternate both | Chrome → JSON → uGUI | synthetic track, final opacity |  | alternate fractional fill | phase9-results.json |
| ✅ | animation-delay | animation-delay:-.5s | Chrome → JSON → uGUI | synthetic track, initial opacity |  | fractional duration and negative delay | phase9-results.json |
| ✅ | rotate | rotate(360deg) | Chrome → JSON → uGUI | half turn |  | rotation t50 | phase9-results.json |
| ✅ | rotate | rotate(360deg) | Chrome → JSON → uGUI | three-quarter turn |  | rotation t75 | phase9-results.json |
| ✅ | @media | @media(max-width:1600px) | Chrome → JSON → uGUI | resize and return |  | window width: @media (max-width:1600px) applies at 1000×1080 (card moves, gap 40px) and switches back at 1920×1080 | phase5-results.json |
| ✅ | main | &lt;main>&lt;header>…&lt;/header>&lt;/main> | Chrome → JSON → uGUI | initial layout |  | build Plain.html: no ids in the markup, generated names in Unity | phase5-results.json |
| ✅ | strong | &lt;strong data-field="price">120&lt;/strong> | Chrome → JSON → uGUI | change formatted price |  | price from C#: bindings.Text("price", "1 500") changes the bold part of «Цена 120 монет» | phase5-results.json |
| ✅ | :hover | button:hover{transform:translateY(-2px)} | Chrome → JSON → uGUI | button |  | hover and press on buy: background #b32a78 and translateY(-2px) from button:hover, back on exit | phase5-results.json |
| ✅ | font-family | font-family:Play | Chrome → JSON → uGUI | initial font |  | every text uses the face Chrome used | phase3-results.json |
| ✅ | font-size | font-size:12px | Chrome → JSON → uGUI | initial TMP size matches CSS on Fonts |  | no automatic sizing: TMP size equals the CSS size | phase3-results.json |
| ✅ | line-height | font:18px/26px Play | Chrome → JSON → uGUI | initial baseline, 45 Fonts labels |  | first baseline within 0.05 px of Chrome | phase3-results.json |
| ✅ | white-space | white-space:pre-line | Chrome → JSON → uGUI | set normal, pre-line and pre values |  | white-space on values | phase3-results.json |
| ✅ | text-transform | text-transform:uppercase | Chrome → JSON → uGUI | runtime Straße, Greek sigma and capitalization |  | text-transform on values: ß → SS, capitalize, lowercase Σ | phase3-results.json |
| ✅ | data-shrink | data-shrink | Chrome → JSON → uGUI | short, overflowing and restored values |  | boxes sized by their text follow longer and shorter values (left, right, centre, flex items, auto height); data-shrink only when a value does not fit | phase3-results.json |
| ✅ | :lang | :lang(ru) #lang | Chrome → JSON → uGUI | ru, en, de and cloned label |  | language fonts: :lang(ru) Play Bold, en and de Chakra Petch SemiBold | phase3-results.json |
| ✅ | language switch | Fonts.html #lang | Chrome → JSON → uGUI | live instance, language and text restored |  | Play Mode: change text and language on a live instance | phase3-results.json |
| ✅ | sub | H&lt;sub>2&lt;/sub>O | Chrome → JSON → uGUI | subscript baseline and size |  | inline formatting: strong, em, u, s, small, sub, sup in one label | phase3-results.json |
| ✅ | sup | x&lt;sup>2&lt;/sup> | Chrome → JSON → uGUI | superscript baseline |  | inline formatting: strong, em, u, s, small, sub, sup in one label | phase3-results.json |
| ✅ | data-field | &lt;b data-field="count">12&lt;/b> | Chrome → JSON → uGUI | replace number and retain bold face |  | bound parts of formatted text | phase3-results.json |
| ✅ | data-loc | &lt;span data-loc="ui.total">20&lt;/span> | Chrome → JSON → uGUI | localize with literal markup |  | bound parts of formatted text | phase3-results.json |
| ✅ | text escaping | &lt;b>x&lt;/b> | Chrome → JSON → uGUI | runtime data, plain and rich labels |  | values are never TMP markup | phase3-results.json |
| ✅ | inline white-space | white-space:break-spaces | synthetic runs → ViceText in Unity | six modes and adjacent fields after clearing |  | inline bindings inherit white-space and preserve adjacent fields | phase3-results.json |
| ✅ | margin-left | margin-left:auto | Chrome → JSON → uGUI | text changes |  | longer texts at runtime: the nested row widens, the bars keep to the link (margin-left:auto), the rule shrinks (FlexLong.json) | phase4-results.json |
| ✅ | display | display:contents | Chrome → JSON → uGUI | children become flex items |  | as built (Inline-0.json) | phase6-results.json |
| ✅ | align-items | align-items:baseline | Chrome → JSON → uGUI | baseline row after value change |  | a longer number and tag (Inline-value.json) | phase6-results.json |
| ✅ | aspect-ratio | aspect-ratio:16 / 9 | Chrome → JSON → uGUI | initial width and height |  | as built (Sizes-0.json) | phase6-results.json |
| ✅ | vw | width:30vw | Chrome → JSON → uGUI | resize to 2560×1080 |  | a 2560×1080 window: 30vw and clamp() follow, the toast keeps to the corner (Sizes-2560.json) | phase6-results.json |
| ✅ | position | position:fixed | Chrome → JSON → uGUI | scroll to the end |  | the list scrolled to its end: the fixed toast stays (Sizes-scroll.json) | phase6-results.json |
| ✅ | grid-auto-flow | grid-auto-flow:dense | Chrome → JSON → uGUI | restore hidden tiles |  | tiles shown again (Dense-0.json) | phase6-results.json |
| ✅ | @container | Container.html | Chrome → JSON → uGUI | initial narrow panel |  | 1920×1080: the panel is 900 px inside, cards in a column, the hint shown (Container-0.json) | phase6-results.json |
| ✅ | display | display:block | Chrome → JSON → uGUI | initial layout |  | Block.json as built | phase6-results.json |
| ✅ | clamp | padding:clamp(12px,3vw,64px) | Chrome → JSON → uGUI | resize |  | padding clamp(12px, 3vw, 64px) follows the window inside one profile and returns | phase6-results.json |
| ✅ | grid-auto-flow | grid-auto-flow:dense | Chrome → JSON → uGUI | visibility changes |  | tiles hidden: the others move into the holes (Dense-hide.json) | phase6-results.json |
| ✅ | @container | container-type:inline-size | Chrome → JSON → uGUI | resize |  | 2560×1080: 1220 px inside, cards in a row, the hint gone (Container-2560.json) | phase6-results.json |
| ✅ | position | position:sticky | Chrome → JSON → uGUI | scroll |  | scrolled 150 px: rows under the header, header at the top (Scroll-150.json) | phase6-results.json |
| ✅ | z-index | z-index:5 | Chrome → JSON → uGUI | raycasts |  | 13 probes: painted on top and clicked as in Chrome (Layers-hits.json) | phase6-results.json |
| ✅ | overflow | overflow:auto | Chrome → JSON → uGUI | wheel |  | wheel over the strip: a vertical turn scrolls the list, a sideways one the strip | phase6-results.json |
| ✅ | opacity | opacity:.5 | Chrome → JSON → uGUI | group blending |  | the texture: the badge covers the card (blue, not purple) | phase6-results.json |
| ✅ | deep mask hierarchy | Deep.json shape.gradient | synthetic format 3 JSON → uGUI | 14 levels and peer node retained |  | deep child hierarchy retains mask gradient and sibling | phase7-results.json |
| 🟡 | border-radius | border-radius:60px / 30px | Chrome → JSON → uGUI | initial and enlarged | Baked corners, sampled sizes in Decor only | Decor #ellipse at 900×120; Decor #ellipse at 1800×180 | phase7-results.json |
| ✅ | clip-path | clip-path:circle(50% at 50% 50%) | Chrome → JSON → uGUI | round mask and hit testing |  | Masks #round at 160×160; Masks: shapes cut hits as in Chrome (outside the shape a point reaches neither the box nor its children) | phase7-results.json |
| ✅ | input cursor | &lt;input maxlength=16> | Chrome → JSON → uGUI | TMP string offsets |  | TMP cursor and selection | phase8-results.json |
| ✅ | Cyrillic paste | &lt;input> | Chrome → JSON → uGUI | TMP Append, no system clipboard |  | TMP Cyrillic replacement via paste path: Ёабк | phase8-results.json |
| ✅ | input padding | input{padding:12px 18px} | Chrome → JSON → uGUI | initial text viewport |  | CSS input padding | phase8-results.json |
| ✅ | range thumb | --vice-thumb-size:30px | Chrome → JSON → uGUI | initial width |  | CSS thumb width | phase8-results.json |
| ✅ | gamepad navigation | role=dialog | Chrome → JSON → uGUI | EventSystem move, simulated |  | gamepad move right in dialog | phase8-results.json |
| ✅ | row drop | data-drag | Chrome → JSON → uGUI | single callback |  | drop once | phase8-results.json |
| ✅ | row reuse | data-drag | Chrome → JSON → uGUI | original key |  | cancel before reuse | phase8-results.json |
| ✅ | row resize | data-drag | Chrome → JSON → uGUI | cancel on viewport change |  | resize cancels transfer | phase8-results.json |
| ✅ | edge scroll | data-drag | Chrome → JSON → uGUI | vertical scroll |  | stationary edge scroll | phase8-results.json |
| ✅ | password | &lt;input type=password> | Chrome → JSON → uGUI | initial mode |  | password | phase8-results.json |
| ✅ | textarea | &lt;textarea> | Chrome → JSON → uGUI | text assignment |  | multiline Cyrillic | phase8-results.json |
| ✅ | readonly | &lt;input readonly> | Chrome → JSON → uGUI | initial mode |  | textarea and readonly | phase8-results.json |
| ✅ | select | &lt;select multiple> | Chrome → JSON → uGUI | value mask |  | change selections | phase8-results.json |
| ✅ | radio | &lt;input type=radio name=pick> | Chrome → JSON → uGUI | submit |  | radio | phase8-results.json |
| ✅ | checkbox | &lt;input type=checkbox> | Chrome → JSON → uGUI | pointer |  | checkbox pointer | phase8-results.json |
| ✅ | required | &lt;input required> | Chrome → JSON → uGUI | validation |  | required | phase8-results.json |
| ✅ | minlength | minlength="2" | Chrome → JSON → uGUI | silent update |  | silent bind | phase8-results.json |
| ✅ | range | type=range step=.05 | Chrome → JSON → uGUI | step |  | range fractional step | phase8-results.json |
| ✅ | number | type=number step=.25 | Chrome → JSON → uGUI | validation |  | invalid step | phase8-results.json |
| ✅ | :invalid | input:invalid{border-color:red} | Chrome → JSON → uGUI | border changes |  | CSS invalid to valid | phase8-results.json |
| ✅ | dialog | role=dialog | Chrome → JSON → uGUI | cancel and focus |  | cancel and restore | phase8-results.json |
| ✅ | tabindex | tabindex=1 | Chrome → JSON → uGUI | Tab method |  | reverse wrap | phase8-results.json |
| ✅ | data-open | data-open="confirm" | Chrome → JSON → uGUI | reopen |  | exactly once on reopen | phase8-results.json |
| ✅ | transition | transition:transform .2s linear,color .4s ease-in .1s | Chrome → JSON → uGUI | sample channel timing |  | independent linear and delayed ease-in | phase9-results.json |
| ✅ | animation | animation:fade .5s linear .125s both,turn 1s linear both | Chrome → JSON → uGUI | separate transform and opacity timing |  | independent opacity duration | phase9-results.json |
| ✅ | animation-delay | animation-delay:.125s,0s | Chrome → JSON → uGUI | backwards fill |  | opacity delayed backwards fill | phase9-results.json |
| ✅ | theme layout | [data-theme=ice] #cards{gap:36px} | Chrome → JSON → uGUI | grid gap after resize |  | theme survives resize | phase9-results.json |
| ✅ | theme type | [data-theme=ice] h1{font:50px Play} | Chrome → JSON → uGUI | fixed text box |  | theme font and size | phase9-results.json |
| ✅ | theme animation | animation-duration:.5s,2s | Chrome → JSON → uGUI | keep playhead |  | theme retimes paused animation | phase9-results.json |
| ✅ | theme restore | data-themes="neon ice" | Chrome → JSON → uGUI | switch back |  | theme restores metrics | phase9-results.json |
| ✅ | rotate | rotate(360deg) | Chrome → JSON → uGUI | sample motion |  | full turn | phase9-results.json |
| ✅ | data-themes | data-themes="neon ice" | Chrome → JSON → uGUI | input colour |  | input theme | phase9-results.json |
| ✅ | data-loc | data-loc="title" | Chrome → JSON → uGUI | language and theme |  | restore theme and language | phase9-results.json |
| ✅ | data-list | data-list="products" | Chrome → JSON → uGUI | sort by key |  | keyed sort | phase9-results.json |
| ✅ | data-row | data-row="a" | Chrome → JSON → uGUI | insert |  | insert and grow | phase9-results.json |
| ✅ | data-field | data-field="price" | Chrome → JSON → uGUI | update |  | live price | phase9-results.json |
| ✅ | data-validate | FormLab.html | Chrome → JSON → uGUI | user action |  | invalid submission blocked | phase8-results.json |
| ✅ | role=tab | FormLab.html | Chrome → JSON → uGUI | user action |  | tab and theme | phase8-results.json |
| ✅ | reset | FormLab.html | Chrome → JSON → uGUI | user action |  | settings cancel | phase8-results.json |
| ✅ | change language | FormLab.html | Chrome → JSON → uGUI | user action |  | language action | phase8-results.json |
| ✅ | search | CatalogLab.html | Chrome → JSON → uGUI | user action |  | search action | phase9-results.json |
| ✅ | stock and sort | CatalogLab.html | Chrome → JSON → uGUI | user action |  | stock and price actions | phase9-results.json |
| ✅ | confirm cart | CatalogLab.html | Chrome → JSON → uGUI | user action |  | cart confirmation | phase9-results.json |
| ✅ | object-fit | object-fit:fill | Chrome → JSON → uGUI | initial |  | Images #fill at 220×140 | phase7-results.json |
| ✅ | object-fit | object-fit:fill | Chrome → JSON → uGUI | resize |  | Images #fill at 330×140 | phase7-results.json |
| ✅ | object-fit | object-fit:contain | Chrome → JSON → uGUI | initial |  | Images #contain at 220×140 | phase7-results.json |
| ✅ | object-fit | object-fit:contain | Chrome → JSON → uGUI | resize |  | Images #contain at 330×140 | phase7-results.json |
| ✅ | object-fit | object-fit:cover | Chrome → JSON → uGUI | initial |  | Images #cover at 220×140 | phase7-results.json |
| ✅ | object-fit | object-fit:cover | Chrome → JSON → uGUI | resize |  | Images #cover at 330×140 | phase7-results.json |
| ✅ | object-fit | object-fit:none | Chrome → JSON → uGUI | initial |  | Images #none at 220×140 | phase7-results.json |
| ✅ | object-fit | object-fit:none | Chrome → JSON → uGUI | resize |  | Images #none at 330×140 | phase7-results.json |
| ✅ | object-fit | object-fit:scale-down | Chrome → JSON → uGUI | initial |  | Images #scaledown at 220×140 | phase7-results.json |
| ✅ | object-fit | object-fit:scale-down | Chrome → JSON → uGUI | resize |  | Images #scaledown at 330×140 | phase7-results.json |
| ✅ | table | &lt;table> | Chrome → JSON → uGUI | initial |  | as built (Table-0.json) | phase6-results.json |
| ✅ | table | &lt;table> | Chrome → JSON → uGUI | longer name |  | a longer name wraps and moves the rows below (Table-long.json) | phase6-results.json |
| ✅ | tbody | &lt;tbody data-list="entries"> | Chrome → JSON → uGUI | remove |  | three rows: the table gets shorter, nothing to scroll (Table-3.json) | phase6-results.json |
| ✅ | th | position:sticky | Chrome → JSON → uGUI | scroll |  | scrolled 60 px: the header row stays at the top (Table-60.json) | phase6-results.json |
| ✅ | grid-template-areas | display:grid | Chrome → JSON → uGUI | initial |  | as built (Grid-0.json) | phase6-results.json |
| ✅ | fr | grid-template-columns:1fr 2fr | Chrome → JSON → uGUI | resize |  | a 2560×1080 window: the 1fr column and the catalog columns grow (Grid-2560.json) | phase6-results.json |
| ✅ | grid-auto-rows | grid-auto-rows:auto | Chrome → JSON → uGUI | data |  | a longer card name: the card's row and the catalog row grow (Grid-name.json) | phase6-results.json |
| ✅ | flex-direction | flex-direction:row-reverse | Chrome → JSON → uGUI | initial |  | build Flow.html: row-reverse, column-reverse and order | phase6-results.json |
| ✅ | scrollbar-width | scrollbar-width:thin | Chrome → JSON → uGUI | initial |  | overlay scroll bars: thin and coloured on the list, default on the strip and the grid | phase6-results.json |
| ✅ | drag scroll | overflow:auto | Chrome → JSON → uGUI | pointer |  | dragging: the list follows the pointer and stops at its ends; a vertical drag over the strip moves the list | phase6-results.json |
| ✅ | autoscroll | overflow:auto | Chrome → JSON → uGUI | focus |  | focus b8: the list scrolls as Chrome's focus() (Scrolls-b8.json) | phase6-results.json |
| ✅ | button:hover span | button:hover span{color:#ffdb81} | Chrome → JSON → uGUI | hover |  | nested hover colour | phase8-results.json |
| ✅ | button:hover span | button:hover span{color:#ffdb81} | Chrome → JSON → uGUI | exit |  | nested colour restored | phase8-results.json |
| ✅ | :focus-within | section:focus-within>label{color:#ffdb81} | Chrome → JSON → uGUI | linked label |  | focus-within label | phase8-results.json |
| ✅ | progress | &lt;progress max=100> | Chrome → JSON → uGUI | change amount |  | HUD data | phase10-results.json |
| ✅ | HUD panel | data-open="drawer" | Chrome → JSON → uGUI | resize |  | HUD resize 2560 | phase10-results.json |
| ✅ | dialog focus return | FormLab #apply: interactable=false | Chrome → JSON → uGUI | cancel after opener state changes |  | focus skips non-interactable opener | phase8-results.json |
| ✅ | dialog focus return | FormLab #apply: SetActive(false) | Chrome → JSON → uGUI | cancel after opener state changes |  | focus skips hidden opener | phase8-results.json |
| ✅ | dialog focus return | FormLab #apply: enabled=false | Chrome → JSON → uGUI | cancel after opener state changes |  | focus skips disabled native opener | phase8-results.json |
| ✅ | dialog focus return | FormLab #apply: enabled=true | Chrome → JSON → uGUI | return to the opener after re-enabling |  | restored opener after re-enabling | phase8-results.json |
| ✅ | prefab local IDs | CatalogLab.html | Chrome → JSON → uGUI | same ordered hierarchy and components after rebuild |  | rebuild preserves all local IDs in hierarchy order | phase9-results.json |
| ✅ | notification | animation:arrive .5s | Chrome → JSON → uGUI | final frame |  | notice end | phase10-results.json |
| ❌ | perspective | perspective:300px | compiler or Doctor | — | 2D transform functions only | inspect compiler | Tools~/viceui.mjs |
| ❌ | rotateX | transform:rotateX(45deg) | compiler or Doctor | — | 3D transform is refused | inspect compiler | Tools~/viceui.mjs |
| ❌ | runtime script | &lt;script> | compiler or Doctor | — | Trusted authoring code runs only in Chrome | inspect compiler | Tools~/viceui.mjs |
| ❌ | external link | &lt;a href="https://example.org"> | compiler or Doctor | — | Requires an explicit game callback | inspect compiler | Tools~/viceui.mjs |
| ❌ | iframe | &lt;iframe> | VUI024 | — | No live browser content | audit() | Tools~/diagnostics.mjs |
| ❌ | video | &lt;video> | VUI024 | — | No live browser content | audit() | Tools~/diagnostics.mjs |
| ❌ | canvas | &lt;canvas> | VUI024 | — | No live browser content | audit() | Tools~/diagnostics.mjs |
| ⬜ | tag html | &lt;html lang="ru"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr lang | lang="ru" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag head | &lt;head> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag meta | &lt;meta charset="utf-8"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr charset | charset="utf-8" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag style | &lt;style> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag body | &lt;body> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag template | &lt;template data-component="product"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr data-component | data-component="product" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag article | &lt;article> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag slot | &lt;slot name="title"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr name | name="title" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag p | &lt;p data-field="price"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag button | &lt;button id="{{id}}-buy" data-states data-open="purchase"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr id | id="{{id}}-buy" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr data-fit | data-fit="adaptive" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr data-theme | data-theme="neon" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag header | &lt;header> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag small | &lt;small> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag h1 | &lt;h1 data-loc="title" data-field="title"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag input | &lt;input id="search" type="search" placeholder="Поиск по названию"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr type | type="search" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr placeholder | placeholder="Поиск по названию" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag div | &lt;div id="cards" data-list="products" data-layout> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag vice-use | &lt;vice-use id="first" data-row="a" data-component="product"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag span | &lt;span slot="title"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr slot | slot="title" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag footer | &lt;footer> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr aria-pressed | aria-pressed="false" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr role | role="dialog" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag section | &lt;section> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag script | &lt;script src="templates.js"> | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | attr src | src="templates.js" | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS src | src:url(../../Assets/ViceEmporium/Fonts/Play/Play-Regular.ttf) | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS margin | margin:0 | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS box-sizing | box-sizing:border-box | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS font | font:inherit | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS color | color:inherit | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS border | border:none | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS width | width:1920px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS height | height:1080px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS background | background:#100c17 | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS padding | padding:110px 220px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS letter-spacing | letter-spacing:3px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS gap | gap:28px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS margin-bottom | margin-bottom:24px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS accent-color | accent-color:#ff3897 | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS text-align | text-align:center | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS border-color | border-color:#fa468f | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS resize | resize:none | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS left | left:530px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS top | top:330px | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS visibility | visibility:hidden | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS right | right:0 | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS grid-template-columns | grid-template-columns:repeat(auto-fit,minmax(360px,1fr)) | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS border-top | border-top:3px solid var(--accent) | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS animation-duration | animation-duration:.5s,2s | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS transform | transform:translateY(-5px) | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | CSS bottom | bottom:8% | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector @font-face | @font-face | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector * | * | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector h1 | h1 | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector h2,small | h2,small | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector section | section | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector article | article | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button,input,select,textarea,a | button,input,select,textarea,a | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button,a | button,a | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button:hover,input:hover,select:hover | button:hover,input:hover,select:hover | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button:focus,input:focus,textarea:focus | button:focus,input:focus,textarea:focus | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button:active | button:active | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button:disabled | button:disabled | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector input[type=radio],input[type=checkbox] | input[type=radio],input[type=checkbox] | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector input[type=range] | input[type=range] | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector ::placeholder | ::placeholder | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector option | option | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector [role=dialog] | [role=dialog] | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector [data-hidden] | [data-hidden] | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector main[data-theme=ice] | main[data-theme=ice] | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector header | header | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector #search | #search | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector #cards | #cards | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector header h1 | header h1 | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector main[data-theme=ice] header h1 | main[data-theme=ice] header h1 | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector main[data-theme=ice] #cards | main[data-theme=ice] #cards | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector main[data-theme=ice] #dot | main[data-theme=ice] #dot | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector article p,article strong | article p,article strong | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector p | p | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button | button | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector button:hover | button:hover | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector footer | footer | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector #dot | #dot | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector @keyframes fade | @keyframes fade | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector to | to | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | selector @keyframes turn | @keyframes turn | source scan | — | No dedicated assertion | CatalogLab.html | CatalogLab.html |
| ⬜ | tag title | &lt;title> | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | tag link | &lt;link rel="stylesheet" href="library.css"> | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr rel | rel="stylesheet" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr href | href="library.css" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-match-mode | data-match-mode="linear" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-min-scale | data-min-scale="0" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-range | data-range="960x540 3840x2160" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-langs | data-langs="en de" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr class | class="ray" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-slice | data-slice="8" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | tag img | &lt;img id="logo" src="../../Assets/ViceEmporium/UI/Chip/Icons/Ui/chip.png"> | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | tag i | &lt;i id="bar6" style="height:6px"> | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr style | style="height:6px" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | tag nav | &lt;nav data-flow data-list="shortcuts" id="rail"> | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-repeat | data-repeat="applications" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-prop-icon | data-prop-icon="{{icon}}" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-prop-title | data-prop-title="{{title}}" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-prop-subtitle | data-prop-subtitle="{{subtitle}}" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | tag kbd | &lt;kbd data-slice="7" id="enter"> | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | tag b | &lt;b data-field="tipTitle" id="tipTitle"> | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-fx | data-fx="7" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-bleed | data-bleed="10" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS font-weight | font-weight:bold | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS justify-content | justify-content:center | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS max-width | max-width:1760px | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS max-height | max-height:980px | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS margin-top | margin-top:-2px | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS margin-right | margin-right:10px | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS cursor | cursor:pointer | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS flex | flex:1 | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS content | content:"" | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS animation-timing-function | animation-timing-function:steps(1,end) | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS transform-origin | transform-origin:0 100% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS inset | inset:0 | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS flex-wrap | flex-wrap:wrap | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS padding-top | padding-top:2px | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS box-shadow | box-shadow:0 0 6px #ff3fa880,inset 0 0 10px #ff3fa840 | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | CSS padding-right | padding-right:16px | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector :root | :root | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector :root:lang(ru) | :root:lang(ru) | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector body | body | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector /* UI Toolkit draws rgb(22,12,30) and rgb(58,36,30) of Chip.uss as blue 29 (its gamma vertex colours, measured with «play parity calibrate»: 16 of 256 levels move by one, 30 is one of them). These fills come from the atlas, which keeps the exact value, so the copy asks for 29 to show what the original shows. */ #projection | /* UI Toolkit draws rgb(22,12,30) and rgb(58,36,30) of Chip.uss as blue 29 (its gamma vertex colours | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #rim | #rim | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #window | #window | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector header,footer,#row,#bars,#tiles,button | header,footer,#row,#bars,#tiles,button | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #headerLine | #headerLine | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #logo | #logo | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #title | #title | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #lead | #lead | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #crumb | #crumb | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #sep | #sep | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #crumb,#status | #crumb,#status | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #bars | #bars | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #bars i | #bars i | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #online | #online | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector button img | button img | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #close | #close | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #close img | #close img | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector nav | nav | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector nav button | nav button | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #home | #home | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #railLine | #railLine | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #row | #row | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #slash | #slash | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #subtitle | #subtitle | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #rule | #rule | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #tiles | #tiles | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #trace | #trace | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #trace::before,#trace::after | #trace::before,#trace::after | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #trace::after | #trace::after | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #footLine | #footLine | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector kbd | kbd | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector footer i | footer i | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #enter | #enter | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #esc | #esc | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #hotkey | #hotkey | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector footer span | footer span | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #emitter | #emitter | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #tl | #tl | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #tr | #tr | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #bl | #bl | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #br | #br | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector button:hover,button:focus,button:active,#home:hover,#home:focus,#home:active | button:hover,button:focus,button:active,#home:hover,#home:focus,#home:active | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @keyframes project | @keyframes project | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 30.76923077% | 30.76923077% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 61.53846154% | 61.53846154% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 62.5% | 62.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 65% | 65% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 67.5% | 67.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 70% | 70% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 72.5% | 72.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 75% | 75% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 77.5% | 77.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 80% | 80% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 82.5% | 82.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 85% | 85% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 87.5% | 87.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 90% | 90% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 92.5% | 92.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 95% | 95% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 97.5% | 97.5% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 100% | 100% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @keyframes content | @keyframes content | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @keyframes beam | @keyframes beam | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 30.76923077%,61.53846154% | 30.76923077%,61.53846154% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @keyframes emitter | @keyframes emitter | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector 20%,75% | 20%,75% | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector .ray | .ray | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #longRay | #longRay | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #rayFill | #rayFill | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @media(min-height:1140px) | @media(min-height:1140px) | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #shortRay | #shortRay | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector .card small | .card small | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector .card b | .card b | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector /* As in the original chip (Chip.uss .chip-tile__name/__sub: white-space normal): long names wrap in the tile. */ /* Line boxes follow the font of the language, as UI Toolkit labels do: line-height normal (Chrome: rounded ascent + descent) plus the label padding, so a Chakra Petch line (en, de) is taller than a Play line (ru) and the content below moves down by the same amount as in the original. */ .card b,.card small | /* As in the original chip (Chip.uss .chip-tile__name/__sub: white-space normal): long names wrap in | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #sub-recipes,#name-inventory,#sub-club,#sub-quests,#sub-character | #sub-recipes,#name-inventory,#sub-club,#sub-quests,#sub-character | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #sub-character | #sub-character | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @media (max-width:1500px) | @media (max-width:1500px) | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #rail button | #rail button | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #rail #rail-recipes,#rail #rail-quests | #rail #rail-recipes,#rail #rail-quests | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector .card img | .card img | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector .card | .card | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #rail | #rail | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @media (min-width:2300px) | @media (min-width:2300px) | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #shield | #shield | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #menu,#tip | #menu,#tip | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #menuTitle,#tipTitle | #menuTitle,#tipTitle | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #tipDetail | #tipDetail | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #menu button:hover,#menu button:focus | #menu button:hover,#menu button:focus | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #menu button | #menu button | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #content | #content | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #content>* | #content>* | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector /* Chip.uss dense tiles keep their last right margin when wrapping. */ #tiles | /* Chip.uss dense tiles keep their last right margin when wrapping. */ #tiles | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @media(max-width:1500px) | @media(max-width:1500px) | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector @media(min-width:2300px) | @media(min-width:2300px) | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | selector #rim,#window | #rim,#window | source scan | — | No dedicated assertion | Chip.html | Chip.html |
| ⬜ | attr data-reference | data-reference="1920x1080" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | tag svg | &lt;svg style="position:absolute;left:0;top:0;" width="508" height="90" viewBox="0 0 508 90" xmlns="htt | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr width | width="508" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr height | height="90" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr viewBox | viewBox="0 0 508 90" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr xmlns | xmlns="http://www.w3.org/2000/svg" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | tag defs | &lt;defs> | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | tag filter | &lt;filter id="pd" x="-10%" y="-50%" width="120%" height="200%"> | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr x | x="-10%" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr y | y="-50%" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | tag feGaussianBlur | &lt;feGaussianBlur stdDeviation="4"/> | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr stdDeviation | stdDeviation="4" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | tag ellipse | &lt;ellipse cx="254" cy="45" rx="200" ry="34" fill="none" stroke="#ff3fa8" stroke-width="12" opacity=". | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr cx | cx="254" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr cy | cy="45" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr rx | rx="200" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr ry | ry="34" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr fill | fill="none" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr stroke | stroke="#ff3fa8" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr stroke-width | stroke-width="12" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr filter | filter="url(#pd)" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr stroke-opacity | stroke-opacity=".6" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | tag u | &lt;u id="cellnum-0"> | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | attr data-src | data-src="{{icon}}" | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | CSS filter | filter:drop-shadow(0 0 10px rgba(255,63,168,.42)) | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | CSS background-image | background-image:radial-gradient(rgba(255,120,200,.16) 1.4px,transparent 1.6px) | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | CSS background-size | background-size:28px 28px | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | CSS flex-shrink | flex-shrink:0 | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | CSS pointer-events | pointer-events:none | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | CSS font-style | font-style:normal | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | CSS text-decoration | text-decoration:none | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl9 | .pnl9 | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector /* плиты (только внутри data-static) */ .box | /* плиты (только внутри data-static) */ .box | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .glow | .glow | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl | .pnl | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl::before | .pnl::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.flat | .pnl.flat | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.hot | .pnl.hot | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.hot::before | .pnl.hot::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.alarm | .pnl.alarm | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.alarm::before | .pnl.alarm::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.blue | .pnl.blue | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.blue::before | .pnl.blue::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.ghost | .pnl.ghost | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .pnl.ghost::before | .pnl.ghost::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .in | .in | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .halo | .halo | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .halo.gold | .halo.gold | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .halo.red | .halo.red | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .halo.teal | .halo.teal | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .dots | .dots | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .track | .track | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .chip | .chip | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector /* динамические элементы */ .t | /* динамические элементы */ .t | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .cap | .cap | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .vb | .vb | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .vb::before | .vb::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .vb span | .vb span | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .fill | .fill | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .ctab::before | .ctab::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .ctab:hover::before,.ctab:focus::before,.ctab:active::before | .ctab:hover::before,.ctab:focus::before,.ctab:active::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .ctab[aria-pressed="true"]::before | .ctab[aria-pressed="true"]::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .ctab | .ctab | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .ctab[aria-pressed="true"],.ctab:hover,.ctab:focus | .ctab[aria-pressed="true"],.ctab:hover,.ctab:focus | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #reset | #reset | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #reset::before | #reset::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #reset:hover,#reset:focus,#reset:active | #reset:hover,#reset:focus,#reset:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #reset:disabled | #reset:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-0 | #off-0 | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-0::before | #off-0::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-0:hover,#off-0:focus,#off-0:active | #off-0:hover,#off-0:focus,#off-0:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-0:disabled | #off-0:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-1 | #off-1 | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-1::before | #off-1::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-1:hover,#off-1:focus,#off-1:active | #off-1:hover,#off-1:focus,#off-1:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-1:disabled | #off-1:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-2 | #off-2 | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-2::before | #off-2::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-2:hover,#off-2:focus,#off-2:active | #off-2:hover,#off-2:focus,#off-2:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #off-2:disabled | #off-2:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .addrow | .addrow | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .addrow>span | .addrow>span | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .addoff | .addoff | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .addoff::before | .addoff::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .addoff:hover,.addoff:focus,.addoff:active | .addoff:hover,.addoff:focus,.addoff:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .addoff:disabled | .addoff:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #addAddition | #addAddition | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #addAddition::before | #addAddition::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #addAddition:hover,#addAddition:focus,#addAddition:active | #addAddition:hover,#addAddition:focus,#addAddition:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #addAddition:disabled | #addAddition:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #gearPage | #gearPage | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #gearPage>* | #gearPage>* | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell | .scell | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell:hover,.scell:focus | .scell:hover,.scell:focus | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell[aria-pressed="true"] | .scell[aria-pressed="true"] | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell * | .scell * | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell img | .scell img | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell b | .scell b | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell i | .scell i | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .scell u | .scell u | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeStack | #takeStack | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeStack::before | #takeStack::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeStack:hover,#takeStack:focus,#takeStack:active | #takeStack:hover,#takeStack:focus,#takeStack:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeStack:disabled | #takeStack:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeOne | #takeOne | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeOne::before | #takeOne::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeOne:hover,#takeOne:focus,#takeOne:active | #takeOne:hover,#takeOne:focus,#takeOne:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #takeOne:disabled | #takeOne:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .hslot | .hslot | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .hslot:hover,.hslot:focus | .hslot:hover,.hslot:focus | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .hslot[aria-pressed="true"] | .hslot[aria-pressed="true"] | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .hslot img | .hslot img | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector .hslot b | .hslot b | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #action::before | #action::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #action:hover::before,#action:focus::before,#action:active::before | #action:hover::before,#action:focus::before,#action:active::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #action:disabled::before | #action:disabled::before | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #action | #action | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #action:hover,#action:focus,#action:active | #action:hover,#action:focus,#action:active | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | selector #action:disabled | #action:disabled | source scan | — | No dedicated assertion | ChipAppCharacter.html | ChipAppCharacter.html |
| ⬜ | tag circle | &lt;circle cx="180" cy="180" r="150" fill="none" stroke="#2c1030" stroke-width="22"/> | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr r | r="150" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | tag g | &lt;g stroke="#ff3fa8" stroke-opacity=".35" stroke-width="2"> | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | tag path | &lt;path d="M180 6V18" transform="rotate(0 180 180)"/> | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr d | d="M180 6V18" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr transform | transform="rotate(0 180 180)" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr stroke-linecap | stroke-linecap="round" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr stroke-linejoin | stroke-linejoin="round" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr min | min="0" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr max | max="100" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr value | value="48" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr step | step="1" | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #pay::before | #pay::before | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #pay:hover::before,#pay:focus::before,#pay:active::before | #pay:hover::before,#pay:focus::before,#pay:active::before | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #pay:disabled::before | #pay:disabled::before | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #pay | #pay | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #pay:hover,#pay:focus,#pay:active | #pay:hover,#pay:focus,#pay:active | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #pay:disabled | #pay:disabled | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #refuse::before | #refuse::before | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #refuse:hover::before,#refuse:focus::before,#refuse:active::before | #refuse:hover::before,#refuse:focus::before,#refuse:active::before | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #refuse:disabled::before | #refuse:disabled::before | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #refuse | #refuse | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #refuse:hover,#refuse:focus,#refuse:active | #refuse:hover,#refuse:focus,#refuse:active | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #refuse:disabled | #refuse:disabled | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #cash | #cash | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | selector #cash::-webkit-slider-thumb | #cash::-webkit-slider-thumb | source scan | — | No dedicated assertion | ChipAppClub.html | ChipAppClub.html |
| ⬜ | attr fill-opacity | fill-opacity=".6" | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | CSS border-left | border-left:3px solid #ff3fa8 | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector /* плиты (только внутри data-static) */ .box | /* плиты (только внутри data-static) */ .box | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector /* динамические элементы */ .t | /* динамические элементы */ .t | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector #open::before | #open::before | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector #open:hover::before,#open:focus::before,#open:active::before | #open:hover::before,#open:focus::before,#open:active::before | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector #open:disabled::before | #open:disabled::before | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector #open | #open | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector #open:hover,#open:focus,#open:active | #open:hover,#open:focus,#open:active | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector #open:disabled | #open:disabled | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector .cell | .cell | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector .cell img | .cell img | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector .cell b | .cell b | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector .cell i | .cell i | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector .part | .part | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector .part img | .part img | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector .part span | .part span | source scan | — | No dedicated assertion | ChipAppInventory.html | ChipAppInventory.html |
| ⬜ | selector #zoomOut | #zoomOut | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #zoomOut::before | #zoomOut::before | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #zoomOut:hover,#zoomOut:focus,#zoomOut:active | #zoomOut:hover,#zoomOut:focus,#zoomOut:active | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #zoomOut:disabled | #zoomOut:disabled | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #zoomIn | #zoomIn | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #zoomIn::before | #zoomIn::before | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #zoomIn:hover,#zoomIn:focus,#zoomIn:active | #zoomIn:hover,#zoomIn:focus,#zoomIn:active | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #zoomIn:disabled | #zoomIn:disabled | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #fit | #fit | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #fit::before | #fit::before | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #fit:hover,#fit:focus,#fit:active | #fit:hover,#fit:focus,#fit:active | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #fit:disabled | #fit:disabled | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode | .pnode | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode::before | .pnode::before | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode:hover::before,.pnode:focus::before | .pnode:hover::before,.pnode:focus::before | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode[aria-pressed="true"]::before | .pnode[aria-pressed="true"]::before | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode * | .pnode * | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode b | .pnode b | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode img | .pnode img | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode .q | .pnode .q | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode .lock | .pnode .lock | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode .dot | .pnode .dot | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode .strip | .pnode .strip | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode .sicon | .pnode .sicon | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pnode .foot | .pnode .foot | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pbranch | .pbranch | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pbranch * | .pbranch * | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pbranch b | .pbranch b | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pbranch span | .pbranch span | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .pbranch i | .pbranch i | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #dbuy | #dbuy | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #dbuy::before | #dbuy::before | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #dbuy:hover,#dbuy:focus,#dbuy:active | #dbuy:hover,#dbuy:focus,#dbuy:active | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector #dbuy:disabled | #dbuy:disabled | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .dt | .dt | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | selector .dbtn | .dbtn | source scan | — | No dedicated assertion | ChipAppManiac.html | ChipAppManiac.html |
| ⬜ | attr color | color="#ff3fa8" | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | attr stroke-dasharray | stroke-dasharray="6 6" | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-0::before | #buy-0::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-0:hover::before,#buy-0:focus::before,#buy-0:active::before | #buy-0:hover::before,#buy-0:focus::before,#buy-0:active::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-0:disabled::before | #buy-0:disabled::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-0 | #buy-0 | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-0:hover,#buy-0:focus,#buy-0:active | #buy-0:hover,#buy-0:focus,#buy-0:active | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-0:disabled | #buy-0:disabled | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-1::before | #buy-1::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-1:hover::before,#buy-1:focus::before,#buy-1:active::before | #buy-1:hover::before,#buy-1:focus::before,#buy-1:active::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-1:disabled::before | #buy-1:disabled::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-1 | #buy-1 | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-1:hover,#buy-1:focus,#buy-1:active | #buy-1:hover,#buy-1:focus,#buy-1:active | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-1:disabled | #buy-1:disabled | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-2::before | #buy-2::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-2:hover::before,#buy-2:focus::before,#buy-2:active::before | #buy-2:hover::before,#buy-2:focus::before,#buy-2:active::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-2:disabled::before | #buy-2:disabled::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-2 | #buy-2 | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-2:hover,#buy-2:focus,#buy-2:active | #buy-2:hover,#buy-2:focus,#buy-2:active | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-2:disabled | #buy-2:disabled | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-3::before | #buy-3::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-3:hover::before,#buy-3:focus::before,#buy-3:active::before | #buy-3:hover::before,#buy-3:focus::before,#buy-3:active::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-3:disabled::before | #buy-3:disabled::before | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-3 | #buy-3 | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-3:hover,#buy-3:focus,#buy-3:active | #buy-3:hover,#buy-3:focus,#buy-3:active | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | selector #buy-3:disabled | #buy-3:disabled | source scan | — | No dedicated assertion | ChipAppPockets.html | ChipAppPockets.html |
| ⬜ | tag radialGradient | &lt;radialGradient id="sw" cx="0" cy="0" r="1"> | source scan | — | No dedicated assertion | ChipAppPolice.html | ChipAppPolice.html |
| ⬜ | tag stop | &lt;stop offset="0" stop-color="#3aa8ff" stop-opacity=".5"/> | source scan | — | No dedicated assertion | ChipAppPolice.html | ChipAppPolice.html |
| ⬜ | attr offset | offset="0" | source scan | — | No dedicated assertion | ChipAppPolice.html | ChipAppPolice.html |
| ⬜ | attr stop-color | stop-color="#3aa8ff" | source scan | — | No dedicated assertion | ChipAppPolice.html | ChipAppPolice.html |
| ⬜ | attr stop-opacity | stop-opacity=".5" | source scan | — | No dedicated assertion | ChipAppPolice.html | ChipAppPolice.html |
| ⬜ | tag em | &lt;em data-field="time" id="histtime-{{id}}"> | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qtab::before | .qtab::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qtab:hover::before,.qtab:focus::before,.qtab:active::before | .qtab:hover::before,.qtab:focus::before,.qtab:active::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qtab[aria-pressed="true"]::before | .qtab[aria-pressed="true"]::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qtab | .qtab | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qtab[aria-pressed="true"],.qtab:hover,.qtab:focus | .qtab[aria-pressed="true"],.qtab:hover,.qtab:focus | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qcard | .qcard | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qcard:hover,.qcard:focus,.qcard[aria-pressed="true"] | .qcard:hover,.qcard:focus,.qcard[aria-pressed="true"] | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qcard * | .qcard * | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qcard b | .qcard b | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qcard span | .qcard span | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qcard img | .qcard img | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #track::before | #track::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #track:hover::before,#track:focus::before,#track:active::before | #track:hover::before,#track:focus::before,#track:active::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #track:disabled::before | #track:disabled::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #track | #track | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #track:hover,#track:focus,#track:active | #track:hover,#track:focus,#track:active | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #track:disabled | #track:disabled | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qsub | .qsub | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qsub:hover,.qsub:focus,.qsub[aria-pressed="true"] | .qsub:hover,.qsub:focus,.qsub[aria-pressed="true"] | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qsub * | .qsub * | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qsub i | .qsub i | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qsub b | .qsub b | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qsub span | .qsub span | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qsub u | .qsub u | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qrew | .qrew | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qrew * | .qrew * | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qrew img | .qrew img | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qrew i | .qrew i | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qrew b | .qrew b | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qrew span | .qrew span | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #showRewards | #showRewards | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #showRewards::before | #showRewards::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #showRewards:hover,#showRewards:focus,#showRewards:active | #showRewards:hover,#showRewards:focus,#showRewards:active | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #showRewards:disabled | #showRewards:disabled | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #subPage | #subPage | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #subPage>* | #subPage>* | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qhist | .qhist | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qhist * | .qhist * | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qhist i | .qhist i | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qhist u | .qhist u | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qhist b | .qhist b | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qhist em | .qhist em | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qhist span | .qhist span | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qitem | .qitem | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qitem * | .qitem * | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qitem img | .qitem img | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qitem b | .qitem b | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qitem>span | .qitem>span | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qitem button | .qitem button | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qinspect | .qinspect | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qinspect::before | .qinspect::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qinspect:hover,.qinspect:focus,.qinspect:active | .qinspect:hover,.qinspect:focus,.qinspect:active | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .qinspect:disabled | .qinspect:disabled | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #noteClose | #noteClose | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #noteClose::before | #noteClose::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #noteClose:hover,#noteClose:focus,#noteClose:active | #noteClose:hover,#noteClose:focus,#noteClose:active | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #noteClose:disabled | #noteClose:disabled | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagePrev | #pagePrev | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagePrev::before | #pagePrev::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagePrev:hover,#pagePrev:focus,#pagePrev:active | #pagePrev:hover,#pagePrev:focus,#pagePrev:active | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagePrev:disabled | #pagePrev:disabled | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pageNext | #pageNext | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pageNext::before | #pageNext::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pageNext:hover,#pageNext:focus,#pageNext:active | #pageNext:hover,#pageNext:focus,#pageNext:active | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pageNext:disabled | #pageNext:disabled | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagesClose | #pagesClose | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagesClose::before | #pagesClose::before | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagesClose:hover,#pagesClose:focus,#pagesClose:active | #pagesClose:hover,#pagesClose:focus,#pagesClose:active | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #pagesClose:disabled | #pagesClose:disabled | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #modalDim | #modalDim | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #modalPlate | #modalPlate | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector #noteModal,#pagesModal | #noteModal,#pagesModal | source scan | — | No dedicated assertion | ChipAppQuests.html | ChipAppQuests.html |
| ⬜ | selector .rtab::before | .rtab::before | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rtab:hover::before,.rtab:focus::before,.rtab:active::before | .rtab:hover::before,.rtab:focus::before,.rtab:active::before | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rtab[aria-pressed="true"]::before | .rtab[aria-pressed="true"]::before | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rtab | .rtab | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rtab[aria-pressed="true"],.rtab:hover,.rtab:focus | .rtab[aria-pressed="true"],.rtab:hover,.rtab:focus | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard | .rcard | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard::before | .rcard::before | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard:hover::before,.rcard:focus::before,.rcard:active::before | .rcard:hover::before,.rcard:focus::before,.rcard:active::before | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard * | .rcard * | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .ricon | .rcard .ricon | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .rtitle | .rcard .rtitle | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .rmach | .rcard .rmach | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .rnew | .rcard .rnew | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .fx | .rcard .fx | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .fx i | .rcard .fx i | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .fx span | .rcard .fx span | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .rcap | .rcard .rcap | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .ing | .rcard .ing | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .ing img | .rcard .ing img | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .ing span | .rcard .ing span | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | selector .rcard .plus | .rcard .plus | source scan | — | No dedicated assertion | ChipAppRecipes.html | ChipAppRecipes.html |
| ⬜ | attr data-prop-rail | data-prop-rail="{{rail}}" | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | tag linearGradient | &lt;linearGradient id="deskmark-fill" x1="0" y1="0" x2="0" y2="1"> | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | attr x1 | x1="0" | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | attr y1 | y1="0" | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | attr x2 | x2="0" | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | attr y2 | y2="1" | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | attr gradientUnits | gradientUnits="userSpaceOnUse" | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | tag pattern | &lt;pattern id="deskmark-grid" width="6" height="6" patternUnits="userSpaceOnUse"> | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | attr patternUnits | patternUnits="userSpaceOnUse" | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | tag clipPath | &lt;clipPath id="deskmark-panelClip"> | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | tag rect | &lt;rect x="916" y="754" width="88" height="132" rx="0" fill="none"/> | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | tag h2 | &lt;h2 id="apptitle" data-field="apptitle"> | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | CSS border-image | border-image:url(ChipHome/frame.svg) 160 360 250 560 fill / 160px 360px 250px 560px | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | CSS text-overflow | text-overflow:ellipsis | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* Рамка окна: 9-slice из ChipHome/frame.svg (1920×1080). Углы, шапка с вырезами и яркие уголки не растягиваются. */ #frame | /* Рамка окна: 9-slice из ChipHome/frame.svg (1920×1080). Углы, шапка с вырезами и яркие уголки не р | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* Сверхширокий экран: окно не шире 2560 px CSS, по центру. */ @media (min-width:2561px) | /* Сверхширокий экран: окно не шире 2560 px CSS, по центру. */ @media (min-width:2561px) | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* шапка */ #logo | /* шапка */ #logo | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #clock | #clock | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* кнопки со срезанными углами: рамка, заливка и свечение — SVG-подложка псевдоэлемента (Tools/ViceUI/ChipHome) */ .cut | /* кнопки со срезанными углами: рамка, заливка и свечение — SVG-подложка псевдоэлемента (Tools/ViceU | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .cut::before | .cut::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #close::before | #close::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #close:hover::before,#close:focus::before,#close:active::before | #close:hover::before,#close:focus::before,#close:active::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #cross | #cross | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* левая панель */ #rail | /* левая панель */ #rail | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .rbtn | .rbtn | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .rbtn::before | .rbtn::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .rbtn:hover::before,.rbtn:focus::before,.rbtn:active::before | .rbtn:hover::before,.rbtn:focus::before,.rbtn:active::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .rbtn img | .rbtn img | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #home::before | #home::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #home:hover::before,#home:focus::before,#home:active::before | #home:hover::before,#home:focus::before,#home:active::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* заголовок и подзаголовок */ #heading | /* заголовок и подзаголовок */ #heading | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* карточки */ #tiles | /* карточки */ #tiles | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard | .dcard | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard::before | .dcard::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard:hover,.dcard:focus,.dcard:active | .dcard:hover,.dcard:focus,.dcard:active | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard:hover::before,.dcard:focus::before,.dcard:active::before | .dcard:hover::before,.dcard:focus::before,.dcard:active::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard img | .dcard img | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard b | .dcard b | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard small | .dcard small | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .dcard .badge | .dcard .badge | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* режим приложения: шапка приложения, путь, подсказки */ #deskarea | /* режим приложения: шапка приложения, путь, подсказки */ #deskarea | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #deskarea>* | #deskarea>* | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #deskarea,#apparea | #deskarea,#apparea | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #deskmotif | #deskmotif | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* Узкое окно (4:3 меньше 1280 px): 4 колонки — ряды плотнее и выше, чтобы 9 приложений поместились. */ #appicon | /* Узкое окно (4:3 меньше 1280 px): 4 колонки — ряды плотнее и выше, чтобы 9 приложений поместились. | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #apptitle | #apptitle | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #appsub | #appsub | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #apprule | #apprule | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #apprule-line | #apprule-line | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #apprule-glow | #apprule-glow | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #hints | #hints | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .hint | .hint | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .kbd | .kbd | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .htext | .htext | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector .rbtn[aria-pressed="true"]::before | .rbtn[aria-pressed="true"]::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #home[aria-pressed="true"]::before | #home[aria-pressed="true"]::before | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector /* подсказка и меню карточки */ #shield | /* подсказка и меню карточки */ #shield | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #tip,#menu | #tip,#menu | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #tipTitle,#menuTitle | #tipTitle,#menuTitle | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | selector #menu button:hover,#menu button:focus,#menu button:active | #menu button:hover,#menu button:focus,#menu button:active | source scan | — | No dedicated assertion | ChipHome.html | ChipHome.html |
| ⬜ | tag aside | &lt;aside id="settings"> | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | tag option | &lt;option> | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | CSS place-items | place-items:center | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | CSS overflow-y | overflow-y:auto | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector header,section,div | header,section,div | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector small,h2 | small,h2 | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector aside | aside | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector h2 | h2 | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector div | div | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector input,select | input,select | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector input[type=range]::-webkit-slider-thumb | input[type=range]::-webkit-slider-thumb | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector input[type=checkbox]:checked | input[type=checkbox]:checked | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector input[type=checkbox] | input[type=checkbox] | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | selector button:hover,button:focus | button:hover,button:focus | source scan | — | No dedicated assertion | Controls.html | Controls.html |
| ⬜ | tag feTurbulence | &lt;feTurbulence baseFrequency=".7" numOctaves="3" seed="12"/> | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | attr baseFrequency | baseFrequency=".7" | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | attr numOctaves | numOctaves="3" | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | attr seed | seed="12" | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | CSS mask-image | mask-image:linear-gradient(to right,black,transparent) | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | CSS text-shadow | text-shadow:0 0 8px #ffae20 | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | CSS padding-bottom | padding-bottom:100px | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | CSS background-color | background-color:#701950 | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | CSS outline | outline:none | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | CSS background-position | background-position:100% 50% | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #glow | #glow | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #glow span | #glow span | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #metal | #metal | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #metal::after | #metal::after | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #metal span | #metal span | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #holo | #holo | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #heading,#left,#middle,#right,#pulse,#scan,#launch | #heading,#left,#middle,#right,#pulse,#scan,#launch | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #heading | #heading | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #left,#middle,#right | #left,#middle,#right | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #left | #left | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #middle | #middle | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #right | #right | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #pulse,#scan,#launch | #pulse,#scan,#launch | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #pulse | #pulse | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector @keyframes signal | @keyframes signal | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #scan | #scan | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #beam | #beam | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector @keyframes pass | @keyframes pass | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector 50% | 50% | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #launch | #launch | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #launch:hover,#launch:focus | #launch:hover,#launch:focus | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | selector #launch:active | #launch:active | source scan | — | No dedicated assertion | Effects.html | Effects.html |
| ⬜ | CSS isolation | isolation:isolate | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | CSS backdrop-filter | backdrop-filter:blur(11px) saturate(1.6) | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | CSS background-blend-mode | background-blend-mode:screen | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | CSS mix-blend-mode | mix-blend-mode:screen | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector main * | main * | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector #version | #version | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector #line | #line | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector #color | #color | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector #glass | #glass | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector #blend | #blend | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector .scene | .scene | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector .sun | .sun | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector .city | .city | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector #color .scene | #color .scene | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector .frost | .frost | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector .light | .light | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector .fade | .fade | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector #hint | #hint | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | selector [data-vice-off] [data-layer] | [data-vice-off] [data-layer] | source scan | — | No dedicated assertion | Filters.html | Filters.html |
| ⬜ | tag label | &lt;label for="alias"> | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | attr for | for="alias" | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | attr maxlength | maxlength="16" | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | attr aria-controls | aria-controls="alertsPanel" | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector input:invalid | input:invalid | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector input:checked | input:checked | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector section:focus-within>label | section:focus-within>label | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector #apply:hover span | #apply:hover span | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector #panelStack | #panelStack | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector #panelStack>div | #panelStack>div | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector main[data-theme=ice] article | main[data-theme=ice] article | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector main[data-theme=ice] button | main[data-theme=ice] button | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector button[aria-pressed=true] | button[aria-pressed=true] | source scan | — | No dedicated assertion | FormLab.html | FormLab.html |
| ⬜ | selector #status | #status | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #charge | #charge | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #charge::-webkit-progress-bar | #charge::-webkit-progress-bar | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #charge::-webkit-progress-value | #charge::-webkit-progress-value | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #amount | #amount | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #signal | #signal | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector svg | svg | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #anchor | #anchor | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #notice | #notice | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector @keyframes arrive | @keyframes arrive | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #show | #show | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | selector #drawer | #drawer | source scan | — | No dedicated assertion | HudLab.html | HudLab.html |
| ⬜ | CSS grid-column | grid-column:span 2 | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector h1,#version,#line,#board | h1,#version,#line,#board | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #board | #board | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #board>* | #board>* | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #wrap | #wrap | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #wrap div,#grid div,button | #wrap div,#grid div,button | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #wrap div | #wrap div | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #wrap #one | #wrap #one | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #grid | #grid | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #grid div | #grid div | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #grid #wide | #grid #wide | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #grid #span | #grid #span | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #stack | #stack | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #stack>* | #stack>* | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #back | #back | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #front | #front | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #pin | #pin | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #bar | #bar | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | selector #stack button:hover,#stack button:focus | #stack button:hover,#stack button:focus | source scan | — | No dedicated assertion | Layout.html | Layout.html |
| ⬜ | attr data-prop-label | data-prop-label="СМЕНИТЬ ТЕМУ" | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector main[data-theme="ice"] | main[data-theme="ice"] | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector main>* | main>* | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #modules,#controls | #modules,#controls | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #modules | #modules | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #controls | #controls | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #apps | #apps | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #controls button | #controls button | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #controls #cycle | #controls #cycle | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #caption | #caption | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #tokens | #tokens | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #tokens i | #tokens i | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #accent | #accent | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #secondary | #secondary | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | selector #ink | #ink | source scan | — | No dedicated assertion | Library.html | Library.html |
| ⬜ | CSS transition-delay | transition-delay:80ms | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector #steps | #steps | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector b | b | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector small | small | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector #one | #one | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector #two | #two | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector #three | #three | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector #track,#gate | #track,#gate | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector #gate | #gate | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector @keyframes flash | @keyframes flash | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | selector #pin[aria-pressed="true"] | #pin[aria-pressed="true"] | source scan | — | No dedicated assertion | Motion.html | Motion.html |
| ⬜ | CSS image-rendering | image-rendering:pixelated | source scan | — | No dedicated assertion | SpadeDoor.html | SpadeDoor.html |
| ⬜ | CSS zoom | zoom:2 | source scan | — | No dedicated assertion | SpadeDoor.html | SpadeDoor.html |
| ⬜ | selector .sheet | .sheet | source scan | — | No dedicated assertion | SpadeDoor.html | SpadeDoor.html |
| ⬜ | selector .pixel | .pixel | source scan | — | No dedicated assertion | SpadeDoor.html | SpadeDoor.html |
| ⬜ | selector .caption | .caption | source scan | — | No dedicated assertion | SpadeDoor.html | SpadeDoor.html |
| ⬜ | selector .stamp | .stamp | source scan | — | No dedicated assertion | SpadeDoor.html | SpadeDoor.html |
| ⬜ | selector #mark | #mark | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #card | #card | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #serial | #serial | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #chip | #chip | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #badge | #badge | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #core | #core | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #ring | #ring | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #arm | #arm | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector @keyframes sweep | @keyframes sweep | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #hub | #hub | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | selector #footer | #footer | source scan | — | No dedicated assertion | Transforms.html | Transforms.html |
| ⬜ | tag br | &lt;br> | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | CSS word-spacing | word-spacing:2px | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #limits | #limits | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #first,#third | #first,#third | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #body | #body | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #second | #second | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #manual | #manual | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #fourth | #fourth | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #fifth | #fifth | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #longTitle,#clipped | #longTitle,#clipped | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #clipped | #clipped | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #clamped | #clamped | source scan | — | No dedicated assertion | Typography.html | Typography.html |
| ⬜ | selector #note | #note | source scan | — | No dedicated assertion | Typography.html | Typography.html |
