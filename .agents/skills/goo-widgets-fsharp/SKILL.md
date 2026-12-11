---
name: goo-widgets-fsharp
description: Drive the Goo.Widgets control library from F#. Covers the 0.24.0 shape — every widget is a data struct in the one Goo.Widgets namespace with Build() and init-only properties — the controlled-input contract (Value/OnChange/OnCommit, OnClick, OnSelect/OnSelectionChange, Open/OnOpenChange, ExpandedIds), why a widget callback rebuilds the host cell, the handler-caching rule for object-expression hosts, styling through the Style property, and virtualized lists. Use whenever F# code builds or configures ListView, DataGrid, TreeView, Slider, TextField, Dialog, TabBar, ProgressBar, NumberInput, ComboBox, or any other Goo.Widgets control.
compatibility: Requires the .NET 10 SDK and projects referencing Goo.Widgets 0.24.0 (Goo 0.33.0 or later) and FunGoo.Widgets.
---

# Goo.Widgets from F#

Read `goo-fsharp` first: it holds the Cell/`Build`/Blob model, the owner rule, mounting,
and the state ladder. This skill covers the control library on top of that model. A
complete worked application lives in `samples/RaznorGoo` in this repository.

## One widget kind

Since Goo.Widgets 0.24.0 every widget is a **data struct** in the one `Goo.Widgets`
namespace. There are no mounted widget cells and no `WidgetInput` types. A widget holds
no app state: you build a fresh struct in each `Build`, set its values through
constructor assignment, and call `.Build()` when composing children, because F# does
not apply the G# implicit conversion to `Blob`:

```fsharp
open Goo.Widgets

Container().Children(
    ProgressBar(Value = 0.6).Build(),
    EmptyState(Title = "No songs").Build())
```

Stateful widgets (a popup, a virtual list) keep their internals inside the blob that
`Build()` returns. App state and I/O stay outside, in your store and services.

All widget properties are **init-only**. Set them in the constructor; there are no
post-construction setters and no generated fluent setters. Style values go in the
`Style` property (a core `Goo.Style`), and part styles are `Style` properties of the
widget, such as `TrackStyle`, `FillStyle`, and `ThumbStyle` on `Slider`.

## The controlled-input contract

The host owns the state. The widget renders from its properties and emits requests
through `Callback` and `Callback<'T>` properties. Wrap your F# handler at the
constructor: `OnClick = Callback(fun () -> ...)`,
`OnCommit = Callback<float>(fun value -> ...)`. A callback rebuilds the cell that
declared it, and the widget blob is declared in your `Build`, so the owner rule
rebuilds your cell. Thus a handler writes the host state and returns. It needs no
call of `Rebuild()`, and it needs no `InvokeInputCallback` (removed in Goo 0.33).

| Concern | Fields |
| --- | --- |
| Primary value | `Value` + `OnChange`, plus `OnCommit` for the final value |
| Activation | `OnClick` for one target, `On<Part>Click` for a part |
| Single selection | `SelectedId` + `OnSelect` |
| Multi selection | `SelectedIds` + `OnSelectionChange` |
| Open state | `Open` + `OnOpenChange` |
| Expansion | `ExpandedIds` + `OnExpandedChange` |
| Query | `Query` + `OnQueryChange` |
| Field metadata | `Label`, `Description`, `Error` (never `Issue`) |
| Gating | `Disabled` blocks interaction and Tab; `ReadOnly` blocks edits, keeps selection and copy |

Rules:

- Update your copy of the value, then return from the handler. Never mutate the
  widget's collections in place; build a new array or set.
- An empty selection set clears the selection. Activation is not selection.
- Uncontrolled mode: omit both the state field and the callback, and the widget
  keeps its own. Pick the mode once per widget; do not infer it from a missing
  callback.
- A widget never mutates caller collections. Treat every callback as a request.

This covers the callbacks that a widget gets through its properties. Two callbacks
do not get it, and your Cell must call `Rebuild()` for them: a delegate that a typed
Cell of yours puts on a Blob of its own, and a callback that you write in a render
function for a Cell that calls that function inside its `Build`. `goo-fsharp` has
the table "Who rebuilds after a callback".

