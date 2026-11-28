namespace FunGoo.Metro

open System
open Goo

/// The arguments of a cubic Bezier simulation.
[<NoComparison; NoEquality>]
type CubicBezierArgs = {
  /// Duration of the simulation in seconds.
  DurationSeconds: float
  /// The position at the start.
  FromValue: float
  /// The position at the end.
  ToValue: float
  /// The x of the first interior control point, from <c>0.0</c> to <c>1.0</c>.
  X1: float
  /// The y of the first interior control point.
  Y1: float
  /// The x of the second interior control point, from <c>0.0</c> to <c>1.0</c>.
  X2: float
  /// The y of the second interior control point.
  Y2: float
}

/// Closed-form cubic Bezier easing simulation with endpoints <c>(0, 0)</c> and
/// <c>(1, 1)</c> and interior control points <c>(x1, y1)</c> and
/// <c>(x2, y2)</c>.
[<RequireQualifiedAccess>]
module CubicBezierSimulation =

  /// Creates a cubic Bezier simulation from <c>FromValue</c> to <c>ToValue</c>
  /// over <c>DurationSeconds</c>. <c>Position</c> evaluates the scalar position
  /// in seconds, <c>Velocity</c> the analytical velocity in units per second,
  /// and <c>Done</c> is <c>true</c> once the elapsed seconds reach the
  /// duration. An argument that is not finite, a negative duration, or an x
  /// outside <c>0.0 .. 1.0</c> throws <c>ArgumentOutOfRangeException</c>.
  val create: args: CubicBezierArgs -> Simulation

/// The arguments of an exponential ease-out simulation.
[<NoComparison; NoEquality>]
type ExponentialEaseArgs = {
  /// Duration of the simulation in seconds.
  DurationSeconds: float
  /// The position at the start.
  FromValue: float
  /// The position at the end.
  ToValue: float
  /// The exponent of the ease.
  Exponent: float
}

/// Closed-form exponential ease-out simulation following
/// <c>(1 - exp(-E * t)) / (1 - exp(-E))</c>, falling back to linear motion when
/// <c>abs Exponent &lt; 1e-6</c>.
[<RequireQualifiedAccess>]
module ExponentialEaseSimulation =

  /// Creates an exponential ease simulation from <c>FromValue</c> to
  /// <c>ToValue</c> over <c>DurationSeconds</c>. <c>Position</c> evaluates the
  /// scalar position, <c>Velocity</c> the analytical velocity in units per
  /// second, and <c>Done</c> is <c>true</c> once the elapsed seconds reach the
  /// duration. An argument that is not finite or a negative duration throws
  /// <c>ArgumentOutOfRangeException</c>.
  val create: args: ExponentialEaseArgs -> Simulation

/// Infinite periodic phase simulation that wraps the elapsed time modulo its
/// period into <c>[0.0, 1.0)</c>. <c>IsInfinite</c> is always <c>true</c> and
/// <c>Done</c> is always <c>false</c>.
[<RequireQualifiedAccess>]
module PeriodicSimulation =

  /// Creates an infinite periodic simulation with the given strictly positive
  /// period in seconds. Another period throws <c>ArgumentOutOfRangeException</c>.
  val create: periodSeconds: float -> Simulation

/// Short-lived argument carrier for <see cref="MetroMotion.cubicBezier"/>: the
/// duration in milliseconds plus the two interior control points. One record
/// keeps the five scalar parameters named at the call site.
[<Struct; NoComparison>]
type MetroCubicBezierArgs = {
  /// Duration of the motion in milliseconds (converted to seconds inside).
  DurationMs: float
  /// The x of the first interior control point, from <c>0.0</c> to <c>1.0</c>.
  X1: float
  /// The y of the first interior control point.
  Y1: float
  /// The x of the second interior control point, from <c>0.0</c> to <c>1.0</c>.
  X2: float
  /// The y of the second interior control point.
  Y2: float
}

/// User-selected motion override for an animated Metro control.
/// <c>Default</c> keeps the control built-in spec, <c>Instant</c> snaps to the
/// final state with no motion, and <c>Custom</c> replaces the built-in spec
/// with the user factory at every animation site of the control.
[<Struct; NoComparison>]
type MetroAnimation =
  /// The control built-in motion spec.
  | Default
  /// Snap to the final state with no motion.
  | Instant
  /// User factory replacing the built-in spec at every animation site.
  | Custom of spec: Func<float, float, float, Simulation>

