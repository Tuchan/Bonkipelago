# Bonkipelago website component and interaction guide

This is the reference for website UI work. Read it before creating or changing controls. It defines the shared components, layout conventions, interaction rules and validation requirements.

Scope: the configuration page, quest editors, shared controls, and supporting development pages. Keep the existing pixel-art game appearance. Reuse components, assets, button treatments, and interactions before introducing another variant.

## 1. Architecture and reuse

The page is composed in [index.html](index.html). Components live in [src/components](src/components); shared styling lives in [src/styles.css](src/styles.css). Most components render into light DOM. `bonk-window` uses shadow DOM and loads the shared stylesheet through `styles-href.js`; check both surfaces when changing styles.

Reuse an existing primitive first. If several features need a new behavior, add it to the shared primitive or a shared wrapper. Do not copy popup positioning, close controls, steppers, grid selection, or tooltip logic into another feature and let the copies diverge.

Separate three kinds of state: the saved configuration, transient editing values, and temporary popup/selection state. Opening a picker must not reset the saved configuration. Closing it must have predictable semantics. Count limits, validation, preset import/export, and YAML generation must agree with what the UI displays.

### Component inventory

| Component/source | Responsibility and reuse rule |
| --- | --- |
| `bonk-window.js` | Main framed window and title bar; contains page sections. |
| `text-header.js` | Blue uppercase subsection title; use instead of individually styled headings. |
| `bonk-button.js` | Standard labeled action button with configurable color/error treatment. |
| `text-box.js` | Text input inside `.field-shell`; surrounding layout supplies its visible label and accessible name. |
| `bonk-dropdown.js` | Text/icon option lists, grouped selection, separate-quest selection, positioning, and mobile close control. |
| `bonk-toggle.js` | Boolean switch with accessible label, description, checked and disabled states. |
| `setting-enum.js` | Labeled discrete option selector with previous/next arrows and position dots. |
| `setting-slider.js` | Labeled bounded range plus editable numeric value, clamping, step snapping, and optional hint. |
| `run-start-count.js` | Labeled minus/value/plus counter; reusable beyond run-start settings. |
| `character-pool.js` | Intro roster for the entire playthrough. Shares the selection grid with Start. |
| `starting-loadout.js` | Starting characters from the enabled roster, starting items, counts, rarity groups and bulk actions. |
| `powerup-settings.js` | Toggleable powerup grid; reuse the common icon-selection treatment. |
| `trap-settings.js` | Trap grid and settings for selected traps only. |
| `goal-character-picks.js` | Specific-character goal selection grid. |
| `goal-character-counts.js` | Character grid with a per-character numeric requirement. |
| `quest-objectives.js` | Quest rows, amounts, enemy/weapon pickers, tiers, Filters and validation. |
| `chest-silver.js` | Simple/advanced chest pricing, price preview and contextual pricing help. |
| `forced-items.js` | Item-name autocomplete and selected item rows with quantities/removal. |
| `template-picker.js` | Preset selection, metadata, import/export and status/validation feedback. |
| `dev-console.js` | Connection and development actions; reuse the same windows, buttons and pickers. |

Supporting modules: `button-text.js` supplies button text markup; `site-shell.js` refreshes button tint filters and volume controls; `sounds.js` owns click sound/volume behavior; `tooltip.js` owns contextual hints; `popup-scroll.js` owns viewport placement and popup overflow handling. `goal-settings.js` coordinates conditional goal fields. The section-jump navigation and autocomplete are also UI surfaces: keep them keyboard-accessible and usable at phone widths.

## 2. Windows, titles and section structure

`bonk-window` is the outer game-style panel. Its title belongs in the framed green title bar, separate from the content. Desktop uses an absolute 64px title bar, a content top inset of `4rem`, horizontal padding of `2rem`, and `2rem` bottom padding. Window containers currently have `1.25rem` top margin.

