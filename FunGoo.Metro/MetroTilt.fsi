namespace FunGoo.Metro

open System
open Goo

/// Rendering path selected automatically by a Metro tilt or perspective
/// control.
[<Struct>]
type MetroTiltMode =
  /// Uses the compiled Slang 3D perspective shader.
  | Perspective3D
  /// Uses paint-bound 2D scale and directional translate animations.
  | Fallback2D

/// Data-only configuration for Metro tactile press tilt.
[<Struct; NoComparison>]
type MetroTiltConfig = {
  /// Maximum 3D tilt angle in degrees along each axis (defaults to <c>5.0</c>).
  MaxDegrees: float
  /// Target uniform scale during press in 3D mode (defaults to <c>0.985</c>).
  PressScale3D: float
  /// Target uniform scale during press in 2D fallback mode (defaults to
  /// <c>0.95</c>).
  FallbackScale: float
  /// Maximum directional shift in logical pixels in 2D fallback mode (defaults
  /// to <c>6.0</c>).
  FallbackOffsetPx: float
  /// Disables pointer tilt when <c>true</c>.
  Disabled: bool
  /// Motion override selecting the press and release specs.
  /// <c>Default</c> keeps the built-in 100 ms press and 167 ms release.
  Animation: MetroAnimation
}

/// Data-only input snapshot for <see cref="MetroTiltCell"/>.
[<Struct; NoComparison>]
type MetroTiltInput = {
  /// Child element wrapped by the tilt container.
  Child: Blob
  /// Tilt behavior configuration.
  Config: MetroTiltConfig
}

/// Stateful wrapper cell that applies Metro tactile press-tilt feedback to a
/// child element, using the embedded 3D perspective shader when available and
/// falling back to 2D scale and directional nudge automatically.
[<AbstractClass>]
type MetroTiltCell =
  inherit Cell<MetroTiltInput>

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

/// Internal reusable press-tilt state engine shared by
/// <see cref="MetroTiltCell"/> and <see cref="MetroLiveTileCell"/>.
type internal TiltEngine = {
  mutable Handle: ElementHandle
  Effect: ShaderEffect voption
  mutable Config: MetroTiltConfig
  mutable IsPressed: bool
  mutable ShaderAttached: bool
  mutable NormalizedX: float
  mutable NormalizedY: float
  mutable ReducedMotion: bool
  mutable PressSpec: Func<float, float, float, Simulation>
  mutable ReleaseSpec: Func<float, float, float, Simulation>
  mutable Scale: Anim<float>
  mutable Translate: Anim<Point>
  mutable Tilt: Anim<Point>
  PointerDown: PointerEvent -> unit
  PointerUp: PointerEvent -> unit
  PointerLeave: PointerEvent -> unit
  PointerCancel: PointerEvent -> unit
}

/// Internal helpers for attaching and driving a <see cref="TiltEngine"/> inside
/// a cell object expression.
module internal TiltEngine =

  /// Creates an unattached <see cref="TiltEngine"/> using
  /// <paramref name="effect"/>.
  val create: effect: ShaderEffect voption -> TiltEngine

  /// Attaches the animations of <paramref name="engine"/> after the cell
  /// object expression exists. The animate delegates create them on the
  /// cell; <paramref name="rebuild"/> runs when the shader detaches after
  /// the release animation settles (motion pump, not a Blob callback, so
  /// the cell rebuilds itself once).
  val attach:
    engine: TiltEngine *
    animateFloat: (float -> Anim<float>) *
    animatePoint: (Point -> Anim<Point>) *
    animateTilt: ((Point -> unit) -> Anim<Point>) *
    rebuild: (unit -> unit) ->
      unit

  /// Updates the configuration and reduced-motion flag of
  /// <paramref name="engine"/> during <c>Build</c>, snapping to rest when
  /// disabled or under reduced motion.
  val sync:
    engine: TiltEngine * config: MetroTiltConfig * reducedMotion: bool -> unit

  /// Snaps all animations of <paramref name="engine"/> to rest and clears
  /// press state.
  val snapToRest: engine: TiltEngine -> unit

  /// Applies the handle, pointer callbacks, paint-bound animations, and active
  /// 3D shader of <paramref name="engine"/> to <paramref name="blob"/>.
  val applyToBlob: engine: TiltEngine * blob: Element -> unit

/// Tactile Metro press-tilt math, animation presets, and the tilt cell helpers.
[<RequireQualifiedAccess>]
module MetroTilt =

  /// Default tilt configuration matching Metrino (<c>5.0°</c> max tilt,
  /// <c>0.985</c> 3D depress scale, <c>0.95</c> 2D fallback scale, <c>6.0</c>
  /// px 2D directional nudge).
  val defaultConfig: MetroTiltConfig

  /// Pre-cached 100 ms Metro cubic-bezier simulation factory for press-down
  /// tilt.
  val pressSpec: Func<float, float, float, Simulation>

  /// Pre-cached 167 ms Metro cubic-bezier simulation factory for release
  /// recovery.
  val releaseSpec: Func<float, float, float, Simulation>

  /// Creates default <see cref="MetroTiltInput"/> wrapping
  /// <paramref name="child"/>.
  val defaults: child: Blob -> MetroTiltInput

  /// Computes centered normalized pointer coordinates in <c>[-1.0, 1.0]</c>
  /// from element-local <paramref name="position"/> and <paramref name="box"/>.
  val normalizedOffset:
    position: Point * box: ElementRect -> struct (float * float)

  /// Computes the 2D fallback translation offset in logical pixels for
  /// normalized press coordinates <paramref name="nx"/> and
  /// <paramref name="ny"/>.
  val fallbackOffset: nx: float * ny: float * maxOffsetPx: float -> Point

  /// Creates a <see cref="MetroTiltCell"/>. The cell uses the embedded 3D
  /// perspective shader when it is available, or the 2D fallback path. The
  /// cell reads its input at each mount and at each build. A host that keeps
  /// the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create: unit -> MetroTiltCell

/// Static form of the Metro tilt. `mount` takes the data of a common call
/// as direct arguments.
[<Sealed; AbstractClass>]
type MetroTilt =
  /// Mounts a tilt cell under <paramref name="key"/> around
  /// <paramref name="child"/>. Each optional parameter sets one field of the
  /// tilt configuration. An omitted parameter keeps the value of
  /// <c>MetroTilt.defaultConfig</c>.
  static member inline mount:
    key: string *
    child: Blob *
    [<Struct>] ?maxDegrees: float *
    [<Struct>] ?pressScale3D: float *
    [<Struct>] ?fallbackScale: float *
    [<Struct>] ?fallbackOffsetPx: float *
    [<Struct>] ?disabled: bool *
    [<Struct>] ?animation: MetroAnimation ->
      Blob
