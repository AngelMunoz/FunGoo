module FunGoo.Metro.Tests.TiltAndAnimatedOverlaysTests

open System
open Xunit
open Goo
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let darkConfig = {
  MetroConfig.defaultConfig with
      Mode = MetroMode.Dark
      Accent = MetroAccentKind.Blue
}


let pointerAt(x: float, y: float) : PointerEvent = pointerEvent(x, y)

[<Fact>]
let ``MetroTilt normalizedOffset and fallbackOffset clamp and handle empty bounds``
  ()
  =
  let box = ElementRect(X = 0.0, Y = 0.0, Width = 200.0, Height = 100.0)

  let struct (cx, cy) =
    MetroTilt.normalizedOffset(Point(X = 100.0, Y = 50.0), box)

  Assert.Equal(0.0, cx, 6)
  Assert.Equal(0.0, cy, 6)

  let struct (tlx, tly) =
    MetroTilt.normalizedOffset(Point(X = 0.0, Y = 0.0), box)

  Assert.Equal(-1.0, tlx, 6)
  Assert.Equal(-1.0, tly, 6)

  let struct (brx, bry) =
    MetroTilt.normalizedOffset(Point(X = 250.0, Y = 150.0), box)

  Assert.Equal(1.0, brx, 6)
  Assert.Equal(1.0, bry, 6)

  let empty = ElementRect(X = 0.0, Y = 0.0, Width = 0.0, Height = 0.0)

  let struct (ex, ey) =
    MetroTilt.normalizedOffset(Point(X = 50.0, Y = 50.0), empty)

  Assert.Equal(0.0, ex, 6)
  Assert.Equal(0.0, ey, 6)

  let offset = MetroTilt.fallbackOffset(0.5, -1.0, 6.0)
  Assert.Equal(3.0, offset.X, 6)
  Assert.Equal(-6.0, offset.Y, 6)

[<Fact>]
let ``Tilt and dialog transition simulations run for their full Metro durations``
  ()
  =
  let assertDuration
    (spec: Func<float, float, float, Simulation>, expectedMs: float)
    =
    let sim = spec.Invoke(0.0, 1.0, 0.0)
    let half = TimeSpan.FromMilliseconds(expectedMs * 0.5)
    let full = TimeSpan.FromMilliseconds expectedMs
    Assert.False(sim.Done TimeSpan.Zero)
    Assert.False(sim.Done half)
    let mid = sim.Position half
    Assert.True(mid > 0.0 && mid < 1.0, $"Expected mid in (0, 1), got {mid}.")
    Assert.True(sim.Done full)
    Assert.Equal(1.0, sim.Position full, 6)

  assertDuration(MetroTilt.pressSpec, 100.0)
  assertDuration(MetroTilt.releaseSpec, 167.0)
  assertDuration(MetroContentDialog.transitionSpec, 280.0)

