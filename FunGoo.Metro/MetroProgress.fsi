namespace FunGoo.Metro

open System
open Goo

/// Data-only properties for a determinate or indeterminate Metro progress bar.
[<Struct; NoComparison>]
type MetroProgressBarProps = {
  /// Raw progress for determinate mode, scaled as <c>Value / Maximum</c>
  /// clamped to <c>[0.0, 1.0]</c>, or <c>ValueNone</c> for indeterminate
  /// 5-dot motion.
  Value: float voption
  /// Scale of <c>Value</c> for determinate mode (defaults to <c>1.0</c>).
  /// Non-finite and non-positive values build as <c>1.0</c>.
  Maximum: float
  /// When <c>true</c>, renders the determinate percent as a
  /// <c>MetroText</c> caption under the bar. Indeterminate bars ignore it.
  ShowLabel: bool
  /// Bar and dot height in logical pixels (defaults to <c>4.0</c>).
  Height: float
  /// Track width (defaults to <c>Length.Percent 100.0</c>).
  Width: Length
  /// Optional accessible name for screen readers.
  AccessibilityName: string voption
  /// Motion override for the indeterminate dots. <c>Default</c> runs the
  /// built-in 5-dot motion; <c>Instant</c> shows the static indicator with no
  /// motion. The dots run on infinite periodic simulations, so <c>Custom</c>
  /// cannot replace them and behaves like <c>Default</c>.
  Animation: MetroAnimation
}

/// Data-only input snapshot for <see cref="MetroIndeterminateBarCell"/>.
[<Struct; NoComparison>]
type MetroIndeterminateBarInput = {
  /// Bar and dot height in logical pixels.
  Height: float
  /// Track width.
  Width: Length
  /// Optional accessible name.
  AccessibilityName: string voption
  /// Motion override for the dots; see <see cref="MetroProgressBarProps"/>.
  Animation: MetroAnimation
}

/// The indeterminate 5-dot progress cell. The dots move on paint, so a frame
/// causes no cell rebuild. <c>MetroIndeterminateBar.create</c> makes the cell.
/// The type holds the surface that hosts use.
[<AbstractClass>]
type MetroIndeterminateBarCell =
  inherit Cell<MetroIndeterminateBarInput>

  /// The handle of the track.
  abstract TrackHandle: ElementHandle

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

/// Construction of the indeterminate bar cell. <see
/// cref="MetroProgressBar.build"/>
/// mounts it.
[<RequireQualifiedAccess>]
module MetroIndeterminateBar =

  /// Creates the indeterminate 5-dot progress cell.
  val create: unit -> MetroIndeterminateBarCell

/// Metro progress bar supporting sharp determinate fills and zero-rebuild
/// indeterminate 5-dot motion.
[<RequireQualifiedAccess>]
module MetroProgressBar =

  /// Creates determinate <see cref="MetroProgressBarProps"/> with
  /// <paramref name="value"/> (scaled by <c>Maximum</c> and clamped to
  /// <c>[0.0, 1.0]</c> when built).
  val determinate: value: float -> MetroProgressBarProps

  /// Default indeterminate <see cref="MetroProgressBarProps"/> with
  /// <c>Value = ValueNone</c>, <c>Maximum = 1.0</c>,
  /// <c>ShowLabel = false</c>, 4 px height, and 100% width.
  val indeterminateProps: MetroProgressBarProps

  /// Creates a determinate bar, or mounts the indeterminate 5-dot progress
  /// cell, under <paramref name="key"/> and from the complete
  /// <paramref name="props"/>.
  val create: key: string * props: MetroProgressBarProps -> Blob