At `720px` viewport width and below, windows fill the available page width, titles center, and content padding reduces. The existing frame extends by 22px on each side and is clipped by the host; this compensates for the decorative border. Do not add a second arbitrary negative-margin treatment. Content must remain inside the readable area, with no horizontal page scrolling.

Use `text-header` for subsections such as Weapon and Tome Slots, Item Stack Caps, Rewards, Powerups, Unlocks, Spawns and Checks, and Upgrades. These are the visual references for header spacing. A header needs breathing room above it and a consistent relationship to the first paragraph/control below it. It is neither an enum row nor a giant button.

## 3. Spacing standard

Use the shared spacing variables in `styles.css` rather than individual compensating margins. Parent gaps and child margins must add up to the following visible spacing roles.

| Relationship | Target/reference |
| --- | --- |
| Adjacent setting rows; controller to its revealed children | `0.45rem` gap, matching Goal and `.bonk-setting-stack`. |
| Separate related setting groups | `1rem`, matching `.goal-block` group spacing. |
| Counter cards in a row/grid | `0.7rem`. |
| Subsection title to following content | `1.25rem` total visible separation. |
| Content before a later subsection title | `2.5rem` total visible separation. |
| First subsection title inside content | `1.25rem` top separation; do not count the window title inset twice. |
| Desktop enemy/weapon grid | About `0.55rem` row and `0.4rem` column gap; five compact icons across. |

Measure the total separation, including parent `gap` and child margins. Do not apply the full intended spacing in both places. Paragraphs inside stacks should not add browser-default margins. Match the established header examples before changing global values.

Maps and Goal use the same group hierarchy: `1rem` between related groups and `0.45rem` inside each group. Do not add extra margins merely because a group has conditional children.

## 4. Descriptions and contextual hints

Use straight quotation marks and apostrophes in website copy. Use three periods (`...`) for loading messages and truncated text.

Use `-` for dashes and ranges in text, and `>` for steps in a sequence or the direction of a chart axis. Keep the minus sign on decrement buttons, the two-way drag arrow, the division sign and the plus-minus sign.

Use visible text when understanding the section requires it and there is no obvious control label to ask for help on. Examples:

- Starting character/item selection needs visible instructions about the selection pool and random choice; do not require users to discover a hover target before they understand the grid.
- Weapon and Tome Slots needs a visible explanation of starting versus maximum slots and progressive unlocks.
- A short explanation of how several goals combine can remain above the goal controls.

Put secondary details, edge cases and explanations of a named setting in a tooltip instead. Avoid repeating the same help above a control, inside its description, and in a popup. Required warnings and actionable errors must remain visible near the relevant control.

Every help-enabled label displays a small decorative `?` badge on desktop and mobile. Use `src/icons/help.svg` so the question mark and circle share a centered viewBox rather than font-dependent alignment. The SVG is `1.25rem` square on both devices. Badge spacing is `0.45rem` on phones and `0.75rem` on desktop. Pricing uses the same SVG centered in its existing help button, without a second circle or duplicate badge. The badge is added by `attachTooltip`, is hidden from assistive technology, and does not have a separate hit area. Keep the whole label available for help; do not put a badge on a control with no help text. Existing help buttons render the shared SVG directly and do not get a duplicate badge. Do not add a general tap/hover instruction above the page.

Use `attachTooltip` from `tooltip.js`: desktop pointer hints, keyboard focus support, and tap access on touch devices. Current desktop delay is 300ms. Pointer-driven focus must not open a tooltip before its click handler: a first tap opens help and a second tap closes it, without a focus/click double toggle. Keyboard focus still opens help. Never rely on hover alone for essential instructions.

For an example that depends on the current settings, pass a function as the third argument to `attachTooltip`. Return a fresh element on open or `null` for text alone. Give the trigger a matching accessible description. Pricing shows up to three base costs beside the Archipelago chest. Only Advanced shows `n` and `prev`. Keep the explanation useful when a short screen leaves no room for the example.

Use `hint-image` on `setting-enum` for a 12:5 game screenshot. Add `hint-second` for a side-by-side comparison. Use `hint-layout="detail"` to show an object beside a wider menu or `hint-layout="rows"` to stack two images. Set `hint-ratio` to the combined width / height when the crops need a different aspect ratio. Keep the four regular chests in one row without captions and name them in the image description. Keep labels and rewards legible at phone widths.

Use Fox for character examples. Capture UI panels at high resolution in the game and save tight, lossless WebP crops. Aim for three source pixels per displayed pixel on phones. For world objects, move the camera close enough to show the full silhouette with a small margin. Use a taller 7:4 frame for a single object and wider frames for groups.

Describe the full example in reading order with one `hint-alt`. Keep the hint text useful on its own. Load both images only when the hint opens and omit the whole comparison if either fails. Anchor hints above or below the whole row and give text priority on short screens. Keep the normal and Archipelago chest comparison visible above Spawns and Checks. In wide windows, center the small image between the Gold and Silver descriptions. In narrow windows, place the descriptions below their respective chests.

The tooltip target is the label and its adjacent explanatory space. **Exclude the active control area**: enum arrows/value area, sliders, number inputs, and toggle switches. Moving onto a switch must dismiss the label hint rather than display it over the action. The progression label in quest Filters follows this split. Preserve an accessible description on the switch without adding a visual tooltip to the switch itself.

## 5. Buttons and text fields

Buttons use the shared game-style frame, pixel rendering, tint and text wrapper. Use `bonk-button` or a native `<button type="button">` containing `buttonText(...)`. Bare text can disappear under the existing button treatment. Use `--button-color` and `refreshButtons()` for dynamically rendered button tinting. Reuse existing sounds and respect mute/volume settings.

Labels describe the action: Select all, Unselect all, Add quests, Remove, Close. Include the object in accessible labels where context would otherwise be ambiguous. Selected buttons need an explicit pressed/checked state, not color alone. Controls at a numerical boundary must not change the value outside its limits. Provide a clear inactive treatment.

Text fields use `.field-shell` and `.field-input`, with a persistent visible label above or beside the field. Placeholder text is an example, not a replacement label. Supply an accessible name separately; `text-box` does not automatically wire an outside label. Keep focus visible. Long text must fit/wrap appropriately; preserve intentional multiline input in description fields.

Autocomplete, such as forced starting items, is a small option picker associated with its input. It must support keyboard selection and dismissal, show useful matches, and add result rows below the input without shifting the input under the cursor.

Rapidly tapped controls use `touch-action: manipulation` in the shared stylesheet. This prevents double-tap zoom on counters, arrows and other buttons while preserving scrolling and pinch-to-zoom. Do not disable zoom through the viewport meta tag or cancel touch events globally.

## 6. Number counters and counter rows

Use a plain capital `X` for multiplication in displayed text, as in `5 X 2` and `2X health`.

Use `run-start-count` for the common card: text above, then **minus | editable value | plus**. Keep the number centered and the buttons visually balanced. Users may type an exact value instead of repeatedly clicking. Use numeric input mode, meaningful increment/decrement labels, min/max validation, and commit typed values on blur or Enter. Reject/recover from invalid input predictably. Do not shrink the value until it becomes unreadable.

Prefer at most **four counters per row**. Reuse `.run-start-settings` and `.run-start-grid`: currently one column by default, two when the container reaches `23rem`, and four at `46rem`, with `0.7rem` gaps. These are container sizes, not viewport breakpoints. The centered counter variant can center an incomplete row. Never force four narrow counters across a phone. Stack or use two columns only if the complete label, value and buttons fit.

On phones, chest spawn/check descriptions use `0.9rem` and their counter titles `0.95rem`. Keep the pair in two columns when the chest container reaches `19rem`, falling back to one column below that. All shared counter groups, including Upgrades, Rewards, rarity counts, slots and Shop, use `0.4rem` row gaps, compact `0.45rem` vertical card padding, and natural-flow `1rem` titles instead of reserved absolute-label space. Centered counter groups use a two-column threshold of `20rem` of container width. Keep this behavior in shared selectors, without per-window opt-in classes. Preserve the minus/value/plus controls and stack when they cannot fit.

