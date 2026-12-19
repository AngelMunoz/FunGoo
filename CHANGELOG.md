# Changelog

## [Unreleased]

## [0.12.0] - 2026-12-19

### Added

- **Core:** New `FunGoo.VirtualList` helpers accept F# functions for `Goo.Virtual.List`: `list`, `listWithAxis`, `listVariable`, and `listVariableWithAxis`. New generated interop helpers cover `Color`, `Length`, and `VectorPath` parsing, including span inputs and sized vector paths.

### Changed

- **Core:** **Breaking:** The Goo dependency is now 0.34.0 (was 0.33.1). Plain F# functions bind to Goo's `Action` and `Func` properties. Generated setters follow the new element property ownership, use `Shader` instead of `ShaderEffect`, and drop obsolete `Try*` and callback wrappers.
- **Core:** **Breaking:** `FunGoo.Widgets` and `samples/RaznorGoo` are temporarily outside the solution until Goo.Widgets supports Goo 0.34.0.
- **Metro:** **Breaking:** The Goo dependency is now 0.34.0. Metro callbacks use F# functions and `Cell.Dispatch` for host rebuilds, durations use `TimeSpan`, and the perspective shader uses Goo's `Shader` API with automatic Slang embedding. `MetroPerspective` returns `Shader`, not `ShaderEffect`, and renames its shader constructors. `MetroImage` and `MetroPersonPicture` accept `ImageSource`.
- **Mvu:** The Goo dependency is now 0.34.0. `MvuSpike` posts through `Application.Post`.
- **Samples:** MetroGallery uses Goo 0.34.0 APIs and the new shader and headless APIs.

## [0.11.0] - 2026-12-11

### Changed

- **Core:** **Breaking:** The Goo dependency is now 0.33.1 (was 0.32.13). Removed `FunGoo.Style.percent` and `FunGoo.Style.topEdge` (use native `Length.Percent` and `Edges.Only`), and `.Children(...)` now replaces the element's children array instead of appending. Generated fluent `Setters` now lower nullable setters to struct-optional parameters, add F# function overloads for `Callback` properties, add `seq` overloads for collection properties, and add grouped `Size`, `MinSize`, and `MaxSize` setters on `Element`.
- **Widgets:** **Breaking:** The Goo.Widgets dependency is now 0.24.0 on Goo 0.33.1, so `FunGoo.Widgets` and the RaznorGoo sample build on the current core again. All widgets now live in the flat `Goo.Widgets` namespace with init-only properties and `Style` overrides, so the old per-widget nullable style setters are gone while `FunGoo.Virtual` stays updated for `VirtualItems`.
- **Metro:** **Breaking:** Dropped the `Goo.Widgets` dependency and ported the Metro controls, gallery, and tests to the Goo 0.33.1 core surface. A page inside a Pivot keeps its bound height, so a scrollable page in a Pivot tab scrolls vertically as before.
- **Mvu:** Migrated `FunGoo.Mvu` and the `MvuSpike` sample to Goo 0.33.1.

### Fixed

- **Metro:** A teaching tip can be closed again. Its close button, its action button, Escape, a press outside, and a second press on the button that opened it all close it.
- **Metro:** A Panorama at the start or the end of its strip no longer traps the mouse wheel. The wheel now scrolls the page around the Panorama.
- **Metro:** Host pages rebuild after an event from the breadcrumb bar, the calendar, the date picker, the tab view, the combo box, the list picker, the flip view, the list view, the grid view, the number box, the rating, and the live, cycle, and flip tiles. Selections, open state, and values stay current with no host-side rebuild workaround.

## [0.10.1] - 2026-12-05

### Changed

- **Core:** The Goo dependency is now 0.32.13 (was 0.32.10). Goo adds Grid, Overlay, and Dock layout algorithms, overhauls the Vulkan UI pipeline with analytic clipping and batched rendering, improves text shaping and emoji handling, decouples ShaderEffect from internal buffers, restores Windows DirectComposition presentation, reports correct native metrics on HiDPI hosts, and fixes TextEditor damage and rich-text LetterSpacing. The generated binding surface is unchanged; no existing FunGoo call site must change.