/// Metro easing simulation factories, pre-cached motion specs, stagger helpers,
/// and reduced-motion adaptation.
[<RequireQualifiedAccess>]
module MetroMotion =

  /// Creates a reusable cubic Bezier simulation factory for the duration and
  /// control points in <paramref name="args"/>.
  val cubicBezier:
    args: MetroCubicBezierArgs -> Func<float, float, float, Simulation>

  /// Creates a reusable exponential ease-out simulation factory for the given
  /// duration in milliseconds and exponent.
  val exponentialOut:
    durationMs: float * exponent: float -> Func<float, float, float, Simulation>

  /// Creates a Metro decelerate simulation factory using cubic Bezier
  /// <c>(0.1, 0.9, 0.2, 1.0)</c>.
  val decelerate: durationMs: float -> Func<float, float, float, Simulation>

  /// Creates a Metro page-glide simulation factory using cubic Bezier
  /// <c>(0.25, 0.46, 0.45, 0.94)</c>.
  val pageGlide: durationMs: float -> Func<float, float, float, Simulation>

  /// Pre-cached 167 ms decelerate simulation factory.
  val fast: Func<float, float, float, Simulation>

  /// Pre-cached 250 ms decelerate simulation factory.
  val normal: Func<float, float, float, Simulation>

  /// Pre-cached 333 ms decelerate simulation factory.
  val slow: Func<float, float, float, Simulation>

  /// Pre-cached 500 ms page-glide turnstile entrance simulation factory.
  val turnstileIn: Func<float, float, float, Simulation>

  /// Pre-cached 400 ms page-glide turnstile exit simulation factory.
  val turnstileOut: Func<float, float, float, Simulation>

  /// Pre-cached 150 ms exponential-out (<c>exponent = 6.0</c>) continuum
  /// simulation factory.
  val continuum: Func<float, float, float, Simulation>

  /// Computes the sub-linear entrance stagger delay in milliseconds for item
  /// <paramref name="index"/>, clamping negative indices to <c>0.0</c>.
  val staggerDelayMs: index: int -> float

  /// Wraps <paramref name="spec"/> with the stagger delay for item
  /// <paramref name="index"/> via <see cref="Motion.Delay"/>.
  val staggered:
    index: int * spec: Func<float, float, float, Simulation> ->
      Func<float, float, float, Simulation>

  /// Returns a cached zero-duration tween when
  /// <see cref="MetroTheme.ReducedMotion"/> is active; otherwise returns
  /// <paramref name="spec"/> unchanged.
  val forTheme:
    theme: MetroTheme * spec: Func<float, float, float, Simulation> ->
      Func<float, float, float, Simulation>

  /// Returns the effective motion spec for <paramref name="animation"/>: the
  /// built-in <paramref name="builtInSpec"/> for
  /// <c>MetroAnimation.Default</c>, a zero-duration snap for
  /// <c>MetroAnimation.Instant</c>, or the user factory for
  /// <c>MetroAnimation.Custom</c>, honoring
  /// <see cref="MetroTheme.ReducedMotion"/> through
  /// <c>MetroMotion.forTheme</c>. A null factory throws
  /// <c>ArgumentNullException</c>.
  val resolveSpec:
    theme: MetroTheme *
    animation: MetroAnimation *
    builtInSpec: Func<float, float, float, Simulation> ->
      Func<float, float, float, Simulation>

/// Pixel translation vector for a Metro Continuum shared-element transition.
[<Struct>]
type ContinuumDelta = {
  /// Horizontal offset in logical pixels.
  OffsetX: float
  /// Vertical offset in logical pixels.
  OffsetY: float
}

/// Play arguments shared by <see cref="Continuum.playEnter"/> and
/// <see cref="Continuum.playExit"/>: the theme plus the two paint-bound
/// animations and the flight offset. One record type serves both directions.
/// A plain (reference) record because <c>Anim</c> values are references.
[<NoComparison>]
type MetroContinuumPlayArgs = {
  /// Theme selecting the motion spec and reduced-motion behavior.
  Theme: MetroTheme
  /// Paint-bound translation animation of the flying element.
  Translate: Anim<Point>
  /// Paint-bound opacity animation of the flying element.
  Opacity: Anim<float>
  /// Flight offset: entrance target on enter, exit target on exit.
  Delta: ContinuumDelta
}

/// Metro Continuum shared-element flight helpers.
[<RequireQualifiedAccess>]
module Continuum =

  /// Canonical Continuum entrance offset (<c>130 px, -70 px</c>).
  val defaultEnterDelta: ContinuumDelta

  /// Canonical Continuum exit offset (<c>225 px, 73 px</c>).
  val defaultExitDelta: ContinuumDelta

  /// Computes the translation offset from <paramref name="destination"/> to
  /// <paramref name="origin"/> (<c>origin - destination</c>).
  val measureDelta:
    origin: ElementRect * destination: ElementRect -> ContinuumDelta

  /// Plays a Continuum entrance animation on the <c>Translate</c> and
  /// <c>Opacity</c> in <paramref name="args"/>, respecting
  /// <see cref="MetroTheme.ReducedMotion"/>.
  val playEnter: args: MetroContinuumPlayArgs -> unit

  /// Plays a Continuum exit animation on the <c>Translate</c> and
  /// <c>Opacity</c> in <paramref name="args"/>, respecting
  /// <see cref="MetroTheme.ReducedMotion"/>.
  val playExit: args: MetroContinuumPlayArgs -> unit

/// 2D transform and opacity fallback approximations for Metro 3D transitions
/// when the perspective shader effect is unavailable.
[<RequireQualifiedAccess>]
module MetroFallbackMotion =

  /// Computes a 2D horizontal scale, translation, and opacity approximation of
  /// a Metro turnstile transition at normalized <paramref name="progress"/>.
  val turnstile2D:
    progress: float * entering: bool -> struct (PanelTransform * float)

  /// Computes a 2D vertical scale, translation, and opacity approximation of a
  /// Metro swivel transition at normalized <paramref name="progress"/>.
  val swivel2D:
    progress: float * entering: bool -> struct (PanelTransform * float)
