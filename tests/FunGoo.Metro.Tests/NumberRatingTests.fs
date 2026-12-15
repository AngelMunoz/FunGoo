module FunGoo.Metro.Tests.NumberRatingTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

/// Mounts `build` in a headless window and returns the built tree.
let private mountInWindow(build: unit -> Blob) : Blob =
  let root = CaptureCell.create(build)

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)
  root.Captured

[<Fact>]
let ``MetroNumberBox maps props with spin buttons and mounts``() =
  let changes = ResizeArray<float>()
  let onChange = changes.Add

  let props = {
    MetroNumberBox.defaults 12.5 with
        Minimum = ValueSome 0.0
        Maximum = ValueSome 100.0
        Step = ValueSome 0.5
        Label = ValueSome "Quantity"
        Width = ValueSome(Length.Px 160.0)
  }

  let input = MetroNumberBox.toInput(props, onChange)
  Assert.Equal(12.5, input.Value)
  Assert.Equal(Nullable 0.0, input.Minimum)
  Assert.Equal(Nullable 100.0, input.Maximum)
  Assert.Equal(Nullable 0.5, input.Step)
  Assert.Equal("Quantity", input.Label)
  Assert.Equal(Nullable true, input.ShowSpinButtons)
  Assert.Equal(Nullable(Length.Px 160.0), input.Width)
  Assert.False(input.Disabled)
  Assert.False(input.ReadOnly)

  input.OnChange.Invoke(13.0)
  assertListEqual([ 13.0 ], List.ofSeq changes)

  // Defaults leave the bounds and the step open, and always show the spin
  // buttons.
  let defaults = MetroNumberBox.toInput(MetroNumberBox.defaults 1.0, onChange)

  Assert.True(defaults.Minimum = Nullable())
  Assert.True(defaults.Maximum = Nullable())
  Assert.True(defaults.Step = Nullable())
  Assert.Null(defaults.Label)
  Assert.Equal(Nullable true, defaults.ShowSpinButtons)

  // Disabled and read-only pass through.
  let locked =
    MetroNumberBox.toInput(
      {
        props with
            Disabled = true
            ReadOnly = true
      },
      onChange
    )

  Assert.True(locked.Disabled)
  Assert.True(locked.ReadOnly)

  // The cell mounts the widget under a key. A second mount of the same
  // cell in one build builds without an error.
  let numberCell = MetroNumberBox.create(changes.Add)

  Assert.NotNull(
    mountInWindow(fun () ->
      Cell.Mount(
        props,
        Func<MetroNumberBoxCell>(fun () -> numberCell),
        "number-again"
      )
      |> ignore

      Cell.Mount(
        props,
        Func<MetroNumberBoxCell>(fun () -> numberCell),
        "number"
      ))
  )

[<Fact>]
let ``MetroRating maps props and mounts``() =
  let changes = ResizeArray<float>()
  let onChange = changes.Add

  let props = {
    MetroRating.defaults 3.0 with
        Maximum = 4
        Step = 0.5
        AccessibilityName = ValueSome "Rate this app"
  }

  let input = MetroRating.toInput(props, onChange)
  Assert.Equal(3.0, input.Value)
  Assert.Equal(Nullable 4, input.Maximum)
  Assert.Equal(Nullable 0.5, input.Step)
  Assert.Equal("Rate this app", input.AccessibilityName)
  Assert.False(input.ReadOnly)
  Assert.False(input.Disabled)

  input.OnChange.Invoke(4.0)
  assertListEqual([ 4.0 ], List.ofSeq changes)

  // Defaults: five stars and a step of one.
  let defaults = MetroRating.toInput(MetroRating.defaults 0.0, onChange)
  Assert.Equal(0.0, defaults.Value)
  Assert.Equal(Nullable 5, defaults.Maximum)
  Assert.Equal(Nullable 1.0, defaults.Step)
  Assert.Null(defaults.AccessibilityName)

  // A highest rating below 1 and a step that is not positive use the widget
  // defaults.
  let invalid =
    MetroRating.toInput(
      {
        props with
            Maximum = 0
            Step = Double.NaN
      },
      onChange
    )

  Assert.True(invalid.Maximum = Nullable())
  Assert.True(invalid.Step = Nullable())

  let readOnly =
    MetroRating.toInput(
      {
        props with
            ReadOnly = true
            Disabled = true
      },
      onChange
    )

  Assert.True(readOnly.ReadOnly)
  Assert.True(readOnly.Disabled)

  // The cell mounts the widget under a key. A second mount of the same
  // cell in one build builds without an error.
  let ratingCell = MetroRating.create(changes.Add)

  Assert.NotNull(
    mountInWindow(fun () ->
      Cell.Mount(
        props,
        Func<MetroRatingCell>(fun () -> ratingCell),
        "rating-again"
      )
      |> ignore

      Cell.Mount(props, Func<MetroRatingCell>(fun () -> ratingCell), "rating"))
  )

/// A real pointer click at a laid-out window position.
let private clickAt(window: Window, x: float, y: float) : unit =
  window.PlatformInput.PointerPress(
    1L,
    PointerDevice.Mouse,
    x,
    y,
    PointerButton.Primary,
    KeyModifiers.None,
    1.0f
  )

  window.PlatformInput.PointerRelease(
    1L,
    PointerDevice.Mouse,
    x,
    y,
    PointerButton.Primary,
    KeyModifiers.None,
    1.0f
  )

[<Fact>]
let ``MetroNumberBoxCell change rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable current = 10.0

  let cell = MetroNumberBox.create(fun value -> current <- value)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroNumberBox.defaults 10.0,
        Func<_>(fun () -> cell),
        "number"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The increase spin button is the top half of the 26-wide spin column at
  // the right edge of the 160-wide, 36-high frame.
  let buildsBefore = root.Builds
  clickAt(window, 147.0, 9.0)
  pumpFrames(host, 2)

  Assert.Equal(11.0, current)
  Assert.Equal(buildsBefore + 1, root.Builds)

[<Fact>]
let ``MetroNumberBox fractional steps land on exact values``() =
  use host = createHost(800, 600)
  let mutable current = 0.1
  let changes = ResizeArray<float>()

  let cell =
    MetroNumberBox.create(fun value ->
      current <- value
      changes.Add value)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroNumberBox.defaults current with
              Step = ValueSome 0.1
        },
        Func<_>(fun () -> cell),
        "number"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  for _ = 1 to 8 do
    clickAt(window, 147.0, 9.0)
    pumpFrames(host, 2)

  // Float addition gives 0.30000000000000004 and 0.7999999999999999 here.
  Assert.Equal<float>([ 0.2; 0.3; 0.4; 0.5; 0.6; 0.7; 0.8; 0.9 ], changes)

  for _ = 1 to 9 do
    clickAt(window, 147.0, 27.0)
    pumpFrames(host, 2)

  Assert.Equal(0.0, current)

[<Fact>]
let ``MetroRatingCell change rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable current = 0.0

  let cell = MetroRating.create(fun value -> current <- value)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(MetroRating.defaults 0.0, Func<_>(fun () -> cell), "rating"))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The third star sits in the middle of the 160-wide row of five stars.
  let buildsBefore = root.Builds
  clickAt(window, 80.0, 16.0)
  pumpFrames(host, 2)

  Assert.Equal(3.0, current)
  Assert.Equal(buildsBefore + 1, root.Builds)