Use counters for exact quantities, prices, number of shop checks, slot counts and similar amounts. Do not replace these with sliders just because they have a maximum. The single overall Goal counters keep their labels above the stepper within a short sentence; the sentence explains what the number applies to and wraps on narrow screens.

For editable game quantities, place the shared `rangeButton` beside the counter or slider. Center the minus, value and plus controls within counter cards, with the die extending to their right. Pass the same bounds as the fixed input. Create one compact `bonk-window` for all dice at page startup so the first visible frame includes the border and title bar. Keep both `run-start-count` controls mounted without an option or die. On each open, reset validation and supply the selected setting’s inclusive integer limits, current values and save action. Apply saves the pair, or sets a fixed value when both limits match. Use fixed restores the previous number, and Escape or Close discards the draft. Display a question mark in place of randomized values. Store ranges in presets and resolve them only when generating YAML. Keep quest ranges on their own row so copying and removing rows preserves independent settings.

## 7. Enums, toggles and sliders

**Enums:** `setting-enum` places the setting label on the left and the previous arrow, current option, next arrow and position dots on the right. Use for a finite list of named choices. Label hints belong on the left, not on the arrows. Keep arrows in the same place while cycling. At a setting container width of `36rem` or less, the current implementation stacks the label above a full-width control area; preserve the same choices and keyboard behavior.

**On/off settings** in the main configuration use `setting-enum` with Off and On so the arrows match the game. Keep `bonk-toggle` for compact picker controls like Combine kills. Explain what on and off mean when it is not obvious. For quest Combine kills, on means sum the selected types and off means one selected type reaches the count.

**Sliders:** use `setting-slider` when a bounded scale is useful to explore: percentages, share of a roster, and a short bounded choice such as Death Link Amnesty. Keep an editable value alongside the range for precision; clamp and snap to the declared min/max/step. Named discrete options belong in an enum; shop prices and amounts of shop checks belong in counters. The fact that a number is finite does not by itself justify a slider.

## 8. Icon grids and group headers

Reuse the Starting/Powerups/Traps/Goal selection treatment: a compact game icon in a framed square, a readable name, and a clear checked/pressed state. Preserve game assets and their aspect ratio; do not enlarge previews so much that browsing a large list becomes tedious. Names must distinguish icons without requiring hover.

A selectable group header, such as an item rarity header, is essentially **one long button spanning the grid**. It identifies the group and its Select all/Unselect all action. Do not create a non-interactive header plus a tiny unrelated bulk button for the same job. Keep decorative text headers distinct from these action headers.

For bulk selection, use the Filters convention: Select all when the group is incomplete, Unselect all when it is fully selected. Scope the operation to the labeled group and the active selection mode. A group action must not wipe out selections from other groups. If a quest requires at least one target, allow an empty editing draft with validation or preserve the last target consistently; never silently turn an empty selection into Any enemy.

Biome presets in enemy grids are Forest, Desert, Graveyard and All maps (shared enemies). Use the shared `MAP_COLORS` palette for biome headers and tier filters: Forest green (`93, 206, 106`), Desert yellow-orange (`230, 193, 74`), and Graveyard purple (`176, 140, 220`). All maps is a group of shared enemies, **not a synonym for every enemy**. Any enemy is the shortcut that includes all types. Keep the existing game-specific grouping notes where they explain exceptions.

### Mobile text density

At phone widths (720px and below), descriptions and helper/warning text use `1rem` with `1.3` line height and left alignment. Setting and dropdown labels use `1.05rem`. Keep buttons comfortably tappable and editable input text at least `1rem`; reduce reading text before reducing controls.