/// Static builder for a progress bar. <c>build</c> and <c>indeterminate</c>
/// make the <see cref="MetroProgressBarProps"/> record from their parameters.
/// Then each calls <c>MetroProgressBar.create</c>.
/// Static builder for a progress bar. <c>build</c> and <c>indeterminate</c>
/// make the <see cref="MetroProgressBarProps"/> record from their parameters.
/// Then each calls <c>MetroProgressBar.create</c>.
[<Sealed; AbstractClass>]
type MetroProgressBar =
  /// Builds a determinate bar under stable <paramref name="key"/>. The bar
  /// shows <paramref name="value"/> and has the properties of
  /// <c>determinate</c>. Each optional parameter replaces one property.
  static member inline build:
    key: string *
    value: float *
    [<Struct>] ?maximum: float *
    [<Struct>] ?showLabel: bool *
    [<Struct>] ?height: float *
    [<Struct>] ?width: Length *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

  /// Mounts the indeterminate 5-dot progress cell under stable
  /// <paramref name="key"/>. The cell has the properties of
  /// <c>indeterminate</c>. Each optional parameter replaces one property.
  static member inline indeterminate:
    key: string *
    [<Struct>] ?height: float *
    [<Struct>] ?width: Length *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

/// Size preset for <see cref="MetroProgressRing"/>.
[<Struct>]
type MetroProgressRingSize =
  /// 24 px bounding box with 9 px orbit radius.
  | Small
  /// 36 px bounding box with 14 px orbit radius.
  | Normal
  /// 52 px bounding box with 21 px orbit radius.
  | Large

/// Data-only properties for an orbiting 5-dot Metro progress ring.
[<Struct; NoComparison>]
type MetroProgressRingProps = {
  /// Runs the orbiting animation when <c>true</c>; pauses and hides when
  /// <c>false</c>.
  Active: bool
  /// Bounding box and orbit radius preset.
  Size: MetroProgressRingSize
  /// Optional dot color overriding <c>MetroTheme.Accent.Base</c>.
  Color: Color voption
  /// Optional accessible name for screen readers.
  AccessibilityName: string voption
  /// Motion override for the orbiting dots. <c>Default</c> runs the built-in
  /// orbit; <c>Instant</c> freezes the dots in a static visible state with
  /// no motion. The dots run on infinite periodic simulations, so
  /// <c>Custom</c> cannot replace them and behaves like <c>Default</c>.
  Animation: MetroAnimation
}

/// The orbiting 5-dot progress ring cell. The dots move on paint, so a frame
/// causes no cell rebuild. <c>MetroProgressRing.create</c> makes the cell. The
/// type holds the surface that hosts use.
[<AbstractClass>]
type MetroProgressRingCell =
  inherit Cell<MetroProgressRingProps>

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

/// Orbiting 5-dot Metro progress ring driven by paint-bound animations without
/// per-tick cell rebuilds.
[<RequireQualifiedAccess>]
module MetroProgressRing =

  /// Creates default <see cref="MetroProgressRingProps"/> with
  /// <see cref="MetroProgressRingSize.Normal"/> and theme accent color.
  val defaults: active: bool -> MetroProgressRingProps

  /// Creates the orbiting 5-dot progress ring cell.
  val create: unit -> MetroProgressRingCell

/// Static builder for a progress ring. <c>mount</c> makes the
/// <see cref="MetroProgressRingProps"/> record from its parameters. Then
/// <c>mount</c> calls <c>Cell.Mount</c> with <c>MetroProgressRing.create</c>.
/// Static builder for a progress ring. <c>mount</c> makes the
/// <see cref="MetroProgressRingProps"/> record from its parameters. Then
/// <c>mount</c> calls <c>Cell.Mount</c> with <c>MetroProgressRing.create</c>.
[<Sealed; AbstractClass>]
type MetroProgressRing =
  /// Mounts the orbiting 5-dot progress ring cell under stable
  /// <paramref name="key"/>. The ring animates when <paramref name="active"/>
  /// is <c>true</c>. The ring has the properties of <c>defaults</c>. Each
  /// optional parameter replaces one property.
  static member inline mount:
    key: string *
    active: bool *
    [<Struct>] ?size: MetroProgressRingSize *
    [<Struct>] ?color: Color *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob
