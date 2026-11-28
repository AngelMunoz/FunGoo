module FunGoo.Metro.Tests.TiltAndAnimatedOverlaysTests

open System
open System.IO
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

let writeMinimalEffectBytes() : byte array =
  use ms = new MemoryStream()
  use bw = new BinaryWriter(ms)
  // Header: Magic ("GEFF"), Schema 2, 1 artifact.
  bw.Write(0x46464547u)
  bw.Write(2u)
  bw.Write(1u)
  // Artifact record: Vulkan SPIR-V kind, 20-byte header payload.
  bw.Write(0x56505356u)
  bw.Write(20u)
  // Minimal valid SPIR-V 1.5 header (magic, version, generator, bound, schema).
  bw.Write(0x07230203u)
  bw.Write(0x00010500u)
  bw.Write(0u)
  bw.Write(1u)
  bw.Write(0u)
  bw.Flush()
  ms.ToArray()

let createSyntheticEffect() : ShaderEffect =
  ShaderEffect(ShaderEffectProgram(writeMinimalEffectBytes()))

let pointerAt(x: float, y: float) : PointerEvent =
  PointerEvent(IsPrimary = true, Position = Point(X = x, Y = y))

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
    let halfSec = (expectedMs * 0.5) / 1000.0
    let fullSec = expectedMs / 1000.0
    Assert.False(sim.Done(0.0))
    Assert.False(sim.Done(halfSec))
    let mid = sim.Position(halfSec)
    Assert.True(mid > 0.0 && mid < 1.0, $"Expected mid in (0, 1), got {mid}.")
    Assert.True(sim.Done(fullSec))
    Assert.Equal(1.0, sim.Position(fullSec), 6)

  assertDuration(MetroTilt.pressSpec, 100.0)
  assertDuration(MetroTilt.releaseSpec, 167.0)
  assertDuration(MetroContentDialog.transitionSpec, 280.0)