## [0.10.0] - 2026-11-29

### Added

- **Metro:** New `FunGoo.Metro` package: Microsoft's native Metro design system for Goo and FunGoo, with reactive dark, light, and system theming, 21 built-in accents, high contrast and reduced motion support, and a flat `Goo.Widgets` theme bridge.
- **Metro:** Metro typography and inputs: the 10-step type ramp, buttons, text boxes, toggle switches, checkboxes, radio buttons, sliders, a number box with spin buttons, a rating control in the accent color, a combo box, and an auto-suggest box, plus progress bars and rings that animate without cell rebuilds.
- **Metro:** Metro motion: cubic Bezier and exponential ease-out simulations, Continuum flights, stagger helpers, and optional 3D perspective shader support with 2D fallbacks.
- **Metro:** Metro navigation and overlays: Pivot, parallax Hub, bin-packed Start tile grids with iconic and cycling live tiles, bottom AppBar, right-docked SettingsFlyout, and full-width ContentDialog.
- **Metro:** Metro selection controls: FlipView (one item at a time with a slide that keeps its direction, edge buttons, indicator dots, swipe, and keys), a virtual ListView with sharp rows, an accent indicator on selected rows, and activation, single, or multiple selection, a bordered ListBox, a virtual GridView of square tiles that mounts only the tiles near the viewport, and SemanticZoom with a detail view, an overview view, and a zoom toggle button. See `samples/MetroGallery` for an interactive showcase with named `goo render` scenes for dark and light frames.
- **Metro:** Metro Pivot header panning, LongListSelector, ListPicker, and TreeView: the Pivot header strip pans with the mouse wheel and keeps the selected tab in view without a visible scrollbar, LongListSelector shows a grouped virtual list with an A–Z jump grid that keeps the scroll position, ListPicker expands inline for short lists and opens a virtualized modal sheet for long lists, and TreeView shows sharp rows with a 3 px accent bar on the selected node. See `samples/MetroGallery` for the `selection` tab.
- **Metro:** Metro ListView grouping: `MetroListViewProps.GroupKey` files rows into native `ListViewInput.Sections` with one non-selectable header per key, sorted with the current culture like the metrino `group-key`, with null and empty keys filed under `"#"`. See `samples/MetroGallery` for the grouped list on the `lists` tab.
- **Metro:** Metro CycleTile and FlipTile: a tile that cycles its faces on a timer while the window is open, and a two-face tile that flips on a click or a property change, both with reduced-motion support.
- **Metro:** `MetroBorder` gains an optional corner radius (sharp by default), `MetroImage` gains placeholder and fallback content, and `MetroProgressBar` gains a maximum value with an optional percent label.
- **Metro:** Metro date and time pickers: a LoopingSelector roller column, an inline date roller with month, day, and year columns, an inline time roller with a 12-hour or 24-hour format and a minute step, and compact date and time fields that open a modal roller sheet with Accept and Cancel actions. A date outside the year range or a minute off the step shows and commits its nearest valid value.
- **Metro:** Metro Calendar and CalendarDatePicker: a month-grid calendar with sharp cells, a solid accent highlight on the selected date, and an accent border on today, plus a compact date field that opens a dropdown calendar with one 2 px border.
- **Metro:** Metro Flyout, MessageDialog, MenuFlyout, ContextMenu, and Tooltip: an anchored flyout with a slide and a fade, a full-window message dialog with up to three commands, a menu flyout with separators and submenus, a context menu for the secondary pointer button, and a tooltip that follows hover and focus. Escape and a press outside dismiss the flyout, the message dialog, and the menus. A press on the dimmed area also dismisses the message dialog.
- **Metro:** Metro InfoBar, Toast, and TeachingTip: an inline severity banner with a start stripe, an action button, and a close button, stacked toast notifications with auto-dismiss timers and a close button, and a teaching tip callout that anchors to a target or centers in the window.
- **Metro:** Metro SplitView, TabView, AppBar parts, Panorama, and BreadcrumbBar: a split view with Compact, Inline, and Overlay display modes, a tab bar with closable tabs and an add action, standalone AppBar buttons, toggle buttons, and separators, a horizontal Panorama with parallax layers, and a breadcrumb bar.
- **Metro:** Metro primitives and layout: MetroIcon, MetroBorder, MetroExpander, MetroImage, MetroPersonPicture, MetroRichTextBlock, MetroScrollViewer, MetroWrapPanel, MetroVariableSizedWrapGrid, and MetroViewbox with Uniform, Fill, UniformToFill, and None stretch modes.
- **Metro:** Accent surfaces use a white foreground for every accent color: tile text and icons, the checked toggle switch thumb, accent buttons, and selected accent fills read white on the accent color.
- **Metro:** Metro controls mirror in right-to-left layouts: Hub and Panorama sections reverse with mirrored peek padding, the SemanticZoom zoom toggle docks to the inline end, WrapPanel items flow right to left, and Pivot headers, TabView, and the PersonPicture presence badge render under an RTL ancestor.
- **Metro:** The release pipeline now compiles the Metro perspective shader and ships it embedded in the `FunGoo.Metro` package, so consumers get the 3D perspective effect without installing shader SDKs.
- **Metro:** Pivot selection transitions now turn in 3D perspective when the compiled shader is available, falling back to the existing slide under reduced motion or without the shader.
- **Metro:** The default Metro typeface is now Selawik, bundled with the package under the SIL Open Font License: light, regular, and bold weights cover the 300, 400, and 700 roles of the type ramp, and attaching a theme registers them automatically while a custom `FontFamily` still overrides the default.
- **Metro:** Each control has one basic function and one inline short call. The module function `create` asks for all that the component needs: the properties record and the callbacks, or the callbacks of a cell. The short call needs no record: the callbacks and the required data go first, and each other property is a named optional argument, for example `MetroButton.build(onClick, "Save", variant = MetroButtonVariant.Accent, disabled = true)` or `MetroTreeView.mount("tree", onEvent, nodes, selectedIds = [| "a" |])`. A build returns the concrete Goo element that it makes, such as `Button`, `Container`, or `Text`. A host that keeps a cell creates it with `create` and mounts it with `Cell.Mount`. A well-known variant has its own inline form, such as `MetroTextBox.input` and `MetroTextBox.passwordInput`.
- **Metro:** Theming takes a palette override and a light scope. `MetroConfig.Palette` holds a `MetroPaletteOverrides` with one optional color for each palette color, and the dark and the light palettes use it (high contrast keeps its own palette). `Metro.scopeWith(change, build)` applies a `MetroThemeChange` (mode, accent, or palette colors) to one subtree, and `MetroThemeChange.empty` gives the base for a `with` copy.
- **Metro:** Menus gain a `Submenu` entry case, so `MetroMenuEntry.Submenu(command, children)` groups a submenu parent with its children and `MetroMenuCommand` no longer holds them.
- **Samples:** The Metro gallery now shows seven Pivot pages (`hub`, `type`, `input`, `collections`, `navigate`, `dialogs`, `motion`), one file per page: dialogs merges the flyout, message dialog, menu, tooltip, info bar, toast, and teaching tip surfaces, and motion pairs the Pivot turnstile shader demo with the Continuum and Stagger demos. The pages use the short control calls.

