module FunGoo.Metro.Tests.MotionAndShaderTests

open System
open System.IO
open System.Numerics
open Xunit
open Goo
open FunGoo.Metro

let private sampleCubic(p1: float, p2: float, u: float) : float =
  let omt = 1.0 - u
  3.0 * omt * omt * u * p1 + 3.0 * omt * u * u * p2 + u * u * u

let private makeTheme(reducedMotion: bool) : MetroTheme = {
  IsDark = true
  Palette = MetroPalette.dark
  Accent = MetroAccent.resolve(MetroAccentKind.Blue, ValueNone)
  FontFamily = ""
  MonoFontFamily = "monospace"
  TileUnit = 150.0
  ReducedMotion = reducedMotion
  HighContrast = false
  TextScaleFactor = 1.0
}

let private seconds(value: float) : TimeSpan = TimeSpan.FromSeconds value

/// Bytes of the compiled Slang shader that Goo embeds in FunGoo.Metro.
let private embeddedShaderBundle() : byte array =
  let assembly = typeof<MetroPerspectiveParams>.Assembly

  let resource =
    assembly.GetManifestResourceNames()
    |> Array.tryFind(fun name -> name.Contains "metro_perspective")
    |> ValueOption.ofOption

  match resource with
  | ValueSome name ->
    use stream = assembly.GetManifestResourceStream name
    use buffer = new MemoryStream()
    stream.CopyTo buffer
    buffer.ToArray()
  | ValueNone -> failwith "Expected the embedded Metro perspective shader."

[<Fact>]
let ``CubicBezierSimulation validates inputs and solves Bx(u)=t within TimeSpan tick precision``
  ()
  =
  let valid: CubicBezierArgs = {
    DurationSeconds = 0.25
    FromValue = 0.0
    ToValue = 1.0
    X1 = 0.1
    Y1 = 0.9
    X2 = 0.2
    Y2 = 1.0
  }

  let invalid = [|
    { valid with DurationSeconds = -0.1 }
    {
      valid with
          DurationSeconds = Double.NaN
    }
    { valid with X1 = -0.01 }
    { valid with X2 = 1.01 }
  |]

  for args in invalid do
    Assert.Throws<ArgumentOutOfRangeException>(fun () ->
      CubicBezierSimulation.create args |> ignore)
    |> ignore

  let curves = [|
    0.0, 0.0, 1.0, 1.0
    0.1, 0.9, 0.2, 1.0
    0.25, 0.46, 0.45, 0.94
    0.0, 0.0, 0.0, 1.0
    1.0, 0.0, 1.0, 1.0
    0.2, 1.4, 0.4, 1.2
  |]

  for x1, y1, x2, y2 in curves do
    let duration = 0.5
    let fromVal = 10.0
    let toVal = 110.0

    let sim =
      CubicBezierSimulation.create {
        DurationSeconds = duration
        FromValue = fromVal
        ToValue = toVal
        X1 = x1
        Y1 = y1
        X2 = x2
        Y2 = y2
      }

    Assert.Equal(fromVal, sim.Position(seconds -0.1))
    Assert.Equal(fromVal, sim.Position(seconds 0.0))
    Assert.Equal(toVal, sim.Position(seconds duration))
    Assert.Equal(toVal, sim.Position(seconds(duration + 0.5)))
    Assert.False(sim.Done(seconds 0.0))
    Assert.False(sim.Done(seconds(duration - 1e-4)))
    Assert.True(sim.Done(seconds duration))
    Assert.True(sim.Done(seconds(duration + 0.1)))
    Assert.Equal(0.0, sim.Velocity(seconds -0.01))
    Assert.Equal(0.0, sim.Velocity(seconds duration))
    Assert.Equal(0.0, sim.Velocity(seconds(duration + 0.1)))

    for u in [| 0.05; 0.2; 0.5; 0.75; 0.95 |] do
      let t = sampleCubic(x1, x2, u)
      let expectedY = sampleCubic(y1, y2, u)
      let expectedPos = fromVal + (toVal - fromVal) * expectedY
      let actualPos = sim.Position(seconds(t * duration))

      // TimeSpan rounds the sample to 100 ns ticks. At this curve speed one
      // tick changes the analytic position by at most about 1e-4.
      Assert.True(abs(actualPos - expectedPos) < 2e-4)

  // Verify analytical velocity matches central difference on decelerate curve.
  let decel =
    CubicBezierSimulation.create {
      DurationSeconds = 0.25
      FromValue = 0.0
      ToValue = 100.0
      X1 = 0.1
      Y1 = 0.9
      X2 = 0.2
      Y2 = 1.0
    }

  let h = 1e-6
  let hTs = seconds h

  for elapsed in [| 0.02; 0.06; 0.125; 0.2 |] do
    let elapsedTs = seconds elapsed

    let numeric =
      (decel.Position(elapsedTs + hTs) - decel.Position(elapsedTs - hTs))
      / (2.0 * h)

    let analytic = decel.Velocity elapsedTs
    Assert.True(abs(analytic - numeric) < 1e-3)

  // Verify Velocity(0.0) on linear (0,0,1,1) handles 0/0 via finite diff.
  let linear =
    CubicBezierSimulation.create {
      DurationSeconds = 0.5
      FromValue = 10.0
      ToValue = 110.0
      X1 = 0.0
      Y1 = 0.0
      X2 = 1.0
      Y2 = 1.0
    }

  Assert.True(abs(linear.Velocity(TimeSpan.Zero) - 200.0) < 1e-3)

  // Zero-duration settles immediately with zero velocity.
  let zero =
    CubicBezierSimulation.create {
      DurationSeconds = 0.0
      FromValue = 5.0
      ToValue = 20.0
      X1 = 0.1
      Y1 = 0.9
      X2 = 0.2
      Y2 = 1.0
    }

  Assert.Equal(5.0, zero.Position(seconds -0.001))
  Assert.Equal(20.0, zero.Position(TimeSpan.Zero))
  Assert.Equal(0.0, zero.Velocity(TimeSpan.Zero))
  Assert.True(zero.Done(TimeSpan.Zero))

