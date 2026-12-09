namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct>]
type MetroTiltMode =
  | Perspective3D
  | Fallback2D

[<Struct; NoComparison>]
type MetroTiltConfig = {
  MaxDegrees: float
  PressScale3D: float
  FallbackScale: float
  FallbackOffsetPx: float
  Disabled: bool
  Animation: MetroAnimation
}

[<Struct; NoComparison>]
type MetroTiltInput = { Child: Blob; Config: MetroTiltConfig }

module TiltConverters =

  let floatConverter =
    MotionConverter<float>(
      1,
      (fun value arr -> arr[0] <- value),
      fun arr -> arr[0]
    )

  let pointConverter =
    MotionConverter<Point>(
      2,
      (fun p arr ->
        arr[0] <- p.X
        arr[1] <- p.Y),
      fun arr -> Point(X = arr[0], Y = arr[1])
    )

[<AbstractClass>]
type MetroTiltCell() =
  inherit Cell<MetroTiltInput>()

  abstract View: Blob

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), TiltConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), TiltConverters.pointConverter)

  member this.AnimateTilt
    (initial: Point, onChange: Point -> unit)
    : Anim<Point> =
    this.Animate(initial, (onChange), TiltConverters.pointConverter)

  member this.RebuildCell() = this.Rebuild()