## The handler-caching rule

Stateful widgets in 0.24.0 (`Slider`, `ListRow`, `Dialog`, `ListView`, `TabBar`,
`ComboBox`) still mount an internal `Cell<'TWidget>` that compares props with
`EqualityComparer<'TWidget>.Default`. Two rules keep both prop equality and automatic
host rebuilds working:

1. **Cache the `Action` or `Action<'T>` once in `create`, before the object expression.**
   A fresh lambda or plain F# function value passed to `Callback(...)` allocates a new
   delegate on each build and fails `Callback.Equals`, forcing stateful widgets to
   rebuild on every parent build.
2. **Wrap the cached delegate in `Callback(...)` inside `Build()`, never in `create`.**
   `Callback` captures `ContextEnvironment.CallbackOwner` at construction time. Wrapping
   in `create` (outside `Build`) records a `null` owner, so when a stateful widget
   invokes `Props.OnCommit.Invoke(...)` or `Props.OnClick.Invoke()`, the host cell does
   not rebuild. Wrapping a cached `Action` inside `Build()` allocates nothing on the
   heap, compares equal across builds, and captures the host cell as owner.

```fsharp
let create (env: #IProvidePlayback, player: PlayerState, onTrackChanged: unit -> unit)
  : BottomBarCell =
  // Cached once before the object expression: same delegate target across builds.
  let onPlayPause = Action(fun () -> playPause (env, player))

  let onNext =
    Action(fun () ->
      skipNext (env, player)
      onTrackChanged ())

  let onSeek = Action<float>(fun seconds -> seek (env, seconds))

  { new BottomBarCell() with
      override _.Build() : Blob =
        Container().Children(
          IconButton(
            Key = "play-pause",
            Icon = Icons.play,
            OnClick = Callback(onPlayPause))
            .Build(),
          IconButton(
            Key = "next",
            Icon = Icons.next,
            OnClick = Callback(onNext))
            .Build(),
          Slider(
            Key = "position",
            Value = float player.Position,
            OnCommit = Callback<float>(onSeek))
            .Build()) }
```

`samples/RaznorGoo/Widgets/BottomBar.fs` in this repository is this form. There is
no media transport widget in 0.24.0: a transport is a row of `IconButton`s and
`Slider`s, as that file does.

## Configuring from F#

- Plain properties set through constructor named arguments:
  `ListRow(Title = song.Name, Selected = isSelected)`.
- Nullable properties take a `Nullable` value in the constructor:
  `Minimum = Nullable 0.0`. To leave a value at the widget default, omit it.
- Style values go in `Style`, including pseudo-state styles through
  `HoverStyle`, `ActiveStyle`, and `FocusStyle` on the `Style` value:

```fsharp
ListRow(
  Title = song.Name,
  Selected = isSelected,
  Style =
    Style(
      MinHeight = Length.Px 36.0,
      BackgroundColor = Color.Rgb(24, 31, 43),
      Color = Color.Rgb(230, 235, 245)))
  .Build()
```

- Handlers are `Callback` values, never plain functions:
  `OnClick = Callback(fun () -> onSelect song)`.

## Styling

- Precedence is fixed: widget theme defaults first, then your `Style` property,
  then part styles such as `TrackStyle` and `ThumbStyle`.
- Widgets inherit the core `Goo.Theme` automatically and fall back to a built-in
  theme when unthemed. There is no widget theme bridge and no `ThemeScope` widget.
- Pseudo-state styles sit on the `Style` value: `HoverStyle`, `ActiveStyle`,
  `FocusStyle`, `DisabledStyle`.

## Virtualized lists

ListView, DataGrid, and TreeView realize rows through a virtual source. Feed them
the FunGoo way:

- Supply an array or an `IReadOnlyList<'T>` view. Never materialize a `seq` per
  build.
- One stable, unique string key per item. Index keys break on reorder.
- Fixed item height. `FunGoo.Virtual.create` wraps the `VirtualItems<'T>` widget
  struct and takes the key and the builder as F# functions. Write the two functions
  in the closure of `create`, not in `Build`: a lambda inside `Build` is a new
  closure at each build, and a function that reads the state of the cell is an
  ambient dependency when it sits at the module level. In the closure, a test
  controls the functions through the factory.