[<Fact>]
let ``ExponentialEaseSimulation evaluates curve linear fallback and velocity``
  ()
  =
  let valid: ExponentialEaseArgs = {
    DurationSeconds = 0.15
    FromValue = 0.0
    ToValue = 1.0
    Exponent = 6.0
  }

  let invalid = [|
    { valid with DurationSeconds = -0.1 }
    {
      valid with
          Exponent = Double.PositiveInfinity
    }
  |]

  for args in invalid do
    Assert.Throws<ArgumentOutOfRangeException>(fun () ->
      ExponentialEaseSimulation.create args |> ignore)
    |> ignore

  let duration = 0.15
  let e = 6.0
  let fromVal = 130.0
  let toVal = 0.0

  let sim =
    ExponentialEaseSimulation.create {
      DurationSeconds = duration
      FromValue = fromVal
      ToValue = toVal
      Exponent = e
    }

  Assert.Equal(fromVal, sim.Position(seconds -0.05))
  Assert.Equal(fromVal, sim.Position(seconds 0.0))
  Assert.Equal(toVal, sim.Position(seconds duration))
  Assert.Equal(0.0, sim.Velocity(seconds -0.01))
  Assert.Equal(0.0, sim.Velocity(seconds duration))
  Assert.False(sim.Done(seconds 0.1))
  Assert.True(sim.Done(seconds duration))

  let denom = 1.0 - Math.Exp(-e)
  let h = 1e-6
  let hTs = seconds h

  for frac in [| 0.1; 0.25; 0.5; 0.75; 0.9 |] do
    let elapsed = frac * duration

    let expected =
      fromVal + (toVal - fromVal) * (1.0 - Math.Exp(-e * frac)) / denom

    let elapsedTs = seconds elapsed
    Assert.Equal(expected, sim.Position elapsedTs, 10)

    let expectedVel =
      (toVal - fromVal) * e * Math.Exp(-e * frac) / (denom * duration)

    Assert.Equal(expectedVel, sim.Velocity elapsedTs, 8)

    let numericVel =
      (sim.Position(elapsedTs + hTs) - sim.Position(elapsedTs - hTs))
      / (2.0 * h)

    Assert.True(abs(sim.Velocity elapsedTs - numericVel) < 1e-2)

  // Near-zero exponent falls back cleanly to linear motion.
  let linear =
    ExponentialEaseSimulation.create {
      DurationSeconds = 0.4
      FromValue = 20.0
      ToValue = 60.0
      Exponent = 1e-8
    }

  Assert.Equal(40.0, linear.Position(seconds 0.2), 10)
  Assert.Equal(100.0, linear.Velocity(seconds 0.2), 10)