All selection grids (characters, items, powerups, traps and quest targets) use compact `0.88rem` name labels on phones (`0.82rem` at 360px and below to accommodate longer item names). Starting-style grids use `0.45rem` horizontal and `0.5rem` vertical gaps. Below 360px, non-character grids tighten horizontal gaps to `0.25rem` and side padding to `0.35rem` so long item names still fit. Wrap at spaces, not arbitrary letters: Megachad, Robinette and Spaceman must remain whole; Sir Oofie and Tony McZoom can use two lines. Never clip names or force them into a fixed-height label. Reduce column count when available container width cannot fit the names. Test Starting and Goal grids at 320px and 390px, including the longest names. Item rarity and other selectable group headers remain a single horizontal button on phones: group name left, Select all/Unselect all right, with flexible empty space and a minimum `0.75rem` gap between them. Do not stack these labels vertically. Item rarity headers specifically use `1.1rem` side padding on phones to inset both labels from the frame; other group headers keep their shared padding. Apply these conventions to shared grid classes, not only character-specific selectors. Desktop typography and spacing are independent of these phone overrides.

Keep the whole-playthrough character pool in Intro, before Start. Explain the effect of removing a character before the grid. For a reduced roster, show a titleless reminder on a dark amber background below the grid. Highlight the advice to finish choosing settings first. Link to the controls and keep the exact shortage in Finish. Players choose their own location counts and ranges. Never add checks automatically or offer a button that balances the pool for them. A shortage alone for a reduced roster blocks YAML generation without raising the floating error count.

Keep Character Completion below the roster in Intro. Default it to Off. Show just the chosen percentages and keep their values when switching modes. Explain that automatic release finishes each character at their target. All other rooms use Finish in Unlocks, even when whole-world release is disabled. Missing chest or quest checks get a link to the relevant setting. Leave the counts unchanged.

In Goal, Stage wins and Character Wins have independent tier filters. Use the same colored buttons as quest tier filters and start with all tiers selected. Let players deselect the last tier. When an enabled goal has no tiers selected, show one error below its filter and block generation. Keep empty selections in presets and history. If the goal is off, export all tiers for an empty filter. Total wins and Character Wins combine wins across the selected tiers. Each tier requires the same count on each selected tier. Per tier offers a separate count for each selected tier. Preserve excluded counts and ranges in presets and omit them from active requirements. Keep the existing `overall` preset value for Each tier. One win per character applies separately to each Stage wins target. Default it to Off. Reject counts and ranges above the enabled roster when On.

Keep One win per character exclusive to Stage wins. Character Wins has its own tier filter. Character Wins and Character Ranks both offer Any characters and Random group. Any characters lets players choose during play. Count each enabled character once when they reach the required win count or saved rank. Random group picks names on export. Both modes show Characters and either Wins each or Rank. In all per-character win and rank grids keep the dice button beside its counter on the same row. Character Wins by Tier has only Off and On. Enter 1 for a single required win.

Character Wins by Tier has a tab strip directly above a single visible character grid. The buttons fill the entire strip edge to edge, with no outer padding or gaps between rows or columns. Fill the entire selected button with solid green. Omit tab markers, corner decorations and target summaries. At narrow widths group Forest and Desert into separate rows with Graveyard below. Support touch, Left, Right, Home and End. Switching tabs preserves drafts and does not create an undo step. Off preserves edits in presets and omits active requirements from YAML.

### Finish

Before How to win, open with a large, friendly invitation to read the recap before downloading. Tell players who picked a preset or skimmed the settings what they can learn here.

For How to win, use the in-game Goals panel’s icons, yellow titles and framed rows. State who counts, which tiers count and whether players choose characters during play or the export selects them. Use the current settings without rolling any values. Show ranges as ranges and keep the location and item totals labeled as a preview when needed.

When Character Completion is enabled, show its targets and release instructions in a separate optional row just below the win requirements. Link back to Character Completion in Intro. Reserve the framed rows for goals required to win.

