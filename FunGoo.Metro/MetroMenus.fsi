namespace FunGoo.Metro

open System
open Goo
open Goo.Widgets.Layout
open Goo.Widgets.Navigation

/// Command entry inside a <see cref="MetroMenuFlyout"/> or
/// <see cref="MetroContextMenu"/>.
[<Struct; NoComparison>]
type MetroMenuCommand = {
  /// Stable unique identifier across all menu and submenu levels.
  Id: string
  /// Visible command label.
  Label: string
  /// Optional Material symbol icon name rendered before the label.
  IconName: string voption
  /// Optional display keyboard chord shown on the item.
  Shortcut: KeyBinding voption
  /// Disables activation when <c>true</c>.
  Disabled: bool
}

/// Entry inside a <see cref="MetroMenuFlyout"/> or <see cref="MetroContextMenu"/>.
[<Struct; NoComparison>]
type MetroMenuEntry =
  /// Selectable leaf command.
  | Command of item: MetroMenuCommand
  /// Submenu parent with its nested entries.
  | Submenu of item: MetroMenuCommand * children: MetroMenuEntry array
  /// Non-interactive horizontal divider with a unique <c>id</c>.
  | Separator of id: string

/// User interaction emitted by a Metro menu flyout and a Metro context menu.
[<Struct; NoComparison>]
type MetroMenuEvent =
  /// A leaf command with identifier <c>id</c> was activated.
  | ItemClicked of id: string
  /// The menu requested opening or closing.
  | OpenChanged of isOpen: bool

/// Data-only properties for an anchor-triggered Metro menu flyout.
[<Struct; NoComparison>]
type MetroMenuFlyoutProps = {
  /// Displays the menu popup when <c>true</c>.
  Open: bool
  /// Mounted anchor handle to position the menu beside.
  Anchor: ElementHandle
  /// Root menu entries.
  Items: MetroMenuEntry array
  /// Preferred placement relative to <see cref="Anchor"/>
  /// (<see cref="PopoverPlacement.BottomStart"/> by default).
  Placement: PopoverPlacement
  /// Optional explicit menu width.
  Width: Length voption
  /// Optional accessible name overriding <c>"Menu"</c>.
  AccessibilityName: string voption
}

/// Stateful Metro menu flyout cell. `MetroMenuFlyout.create` makes the cell.
/// The cell keeps the mapped items, the icon map, and the callback delegates.
[<AbstractClass>]
type MetroMenuFlyoutCell =
  inherit Cell<MetroMenuFlyoutProps>

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// Gives one menu event of this cell to the host cell, as a Goo.Widgets
  /// control does. The owner rule then rebuilds the host cell, so a host
  /// does not call <c>Rebuild</c> on itself in the event callback.
  member Raise: callback: Action<MetroMenuEvent> * value: MetroMenuEvent -> unit

  /// Mounts the menu flyout widget under <paramref name="key"/> with
  /// <paramref name="props"/>.
  abstract Mount: key: string * props: MetroMenuFlyoutProps -> Blob

/// Helpers for Metro menu flyouts.
[<RequireQualifiedAccess>]
module MetroMenuFlyout =

  /// Helper creating a leaf <see cref="MetroMenuEntry.Command"/>.
  val item: id: string * label: string -> MetroMenuEntry

  /// Helper creating a leaf <see cref="MetroMenuEntry.Command"/> with a
  /// Material symbol icon.
  val iconItem: id: string * label: string * iconName: string -> MetroMenuEntry

  /// Helper creating a <see cref="MetroMenuEntry.Submenu"/> parent with its
  /// <paramref name="children"/>.
  val submenu:
    id: string * label: string * children: MetroMenuEntry array ->
      MetroMenuEntry

  /// Helper creating a <see cref="MetroMenuEntry.Separator"/>.
  val separator: id: string -> MetroMenuEntry

  /// Creates default <see cref="MetroMenuFlyoutProps"/> for
  /// <paramref name="anchor"/> and <paramref name="items"/>.
  val defaults:
    anchor: ElementHandle * items: MetroMenuEntry array * isOpen: bool ->
      MetroMenuFlyoutProps

  /// Purely maps <paramref name="entries"/> to <see cref="MenuItem"/> values.
  val mapEntries: entries: MetroMenuEntry array -> MenuItem array

  /// Creates a <see cref="MetroMenuFlyoutCell"/> that raises
  /// <paramref name="onEvent"/>. The cell reads its properties at each mount
  /// and at each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val create: onEvent: (MetroMenuEvent -> unit) -> MetroMenuFlyoutCell

