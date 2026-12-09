namespace FunGoo.Metro

open System
open Goo

/// Preferred placement of an anchored <see cref="MetroFlyoutCell"/> or
/// <see cref="MetroTooltipCell"/> relative to its target handle.
[<Struct>]
type MetroFlyoutPlacement =
  /// Above the target, centered horizontally.
  | Top
  /// Above the target, aligned to its start edge.
  | TopStart
  /// Above the target, aligned to its end edge.
  | TopEnd
  /// Below the target, centered horizontally.
  | Bottom
  /// Below the target, aligned to its start edge.
  | BottomStart
  /// Below the target, aligned to its end edge.
  | BottomEnd
  /// To the left of the target.
  | Left
  /// To the right of the target.
  | Right

/// Data-only properties for an anchored Metro popup flyout.
[<Struct; NoComparison>]
type MetroFlyoutProps = {
  /// Displays the flyout when <c>true</c>.
  Open: bool
  /// Handle of the anchor element to position the flyout beside.
  Anchor: ElementHandle
  /// Preferred placement relative to <see cref="Anchor"/>
  /// (<see cref="MetroFlyoutPlacement.BottomStart"/> by default).
  Placement: MetroFlyoutPlacement
  /// Minimum panel width in logical pixels (defaults to <c>200.0</c>).
  MinWidth: float
  /// Optional maximum panel width in logical pixels.
  MaxWidth: float voption
  /// Dismisses on outside click or Escape when <c>true</c> (defaults to
  /// <c>true</c>).
  LightDismiss: bool
  /// Optional accessible name overriding <c>"Flyout"</c>.
  AccessibilityName: string voption
  /// Motion override selecting the slide spec. <c>Default</c> keeps the
  /// built-in 250 ms decelerate motion.
  Animation: MetroAnimation
}

/// Stateful anchored Metro flyout cell that animates slide and fade over 250 ms
/// on open and close, honoring reduced motion.
/// <c>MetroFlyout.create</c> makes the cell.
[<AbstractClass>]
type MetroFlyoutCell =
  inherit Cell<MetroFlyoutProps>

  /// <c>true</c> when the input asks for the flyout to be open.
  abstract IsOpen: bool

  /// <c>true</c> while the flyout portal is mounted (open or running its close
  /// animation).
  abstract IsVisible: bool

  /// The tree of the current state. Call inside a build where the Metro theme
  /// is readable.
  abstract View: Blob

  /// Triggers dismissal through the same callback path as Escape and outside
  /// clicks.
  abstract Dismiss: unit -> unit

  /// Gives one dismiss request to the host cell through
  /// <c>InvokeInputCallback</c>, so the owner rule rebuilds the host cell.
  member Raise: callback: (unit -> unit) -> unit

/// Helpers for anchored Metro flyouts: stateful cells and a stateless portal.
/// The stateless portal has no open and close animation.
[<RequireQualifiedAccess>]
module MetroFlyout =

  /// Maps <paramref name="placement"/> onto a core <see cref="PortalPlacement"/>.
  val toPortalPlacement: placement: MetroFlyoutPlacement -> PortalPlacement

  /// Creates default <see cref="MetroFlyoutProps"/> anchored to
  /// <paramref name="anchor"/> with <see cref="MetroFlyoutPlacement.BottomStart"/>.
  val defaults: anchor: ElementHandle * isOpen: bool -> MetroFlyoutProps

  /// Creates an animated <see cref="MetroFlyoutCell"/>. The cell gives
  /// <paramref name="onDismiss"/> to the host through
  /// <c>InvokeInputCallback</c>. Callbacks inside <paramref name="renderContent"/>
  /// belong to this cell. When they change the state of the host, the host
  /// must rebuild itself. The cell reads its properties at each mount and at
  /// each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val createCell:
    onDismiss: (unit -> unit) * renderContent: (unit -> Blob) -> MetroFlyoutCell

  /// Builds a portal for <paramref name="props"/> without the open and close
  /// animation. The flyout gives each dismiss request to
  /// <paramref name="onDismiss"/> and builds its content through
  /// <paramref name="renderContent"/>. A closed flyout builds an empty
  /// container.
  val create:
    props: MetroFlyoutProps *
    onDismiss: (unit -> unit) *
    renderContent: (unit -> Blob) ->
      Blob

/// Static form of the anchored Metro flyout. `build` makes a portal without
/// the open and close animation. `mount` mounts an animated
/// <see cref="MetroFlyoutCell"/>. Each member takes the data of a common call
/// as direct arguments and calls the module function. An optional argument
/// that the host does not supply keeps the value of
/// <c>MetroFlyout.defaults</c>.
[<Sealed; AbstractClass>]
type MetroFlyout =
  /// Builds a portal for a flyout anchored to <paramref name="anchor"/>. The
  /// flyout gives each dismiss request to <paramref name="onDismiss"/> and
  /// builds its content through <paramref name="renderContent"/>.
  static member inline build:
    [<InlineIfLambda>] onDismiss: (unit -> unit) *
    [<InlineIfLambda>] renderContent: (unit -> Blob) *
    anchor: ElementHandle *
    isOpen: bool *
    [<Struct>] ?placement: MetroFlyoutPlacement *
    [<Struct>] ?minWidth: float *
    [<Struct>] ?maxWidth: float *
    [<Struct>] ?lightDismiss: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

  /// Mounts an animated flyout under <paramref name="key"/>. The flyout is
  /// anchored to <paramref name="anchor"/>. It gives each dismiss request to
  /// <paramref name="onDismiss"/> and builds its content through
  /// <paramref name="renderContent"/>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onDismiss: (unit -> unit) *
    [<InlineIfLambda>] renderContent: (unit -> Blob) *
    anchor: ElementHandle *
    isOpen: bool *
    [<Struct>] ?placement: MetroFlyoutPlacement *
    [<Struct>] ?minWidth: float *
    [<Struct>] ?maxWidth: float *
    [<Struct>] ?lightDismiss: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob
