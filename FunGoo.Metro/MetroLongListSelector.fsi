namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo

/// Descriptor for a single item inside a <see cref="MetroLongListGroup"/>.
[<Struct; NoComparison>]
type MetroLongListItem = {
  /// Stable unique identifier across all groups in the selector.
  Id: string
  /// Primary visible row label.
  Label: string
  /// Optional secondary caption rendered below or beside the label.
  Caption: string voption
  /// Disables activation and selection when <c>true</c>.
  Disabled: bool
}

/// Descriptor for one section group in a <see
/// cref="MetroLongListSelectorCell"/>.
[<Struct; NoComparison>]
type MetroLongListGroup = {
  /// Stable unique group key used for jump navigation and scroll targets.
  Key: string
  /// Group header title rendered in uppercase in the list and on jump tiles.
  Title: string
  /// Items belonging to this group. An empty array renders a dimmed, disabled
  /// tile in the jump grid so full A–Z grids keep empty letters visible.
  Items: MetroLongListItem array
}

/// Flattened virtual row produced by <c>MetroLongListSelector.flattenRows</c>.
[<Struct; NoComparison>]
type MetroLongListRow =
  /// Group header row for <c>key</c> and <c>title</c>.
  | Header of key: string * title: string * interactive: bool
  /// Item row with its resolved selection flag.
  | Item of item: MetroLongListItem * selected: bool

/// Data-only input snapshot for <see cref="MetroLongListSelectorCell"/>.
[<Struct; NoComparison>]
type MetroLongListInput = {
  /// Ordered groups rendered in the list and in the jump grid.
  Groups: MetroLongListGroup array
  /// Currently selected item identifiers.
  SelectedIds: string array
  /// Selection mode (<see cref="MetroListSelectionMode.Activate"/>,
  /// <see cref="MetroListSelectionMode.Single"/>, or
  /// <see cref="MetroListSelectionMode.Multiple"/>).
  Mode: MetroListSelectionMode
  /// Displays the zoomed-out group jump grid when <c>true</c>; shows the
  /// grouped virtual list when <c>false</c>.
  JumpOpen: bool
  /// Makes group headers interactive buttons that open the jump grid when
  /// <c>true</c>.
  ShowJumpGrid: bool
  /// Uniform virtual row height in logical pixels at text scale 1.0
  /// (defaults to <c>44.0</c>). The built rows scale this base value with
  /// the theme text scale factor.
  RowHeight: float
  /// Optional explicit viewport height.
  Height: Length voption
  /// Optional accessible name overriding <c>"Long list selector"</c>.
  AccessibilityName: string voption
  /// Motion override selecting the jump panel spec. <c>Default</c> keeps the
  /// built-in 250 ms decelerate scale with a fade.
  Animation: MetroAnimation
}

/// User interaction emitted by <see cref="MetroLongListSelectorCell"/>.
[<Struct; NoComparison>]
type MetroLongListEvent =
  /// The selected item set changed.
  | SelectionChanged of ids: string array
  /// An item was activated in <see cref="MetroListSelectionMode.Activate"/>
  /// mode.
  | ItemClick of id: string
  /// The user opened or dismissed the group jump grid.
  | JumpOpenChanged of isOpen: bool
  /// The user selected a group tile in the jump grid.
  | GroupJumped of groupKey: string

/// Stateful Metro grouped virtual list with an interactive group jump grid.
/// Owns its <see cref="Virtual"/> scroll viewport and <see
/// cref="ElementHandle"/>
/// so selecting a group tile scrolls directly to that group header.
/// <c>MetroLongListSelector.create</c> makes the cell.
[<AbstractClass>]
type MetroLongListSelectorCell =
  inherit Cell<MetroLongListInput>

  /// Handle of the grouped virtual list viewport.
  abstract ScrollHandle: ElementHandle

  /// <c>true</c> when the jump grid is currently shown.
  abstract IsJumpOpen: bool

  /// The tree of the current state. Call inside a mounted cell <c>Build</c>,
  /// where the Metro theme and virtual items context are active.
  abstract View: Blob

  /// Drives one event through the same path as pointer and keyboard actions.
  abstract Handle: event: MetroLongListEvent -> unit

  /// Gives one event to the host cell through <c>InvokeInputCallback</c>, so
  /// the owner rule rebuilds the host cell without an explicit <c>Rebuild</c>.
  member Raise:
    callback: (MetroLongListEvent -> unit) * value: MetroLongListEvent -> unit

/// Builders and cell constructors for <see cref="MetroLongListSelectorCell"/>.
[<RequireQualifiedAccess>]
module MetroLongListSelector =

  /// Default uniform row height (<c>44.0</c> logical pixels).
  val defaultRowHeightPx: float

  /// Creates default <see cref="MetroLongListInput"/> for
  /// <paramref name="groups"/> in single-selection mode with jump-grid support
  /// enabled.
  val defaults: groups: MetroLongListGroup array -> MetroLongListInput

  /// Purely flattens non-empty <see cref="MetroLongListGroup"/> entries into
  /// header and item virtual rows.
  val flattenRows: input: MetroLongListInput -> MetroLongListRow array

  /// Builds the group jump grid <see cref="Blob"/> for <paramref
  /// name="input"/>,
  /// invoking <paramref name="onSelectGroup"/> when an active group tile is
  /// clicked and <paramref name="onCancel"/> on Escape. Call inside a build
  /// where the Metro theme is readable.
  val buildJumpGrid:
    input: MetroLongListInput *
    onSelectGroup: (string -> unit) *
    onCancel: (unit -> unit) ->
      Blob

  /// Creates a <see cref="MetroLongListSelectorCell"/> delivering events to
  /// <paramref name="onEvent"/> through <c>InvokeInputCallback</c>.
  val create: onEvent: (MetroLongListEvent -> unit) -> MetroLongListSelectorCell

/// Static builder for a long list selector. <c>mount</c> makes the
/// <see cref="MetroLongListInput"/> record from its parameters. Then
/// <c>mount</c> calls
/// <c>Cell.Mount</c> with <c>MetroLongListSelector.create</c>.
[<Sealed; AbstractClass>]
type MetroLongListSelector =
  /// Mounts a long list selector under <paramref name="key"/>.
  /// The host owns the selection, so update the data after each event and
  /// rebuild the owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroLongListSelector.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroLongListEvent -> unit) *
    groups: (MetroLongListGroup array) *
    ?selectedIds: (string array) *
    [<Struct>] ?mode: (MetroListSelectionMode) *
    [<Struct>] ?jumpOpen: (bool) *
    [<Struct>] ?showJumpGrid: (bool) *
    [<Struct>] ?rowHeight: (float) *
    [<Struct>] ?height: (Length) *
    ?accessibilityName: (string) *
    [<Struct>] ?animation: (MetroAnimation) ->
      Blob