### Changed

- **Core:** The Goo dependency is now 0.32.10 (was 0.31.0). Goo replaces its layout engine with its own CSS-true flex engine, adds Grid, Overlay, and Dock layout algorithms, decodes WebP images, copies pixels out of an `ImageSource`, moves and resizes windows from handlers, and extends the properties that can transition. The generated surface gains the `Image.KeepPreviousWhilePending` and `Window.LayerImage` setters; no existing FunGoo call site must change.
- **Core:** Generated parameters that collide with words the F# compiler reserves for future use are now escaped, so the new `Accessibility.Checked` setter takes a ``checked`` parameter instead of warning FS0046.
- **Widgets:** **Breaking (behavioral):** The Goo.Widgets dependency is now 0.23.2 (was 0.22.2). Upstream dims disabled controls once and removes `Checkbox.DisabledOpacity`, `SliderInput.DisabledOpacity`, `Chip.DisabledOpacity`, and `Disclosure.DisabledOpacity`; apps that set those fields must delete the setting or use the widgets theme instead. Focus rings, disabled colors, DataGrid cell placement, and TokenInput editing improve upstream.
- **Metro:** The checkbox and the slider follow the disabled-dimming change: they no longer set a per-widget disabled opacity, and the widgets theme bridge keeps the 0.4 disabled opacity for slot content.