[<Fact>]
let ``PeriodicSimulation wraps phase into 0..1 with constant velocity``() =
  for period in [| 0.0; -1.0; Double.Epsilon |] do
    Assert.Throws<ArgumentOutOfRangeException>(fun () ->
      PeriodicSimulation.create period |> ignore)
    |> ignore

  let sim = PeriodicSimulation.create 2.0
  Assert.True(sim.IsInfinite)
  Assert.False(sim.Done(TimeSpan.Zero))
  Assert.False(sim.Done(seconds 10000.0))
  Assert.Equal(0.5, sim.Velocity(TimeSpan.Zero), 12)
  Assert.Equal(0.5, sim.Velocity(seconds 9.5), 12)

  Assert.Equal(0.0, sim.Position(TimeSpan.Zero), 12)
  Assert.Equal(0.25, sim.Position(seconds 0.5), 12)
  Assert.Equal(0.5, sim.Position(seconds 1.0), 12)
  Assert.Equal(0.0, sim.Position(seconds 2.0), 12)
  Assert.Equal(0.75, sim.Position(seconds 5.5), 12)
  Assert.Equal(0.75, sim.Position(seconds -0.5), 12)

  for sample in [| -10.0; -1e-17; -0.001; 0.0; 1.999999; 2.0; 100.0 |] do
    let p = sim.Position(seconds sample)
    Assert.True(p >= 0.0 && p < 1.0)

[<Fact>]
let ``Simulation Position and Velocity allocate nothing``() =
  let bezier =
    CubicBezierSimulation.create {
      DurationSeconds = 0.5
      FromValue = 10.0
      ToValue = 110.0
      X1 = 0.1
      Y1 = 0.9
      X2 = 0.2
      Y2 = 1.0
    }

  let exponential =
    ExponentialEaseSimulation.create {
      DurationSeconds = 0.15
      FromValue = 130.0
      ToValue = 0.0
      Exponent = 6.0
    }

  let periodic = PeriodicSimulation.create 2.0
  let samples = 10000
  let mutable acc = 0.0

  // One pass first, so that the measurement sees no first-call work.
  for i in 0 .. samples - 1 do
    let elapsed = seconds(float i * 5e-5)

    acc <-
      acc
      + bezier.Position elapsed
      + exponential.Position elapsed
      + periodic.Position elapsed

  let before = GC.GetAllocatedBytesForCurrentThread()

  for i in 0 .. samples - 1 do
    let elapsed = seconds(float i * 5e-5)
    acc <- acc + bezier.Position elapsed
    acc <- acc + bezier.Velocity elapsed
    acc <- acc + exponential.Position elapsed
    acc <- acc + exponential.Velocity elapsed
    acc <- acc + periodic.Position elapsed
    acc <- acc + periodic.Velocity elapsed

  let allocated = GC.GetAllocatedBytesForCurrentThread() - before
  Assert.True(acc <> 0.0)
  Assert.Equal(0L, allocated)