Use original game textures for Finish icons. Keep the rainbow chest render for Archipelago Chests. Use the game's gold chest for Chest Upgrades, the silver coin for Shop Checks, the All Quests icon for Global Quests and the character grid's question mark for Character Quests.

Keep Chests, Shop and Quests in the location totals even at zero. Explain only the active checks and changes to play. Show starting portraits, item icons, prices, quest objectives and trap effects directly, without disclosures. Keep the names of icon-only entries available as alternative text. Link each heading back to its setting. Keep Download at the end without a shortcut in the recap.

## 9. Conditional content and stable interaction

Show extra controls only when useful. Traps is the reference: present the trap grid first, then show settings only for selected traps. Other examples are Goal percentages, amounts and specific-character requirements revealed by their enum, and map requirements revealed by their on/off setting.

Each revealed block is a child of the setting it configures, immediately **below its controlling row**. It is not a new unrelated section or part of the next setting. Use the normal `0.45rem` child gap. Hidden controls must not leave empty margins or accept keyboard focus.

**Do not move the control being clicked.** New content grows downward, below the triggering row. Repeatedly clicking an enum arrow must keep hitting that arrow even as dependent content appears. Avoid vertical centering of a controller with an expanding block, inserting warnings above it, or moving the whole row to another column when its own state changes. Do not auto-scroll the page on every choice. Test repeated forward/back cycling, including near the bottom of the viewport where browser scroll anchoring can matter.

## 10. Dropdowns and popup layout

Use `bonk-dropdown`, shared popup positioning and shared close behavior. Small text lists and large icon pickers are different densities within the same system; they should not get unrelated positioning code.

### Desktop

- Size to useful content and the available viewport. Short choices such as a chest amount mode should not inherit a large icon-picker minimum width.
- Keep each preset category together. At `44rem` of menu width, put Difficulty across the top with times below the names. Place Community across two columns beside Other on the next row. Stack authors under titles where the two no longer fit side by side. From `36rem` up to `44rem`, put Difficulty on the left and stack Community above Other on the right. Let each list grow with its contents.
- Prefer enough space to show useful options in long enemy/weapon lists and Filters. Use available height before introducing scrolling, then constrain the content to the visible viewport. Avoid an arbitrary small body cap that leaves unused screen space.
- Preserve five compact columns for desktop quest enemy/weapon browsing. Do not match Filters by making every enemy thumbnail much larger.
- Align related popup padding, framing, section spacing and bulk controls. Equal visual rules do not mean every popup must have identical width regardless of content.
- Keep headers such as Combine kills inside the scrollable content. The close action can stay outside that scroll area. Do not pin explanatory controls unnecessarily.
- Keep borders, shadows and sibling summaries inside the viewport; collapse secondary summaries into the flow when there is insufficient room.

### Mobile

Large selection pickers and Filters use a fullscreen sheet at `720px` and below: `100dvh` with a `100vh` fallback, a visible top-right close button, safe-area spacing, and an internally scrollable content region. Reuse `.mobile-fullscreen` and the shared close treatment. The shared lifecycle promotes open sheets to manual popovers in the browser top layer where supported; this prevents Safari ancestor/window clipping without moving Lit-owned DOM. Remove top-layer state on close or desktop resize. Tooltip help also uses the top layer so it can appear above sheets. Keep a fixed-position fallback for browsers without the Popover API. Background page scrolling must not compete with sheet scrolling. Both Filters and target pickers have one bounded flex child (`min-height: 0; overflow-y: auto`); never override Filters with `overflow: visible` on mobile. Shared sheet geometry follows the visual viewport so phone browser chrome and the keyboard cannot leave a desktop-sized panel. Every option and bottom action must be reachable. Content occupies the full sheet, with only normal edge/safe-area padding; do not reserve a blank header strip for the close button. The close action floats above the scrollable content and remains available after scrolling. Give only the first controls enough right-side clearance to avoid overlap with it; later content scrolls behind it.