[<Fact>]
let ``MetroTiltCell wraps the child, exposes press handlers and passes the child click``
  ()
  =
  use host = createHost(400, 300)
  let mutable clicks = 0

  // The host keeps the cell and mounts it with the input of each build.
  let tiltCell = MetroTilt.create()

  let root =
    CaptureCell.create(fun () ->
      let child =
        MetroIconicTile.build((fun () -> clicks <- clicks + 1), "Mail", "mail")

      Container(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Start
      )
        .Children(
          [|
            Cell.Mount(
              MetroTilt.defaults child,
              Func<_>(fun () -> tiltCell),
              "tilt-2d"
            )

          |]
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable wrapper: Container = null
  root.DuringBuild(host, fun () -> wrapper <- tiltCell.View :?> Container)

  // The view holds the child only, and it takes pointer presses.
  Assert.Equal(1, childCount wrapper)
  Assert.NotNull(wrapper.OnPointerDown)
  Assert.NotNull(wrapper.OnPointerUp)

  // A press and a release do not click the child.
  wrapper.OnPointerDown.Invoke(pointerAt(152.0, 152.0))
  pumpFrames(host, 1)
  wrapper.OnPointerUp.Invoke(pointerAt(152.0, 152.0))
  pumpFrames(host, 1)
  Assert.Equal(0, clicks)

  // The click of the child reaches the host.
  (childAt(wrapper, 0) :?> Button).OnClick.Invoke()
  Assert.Equal(1, clicks)

  // Under reduced motion, the view still takes presses and does not click.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 2)

  let mutable reduced: Container = null
  root.DuringBuild(host, fun () -> reduced <- tiltCell.View :?> Container)
  Assert.NotNull(reduced.OnPointerDown)
  reduced.OnPointerDown.Invoke(pointerAt(10.0, 10.0))
  pumpFrames(host, 1)
  reduced.OnPointerUp.Invoke(pointerAt(10.0, 10.0))
  pumpFrames(host, 1)
  Assert.Equal(1, clicks)

[<Fact>]
let ``MetroLiveTileCell takes a press and rebuilds host on click``() =
  use host = createHost(600, 400)
  let mutable clicks = 0
  let mutable hostBuilds = 0

  let faces = [|
    {
      Title = "Mail"
      Subtitle = ValueSome "3 unread"
      Metric = ValueSome "3"
      AccentOverride = ValueNone
    }
  |]

  // The host keeps the cell and mounts it with the input of each build.
  let tile = MetroLiveTile.create(fun () -> clicks <- clicks + 1)

  let root =
    CaptureCell.create(fun () ->
      hostBuilds <- hostBuilds + 1

      Container(FlexDirection = FlexDirection.Row, Gap = Length.Px 16.0)
        .Children(
          [|
            Cell.Mount(
              MetroLiveTile.defaults faces,
              Func<_>(fun () -> tile),
              "live"
            )

          |]
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tileButton: Button = null

  root.DuringBuild(host, fun () -> tileButton <- tile.View :?> Button)

  // The tile is a button that takes a press.
  Assert.NotNull(tileButton.OnPointerDown)
  tileButton.OnPointerDown.Invoke(pointerAt(10.0, 10.0))
  pumpFrames(host, 1)
  Assert.Equal(0, clicks)

  // Clicking delivers the callback to the host and rebuilds the host.
  let buildsBefore = hostBuilds
  tileButton.OnClick.Invoke()
  pumpFrames(host, 1)
  Assert.Equal(1, clicks)
  Assert.Equal(buildsBefore + 1, hostBuilds)

[<Fact>]
let ``MetroSettingsFlyoutCell shows and hides and delivers dismiss to host``() =
  use host = createHost(900, 600)
  let mutable isOpen = false
  let mutable dismisses = 0
  let mutable hostBuilds = 0
  // The host keeps the cell and mounts it with the input of each build.
  let flyout =
    MetroSettingsFlyout.createCell(
      (fun () ->
        dismisses <- dismisses + 1
        isOpen <- false),
      fun () -> MetroText.body "Theme controls"
    )

  let root =
    CaptureCell.create(fun () ->
      hostBuilds <- hostBuilds + 1

      Cell.Mount(
        MetroSettingsFlyout.defaults("Settings", isOpen),
        Func<_>(fun () -> flyout),
        "test-flyout"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.False(flyout.IsVisible)

  // Open shows the flyout.
  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.True(flyout.IsVisible)

  // Dismiss through Portal.OnDismiss rebuilds host without Rebuild() in handler.
  let mutable portal: Portal = null
  root.DuringBuild(host, fun () -> portal <- flyout.View :?> Portal)
  let buildsBefore = hostBuilds
  portal.OnDismiss.Invoke(PopupDismissReason.Escape)
  pumpFrames(host, 2)

  Assert.Equal(1, dismisses)
  Assert.False(isOpen)
  Assert.Equal(buildsBefore + 1, hostBuilds)
  Assert.True(flyout.IsVisible)

  // Reduced motion closes immediately with no lingering visibility.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 2)
  Assert.False(flyout.IsVisible)

[<Fact>]
let ``MetroContentDialogCell opens with the embedded perspective shader and delivers actions to host``
  ()
  =
  use host = createHost(900, 600)
  let mutable isOpen = false
  let mutable hostBuilds = 0
  let mutable lastAction: MetroContentDialogAction voption = ValueNone

  // The host keeps the cell and mounts it with the input of each build.
  let dialog =
    MetroContentDialog.createCell(
      (fun action ->
        lastAction <- ValueSome action
        isOpen <- false),
      fun () -> MetroText.body "2D body"
    )

  let root =
    CaptureCell.create(fun () ->
      hostBuilds <- hostBuilds + 1

      Container(Width = Length.Percent 100.0, Height = Length.Percent 100.0)
        .Children(
          [|
            Cell.Mount(
              {
                MetroContentDialog.defaults("2D Dialog", isOpen) with
                    PrimaryText = ValueSome "OK"
              },
              Func<_>(fun () -> dialog),
              "dlg-2d"
            )

          |]
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.Equal(MetroTiltMode.Perspective3D, dialog.Mode)
  Assert.False(dialog.IsVisible)

  // Open the dialog: the embedded shader attaches while the swivel runs.
  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.True(dialog.IsVisible)
  Assert.True(dialog.IsShaderAttached)

  // Activating the primary action rebuilds the host without Rebuild() in
  // the handler.
  let buildsBefore = hostBuilds
  dialog.Handle MetroContentDialogAction.Primary
  pumpFrames(host, 2)

  Assert.Equal(ValueSome MetroContentDialogAction.Primary, lastAction)
  Assert.False(isOpen)
  Assert.Equal(buildsBefore + 1, hostBuilds)

  // Dismissing the dialog through Portal.OnDismiss also rebuilds the host.
  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  let mutable portal: Portal = null
  root.DuringBuild(host, fun () -> portal <- dialog.View :?> Portal)
  let buildsBeforeDismiss = hostBuilds
  portal.OnDismiss.Invoke(PopupDismissReason.Escape)
  pumpFrames(host, 2)
  Assert.Equal(ValueSome MetroContentDialogAction.Dismiss, lastAction)
  Assert.False(isOpen)
  Assert.Equal(buildsBeforeDismiss + 1, hostBuilds)

  // Reduced motion snaps the dialog closed immediately.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.False(dialog.IsVisible)

[<Fact>]
let ``MetroTilt keeps the child click per tile and removes handlers for a disabled child``
  ()
  =
  use host = createHost(900, 600)
  let mutable tapCount = 0
  // The host keeps each cell and mounts it with the input of each build.
  let photosCell = MetroTilt.create()
  let settingsCell = MetroTilt.create()
  let disabledCell = MetroTilt.create()

  let root =
    CaptureCell.create(fun () ->
      Container(FlexDirection = FlexDirection.Row, Gap = Length.Px 8.0)
        .Children(
          Cell.Mount(
            MetroTilt.defaults(
              MetroIconicTile.build(
                (fun () -> tapCount <- tapCount + 1),
                "Photos",
                "photo",
                ?size = ValueSome MetroTileSize.Small,
                ?accentOverride = ValueSome(Color.Rgb(162, 0, 255))
              )
            ),
            Func<_>(fun () -> photosCell),
            "iso-photos"
          ),
          Cell.Mount(
            MetroTilt.defaults(
              MetroIconicTile.build(
                (fun () -> tapCount <- tapCount + 1),
                "Settings",
                "settings",
                ?size = ValueSome MetroTileSize.Small,
                ?accentOverride = ValueSome(Color.Rgb(100, 118, 135))
              )
            ),
            Func<_>(fun () -> settingsCell),
            "iso-settings"
          ),
          Cell.Mount(
            MetroTilt.defaults(
              MetroButton.build(ignore, "Disabled", ?disabled = ValueSome true)
            ),
            Func<_>(fun () -> disabledCell),
            "iso-disabled"
          )
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable photosWrap: Container = null
  let mutable settingsWrap: Container = null
  let mutable disabledWrap: Container = null

  root.DuringBuild(
    host,
    fun () ->
      photosWrap <- photosCell.View :?> Container
      settingsWrap <- settingsCell.View :?> Container
      disabledWrap <- disabledCell.View :?> Container
  )

  // A click on each tile reaches the host. The other tile does not react.
  (childAt(photosWrap, 0) :?> Button).OnClick.Invoke()
  (childAt(settingsWrap, 0) :?> Button).OnClick.Invoke()
  Assert.Equal(2, tapCount)

  // Wrapping a disabled MetroButton removes the pointer handlers.
  Assert.Null(disabledWrap.OnPointerDown)
  Assert.Null(disabledWrap.OnPointerUp)

[<Fact>]
let ``ReducedMotion tooltip still waits for DelayMs before showing``() =
  use host = createHost(500, 400)

  // The host keeps the cell and mounts it with the input of each build.
  let tip = MetroTooltip.create()

  let input = {
    MetroTooltip.defaults(Container(), "Delayed tip") with
        DelayMs = 300.0
  }

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input, Func<_>(fun () -> tip), "tip"))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 2)

  Assert.False(tip.IsVisible)

  let mutable target: Container = null

  root.DuringBuild(
    host,
    fun () ->
      match findBlobByKey(tip.View, "metro-tooltip-target") with
      | ValueSome blob -> target <- blob :?> Container
      | ValueNone -> failwith "Expected tooltip target."
  )

  target.OnPointerEnter.Invoke(pointerAt(4.0, 4.0))
  root.RebuildCell()
  tip.RebuildCell()
  pumpFrames(host, 2)

  // The hover delay still gates the show under reduced motion.
  Assert.False(tip.IsVisible)

  // A window timer uses the wall clock, thus the test waits in real time for
  // more than the delay. The next frames run the timer action.
  System.Threading.Thread.Sleep(400)
  pumpFrames(host, 3)
  Assert.True(tip.IsVisible)

[<Fact>]
let ``MetroContentDialog reopen mid-close stays visible``() =
  use host = createHost(900, 600)
  let mutable isOpen = false

  // The host keeps the cell and mounts it with the input of each build.
  let dialog =
    MetroContentDialog.createCell(
      (fun _ -> isOpen <- false),
      fun () -> MetroText.body "2D body"
    )

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroContentDialog.defaults("2D Dialog", isOpen),
        Func<_>(fun () -> dialog),
        "dlg-2d-reopen"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let dlg = dialog
  Assert.False(dlg.IsVisible)

  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 25)

  // The headless host has no presentation target, so its animation clock does not advance.
  // The embedded 3D shader therefore remains attached in this harness.
  Assert.True(dlg.IsVisible)
  Assert.Equal(MetroTiltMode.Perspective3D, dlg.Mode)
  Assert.True(dlg.IsShaderAttached)

  // Start closing, then reopen mid-close while the dialog is still visible.
  isOpen <- false
  root.RebuildCell()
  pumpFrames(host, 10)
  Assert.True(dlg.IsVisible)
  Assert.True(dlg.IsShaderAttached)

  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 1)
  Assert.True(dlg.IsVisible)
  Assert.True(dlg.IsShaderAttached)
