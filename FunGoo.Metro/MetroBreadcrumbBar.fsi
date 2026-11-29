namespace FunGoo.Metro

open System
open Goo
open Goo.Widgets.Navigation

/// Data-only description of one segment in a <see cref="MetroBreadcrumbBar"/>.
[<Struct; NoComparison>]
type MetroBreadcrumbItem = {
  /// Unique segment identifier passed to the selection handler.
  Id: string
  /// Visible segment text.
  Text: string
  /// Optional leading Material icon name.
  IconName: string voption
}

/// Data-only properties of a <see cref="MetroBreadcrumbBar"/>.
[<Struct; NoComparison>]
type MetroBreadcrumbProps = {
  /// Ordered path segments from root to current location.
  Items: MetroBreadcrumbItem array
  /// Number of leading segments kept visible when collapsing middle segments
  /// (defaults to <c>1</c>). The value is at least <c>1</c>; a smaller value
  /// gives <c>1</c>.
  KeepStart: int
  /// Number of trailing segments kept visible when collapsing middle segments
  /// (defaults to <c>2</c>). The value is at least <c>1</c>; a smaller value
  /// gives <c>1</c>.
  KeepEnd: int
  /// Optional accessible name override.
  AccessibilityName: string voption
}

/// Stateful Metro breadcrumb bar cell. `MetroBreadcrumbBar.create` makes the
/// cell. The cell keeps the mapped items and the select delegate. The same
/// items array gives the same mapped items.
[<AbstractClass>]
type MetroBreadcrumbCell =
  inherit Cell<MetroBreadcrumbProps>

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// Gives one selection of this cell to the host cell, as a Goo.Widgets
  /// control does. The owner rule then rebuilds the host cell, so a host
  /// does not call <c>Rebuild</c> on itself in the event callback.
  member Raise: callback: Action<string> * value: string -> unit

  /// Mounts the breadcrumb bar widget under <paramref name="key"/> with
  /// <paramref name="props"/>.
  abstract Mount: key: string * props: MetroBreadcrumbProps -> Blob

/// Helpers for the flat Metro <c>BreadcrumbBar</c>.
[<RequireQualifiedAccess>]
module MetroBreadcrumbBar =

  /// Creates a breadcrumb segment without an icon.
  val item: id: string * label: string -> MetroBreadcrumbItem

  /// Creates a breadcrumb segment with a leading Material icon.
  val iconItem:
    id: string * label: string * iconName: string -> MetroBreadcrumbItem

  /// Returns default breadcrumb properties for <paramref name="items"/>.
  val defaults: items: MetroBreadcrumbItem array -> MetroBreadcrumbProps

  /// Creates a <see cref="MetroBreadcrumbCell"/> that reports each selection to
  /// <paramref name="onSelect"/>. The cell reads its properties at each mount
  /// and at each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val create: onSelect: (string -> unit) -> MetroBreadcrumbCell

/// Static form of the Metro breadcrumb bar. `mount` takes the data of a
/// common call as direct arguments and calls `MetroBreadcrumbBar.create` in the
/// module.
[<Sealed; AbstractClass>]
type MetroBreadcrumbBar =
  /// Mounts a breadcrumb bar under <paramref name="key"/>. The bar reports
  /// each selection to <paramref name="onSelect"/>. An optional argument that
  /// the host does not supply keeps the value of `MetroBreadcrumbBar.defaults`.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onSelect: (string -> unit) *
    items: MetroBreadcrumbItem array *
    [<Struct>] ?keepStart: int *
    [<Struct>] ?keepEnd: int *
    ?accessibilityName: string ->
      Blob
