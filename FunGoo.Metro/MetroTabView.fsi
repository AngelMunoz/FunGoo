namespace FunGoo.Metro

open System
open Goo
open Goo.Widgets.Navigation

/// Data-only description of one tab in a <see cref="MetroTabView"/>.
[<Struct; NoComparison>]
type MetroTabItem = {
  /// Unique tab identifier.
  Id: string
  /// Visible tab header text.
  Header: string
  /// Optional leading Material icon name.
  IconName: string voption
  /// When <c>true</c>, renders a close button on the tab when closing is
  /// enabled.
  Closable: bool
  /// When <c>true</c>, disables tab selection.
  Disabled: bool
}

/// Event emitted by a Metro tab view.
[<Struct; NoComparison>]
type MetroTabViewEvent =
  | Selected of id: string
  | Closed of id: string
  | AddRequested

/// Data-only properties of a <see cref="MetroTabView"/>.
[<Struct; NoComparison>]
type MetroTabViewProps = {
  /// Ordered tab entries.
  Items: MetroTabItem array
  /// Currently selected tab identifier.
  SelectedId: string
  /// When <c>true</c>, displays a trailing <c>+</c> add-tab button.
  ShowAddButton: bool
  /// Optional accessible name for the tab list.
  AccessibilityName: string voption
}

/// Stateful Metro tab view cell. `MetroTabView.create` makes the cell. The
/// cell keeps the mapped items and the callback delegates. The same items
/// array gives the same mapped items.
[<AbstractClass>]
type MetroTabViewCell =
  inherit Cell<MetroTabViewProps>

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// Gives one tab view event of this cell to the host cell, as a Goo.Widgets
  /// control does. The owner rule then rebuilds the host cell, so a host
  /// does not call <c>Rebuild</c> on itself in the event callback.
  member Raise:
    callback: Action<MetroTabViewEvent> * value: MetroTabViewEvent -> unit

  /// Mounts the tab strip widget under <paramref name="key"/> with
  /// <paramref name="props"/>.
  abstract Mount: key: string * props: MetroTabViewProps -> Blob

/// Helpers for the flat Metro tab view.
[<RequireQualifiedAccess>]
module MetroTabView =

  /// Creates a closable tab item.
  val item: id: string * header: string -> MetroTabItem

  /// Creates a non-closable (pinned) tab item.
  val pinnedItem: id: string * header: string -> MetroTabItem

  /// Creates a closable tab item with a leading Material icon.
  val iconItem: id: string * header: string * iconName: string -> MetroTabItem

  /// Returns default tab-view properties for <paramref name="items"/> and
  /// <paramref name="selectedId"/>.
  val defaults:
    items: MetroTabItem array * selectedId: string -> MetroTabViewProps

  /// Creates a <see cref="MetroTabViewCell"/> that reports each event to
  /// <paramref name="onEvent"/> and renders the active panel through
  /// <paramref name="renderPanel"/>. A Blob callback that
  /// <paramref name="renderPanel"/> creates belongs to this cell, so the
  /// owner rule rebuilds this cell and not the host. When such a callback
  /// changes the state of the host, it must also rebuild the host. The cell
  /// reads its properties at each mount and at each build. A host that keeps
  /// the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val create:
    onEvent: (MetroTabViewEvent -> unit) * renderPanel: (string -> Blob) ->
      MetroTabViewCell

/// Static form of the Metro tab view. `mount` takes the data of a common call
/// as direct arguments and calls `MetroTabView.create` in the module.
[<Sealed; AbstractClass>]
type MetroTabView =
  /// Mounts a tab view under <paramref name="key"/>. The tab view reports
  /// each event to <paramref name="onEvent"/> and renders the active panel
  /// through <paramref name="renderPanel"/>. An optional argument that the
  /// host does not supply keeps the value of <c>MetroTabView.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroTabViewEvent -> unit) *
    [<InlineIfLambda>] renderPanel: (string -> Blob) *
    items: MetroTabItem array *
    selectedId: string *
    [<Struct>] ?showAddButton: bool *
    ?accessibilityName: string ->
      Blob
