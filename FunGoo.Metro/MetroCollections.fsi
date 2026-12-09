namespace FunGoo.Metro

open System
open Goo

/// Bordered Metro list box for a small set of choices. The box holds a
/// <see cref="MetroListView"/> list, so the host owns the selection in the
/// same
/// way.
[<RequireQualifiedAccess>]
module MetroListBox =

  /// Border width in logical pixels of a list box.
  val borderWidthPx: float

  /// Creates a sharp 2 px bordered box that holds the Metro list under
  /// <paramref name="key"/>. The list has the properties of
  /// <paramref name="props"/>. It raises its events to
  /// <paramref name="onEvent"/>.
  val create:
    key: string * props: MetroListViewProps * onEvent: (MetroListEvent -> unit) ->
      Container

/// Static builder for a list box. <c>build</c> makes the
/// <see cref="MetroListViewProps"/> record from its parameters. Then
/// <c>build</c> calls <c>MetroListBox.create</c>.
[<Sealed; AbstractClass>]
type MetroListBox =
  /// Builds a list box under <paramref name="key"/>. The list raises its
  /// events to <paramref name="onEvent"/>. The host owns the selection, so
  /// update the data after each event and rebuild the owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroListView.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onEvent: (MetroListEvent -> unit) *
    key: string *
    items: (MetroListItem array) *
    ?selectedIds: (string array) *
    [<Struct>] ?mode: (MetroListSelectionMode) *
    [<Struct>] ?rowHeight: (float) *
    [<Struct>] ?height: (Length) *
    ?accessibilityName: (string) *
    ?groupKey: (MetroListItem -> string) ->
      Container

/// One tile of a grid view.
[<Struct; NoComparison>]
type MetroGridViewItem = {
  /// Stable unique identifier of the tile.
  Id: string
  /// Label of the tile.
  Label: string
  /// Optional Material symbol icon name shown above the label.
  IconName: string voption
}

/// Data-only properties for a Metro grid view.
[<Struct; NoComparison>]
type MetroGridViewProps = {
  /// Tiles in reading order.
  Items: MetroGridViewItem array
  /// Identifiers of the selected tiles.
  SelectedIds: string array
  /// Selection behavior. <see cref="MetroListSelectionMode.Activate"/> raises
  /// <see cref="MetroListEvent.ItemClick"/> only.
  Mode: MetroListSelectionMode
  /// Tile edge length in logical pixels. A value that is not finite and
  /// positive selects <see cref="MetroGridView.defaultTilePx"/>.
  TileSize: float
  /// Height of the grid. <c>ValueNone</c> lets the grid grow with its rows.
  Height: Length voption
  /// Optional accessible name of the grid.
  AccessibilityName: string voption
}

/// Stateful Metro grid view cell. <c>MetroGridView.create</c> makes the
/// cell. The type holds the surface that hosts use.
[<AbstractClass>]
type MetroGridViewCell =
  inherit Cell<MetroGridViewProps>

  /// The tree of the current input: the mounted virtual grid. Read it only
  /// inside a build, where the Metro theme is readable.
  abstract View: Blob

  /// Gives one grid event to the host cell, as a Goo.Widgets control does.
  /// The owner rule then rebuilds the host cell, so a host does not call
  /// <c>Rebuild</c> on itself in the event callback.
  member Raise:
    callback: (MetroListEvent -> unit) * value: MetroListEvent -> unit

/// Tile edge length and gap defaults of the Metro grid view.
[<RequireQualifiedAccess>]
module MetroGridView =

  /// Tile edge length in logical pixels when <c>TileSize</c> is not set.
  val defaultTilePx: float

  /// Gap between tiles in logical pixels.
  val gapPx: float

  /// Creates <see cref="MetroGridViewProps"/> for <paramref name="items"/>
  /// with
  /// multiple selection, no selection, and the default tile size.
  val defaults: items: MetroGridViewItem array -> MetroGridViewProps

  /// Creates a <see cref="MetroGridViewCell"/> that raises its events to
  /// <paramref name="onEvent"/>. The cell gives each event to the host cell
  /// through <c>InvokeInputCallback</c>, so the owner rule rebuilds the host
  /// cell. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val create: onEvent: (MetroListEvent -> unit) -> MetroGridViewCell

/// Static builder for a grid view. <c>mount</c> makes the
/// <see cref="MetroGridViewProps"/> record from its parameters. Then
/// <c>mount</c> calls <c>Cell.Mount</c> with <c>MetroGridView.create</c>.
[<Sealed; AbstractClass>]
type MetroGridView =
  /// Mounts a grid view under <paramref name="key"/>. The grid raises its
  /// events to <paramref name="onEvent"/>. The host owns the selection, so
  /// update the data after each event and rebuild the owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroGridView.defaults</c>.
  static member inline mount:
    [<InlineIfLambda>] onEvent: (MetroListEvent -> unit) *
    key: string *
    items: (MetroGridViewItem array) *
    ?selectedIds: (string array) *
    [<Struct>] ?mode: (MetroListSelectionMode) *
    [<Struct>] ?tileSize: (float) *
    [<Struct>] ?height: (Length) *
    ?accessibilityName: (string) ->
      Blob