[<Fact>]
let ``MetroMotion presets stagger delays and ReducedMotion work correctly``() =
  // Pre-cached specs expose expected durations.
  let checkDuration
    (spec: Func<float, float, float, Simulation>, expectedMs: float)
    =
    let sim = spec.Invoke(0.0, 1.0, 0.0)
    let expected = TimeSpan.FromMilliseconds expectedMs
    Assert.False(sim.Done(expected - TimeSpan.FromMilliseconds 1.0))
    Assert.True(sim.Done expected)

  checkDuration(MetroMotion.fast, 167.0)
  checkDuration(MetroMotion.normal, 250.0)
  checkDuration(MetroMotion.slow, 333.0)
  checkDuration(MetroMotion.turnstileIn, 500.0)
  checkDuration(MetroMotion.turnstileOut, 400.0)
  checkDuration(MetroMotion.continuum, 150.0)

  // Stagger delays clamp negative indices, match 0..9, and extend smoothly.
  Assert.Equal(0.0, MetroMotion.staggerDelayMs -5)
  Assert.Equal(0.0, MetroMotion.staggerDelayMs -1)

  // ReducedMotion returns a cached zero-duration tween.
  let normalTheme = makeTheme false
  let reducedTheme = makeTheme true

  Assert.Same(
    MetroMotion.normal,
    MetroMotion.forTheme(normalTheme, MetroMotion.normal)
  )

  let reduced1 = MetroMotion.forTheme(reducedTheme, MetroMotion.normal)
  let reduced2 = MetroMotion.forTheme(reducedTheme, MetroMotion.slow)
  Assert.Same(reduced1, reduced2)

  let instantSim = reduced1.Invoke(0.0, 42.0, 0.0)
  Assert.True(instantSim.Done(TimeSpan.Zero))
  Assert.Equal(42.0, instantSim.Position(TimeSpan.Zero))


[<Fact>]
let ``Continuum measures the enter delta between two elements``() =
  Assert.Equal(130.0, Continuum.defaultEnterDelta.OffsetX)
  Assert.Equal(-70.0, Continuum.defaultEnterDelta.OffsetY)
  Assert.Equal(225.0, Continuum.defaultExitDelta.OffsetX)
  Assert.Equal(73.0, Continuum.defaultExitDelta.OffsetY)

  let origin = ElementRect(X = 180.0, Y = 50.0, Width = 120.0, Height = 32.0)
  let dest = ElementRect(X = 50.0, Y = 120.0, Width = 260.0, Height = 56.0)
  let measured = Continuum.measureDelta(origin, dest)
  Assert.Equal(130.0, measured.OffsetX)
  Assert.Equal(-70.0, measured.OffsetY)