/// Static form of the Metro menu flyout. `mount` takes the data of a common
/// call as direct arguments and calls `MetroMenuFlyout.create` in the module.
[<Sealed; AbstractClass>]
type MetroMenuFlyout =
  /// Mounts a menu flyout under <paramref name="key"/>. The menu raises each
  /// event to <paramref name="onEvent"/>. An optional argument that the host
  /// does not supply keeps the value of <c>MetroMenuFlyout.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroMenuEvent -> unit) *
    anchor: ElementHandle *
    items: MetroMenuEntry array *
    isOpen: bool *
    [<Struct>] ?placement: PopoverPlacement *
    [<Struct>] ?width: Length *
    ?accessibilityName: string ->

      Blob

/// Data-only properties for a pointer-positioned Metro context menu.
[<Struct; NoComparison>]
type MetroContextMenuProps = {
  /// Displays the context menu when <c>true</c>.
  Open: bool
  /// Origin point in window logical pixels where the context menu opens.
  Position: Point
  /// Root menu entries.
  Items: MetroMenuEntry array
  /// Optional explicit menu width.
  Width: Length voption
  /// Optional accessible name overriding <c>"Context menu"</c>.
  AccessibilityName: string voption
}

/// Stateful Metro context menu cell. `MetroContextMenu.create` makes the cell.
/// The cell keeps the mapped items, the icon map, and the callback delegates.
[<AbstractClass>]
type MetroContextMenuCell =
  inherit Cell<MetroContextMenuProps>

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// Gives one menu event of this cell to the host cell, as a Goo.Widgets
  /// control does. The owner rule then rebuilds the host cell, so a host
  /// does not call <c>Rebuild</c> on itself in the event callback.
  member Raise: callback: Action<MetroMenuEvent> * value: MetroMenuEvent -> unit

  /// Mounts the context menu widget under <paramref name="key"/> with
  /// <paramref name="props"/>.
  abstract Mount: key: string * props: MetroContextMenuProps -> Blob

/// Helpers for Metro context menus, with the secondary-click target wrapper.
[<RequireQualifiedAccess>]
module MetroContextMenu =

  /// Creates default <see cref="MetroContextMenuProps"/> at
  /// <paramref name="position"/> for <paramref name="items"/>.
  val defaults:
    position: Point * items: MetroMenuEntry array * isOpen: bool ->
      MetroContextMenuProps

  /// Wraps <paramref name="child"/> in a container that invokes
  /// <paramref name="onRequest"/> with <c>WindowPosition</c> on secondary
  /// (right) pointer press.
  val target: child: Blob * onRequest: (Point -> unit) -> Blob

  /// Creates a <see cref="MetroContextMenuCell"/> that raises
  /// <paramref name="onEvent"/>. The cell reads its properties at each mount
  /// and at each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val create: onEvent: (MetroMenuEvent -> unit) -> MetroContextMenuCell

/// Static form of the Metro context menu. `mount` takes the data of a common
/// call as direct arguments and calls `MetroContextMenu.create` in the module.
[<Sealed; AbstractClass>]
type MetroContextMenu =
  /// Mounts a context menu under <paramref name="key"/>. The menu raises each
  /// event to <paramref name="onEvent"/>. An optional argument that the host
  /// does not supply keeps the value of <c>MetroContextMenu.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroMenuEvent -> unit) *
    position: Point *
    items: MetroMenuEntry array *
    isOpen: bool *
    [<Struct>] ?width: Length *
    ?accessibilityName: string ->
      Blob