### Fixed

- **Samples:** The overview start section of the Metro gallery lays out without overlap again: the tile grid slots follow the mount order of the start tiles, and the secondary cycle tile runs on a calmer 6 s cadence so the two wide cycling tiles no longer fight the telemetry live tile.

## [0.9.0] - 2026-11-16

### Added

- **MVU:** New `FunGoo.Mvu` package: run stock Elmish programs on Goo with `MvuCell`, which mounts a program as a cell and rebuilds it on each model change. Each cell owns its model, so a window can compose several MVU cells and a message in one cell rebuilds that cell only. The package adds subscription helpers for timers and Goo `Action` events, plus a `Cmd.ofAction` helper. See `samples/MvuSpike` for a counter and a timer as two independent cells.

### Changed

- **Core:** **Breaking:** The Goo dependency is now 0.31.0 (was 0.30.0). App startup moves to `Application.Configure` and `Application.Run`, window size uses `Size` with `LayoutSize`, `Window.TryPost` is now `Window.Post`, and `Cell.Mount` takes the key before the factory. The generated surface gains `Row` and `Column` children helpers and follows the new setter shapes.
- **Widgets:** **Breaking:** The Goo.Widgets dependency is now 0.22.2 (was 0.21.0). The generated surface follows the upstream rename of `Create*` element hooks to `Configure*` and drops the removed `Avatar.ImagePath` and `AsyncImage.ImagePath` setters.
- **MVU:** `FunGoo.Mvu` follows Goo 0.31.0. The post shape is `Window.Post`, and factory mounts take the key first.
- **Samples:** RaznorGoo and MvuSpike move to Goo 0.31.0 and the new startup, size, post, and mount call shapes.
- **Samples:** RaznorGoo now follows the `goo-fsharp` skill shape: shared playback state lives in one store record read inside `Build` (no adaptive values), widget callbacks arrive as function parameters instead of record fields, dependencies flow through capability interfaces with a single UI marshaller, playback subscriptions go through the `IPlayback` worker interface instead of a loose function returned beside it, and the file picker is its own mounted cell so background loads no longer rebuild the whole window.

## [0.8.0] - 2026-11-11

### Changed

- **Core:** **Breaking (behavioral):** The Goo dependency is now 0.30.0 (was 0.29.1). Two layout defaults change: `FlexShrink` now defaults to 1, and elements with `Scroll` or `Hidden` overflow no longer get an automatic minimum size. Set `FlexShrink = 0` or explicit `MinWidth`/`MinHeight` values where the old defaults mattered. Apps also gain sharper text and border alignment at fractional display scales, mipmap smoothing for downscaled images, device-pixel snapping for custom layouts and anchored popups, GPU image caches that follow the driver memory budget, and inherited style changes that apply in one pass. New Goo APIs of this release (`Window.PixelScale`, `ElementHandle.RawBorderBox`, `Window.MeasureText`) need no FunGoo wrappers. The generated binding surface is unchanged.
- **Samples:** RaznorGoo moves to Goo 0.30.0.