Use available width for a responsive icon grid without making targets tiny. The current mobile picker uses `auto-fill` with a `4.5rem` minimum column size. Keep names legible and allow wrapping. Short text-only menus can remain compact viewport-bounded lists when they do not need a full sheet; they still need reliable dismissal and touch targets.

Use `.groups` for dropdown sections. Static headings use the same blue `text-header` as Bonk windows, without a divider or a link in the page navigation. Keep bulk selection headings as buttons.

For a long text menu like Presets, set `sheet-label` on `bonk-dropdown` to name the dialog and reuse the mobile sheet. Keep the top row clear of the close button. Below `36rem`, stack categories, give the introductory preset a full row and pair the remaining difficulty choices. Give each community entry a full row for its author. Wrap long names, keep touch targets at least `2.75rem` high and scroll inside the menu.

Closing must preserve accepted selections, restore focus to the opener, and restore page scrolling. Support Escape and keyboard navigation as well as touch. Do not let desktop placement functions overwrite fullscreen mobile coordinates or reintroduce a desktop maximum height. Test opening, resizing while open, scrolling, closing and reopening.

## 11. Quest editor workflow

Clarity takes priority over fitting every control into a dense row. Add quest opens a list of quest types. Choosing one creates an understandable row with its target, amount, Filters and removal action. Use target-specific language: enemy, weapon, level, kills; never call weapons mobs or upgrades kills.

### One quest with several matching targets

The target picker selects one or more enemies/weapons directly. Ordinary clicks/taps select or unselect targets without closing the window. Show selection state and a useful summary such as `3 enemies`. There is no Selected enemies placeholder option that sends users elsewhere to make the selection.

For Kill, place **Combine kills** in the enemy popup, with a short explanation of the active mode. For a goal of 51:

| Targets | Combine on | Combine off |
| --- | --- | --- |
| Skeleton and Goblin | Their combined kills reach 51. | Either Skeleton alone or Goblin alone reaches 51. |
| Any enemy | All enemy kills total 51. | Any one enemy type reaches 51. |
| All enemy types explicitly selected | Same as Any enemy. | Same as Any enemy. |

Selecting Forest/Desert/Graveyard adds that group's targets to this one quest; it does not create a quest per enemy. Apply counting to this selection pool. Keep the counting control in the scroll flow, not stuck at the screen top.

### Branching one quest into several quests

Provide a **visible mode control** inside the target popup, for example `One quest` / `Separate quests`. Right-click/long-press must not be the only discoverable way to branch. If retained, shortcuts supplement the visible control.

In Separate quests mode, users select targets, can Select all/Unselect all globally or by group, and see a preview such as `Create 19 quests - one per enemy`. A clear bottom action, `Add 19 quests`, commits the operation. Selection itself must not create rows. Cancel returns without modifying the source quest.

Each generated quest has one concrete selected target and inherits the source's amount, relevant level, tiers, character scope/pool/count, progression permission, counting mode and other applicable filters. Use copies of mutable collections so editing one quest does not change its siblings. Do not reset filters to defaults. Any enemy is not a concrete target to expand into an extra row; offer an explicit Select all action for branching every enemy.

Keep the source unchanged and add the previewed new rows; state this in the preview. Never silently discard a configured quest. Respect quest limits and duplicates before showing the final creation count; do not silently truncate a larger promised batch.

After creation, each row can be customized independently. Exact controls and wording can be refined, but explicit mode selection, preview, inheritance and a deliberate commit are required.

### Steps and bulk editing

Offer Steps on quests with a numeric count, level, rank or duration. The Targets count includes the starting value. Up to uses an inclusive ceiling. Add uses a fixed increment. Multiply rounds each new target to the nearest integer and always advances by at least one. Show the sequence under its unit heading, with existing targets and overlapping random ranges crossed out. Shorten long previews with three dots between the first and last few values. Keep the full new quest count on the Add button. Keep the source in place and insert independent, editable quests next to it. Only the generated target becomes fixed.