[<Fact>]
let ``MetroFallbackMotion turnstile2D and swivel2D hit identity and opacity``
  ()
  =
  let identity = Transform()

  let struct (tEnterStart, oEnterStart) =
    MetroFallbackMotion.turnstile2D(0.0, true)

  Assert.Equal(0.0, oEnterStart, 6)
  Assert.True(tEnterStart.ScaleX < 1.0)
  Assert.True(tEnterStart.TranslateX.Magnitude > 0.0)

  let struct (tEnterEnd, oEnterEnd) = MetroFallbackMotion.turnstile2D(1.0, true)
  Assert.Equal(identity, tEnterEnd)
  Assert.Equal(1.0, oEnterEnd, 6)

  let struct (tExitStart, oExitStart) =
    MetroFallbackMotion.turnstile2D(0.0, false)

  Assert.Equal(identity, tExitStart)
  Assert.Equal(1.0, oExitStart, 6)

  let struct (tExitEnd, oExitEnd) = MetroFallbackMotion.turnstile2D(1.0, false)
  Assert.Equal(0.0, oExitEnd, 6)
  Assert.True(tExitEnd.ScaleX < 1.0)
  Assert.True(tExitEnd.TranslateX.Magnitude < 0.0)

  let struct (sEnterStart, soEnterStart) =
    MetroFallbackMotion.swivel2D(0.0, true)

  Assert.Equal(0.0, soEnterStart, 6)
  Assert.True(sEnterStart.ScaleY < 1.0 && sEnterStart.ScaleY > 0.0)
  Assert.True(sEnterStart.TranslateY.Magnitude < 0.0)

  let struct (sEnterEnd, soEnterEnd) = MetroFallbackMotion.swivel2D(1.0, true)
  Assert.Equal(identity, sEnterEnd)
  Assert.Equal(1.0, soEnterEnd, 6)

  let struct (sExitStart, soExitStart) =
    MetroFallbackMotion.swivel2D(0.0, false)

  Assert.Equal(identity, sExitStart)
  Assert.Equal(1.0, soExitStart, 6)

  let struct (sExitEnd, soExitEnd) = MetroFallbackMotion.swivel2D(1.0, false)
  Assert.Equal(0.0, soExitEnd, 6)
  Assert.True(sExitEnd.ScaleY < 1.0 && sExitEnd.ScaleY > 0.0)
  Assert.True(sExitEnd.TranslateY.Magnitude > 0.0)

  // Out-of-range and NaN inputs clamp safely.
  let struct (tNaN, oNaN) = MetroFallbackMotion.turnstile2D(Double.NaN, true)
  Assert.Equal(tEnterStart, tNaN)
  Assert.Equal(0.0, oNaN, 6)

  let struct (sOver, soOver) = MetroFallbackMotion.swivel2D(2.5, true)
  Assert.Equal(identity, sOver)
  Assert.Equal(1.0, soOver, 6)