```fsharp
let create (songs: Song array, onSelect: Song -> unit) : Cell =
  let itemKey (song: Song) = song.Id
  let buildRow (song: Song) : Blob = songRow (song, onSelect)

  { new Cell() with
      override _.Build() : Blob =
        Container(Height = 400.0)
          .Children(FunGoo.Virtual.create songs 240.0 36.0 itemKey buildRow) }
```

- `FunGoo.Virtual.ofIndexed` wraps count plus indexer in a list view without
  copying.
- `VirtualItems.Build()` creates a `Virtual` element directly and runs headless
  without a window. Mount the owning cell in a headless `EmbeddedWindowHost`
  when checking realized rows, scroll behavior, or widget callbacks.

## Hosts and overlays

- `Dialog` is a value struct like every other widget: build it with its `Open`
  property and `OnOpenChange` callback. There is no dialog host cell to mount.
- Popover, Tooltip, Menu, and Drawer present through the window's overlay. No
  manual z-order, no manual positioning.
- `SearchList` is a value struct whose `Build` mounts an internal state cell;
  treat it as a value widget and call `.Build()`.

## Widget map

All 56 buildable widgets live in `Goo.Widgets`. This map groups all 56 by job:

| Job | Widgets |
| --- | --- |
| Actions | ActionButton, IconButton, ToggleButton, ToggleGroup |
| Inputs | TextField, TextArea, NumberInput, Slider, Checkbox, RadioButton, RadioGroup, ToggleSwitch, TokenInput, Stepper, Calendar, DatePicker, TimePicker, ColorPicker, ComboBox, RatingControl, SearchList, FormField |
| Lists and data | ListView, DataGrid, TreeView, ListRow, Chip, Badge, VirtualItems, VirtualRows |
| Feedback | ProgressBar, Banner, EmptyState, Skeleton, Spinner, ToastHost |
| Layout | Card, Drawer, Disclosure, SplitPane, AppBar, WindowChrome, StatusBar, Dialog, HoverCard, Popover |
| Navigation | TabBar, Breadcrumb, Menu, MenuButton, CommandPalette, NavigationRail |
| Content | Avatar, AvatarGroup, Kbd, Tooltip |

There are no Material icons in the package: an icon is a `Blob`, for example an
`Svg` over `SvgSource.Parse`, as in `samples/RaznorGoo/Icons.fs`.

## Checklist for review

List each of these in the diff:

- `.Build()` missing on a value widget composed as a child.
- A widget property set after construction, or a generated fluent setter that no
  longer exists. Values belong in the constructor or in `Style`.
- A plain F# function passed where a widget takes a `Callback`.
- A `Callback` constructed outside `Build()` (in `create`), which loses the host cell
  as owner, or a fresh lambda / uncached delegate passed to `Callback(...)` inside
  `Build()` for a stateful widget, which breaks `Callback.Equals` and forces extra
  rebuilds.
- A handler of a widget callback that calls `Rebuild()` on its own Cell. The
  owner rule already does it.
- A callback that changes the state of your Cell and does not rebuild it, when
  the callback is not on a widget built in your `Build`: a render function, or a
  Blob of a typed Cell of yours.
- A named class that holds the logic of a Cell (see `goo-fsharp`).
- Host state mutated by the widget's own code instead of updated through a
  callback.
- An `OnChange` handler that mutates the widget's collection in place.
- A `seq` materialized per build for a virtual list; keys unstable or
  index-based.
- A widget holding app state or doing I/O.

Each item: fix it, or state why it stays.

## Verify

In the target project:

1. `dotnet build` — the constructor and `Callback` shapes above must compile as
   written.
2. Call the parent `Build()` headless and assert the widget values on the
   returned tree.
3. Rebuild the parent twice with unchanged store data and measure allocated
   bytes around the second `Build()`: cached handlers add near zero; fresh
   closures show up here.
4. Check the rebuild of the host: run one callback of the widget through the
   retained node of the widget, then assert that the host built again. A host
   with a correct widget callback builds again with no call of `Rebuild()`.