Place a compact checkbox icon on the left of each quest, using the same unframed treatment as the range die. A checkmark and highlighted border show selection. Clicking or tapping the icon or the row toggles only that quest. Shift-click selects a range. Ctrl/Cmd-Shift-click adds a range to the selection. Keep editing controls independent. Show Select all, Clear and a counted Remove action within the active list. Loading a preset clears selections.

### Undo and Redo

Keep one chronological history of up to 100 edits per page, cleared on reload. Use the fixed Undo and Redo controls or Ctrl/Cmd+Z and Ctrl/Cmd+Shift+Z. Ctrl+Y also redoes an edit. Leave text editing shortcuts to the browser in focused fields.

Treat consecutive plus and minus presses on one counter as a single edit until the user switches controls or invokes Undo. Keep only the initial and final values. Returning to the original state uses no history.

Group a typing session, slider drag, batch of quest steps, bulk removal, preset load or import into one action, including dependent changes. A new edit clears Redo. Selection, scrolling and opening pickers leave history intact. Register new generator settings in `generator-history.js` and preserve editable values, including hidden settings.

### Filters and amount controls

Filters is for applicable context: tiers, character assignment and progression eligibility. Targets belong in their target picker. Do not duplicate the enemy grid as dozens of text buttons in Filters. Apply this rule to **Kill with weapon too**, not only Kill. If weapon kills can restrict enemy types, give that restriction the same reusable enemy picker, with a clear entry point; do not remove the capability while removing the redundant button list.

Keep the character assignment summary directly below the portrait grid, inside the same scrolling section and dropdown border.

Move counting into the relevant target picker when it operates on that pool. Omit inapplicable controls. A simple Open chests amount choice can stay compact: a clearly labeled quantity versus All in one run, without a huge mostly empty panel. Evaluate stacked labeled options or a small enum instead of one long line stretched across an oversized popup.

## 12. Validation

For any affected component, exercise its real interaction rather than only checking compilation:

- Desktop, a phone around 390px, and a narrow phone around 320px; verify actual container breakpoints as well as viewport width. Check desktop/mobile transitions with a popup open.
- Long labels, many options, empty and full selections, boundary values, typed numeric edits, invalid drafts, visible errors and imported presets.
- Mobile sheet geometry, reachable close/bottom actions, internal scrolling, page scroll restoration, no horizontal overflow, and no unexplained unused content area.
- Repeated enum clicks do not move the clicked arrow; revealed content is below its controller.
- Hints work with pointer, keyboard and touch and do not overlap the control being operated.
- Quest Any enemy versus explicit full selection, both counting modes, biome combinations, independent branched rows, inherited filters and quest limits.
- Preset/YAML round trips retain target arrays, counts and filters. Add focused behavioral tests when changing those semantics.
- Run `npm run build` from `website`; inspect affected desktop/mobile views and capture representative screenshots. A passing build is not visual or interaction verification.

Use this guide as the default for future changes. Update it when an intentional new shared convention is agreed.

## Interaction performance

Short click effects use the shared decoded-buffer player in `sounds.js`/`click-audio.js`. Preload effects once, resume audio from a gesture, and drop stale feedback rather than queueing taps behind loading. Muting stops active and pending feedback. Do not create a media element per click.

Call `refreshButtons(this)` after a component renders. Refreshes coalesce into one animation frame, read only the requested component's buttons, and update attributes/styles only when changed. Reserve document-wide refresh for initial setup. Do not rebuild the complete button stylesheet twice on every input.

When comparing a local development server with public hosting, test the same production build (`npm run build`, then `npm run preview -- --host 0.0.0.0`) on the same phone. Development-module loading, network conditions and cached versions differ; a fast desktop alone does not establish mobile performance. Check repeated input updates and stale sound buildup separately, and run the sound/refresh regression tests with `node --test src/*.test.js`.
## Website versions

The published site adds a version selector to the header of each archived release and the current page. Keep the selector usable at phone widths. Release configuration and publishing instructions are in [VERSIONS.md](VERSIONS.md).