[<Fact>]
let ``MetroPerspective packs params clamps ranges and falls back cleanly``() =
  Assert.Equal("Shaders/metro_perspective.slang", MetroPerspective.shaderName)

  let struct (v0Id, v1Id) =
    MetroPerspective.toParameterVectors MetroPerspective.identity

  Assert.Equal(Vector4(0.0f, 0.0f, 2.0f, 0.5f), v0Id)
  Assert.Equal(Vector4(0.5f, 1.0f, 0.0f, 0.0f), v1Id)

  let tiStart = MetroPerspective.turnstileIn 0.0
  let tiEnd = MetroPerspective.turnstileIn 1.0
  Assert.Equal(10.0f, tiStart.AngleYDeg, 4)
  Assert.Equal(0.0f, tiStart.Opacity, 4)
  Assert.Equal(0.0f, tiEnd.AngleYDeg, 4)
  Assert.Equal(1.0f, tiEnd.Opacity, 4)
  Assert.Equal(0.0f, tiEnd.EdgeFeather, 4)

  let toStart = MetroPerspective.turnstileOut 0.0
  let toEnd = MetroPerspective.turnstileOut 1.0
  Assert.Equal(0.0f, toStart.AngleYDeg, 4)
  Assert.Equal(1.0f, toStart.Opacity, 4)
  Assert.Equal(-15.0f, toEnd.AngleYDeg, 4)
  Assert.Equal(0.0f, toEnd.Opacity, 4)

  let swInStart = MetroPerspective.dialogSwivel(0.0, true)
  let swInEnd = MetroPerspective.dialogSwivel(1.0, true)
  let swOutEnd = MetroPerspective.dialogSwivel(1.0, false)
  Assert.Equal(90.0f, swInStart.AngleXDeg, 4)
  Assert.Equal(0.0f, swInStart.Opacity, 4)
  Assert.Equal(0.0f, swInEnd.AngleXDeg, 4)
  Assert.Equal(1.0f, swInEnd.Opacity, 4)
  Assert.Equal(90.0f, swOutEnd.AngleXDeg, 4)
  Assert.Equal(0.0f, swOutEnd.Opacity, 4)

  let struct (v0Sw, v1Sw) = MetroPerspective.toParameterVectors swInStart
  Assert.Equal(float32(Math.PI * 0.5), v0Sw.X, 5)
  Assert.Equal(0.0f, v0Sw.Y, 5)
  Assert.Equal(0.0f, v1Sw.Y, 5)

  let flipped = MetroPerspective.flipTile 180.0
  let struct (v0Flip, _) = MetroPerspective.toParameterVectors flipped
  Assert.Equal(float32 Math.PI, v0Flip.Y, 5)

  let flatTilt = MetroPerspective.pressTilt(0.0, 0.0, 8.0)
  Assert.Equal(0.0f, flatTilt.AngleXDeg, 4)
  Assert.Equal(0.0f, flatTilt.AngleYDeg, 4)
  Assert.Equal(0.0f, flatTilt.EdgeFeather, 4)

  let cornerTilt = MetroPerspective.pressTilt(2.0, -3.0, 6.0)
  Assert.Equal(6.0f, cornerTilt.AngleXDeg, 4)
  Assert.Equal(6.0f, cornerTilt.AngleYDeg, 4)

  // Non-finite and out-of-range values clamp to safe finite shader inputs.
  let wild: MetroPerspectiveParams = {
    AngleXDeg = Single.NaN
    AngleYDeg = 999.0f
    PerspectiveNormalized = -5.0f
    PivotX = -2.0f
    PivotY = 4.0f
    Opacity = 3.0f
    BackfaceDim = Single.PositiveInfinity
    EdgeFeather = 5.0f
  }

  let struct (v0Wild, v1Wild) = MetroPerspective.toParameterVectors wild
  Assert.Equal(0.0f, v0Wild.X, 5)
  Assert.Equal(float32(2.0 * Math.PI), v0Wild.Y, 5)
  Assert.Equal(0.25f, v0Wild.Z, 5)
  Assert.Equal(0.0f, v0Wild.W, 5)
  Assert.Equal(1.0f, v1Wild.X, 5)
  Assert.Equal(1.0f, v1Wild.Y, 5)
  Assert.Equal(0.0f, v1Wild.Z, 5)
  Assert.Equal(0.5f, v1Wild.W, 5)

  // The FunGoo.Metro build embeds the compiled Slang shader. The default
  // shader loads and accepts both packed parameter slots.
  Assert.True MetroPerspective.isEmbeddedShaderAvailable
  let embedded = MetroPerspective.tryCreateDefault()
  Assert.True(embedded.IsSome)

  embedded
  |> ValueOption.iter(fun effect ->
    MetroPerspective.applyParams(effect, tiStart)
    let struct (v0, v1) = MetroPerspective.toParameterVectors tiStart
    Assert.Equal(v0, effect.GetParameter 0)
    Assert.Equal(v1, effect.GetParameter 1))

  // Missing shader sources return ValueNone instead of throwing.
  Assert.True(
    (MetroPerspective.tryCreateFromAssembly typeof<int>.Assembly).IsNone
  )

  Assert.True((MetroPerspective.tryCreateFromAssembly null).IsNone)

  Assert.True(
    (MetroPerspective.tryCreateFromFile "/nonexistent/metro_perspective.gsp")
      .IsNone
  )

  Assert.True((MetroPerspective.tryCreateFromFile "").IsNone)

  // The embedded compiled bundle bytes load through Shader.FromBytes and
  // through a compiled .gsp file, and both accept the packed parameters.
  let bundle = embeddedShaderBundle()
  let fromBytes = Shader.FromBytes bundle
  MetroPerspective.applyParams(fromBytes, tiStart)
  let struct (v0Bytes, v1Bytes) = MetroPerspective.toParameterVectors tiStart
  Assert.Equal(v0Bytes, fromBytes.GetParameter 0)
  Assert.Equal(v1Bytes, fromBytes.GetParameter 1)

  let tempPath =
    Path.Combine(
      Path.GetTempPath(),
      $"metro-perspective-test-{Guid.NewGuid():N}.gsp"
    )

  try
    File.WriteAllBytes(tempPath, bundle)
    let loaded = MetroPerspective.tryCreateFromFile tempPath
    Assert.True(loaded.IsSome)

    loaded
    |> ValueOption.iter(fun effect ->
      MetroPerspective.applyParams(effect, tiStart)
      Assert.Equal(v0Bytes, effect.GetParameter 0)
      Assert.Equal(v1Bytes, effect.GetParameter 1))

    Assert.True(
      (MetroPerspective.tryCreateFromFile(tempPath + ".missing")).IsNone
    )
  finally
    if File.Exists tempPath then
      File.Delete tempPath