[<Fact>]
let ``MetroTiltCell wraps the child, exposes press handlers and passes the child click``
  ()
  =
  use host = createHost(400, 300)
  let mutable tiltRef: MetroTiltCell voption = ValueNone
  let mutable clicks = 0

  let tiltFactory() =
    let cell = MetroTilt.createWithEffect ValueNone
    tiltRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      let child =
        MetroIconicTile.build(
          MetroIconicTile.defaults("Mail", "mail"),
          fun () -> clicks <- clicks + 1
        )

      Container(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.FlexStart
      )
        .Children(
          MetroTilt.mountWith("tilt-2d", MetroTilt.defaults child, tiltFactory)
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let tiltCell =
    match tiltRef with
    | ValueSome cell -> cell
    | ValueNone -> failwith "Expected MetroTiltCell to mount."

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
let ``MetroLiveTileCell takes a press in 3D and 2D modes and rebuilds host on click``
  ()
  =
  use host = createHost(600, 400)
  let effect = createSyntheticEffect()
  let mutable clicks = 0
  let mutable hostBuilds = 0
  let mutable tile3dRef: MetroLiveTileCell voption = ValueNone
  let mutable tile2dRef: MetroLiveTileCell voption = ValueNone

  let faces = [|
    {
      Title = "Mail"
      Subtitle = ValueSome "3 unread"
      Metric = ValueSome "3"
      AccentOverride = ValueNone
    }
  |]

  let factory3d() =
    let cell =
      MetroLiveTile.createWithEffect(
        ValueSome effect,
        fun () -> clicks <- clicks + 1
      )

    tile3dRef <- ValueSome cell
    cell

  let factory2d() =
    let cell =
      MetroLiveTile.createWithEffect(ValueNone, fun () -> clicks <- clicks + 1)

    tile2dRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      hostBuilds <- hostBuilds + 1

      Container(FlexDirection = FlexDirection.Row, Gap = Length.Pixels 16.0)
        .Children(
          MetroLiveTile.mount(
            "live-3d",
            MetroLiveTile.defaults faces,
            factory3d
          ),
          MetroLiveTile.mount(
            "live-2d",
            MetroLiveTile.defaults faces,
            factory2d
          )
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let tile3d = tile3dRef.Value
  let tile2d = tile2dRef.Value

  let mutable btn3d: Button = null
  let mutable btn2d: Button = null

  root.DuringBuild(
    host,
    fun () ->
      btn3d <- tile3d.View :?> Button
      btn2d <- tile2d.View :?> Button
  )

  // Each tile is a button that takes a press in both modes.
  Assert.NotNull(btn3d.OnPointerDown)
  Assert.NotNull(btn2d.OnPointerDown)
  btn3d.OnPointerDown.Invoke(pointerAt(10.0, 10.0))
  btn2d.OnPointerDown.Invoke(pointerAt(10.0, 10.0))
  pumpFrames(host, 1)
  Assert.Equal(0, clicks)

  // Clicking delivers the callback to the host and rebuilds the host.
  let buildsBefore = hostBuilds
  btn3d.OnClick.Invoke()
  pumpFrames(host, 1)
  Assert.Equal(1, clicks)
  Assert.Equal(buildsBefore + 1, hostBuilds)

[<Fact>]
let ``MetroSettingsFlyoutCell shows and hides and delivers dismiss to host``() =
  use host = createHost(900, 600)
  let mutable isOpen = false
  let mutable dismisses = 0
  let mutable hostBuilds = 0
  let mutable flyoutRef: MetroSettingsFlyoutCell voption = ValueNone

  let flyoutFactory() =
    let cell =
      MetroSettingsFlyout.create(
        (fun () ->
          dismisses <- dismisses + 1
          isOpen <- false),
        fun () -> MetroText.body "Theme controls"
      )

    flyoutRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      hostBuilds <- hostBuilds + 1

      MetroSettingsFlyout.mount(
        "test-flyout",
        MetroSettingsFlyout.defaults("Settings", isOpen),
        flyoutFactory
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let flyout = flyoutRef.Value
  Assert.False(flyout.IsVisible)

  // Open shows the flyout.
  isOpen <- true
  root.Rebuild()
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
let ``MetroContentDialogCell opens in 3D and 2D modes and delivers actions to host``
  ()
  =
  use host = createHost(900, 600)
  let effect = createSyntheticEffect()
  let mutable open3d = false
  let mutable open2d = false
  let mutable hostBuilds = 0
  let mutable lastAction: MetroContentDialogAction voption = ValueNone
  let mutable dialog3dRef: MetroContentDialogCell voption = ValueNone
  let mutable dialog2dRef: MetroContentDialogCell voption = ValueNone

  let factory3d() =
    let cell =
      MetroContentDialog.createWithEffect(
        ValueSome effect,
        (fun action ->
          lastAction <- ValueSome action
          open3d <- false),
        fun () -> MetroText.body "3D body"
      )

    dialog3dRef <- ValueSome cell
    cell

  let factory2d() =
    let cell =
      MetroContentDialog.createWithEffect(
        ValueNone,
        (fun action ->
          lastAction <- ValueSome action
          open2d <- false),
        fun () -> MetroText.body "2D body"
      )

    dialog2dRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      hostBuilds <- hostBuilds + 1

      Container(Width = Length.Percent 100.0, Height = Length.Percent 100.0)
        .Children(
          MetroContentDialog.mount(
            "dlg-3d",
            {
              MetroContentDialog.defaults("3D Dialog", open3d) with
                  PrimaryText = ValueSome "Confirm"
                  SecondaryText = ValueSome "Cancel"
            },
            factory3d
          ),
          MetroContentDialog.mount(
            "dlg-2d",
            {
              MetroContentDialog.defaults("2D Dialog", open2d) with
                  PrimaryText = ValueSome "OK"
            },
            factory2d
          )
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let dlg3d = dialog3dRef.Value
  let dlg2d = dialog2dRef.Value
  Assert.Equal(MetroTiltMode.Perspective3D, dlg3d.Mode)
  Assert.Equal(MetroTiltMode.Fallback2D, dlg2d.Mode)
  Assert.False(dlg3d.IsVisible)
  Assert.False(dlg2d.IsVisible)

  // Open both dialogs: 3D attaches the shader, 2D has no shader.
  open3d <- true
  open2d <- true
  root.Rebuild()
  pumpFrames(host, 2)

  Assert.True(dlg3d.IsVisible)
  Assert.True(dlg3d.IsShaderAttached)

  Assert.True(dlg2d.IsVisible)
  Assert.False(dlg2d.IsShaderAttached)

  // Activating the primary action rebuilds the host without Rebuild() in handler.
  let buildsBefore = hostBuilds
  dlg3d.Handle MetroContentDialogAction.Primary
  pumpFrames(host, 2)

  Assert.Equal(ValueSome MetroContentDialogAction.Primary, lastAction)
  Assert.False(open3d)
  Assert.Equal(buildsBefore + 1, hostBuilds)
  Assert.True(dlg3d.IsVisible)
  Assert.True(dlg3d.IsShaderAttached)

  // Dismissing the 2D dialog through Portal.OnDismiss also rebuilds the host.
  let mutable portal2d: Portal = null
  root.DuringBuild(host, fun () -> portal2d <- dlg2d.View :?> Portal)
  let buildsBefore2d = hostBuilds
  portal2d.OnDismiss.Invoke(PopupDismissReason.Escape)
  pumpFrames(host, 2)
  Assert.Equal(ValueSome MetroContentDialogAction.Dismiss, lastAction)
  Assert.False(open2d)
  Assert.Equal(buildsBefore2d + 1, hostBuilds)
  Assert.True(dlg2d.IsVisible)

  // Reduced motion snaps closed immediately and detaches the 3D shader.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  root.Rebuild()
  pumpFrames(host, 2)
  Assert.False(dlg3d.IsVisible)
  Assert.False(dlg3d.IsShaderAttached)
  Assert.False(dlg2d.IsVisible)

[<Fact>]
let ``MetroTilt keeps the child click per tile and removes handlers for a disabled child``
  ()
  =
  use host = createHost(900, 600)
  let mutable tapCount = 0
  let mutable photosRef: MetroTiltCell voption = ValueNone
  let mutable settingsRef: MetroTiltCell voption = ValueNone
  let mutable disabledRef: MetroTiltCell voption = ValueNone

  let photosFactory() =
    let cell = MetroTilt.createWithEffect ValueNone
    photosRef <- ValueSome cell
    cell

  let settingsFactory() =
    let cell = MetroTilt.createWithEffect ValueNone
    settingsRef <- ValueSome cell
    cell

  let disabledFactory() =
    let cell = MetroTilt.createWithEffect ValueNone
    disabledRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Container(FlexDirection = FlexDirection.Row, Gap = Length.Pixels 8.0)
        .Children(
          MetroTilt.mountWith(
            "iso-photos",
            MetroTilt.defaults(
              MetroIconicTile.build(
                {
                  MetroIconicTile.defaults("Photos", "photo") with
                      Size = MetroTileSize.Small
                      AccentOverride = ValueSome(Color.Rgb(162, 0, 255))
                },
                fun () -> tapCount <- tapCount + 1
              )
            ),
            photosFactory
          ),
          MetroTilt.mountWith(
            "iso-settings",
            MetroTilt.defaults(
              MetroIconicTile.build(
                {
                  MetroIconicTile.defaults("Settings", "settings") with
                      Size = MetroTileSize.Small
                      AccentOverride = ValueSome(Color.Rgb(100, 118, 135))
                },
                fun () -> tapCount <- tapCount + 1
              )
            ),
            settingsFactory
          ),
          MetroTilt.mountWith(
            "iso-disabled",
            MetroTilt.defaults(
              MetroButton.build(
                {
                  MetroButton.defaults "Disabled" with
                      Disabled = true
                },
                ignore
              )
            ),
            disabledFactory
          )
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let photosCell = photosRef.Value
  let settingsCell = settingsRef.Value
  let disabledCell = disabledRef.Value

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

  let mutable tipRef: MetroTooltipCell voption = ValueNone

  let factory() =
    let cell = MetroTooltip.create()
    tipRef <- ValueSome cell
    cell

  let input = {
    MetroTooltip.defaults(Container(), "Delayed tip") with
        DelayMs = 300.0
  }

  let root =
    CaptureCell.create(fun () -> MetroTooltip.mountWith("tip", input, factory))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 2)

  let tip = tipRef.Value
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
  root.Rebuild()
  tip.Rebuild()
  pumpFrames(host, 2)

  // The hover delay still gates the show under reduced motion.
  Assert.False(tip.IsVisible)

  // A window timer uses the wall clock, thus the test waits in real time for
  // more than the delay. The next frames run the timer action.
  System.Threading.Thread.Sleep(400)
  pumpFrames(host, 3)
  Assert.True(tip.IsVisible)

[<Fact>]
let ``MetroContentDialog 3D reopen mid-close stays visible with its shader``() =
  use host = createHost(900, 600)
  let effect = createSyntheticEffect()
  let mutable isOpen = false
  let mutable dialogRef: MetroContentDialogCell voption = ValueNone

  let factory() =
    let cell =
      MetroContentDialog.createWithEffect(
        ValueSome effect,
        (fun _ -> isOpen <- false),
        fun () -> MetroText.body "3D body"
      )

    dialogRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      MetroContentDialog.mount(
        "dlg-3d-reopen",
        MetroContentDialog.defaults("3D Dialog", isOpen),
        factory
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let dlg = dialogRef.Value
  Assert.False(dlg.IsVisible)

  isOpen <- true
  root.Rebuild()
  pumpFrames(host, 25)
  Assert.True(dlg.IsVisible)
  Assert.Equal(MetroTiltMode.Perspective3D, dlg.Mode)
  Assert.True(dlg.IsShaderAttached)

  // Start closing, then reopen mid-close. The dialog stays visible and keeps
  // its shader.
  isOpen <- false
  root.Rebuild()
  pumpFrames(host, 10)
  Assert.True(dlg.IsVisible)

  isOpen <- true
  root.Rebuild()
  pumpFrames(host, 1)
  Assert.True(dlg.IsVisible)
  Assert.True(dlg.IsShaderAttached)

[<Fact>]
let ``MetroContentDialog 2D reopen mid-close stays visible``() =
  use host = createHost(900, 600)
  let mutable isOpen = false
  let mutable dialogRef: MetroContentDialogCell voption = ValueNone

  let factory() =
    let cell =
      MetroContentDialog.createWithEffect(
        ValueNone,
        (fun _ -> isOpen <- false),
        fun () -> MetroText.body "2D body"
      )

    dialogRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      MetroContentDialog.mount(
        "dlg-2d-reopen",
        MetroContentDialog.defaults("2D Dialog", isOpen),
        factory
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let dlg = dialogRef.Value
  Assert.False(dlg.IsVisible)

  isOpen <- true
  root.Rebuild()
  pumpFrames(host, 25)
  Assert.True(dlg.IsVisible)
  Assert.Equal(MetroTiltMode.Fallback2D, dlg.Mode)
  Assert.False(dlg.IsShaderAttached)

  // Start closing, then reopen mid-close while the dialog is still visible.
  isOpen <- false
  root.Rebuild()
  pumpFrames(host, 10)
  Assert.True(dlg.IsVisible)

  isOpen <- true
  root.Rebuild()
  pumpFrames(host, 1)
  Assert.True(dlg.IsVisible)
