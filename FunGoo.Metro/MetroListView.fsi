namespace FunGoo.Metro

open System
open Goo

/// One row of a Metro list.
[<Struct; NoComparison>]
type MetroListItem = {
  /// Stable unique identifier of the row.
  Id: string
  /// Primary label of the row. An empty label shows the identifier.
  Label: string
  /// Optional secondary caption under the label.
  Caption: string voption
  /// Optional count at the end of the row.
  Count: int voption
  /// Rejects interaction for this row and dims its presentation.
  Disabled: bool
}

/// Selection behavior of a Metro list.
[<Struct>]
type MetroListSelectionMode =
  /// Rows do not select. Activation raises
  /// <see cref="MetroListEvent.ItemClick"/>.
  | Activate
  /// One row selects at a time.
  | Single
  /// Any number of rows select.
  | Multiple

/// Data-only properties for a Metro list view.
[<Struct; NoComparison>]
type MetroListViewProps = {
  /// Rows in display order.
  Items: MetroListItem array
  /// Identifiers of the selected rows. <see
  /// cref="MetroListSelectionMode.Activate"/>
  /// ignores this field.
  SelectedIds: string array
  /// Selection behavior.
  Mode: MetroListSelectionMode
  /// Row height in logical pixels. A value that is not finite and positive
  /// selects <see cref="MetroListView.defaultRowHeightPx"/>.
  RowHeight: float
  /// Height of the list. <c>ValueNone</c> lets the list grow and shrink to
  /// fill
  /// the free space of its parent.
  Height: Length voption
  /// Optional accessible name of the list.
  AccessibilityName: string voption
  /// Groups rows under one non-selectable header per key when set, matching
  /// the metrino <c>group-key</c> behavior: keys sort with the current
  /// culture, each header shows its key, and a null or empty key files its
  /// row under <c>"#"</c>. <c>ValueNone</c> renders one flat row list.
  GroupKey: (MetroListItem -> string) voption
}

/// One labeled group of a Metro list. The header is not selectable.
[<Struct; NoComparison>]
type MetroListViewSection = {
  /// Stable group key. An empty key files its rows under <c>"#"</c>.
  Id: string
  /// Visible and accessible header text.
  Label: string
  /// Rows of the group in display order.
  Items: MetroListItem array
}

/// Normalized Metro list input. <c>MetroListView.toInput</c> maps the
/// props to this record. Activation mode clears the selection, grouped
/// rows move to <see cref="Sections"/>, and an invalid row height selects
/// the default row height.
[<Struct; NoComparison>]
type MetroListViewInput = {
  /// Flat rows in display order. Empty when the list is grouped.
  Items: MetroListItem array
  /// Grouped rows in display order. Empty when the list is flat.
  Sections: MetroListViewSection array
  /// Identifiers of the selected rows. Empty in activation mode.
  SelectedIds: string array
  /// <c>true</c> when any number of rows select.
  Multiple: bool
  /// Row height in logical pixels.
  RowHeight: float
  /// Height of the list. <c>ValueNone</c> uses the default height and
  /// fills the free space of the parent.
  Height: Length voption
  /// Optional accessible name of the list.
  AccessibilityName: string voption
}

/// Events raised by a Metro list view.
[<Struct; NoComparison>]
type MetroListEvent =
  /// The selection changed. An empty array clears the selection.
  | SelectionChanged of ids: string array
  /// The user activated a row.
  | ItemClick of id: string

/// Stateful Metro list view cell. <c>MetroListView.create</c> makes the
/// cell. The type holds the surface that hosts use.
[<AbstractClass>]
type MetroListViewCell =
  inherit Cell<MetroListViewProps>

  /// The tree of the current input: the Metro virtual list. Read it only
  /// inside a build, where the Metro theme is readable.
  abstract View: Blob

  /// Gives one list event to the host cell. The owner rule then rebuilds
  /// the host cell, so a host does not call <c>Rebuild</c> on itself in
  /// the event callback.
  member Raise:
    callback: (MetroListEvent -> unit) * value: MetroListEvent -> unit

[<RequireQualifiedAccess>]
module MetroListView =

  /// Row height in logical pixels when <c>RowHeight</c> is not set.
  val defaultRowHeightPx: float

  /// Width in logical pixels of the accent indicator on a selected row.
  val indicatorWidthPx: float

  /// Creates <see cref="MetroListViewProps"/> for <paramref name="items"/>
  /// with
  /// single selection, no selection, and the default row height.
  val defaults: items: MetroListItem array -> MetroListViewProps

  /// Maps <paramref name="props"/> to the normalized list input, without
  /// callbacks.
  val toInput: props: MetroListViewProps -> MetroListViewInput

  /// Creates a <see cref="MetroListViewCell"/> that raises its events to
  /// <paramref name="onEvent"/>. The cell gives each event to the host
  /// cell, so the owner rule rebuilds the host cell. A host that keeps
  /// the cell mounts it with <c>Cell.Mount</c> and a factory that returns
  /// the cell.
  val create: onEvent: (MetroListEvent -> unit) -> MetroListViewCell

/// Static builder for a list view. <c>mount</c> makes the
/// <see cref="MetroListViewProps"/> record from its parameters. Then
/// <c>mount</c> calls <c>Cell.Mount</c> with <c>MetroListView.create</c>.
[<Sealed; AbstractClass>]
type MetroListView =
  /// Mounts a list view under <paramref name="key"/>. The list raises its
  /// events to <paramref name="onEvent"/>. The host owns the selection, so
  /// update the data after each event and rebuild the owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroListView.defaults</c>.
  static member inline mount:
    [<InlineIfLambda>] onEvent: (MetroListEvent -> unit) *
    key: string *
    items: (MetroListItem array) *
    ?selectedIds: (string array) *
    [<Struct>] ?mode: (MetroListSelectionMode) *
    [<Struct>] ?rowHeight: (float) *
    [<Struct>] ?height: (Length) *
    ?accessibilityName: (string) *
    ?groupKey: (MetroListItem -> string) ->
      Blob

/// Property mapping for the Metro list view, a virtual list with sharp
/// rows, a 3 px accent indicator on the start edge of each selected row,
/// and an accent tint on selected rows.