[<Fact>]
let ``MetroPerspective shader parameter and data slots retain publications``() =
  let effect =
    match MetroPerspective.tryCreateDefault() with
    | ValueSome shader -> shader
    | ValueNone -> failwith "Expected the embedded Metro perspective shader."

  let p = MetroPerspective.pressTilt(0.5, -0.5, 8.0)
  MetroPerspective.applyParams(effect, p)
  let struct (v0, v1) = MetroPerspective.toParameterVectors p
  Assert.Equal(v0, effect.GetParameter 0)
  Assert.Equal(v1, effect.GetParameter 1)

  // The scalar overload updates one parameter slot.
  Assert.True(effect.SetParameter(3, 1.0, 2.0, 3.0, 4.0))
  Assert.Equal(Vector4(1.0f, 2.0f, 3.0f, 4.0f), effect.GetParameter 3)

  // Binding bytes keeps a retained data source at the slot.
  let initial = Array.init 16 (fun index -> byte index)
  Assert.True(effect.SetData(0, initial))
  let data = effect.GetData 0
  Assert.NotNull data
  Assert.Equal(initial.Length, data.ByteLength)

  let version = data.ContentVersion
  data.Publish(Array.init 16 (fun index -> byte(255 - index)))
  Assert.True(data.ContentVersion > version)
  Assert.Equal(initial.Length, data.ByteLength)

  use standalone = new ShaderData(Array.init 8 (fun index -> byte index))
  Assert.Equal(8, standalone.ByteLength)
  let standaloneVersion = standalone.ContentVersion
  standalone.Publish(Array.init 8 (fun index -> byte(255 - index)))
  Assert.True(standalone.ContentVersion > standaloneVersion)
  standalone.Dispose()
  Assert.True standalone.IsDisposed

[<Fact>]
let ``Hot-path perspective packing and 2D fallbacks allocate zero bytes``() =
  let effect =
    match MetroPerspective.tryCreateDefault() with
    | ValueSome shader -> shader
    | ValueNone -> failwith "Expected the embedded Metro perspective shader."

  let mutable acc = 0.0

  // Warm up JIT and static initializers before measuring allocations.
  // Goo 0.34 Shader.SetParameter allocates about 152 bytes per call in its own
  // retained parameter update. This test covers Metro packing and its 2D
  // fallback maths; applyParams runs only in the warm-up.
  for i = 0 to 15 do
    let progress = float i / 15.0
    let p = MetroPerspective.turnstileIn progress
    let struct (v0, v1) = MetroPerspective.toParameterVectors p
    MetroPerspective.applyParams(effect, p)
    let struct (t1, o1) = MetroFallbackMotion.turnstile2D(progress, true)
    let struct (t2, o2) = MetroFallbackMotion.swivel2D(progress, false)
    acc <- acc + float v0.Y + float v1.Y + t1.ScaleX + o1 + t2.ScaleY + o2

  let before = GC.GetAllocatedBytesForCurrentThread()

  for i = 0 to 9999 do
    let progress = float(i % 100) / 100.0
    let p = MetroPerspective.turnstileIn progress
    let struct (v0, v1) = MetroPerspective.toParameterVectors p
    let struct (t1, o1) = MetroFallbackMotion.turnstile2D(progress, true)
    let struct (t2, o2) = MetroFallbackMotion.swivel2D(progress, false)
    acc <- acc + float v0.Y + float v1.Y + t1.ScaleX + o1 + t2.ScaleY + o2

  let allocated = GC.GetAllocatedBytesForCurrentThread() - before
  Assert.True(acc > 0.0)
  Assert.Equal(0L, allocated)
