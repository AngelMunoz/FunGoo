namespace FunGoo.Metro

open System
open Goo

/// Data-only input snapshot for <see cref="MetroTooltipCell"/>.
[<Struct; NoComparison>]
type MetroTooltipInput = {
  /// Target element wrapped by the tooltip trigger area.
  Target: Blob
  /// Informational text displayed inside the tooltip bubble.
  Text: string
  /// Preferred placement relative to the target
  /// (<see cref="MetroFlyoutPlacement.Top"/> by default).
  Placement: MetroFlyoutPlacement
  /// Optional controlled visibility override (<c>ValueNone</c> uses automatic
  /// hover and focus visibility). A controlled hidden state ends the current
  /// hover and focus. After a change back to <c>ValueNone</c>, the tooltip
  /// stays hidden until the pointer or the focus returns.
  Open: bool voption
  /// Hover delay in milliseconds before showing in uncontrolled mode when the
  /// host window is open (defaults to <c>400.0</c>).
  DelayMs: float
  /// Suppresses the tooltip when <c>true</c>. When the input is enabled
  /// again, the tooltip stays hidden. The pointer or the focus must return
  /// before it shows again.
  Disabled: bool
  /// Motion override selecting the fade spec. <c>Default</c> keeps the
  /// built-in 167 ms decelerate motion.
  Animation: MetroAnimation
}

/// Stateful Metro tooltip cell presenting a sharp 0 px bordered popup near its
/// target via <see cref="Portal"/>. Guards window timers behind
/// <c>Window.IsOpen</c> so display-free <c>goo render</c> frames succeed.
/// <c>MetroTooltip.create</c> makes the cell.
[<AbstractClass>]
type MetroTooltipCell =
  inherit Cell<MetroTooltipInput>

  /// <c>true</c> when the tooltip bubble is currently visible.
  abstract IsVisible: bool

  /// The tree of the current state. Call inside a build where the Metro theme
  /// is readable.
  abstract View: Blob

  /// Runs one rebuild of this cell.
  member RebuildCell: unit -> unit

/// Helpers for the Metro tooltip.
[<RequireQualifiedAccess>]
module MetroTooltip =

  /// Default hover delay (<c>400.0</c> ms).
  val defaultDelayMs: float

  /// Creates default <see cref="MetroTooltipInput"/> for
  /// <paramref name="target"/> and <paramref name="text"/> placed above the
  /// target.
  val defaults: target: Blob * text: string -> MetroTooltipInput

  /// Creates a new <see cref="MetroTooltipCell"/>. The cell reads its input at
  /// each mount and at each build. A host that keeps the cell mounts it with
  /// the Goo call <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create: unit -> MetroTooltipCell

/// Static form of the Metro tooltip. `mount` takes the data of a common
/// call as direct arguments and calls `MetroTooltip.create` in the module.
[<Sealed; AbstractClass>]
type MetroTooltip =
  /// Mounts a tooltip under <paramref name="key"/> for <paramref name="target"/>
  /// with <paramref name="text"/>. Each optional parameter sets one field of
  /// the tooltip input. An omitted parameter keeps the value of
  /// <c>MetroTooltip.defaults</c>.
  static member inline mount:
    key: string *
    target: Blob *
    text: string *
    [<Struct>] ?placement: MetroFlyoutPlacement *
    [<Struct>] ?isOpen: bool *
    [<Struct>] ?delayMs: float *
    [<Struct>] ?disabled: bool *
    [<Struct>] ?animation: MetroAnimation ->
      Blob