type TiltEngine = {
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

module TiltInternals =

  let zeroPoint = Point(X = 0.0, Y = 0.0)

  let defaultConfig: MetroTiltConfig = {
    MaxDegrees = 5.0
    PressScale3D = 0.985
    FallbackScale = 0.95
    FallbackOffsetPx = 6.0
    Disabled = false
    Animation = MetroAnimation.Default
  }

  let pressSpec = MetroMotion.decelerate 100.0
  let releaseSpec = MetroMotion.fast

  // Mirrors `MetroMotion.resolveSpec` for pointer-event sites that run
  // outside a build: `ReducedMotion` arrives as the folded flag from `sync`,
  // which is the only theme value that `MetroMotion.forTheme` reads.
  let resolveEventSpec
    (
      reducedMotion: bool,
      animation: MetroAnimation,
      builtInSpec: Func<float, float, float, Simulation>
    ) : Func<float, float, float, Simulation> =
    if reducedMotion then
      Motion.Tween(0.0)
    else
      match animation with
      | MetroAnimation.Default -> builtInSpec
      | MetroAnimation.Instant -> Motion.Tween(0.0)
      | MetroAnimation.Custom spec ->
        if isNull spec then
          raise(ArgumentNullException(nameof spec))

        spec

  let clampUnit(value: float) : float =
    if not(Double.IsFinite value) then 0.0
    elif value < -1.0 then -1.0
    elif value > 1.0 then 1.0
    else value

  let normalizedOffset
    (position: Point, box: ElementRect)
    : struct (float * float) =
    if
      not(Double.IsFinite box.Width)
      || not(Double.IsFinite box.Height)
      || box.Width <= 0.0
      || box.Height <= 0.0
    then
      struct (0.0, 0.0)
    else
      let cx = box.Width * 0.5
      let cy = box.Height * 0.5
      let nx = clampUnit((position.X - cx) / cx)
      let ny = clampUnit((position.Y - cy) / cy)
      struct (nx, ny)

  let fallbackOffset(nx: float, ny: float, maxOffsetPx: float) : Point =
    let offset =
      if Double.IsFinite maxOffsetPx && maxOffsetPx > 0.0 then
        maxOffsetPx
      else
        0.0

    Point(X = clampUnit nx * offset, Y = clampUnit ny * offset)

  let resolveMaxDegrees(value: float) : float =
    if Double.IsFinite value && value > 0.0 then value else 0.0

  let resolveScale(value: float, fallback: float) : float =
    if Double.IsFinite value && value > 0.0 && value <= 1.0 then
      value
    else
      fallback

module TiltEngine =

  let snapToRest(engine: TiltEngine) : unit =
    engine.IsPressed <- false
    engine.ShaderAttached <- false
    engine.NormalizedX <- 0.0
    engine.NormalizedY <- 0.0

    if not(isNull engine.Scale) then
      engine.Scale.Snap(1.0)

    if not(isNull engine.Translate) then
      engine.Translate.Snap(TiltInternals.zeroPoint)

    if not(isNull engine.Tilt) then
      engine.Tilt.Snap(TiltInternals.zeroPoint)

    engine.Effect
    |> ValueOption.iter(fun eff ->
      MetroPerspective.applyParams(eff, MetroPerspective.identity))

  let press(engine: TiltEngine, e: PointerEvent) : unit =
    if engine.Config.Disabled || engine.ReducedMotion then
      snapToRest engine
    else
      let struct (nx, ny) =
        TiltInternals.normalizedOffset(e.Position, engine.Handle.BorderBox)

      engine.IsPressed <- true
      engine.NormalizedX <- nx
      engine.NormalizedY <- ny

      match engine.Effect with
      | ValueSome _ ->
        engine.ShaderAttached <- true

        let targetScale =
          TiltInternals.resolveScale(engine.Config.PressScale3D, 0.985)

        engine.Tilt.To(Point(X = nx, Y = ny), engine.PressSpec)
        engine.Scale.To(targetScale, engine.PressSpec)
      | ValueNone ->
        let targetScale =
          TiltInternals.resolveScale(engine.Config.FallbackScale, 0.95)

        let targetOffset =
          TiltInternals.fallbackOffset(nx, ny, engine.Config.FallbackOffsetPx)

        engine.Tilt.To(Point(X = nx, Y = ny), engine.PressSpec)
        engine.Scale.To(targetScale, engine.PressSpec)
        engine.Translate.To(targetOffset, engine.PressSpec)

  let release(engine: TiltEngine) : unit =
    if engine.IsPressed then
      engine.IsPressed <- false
      engine.NormalizedX <- 0.0
      engine.NormalizedY <- 0.0

      if engine.ReducedMotion then
        snapToRest engine
      else
        engine.Tilt.To(TiltInternals.zeroPoint, engine.ReleaseSpec)
        engine.Scale.To(1.0, engine.ReleaseSpec)

        if engine.Effect.IsNone then
          engine.Translate.To(TiltInternals.zeroPoint, engine.ReleaseSpec)
        elif not engine.Tilt.IsRunning && engine.ShaderAttached then
          engine.ShaderAttached <- false

          engine.Effect
          |> ValueOption.iter(fun eff ->
            MetroPerspective.applyParams(eff, MetroPerspective.identity))

  let create(effect: ShaderEffect voption) : TiltEngine =
    let mutable engineSlot: TiltEngine voption = ValueNone

    let onDown =
      (fun e -> engineSlot |> ValueOption.iter(fun eng -> press(eng, e)))

    let onUp = (fun _ -> engineSlot |> ValueOption.iter release)

    let onLeave = (fun _ -> engineSlot |> ValueOption.iter release)

    let onCancel = (fun _ -> engineSlot |> ValueOption.iter release)

    let engine: TiltEngine = {
      Handle = ElementHandle()
      Effect = effect
      Config = TiltInternals.defaultConfig
      IsPressed = false
      ShaderAttached = false
      NormalizedX = 0.0
      NormalizedY = 0.0
      ReducedMotion = false
      PressSpec = TiltInternals.pressSpec
      ReleaseSpec = TiltInternals.releaseSpec
      Scale = Unchecked.defaultof<Anim<float>>
      Translate = Unchecked.defaultof<Anim<Point>>
      Tilt = Unchecked.defaultof<Anim<Point>>
      PointerDown = onDown
      PointerUp = onUp
      PointerLeave = onLeave
      PointerCancel = onCancel
    }

    engineSlot <- ValueSome engine
    engine

  let attach
    (
      engine: TiltEngine,
      animateFloat: float -> Anim<float>,
      animatePoint: Point -> Anim<Point>,
      animateTilt: (Point -> unit) -> Anim<Point>,
      rebuild: unit -> unit
    ) : unit =
    engine.Scale <- animateFloat 1.0
    engine.Translate <- animatePoint TiltInternals.zeroPoint

    match engine.Effect with
    | ValueSome eff ->
      MetroPerspective.applyParams(eff, MetroPerspective.identity)

      let tiltAnim =
        animateTilt(fun pt ->
          let maxDeg = TiltInternals.resolveMaxDegrees engine.Config.MaxDegrees

          MetroPerspective.applyParams(
            eff,
            MetroPerspective.pressTilt(pt.X, pt.Y, maxDeg)
          ))

      tiltAnim.add_Completed(
        (fun _ ->
          if not engine.IsPressed && engine.ShaderAttached then
            engine.ShaderAttached <- false
            MetroPerspective.applyParams(eff, MetroPerspective.identity)
            rebuild())
      )

      engine.Tilt <- tiltAnim
    | ValueNone -> engine.Tilt <- animatePoint TiltInternals.zeroPoint

  let sync
    (engine: TiltEngine, config: MetroTiltConfig, reducedMotion: bool)
    : unit =
    engine.Config <- config
    engine.ReducedMotion <- reducedMotion

    engine.PressSpec <-
      TiltInternals.resolveEventSpec(
        reducedMotion,
        config.Animation,
        TiltInternals.pressSpec
      )

    engine.ReleaseSpec <-
      TiltInternals.resolveEventSpec(
        reducedMotion,
        config.Animation,
        TiltInternals.releaseSpec
      )

    if config.Disabled || reducedMotion then
      snapToRest engine

  let applyToBlob(engine: TiltEngine, blob: Element) : unit =
    blob.Handle <- engine.Handle

    blob.Animated <-
      AnimatedStyle(Scale = engine.Scale, Translate = engine.Translate)

    if not engine.Config.Disabled then
      blob.OnPointerDown <-
        Callback<PointerEvent>((fun e -> engine.PointerDown(e)))

      blob.OnPointerUp <- Callback<PointerEvent>((fun e -> engine.PointerUp(e)))

      blob.OnPointerLeave <- (fun e -> engine.PointerLeave(e))

      blob.OnPointerCancel <-
        Callback<PointerEvent>((fun e -> engine.PointerCancel(e)))

    if engine.ShaderAttached then
      engine.Effect |> ValueOption.iter(fun eff -> blob.ShaderEffect <- eff)

[<RequireQualifiedAccess>]
module MetroTilt =

  let defaultConfig = TiltInternals.defaultConfig
  let pressSpec = TiltInternals.pressSpec
  let releaseSpec = TiltInternals.releaseSpec

  let defaults(child: Blob) : MetroTiltInput = {
    Child = child
    Config = defaultConfig
  }

  let normalizedOffset(position: Point, box: ElementRect) =
    TiltInternals.normalizedOffset(position, box)

  let fallbackOffset(nx: float, ny: float, maxOffsetPx: float) =
    TiltInternals.fallbackOffset(nx, ny, maxOffsetPx)

  let effectiveConfig(input: MetroTiltInput) : MetroTiltConfig =
    let childDisabled =
      match input.Child with
      | null -> false
      | :? Element as el -> el.Disabled
      | _ -> false

    if childDisabled then
      { input.Config with Disabled = true }
    else
      input.Config

  let buildView(engine: TiltEngine, input: MetroTiltInput) : Blob =
    let wrapper = Container(FlexShrink = 0.0)
    TiltEngine.applyToBlob(engine, wrapper)

    if not(isNull input.Child) then
      wrapper.Add(input.Child)

    wrapper

  let build(engine: TiltEngine, input: MetroTiltInput) : Blob =
    let theme = Metro.read()
    TiltEngine.sync(engine, effectiveConfig input, theme.ReducedMotion)
    buildView(engine, input)

  let createWithEffect(effect: ShaderEffect voption) : MetroTiltCell =
    let mutable lastInput: MetroTiltInput = defaults null
    let engine = TiltEngine.create effect

    let cell = {
      new MetroTiltCell() with
        override _.View = buildView(engine, lastInput)

        override tiltCell.PropsChanged(_previous) =
          let input = tiltCell.Props
          lastInput <- input
          let cfg = effectiveConfig input
          engine.Config <- cfg

          if cfg.Disabled then
            TiltEngine.snapToRest engine


        override tiltCell.Build() : Blob =
          let input = tiltCell.Props
          lastInput <- input
          build(engine, input)
    }

    TiltEngine.attach(
      engine,
      (fun v -> cell.AnimateFloat(v)),
      (fun v -> cell.AnimatePoint(v)),
      (fun onChange -> cell.AnimateTilt(TiltInternals.zeroPoint, onChange)),
      (fun () -> cell.RebuildCell())
    )

    cell



  let create() : MetroTiltCell =
    createWithEffect(MetroPerspective.tryCreateDefault())

[<Sealed; AbstractClass>]
type MetroTilt =

  static member inline mount
    (
      key: string,
      child: Blob,
      [<Struct>] ?maxDegrees: float,
      [<Struct>] ?pressScale3D: float,
      [<Struct>] ?fallbackScale: float,
      [<Struct>] ?fallbackOffsetPx: float,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    let config = MetroTilt.defaultConfig

    let props = {
      MetroTilt.defaults child with
          Config = {
            config with
                MaxDegrees =
                  ValueOption.defaultValue config.MaxDegrees maxDegrees
                PressScale3D =
                  ValueOption.defaultValue config.PressScale3D pressScale3D
                FallbackScale =
                  ValueOption.defaultValue config.FallbackScale fallbackScale
                FallbackOffsetPx =
                  ValueOption.defaultValue
                    config.FallbackOffsetPx
                    fallbackOffsetPx
                Disabled = ValueOption.defaultValue false disabled
                Animation = ValueOption.defaultValue config.Animation animation
          }
    }

    Cell.Mount<MetroTiltInput, MetroTiltCell>(
      props,
      factory = (fun () -> MetroTilt.create()),
      key = key
    )
