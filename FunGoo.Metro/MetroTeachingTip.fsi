namespace FunGoo.Metro

open System
open Goo

/// Event raised by a <see cref="MetroTeachingTip"/> callout.
[<Struct; NoComparison>]
type MetroTeachingTipEvent =
  | Closed
  | ActionInvoked

/// Data-only properties of a <see cref="MetroTeachingTip"/> callout.
[<Struct; NoComparison>]
type MetroTeachingTipProps = {
  /// Whether the teaching tip is currently open.
  Open: bool
  /// Optional target <see cref="ElementHandle"/> to anchor to. When
  /// <c>ValueNone</c>, the tip presents centered near the top of the window.
  Anchor: ElementHandle voption
  /// Preferred placement relative to <c>Anchor</c>.
  Placement: MetroFlyoutPlacement
  /// Heading text displayed at the top of the callout.
  Title: string
  /// Optional secondary heading below <c>Title</c>.
  Subtitle: string voption
  /// Optional plain-text body guidance.
  Body: string voption
  /// Optional primary action button label.
  ActionText: string voption
  /// When <c>true</c>, displays a close button in the header.
  Closable: bool
  /// When <c>true</c>, Escape and outside pointer clicks dismiss the callout.
  LightDismiss: bool
  /// Minimum callout width in logical pixels (defaults to <c>220.0</c>).
  MinWidth: float
  /// Maximum callout width in logical pixels (defaults to <c>320.0</c>).
  MaxWidth: float
  /// Optional accessible label override.
  AccessibilityName: string voption
  /// Motion override selecting the transition specs. <c>Default</c> keeps the
  /// built-in 250 ms open and 167 ms close motions.
  Animation: MetroAnimation
}

/// Retained Metro teaching-tip cell with a 3 px top accent border, 250 ms
/// slide + fade entrance animation, Escape/light-dismiss handling, and
/// optional
/// rich body content.
[<AbstractClass>]
type MetroTeachingTipCell =
  inherit Cell<MetroTeachingTipProps>

  internal new: unit -> MetroTeachingTipCell

  /// <c>true</c> while the callout is open or animating closed.
  abstract IsPresented: bool

  /// Current view. Read it only inside a build, where the Metro theme is
  /// readable.
  abstract View: Blob

  /// Requests dismissal through the host callback.
  abstract Close: unit -> unit

  /// Invokes the primary action through the host callback.
  abstract InvokeAction: unit -> unit

/// Sharp Metro teaching-tip callout builder and animated retained cell.
[<RequireQualifiedAccess>]
module MetroTeachingTip =

  /// Returns default non-targeted teaching-tip properties.
  val defaults: title: string * isOpen: bool -> MetroTeachingTipProps

  /// Returns teaching-tip properties anchored to <paramref name="anchor"/>.
  val anchored:
    anchor: ElementHandle * title: string * isOpen: bool ->
      MetroTeachingTipProps

  /// Creates an animated <see cref="MetroTeachingTipCell"/> using the plain
  /// text fields in <see cref="MetroTeachingTipProps"/>. The cell gives each
  /// event to the host cell, and the owner rule then rebuilds the host
  /// cell, so a host does not call <c>Rebuild</c> on itself in the event
  /// callback. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val createCell:
    onEvent: (MetroTeachingTipEvent -> unit) -> MetroTeachingTipCell

  /// Creates an animated <see cref="MetroTeachingTipCell"/> with an additional
  /// custom <paramref name="renderContent"/> body builder.
  val createCellWithContent:
    onEvent: (MetroTeachingTipEvent -> unit) * renderContent: (unit -> Blob) ->
      MetroTeachingTipCell

  /// Creates the stateless <see cref="Portal"/> teaching tip from the complete
  /// <paramref name="props"/>. The tip reports its events to
  /// <paramref name="onEvent"/>.
  val create:
    props: MetroTeachingTipProps * onEvent: (MetroTeachingTipEvent -> unit) ->
      Blob

  /// Creates the sharp 3 px top-accented teaching-tip panel surface from the
  /// complete <paramref name="props"/> without a <see cref="Portal"/>. The
  /// surface reports its events to <paramref name="onEvent"/>.
  val createSurface:
    props: MetroTeachingTipProps * onEvent: (MetroTeachingTipEvent -> unit) ->
      Container

/// Static builder for a teaching tip. <c>build</c> makes the
/// <see cref="MetroTeachingTipProps"/> record from its parameters. Then
/// <c>build</c> calls <c>MetroTeachingTip.create</c>.
/// Static builder for a teaching tip. <c>build</c> makes the
/// <see cref="MetroTeachingTipProps"/> record from its parameters. Then
/// <c>build</c> calls <c>MetroTeachingTip.create</c>.
[<Sealed; AbstractClass>]
type MetroTeachingTip =
  /// Builds a stateless <see cref="Portal"/> teaching tip inside a
  /// <c>Cell.Build</c> scope. The tip reports its events to
  /// <paramref name="onEvent"/>. The tip has the properties of
  /// <c>defaults</c>. Each optional parameter replaces one property.
  static member inline build:
    [<InlineIfLambda>] onEvent: (MetroTeachingTipEvent -> unit) *
    title: string *
    isOpen: bool *
    ?anchor: ElementHandle *
    [<Struct>] ?placement: MetroFlyoutPlacement *
    ?subtitle: string *
    ?body: string *
    ?actionText: string *
    [<Struct>] ?closable: bool *
    [<Struct>] ?lightDismiss: bool *
    ?accessibilityName: string *
    [<Struct>] ?minWidth: float *
    [<Struct>] ?maxWidth: float *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

  /// Builds the sharp 3 px top-accented teaching-tip panel surface inside a
  /// <c>Cell.Build</c> scope without a <see cref="Portal"/>. The surface has
  /// the properties of <c>defaults</c>. <c>buildSurface</c> makes the
  /// <see cref="MetroTeachingTipProps"/> record from its parameters. Then
  /// <c>buildSurface</c> calls <c>MetroTeachingTip.createSurface</c>. Each
  /// optional parameter replaces one
  /// property.
  static member inline buildSurface:
    [<InlineIfLambda>] onEvent: (MetroTeachingTipEvent -> unit) *
    title: string *
    isOpen: bool *
    ?anchor: ElementHandle *
    [<Struct>] ?placement: MetroFlyoutPlacement *
    ?subtitle: string *
    ?body: string *
    ?actionText: string *
    [<Struct>] ?closable: bool *
    [<Struct>] ?lightDismiss: bool *
    ?accessibilityName: string *
    [<Struct>] ?minWidth: float *
    [<Struct>] ?maxWidth: float *
    [<Struct>] ?animation: MetroAnimation ->
      Container