## [0.7.0] - 2026-11-09

### Changed

- **Core:** **Breaking:** The Goo dependency is now 0.29.1 (was 0.28.7). Goo 0.29 removes `Goo.Tokens`, `Cell.MountSeeded`, and `Goo.Command` with `Button.Command` and `KeyBinding.Command`; apps that use those APIs must move to direct token values, `Cell.Mount`, and `OnClick` or `Action`. `Window.Post` now returns `bool`. Apps gain callback ownership fixes, so an input callback rebuilds the cell that made the content, and headless render support. The generated FunGoo setter, children, and interop surface is unchanged, so no FunGoo call site must change.
- **Widgets:** The Goo.Widgets dependency is now 0.21.0 (was 0.19.8). Widgets gain theme depth shadows, a `TextField` handle for focus control, ComboBox popup padding, and crisp WindowChrome caption icons. The generated FunGoo.Widgets binding surface is unchanged, so no FunGoo.Widgets call site must change.
- **Samples:** RaznorGoo moves to Goo 0.29.1.

## [0.6.0] - 2026-11-07

### Added

- **Widgets:** New optional setter `handleColor` for the SplitPane divider color. Call it with a color to paint the divider, or with no argument to keep the theme border color.

### Changed

- **Core:** The Goo dependency is now 0.28.7 (was 0.28.3). Apps gain Goo's rendering and input fixes: focus rings stay inside rounded clipping parents, scrolling moves whole physical pixels without relayout, deferred virtual rows realize before the next render, element handles report clamped scroll offsets, VSync works on software Vulkan devices, and initial windows stay inside the display's usable area.
- **Widgets:** The Goo.Widgets dependency is now 0.19.8 (was 0.19.3). Widgets gain inset row focus rings, content-sized Checkbox and RadioButton focus rings, a SplitPane divider drawn as a hover-highlighting theme-width line (`HandleSize` now sizes the pointer target), Banner dismiss buttons that stay inside their bounds, and tighter Markdown line spacing with content-sized list markers.
- **Samples:** RaznorGoo moves to Goo 0.28.7.

## [0.5.0] - 2026-11-06

### Changed

- **Core:** **Breaking:** The Goo dependency is now 0.28.3 (was 0.7.9). Goo merged its former optional packages into the main assembly and discontinued the Goo.Svg package: SVG loading, spell check, rich text, gestures, native dialogs and menus, printing, and notifications now come from the Goo package alone. Generated setters cover the merged types in their new sub-namespaces, and `FunGoo.Style.percent` keeps its signature while calling Goo's named `Length.Percent` factory.
- **Widgets:** **Breaking:** The Goo.Widgets dependency is now 0.19.3 (was 0.2.9). Generated optional setters follow the Goo.Widgets API migration: size fields such as `MinHeight` and `Width` take nullable `Length` values, numeric style fields are nullable tokens, and selection callbacks follow the new `OnChange`/`OnCommit` naming (MediaTransport uses `OnPositionChange`/`OnPositionCommit` and `OnVolumeChange`/`OnVolumeCommit`).
- **Widgets:** **Breaking:** The `FunGoo.Virtual` module moved from the FunGoo package to FunGoo.Widgets. Goo removed its package-level virtual collection function in 0.7.22; the `create`, `ofSeq`, and `ofIndexed` helpers keep their signatures and now build on Goo.Widgets' `VirtualItems`.
- **Samples:** RaznorGoo moves to Goo 0.28.3 and drops the discontinued Goo.Svg package reference. Playlist rows, file-picker rows, and the empty state pass nullable lengths for their minimum heights, and the player bar uses the renamed MediaTransport callbacks.

## [0.4.0] - 2026-10-15

### Added

- **Core:** New `FunGoo.Style` module with `percent`, a percentage length helper for the Goo `Percent` function, and `topEdge`, a top-only border-width edge value. Both cover the Goo APIs removed in 0.6.6 (`Length.Percent`, per-side border-width properties).
- **Samples:** RaznorGoo gains a file-system service behind an `IFileSystem` entry in its environment record: list a folder's sub-folders and extension-filtered files in one call, search the entries of one folder by name, case-insensitive, list the ready drives of the system, and ask for the parent folder of a path. Extension filters accept `*.mp3`, `.mp3`, or `mp3` forms, and unreadable folders return empty results instead of errors.
- **Samples:** The RaznorGoo file picker shows the drive list above every drive root, so folders on other drives are now reachable. The picker and the playlist loader go through the file-system service instead of direct `System.IO` calls.

### Changed

- **Core:** **Breaking:** The Goo dependency is now 0.7.9 (was 0.5.3). The generated surface follows the new Goo API: `Padding`, `Margin`, `BorderWidth`, and `BorderColor` setters take grouped `Edges` values, and the interop module gains `Edges` and `Edges<Color>` conversion helpers plus a `tryCreate` wrapper for the new static `NativeFileDrag.TryCreate`.
- **Widgets:** **Breaking:** The Goo.Widgets dependency is now 0.2.9 (was 0.1.1). Generated optional setters cover the new widget fields, including Calendar, DatePicker, ComboBox, Tooltip, and Markdown-era widgets; button text is now authored through `Content` instead of `Label`.
- **Samples:** RaznorGoo moves to Goo and Goo.Svg 0.7.9: percentage sizes go through `FunGoo.Style.percent`, the player bar's top border goes through `topEdge`, menu and picker buttons author `Content`, and the playlist and file-picker scrollbars now own authored track and thumb parts, which Goo requires to paint a scrollbar.
- **Samples:** The RaznorGoo player bar is now a mounted `MediaTransport` cell from `Goo.Widgets`: position, seek, volume, and play state render from immutable input snapshots, seek and volume work against the playback service, and the hand-rolled media menu and progress widgets are gone. Playback state reports seconds, and the now-playing title derives adaptively from the selection.
- **Samples:** RaznorGoo renders the playlist and the player bar as mounted cells that rebuild only on the events that touch them, the playback events are subscribed after the app is wired instead of during service construction, and playback ticks no longer re-render the whole window. The app file is split into a bottom-bar widget, a layout view, and a slim composition root.
- **Samples:** RaznorGoo builds its menu buttons, transport buttons, playlist rows, progress bar, and file picker rows and buttons from `Goo.Widgets` through `FunGoo.Widgets`, gaining hover, focus, and accessibility semantics. Icons come from the Material Symbols set, with one hand-parsed SVG kept for the missing "repeat off" glyph.

## [0.3.0] - 2026-09-09

### Added

- **Widgets:** New `FunGoo.Widgets` package for the `Goo.Widgets` library, pinned to Goo.Widgets 0.1.1. Widgets compose through F# constructor property assignment, and generated optional setters cover nullable widget properties: call with a value to set it, or with no argument to reset it to the widget default.

## [0.2.0] - 2026-09-09

### Changed

- **Core:** The Goo dependency is now 0.5.3. The RaznorGoo sample moves to Goo and Goo.Svg 0.5.3.

## [0.1.0] - 2026-09-08

### Added

- **Core:** Children helpers for `Container` and `Button`: append children in one call from a sequence or individual elements.
- **Core:** Fluent setter extensions for `Window`, `TextEditorController`, `ShaderEffect`, and `TextCommandEvent`: chain configuration calls and keep the same instance back.
- **Core:** `voption` wrappers for the `ElementHandle` text queries, and inline conversion helpers from `float` and `int` to `Length` and from CSS color strings to `Color`.
- **Core:** `Virtual` bindings for Goo's virtualized lists: build from an `IReadOnlyList`, a sequence, or a count and indexer without touching G#'s compiler-generated entry points.
- **Samples:** RaznorGoo, a media player built on Goo: adaptive playlist and playback state, LibVLCSharp audio behind an environment record, runtime SVG icons, and a custom file and folder picker.
