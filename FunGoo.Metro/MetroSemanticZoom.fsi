namespace FunGoo.Metro

open System
open Goo

/// Data-only input snapshot for <see cref="MetroSemanticZoomCell"/>.
[<Struct; NoComparison>]
type MetroSemanticZoomInput = {
  /// Shows the zoomed-out overview when <c>true</c>, and the zoomed-in detail
  /// when <c>false</c>.
  IsZoomedOut: bool
  /// Shows the zoom toggle button in the top end corner.
  ShowToggleButton: bool
  /// Optional accessible name of the semantic zoom region.
  AccessibilityName: string voption
  /// Motion override selecting the zoom spec. <c>Default</c> keeps the
  /// built-in 250 ms decelerate motion.
  Animation: MetroAnimation
}

/// Events raised by the tree of <see cref="MetroSemanticZoomCell"/>.
[<Struct; NoComparison>]
type MetroSemanticZoomEvent =
  /// Requests the zoomed-out overview.
  | ZoomOut
  /// Requests the zoomed-in detail.
  | ZoomIn

/// Stateful Metro SemanticZoom cell: a zoomed-in detail view and a zoomed-out
/// overview view of the same content, with a zoom toggle button and a short
/// scale and fade transition. Only the active view mounts.
/// <c>MetroSemanticZoom.create</c> makes the cell. The type holds the surface
/// that hosts use.
[<AbstractClass>]
type MetroSemanticZoomCell =
  inherit Cell<MetroSemanticZoomInput>

  /// <c>true</c> when the active view is the zoomed-out overview.
  abstract IsZoomedOut: bool

  /// Handle of the zoom toggle button. A host reads its position.
  abstract ToggleHandle: ElementHandle

  /// Builds the semantic zoom tree for the current input.
  /// Call it inside a <c>Cell.Build</c>, because it reads the active Metro
  /// theme.
  abstract View: Blob

  /// Event handler of the view tree. A zoom request goes to the host.
  abstract Handle: event: MetroSemanticZoomEvent -> unit

  /// Gives one zoom request of this cell to the host cell, as a Goo.Widgets
  /// control does. The owner rule then rebuilds the host cell, so a host
  /// does not call <c>Rebuild</c> on itself in the event callback.
  member Raise:
    callback: (MetroSemanticZoomEvent -> unit) * value: MetroSemanticZoomEvent ->
      unit

/// Metro SemanticZoom tree builder and construction helpers.
[<RequireQualifiedAccess>]
module MetroSemanticZoom =

  /// Creates <see cref="MetroSemanticZoomInput"/> for <paramref
  /// name="isZoomedOut"/>
  /// with the zoom toggle button shown.
  val defaults: isZoomedOut: bool -> MetroSemanticZoomInput

  /// Creates a semantic zoom cell. The cell gives each zoom request to
  /// <paramref name="onEvent"/>, and the owner rule then rebuilds the host
  /// cell. <paramref name="render"/> builds the active view: <c>true</c>
  /// selects the zoomed-out overview, <c>false</c> the zoomed-in detail.
  /// The cell calls <paramref name="render"/> inside its own
  /// <c>Build</c>. A callback that <paramref name="render"/> creates
  /// belongs to this cell, so the owner rule rebuilds this cell and not the
  /// caller. Such a callback must rebuild the caller cell when it changes the
  /// state of the caller cell.
  val create:
    onEvent: (MetroSemanticZoomEvent -> unit) * render: (bool -> Blob) ->
      MetroSemanticZoomCell

/// Static builder for a semantic zoom. <c>mount</c> makes the
/// <see cref="MetroSemanticZoomInput"/> record from its parameters. Then
/// <c>mount</c> calls
/// <c>Cell.Mount</c> with <c>MetroSemanticZoom.create</c>.
[<Sealed; AbstractClass>]
type MetroSemanticZoom =
  /// Mounts a semantic zoom under <paramref name="key"/>.
  /// Each zoom request goes to <paramref name="onEvent"/>. <paramref
  /// name="render"/> builds the active view. <c>true</c> selects the
  /// zoomed-out overview. <c>false</c> selects the zoomed-in detail.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroSemanticZoom.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroSemanticZoomEvent -> unit) *
    [<InlineIfLambda>] render: (bool -> Blob) *
    isZoomedOut: (bool) *
    [<Struct>] ?showToggleButton: (bool) *
    ?accessibilityName: (string) *
    [<Struct>] ?animation: (MetroAnimation) ->
      Blob
