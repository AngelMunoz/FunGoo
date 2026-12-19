module FunGoo.Metro.Tests.DialogsAndMenusTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

[<Fact>]
let ``MetroFlyoutCell animates open and close and rebuilds host via owner rule``
  ()
  =
  use host = createHost(500, 400)
  let anchor = ElementHandle()
  let mutable isOpen = false
  let mutable dismissedCount = 0
  // The host keeps the cell.
  let flyout =
    MetroFlyout.createCell(
      (fun () ->
        isOpen <- false
        dismissedCount <- dismissedCount + 1),
      fun () -> MetroText.body "Flyout content"
    )

  let root =
    CaptureCell.create(fun () ->
      let btn = Button(Handle = anchor)

      let fly =
        Cell.Mount(
          MetroFlyout.defaults(anchor, isOpen),
          Func<_>(fun () -> flyout),
          "fly"
        )

      Container().Children(btn, fly))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.False(flyout.IsVisible)

  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.True(flyout.IsVisible)

  let buildsBefore = root.Builds
  flyout.Dismiss()
  pumpFrames(host, 2)

  Assert.False(isOpen)
  Assert.Equal(1, dismissedCount)
  Assert.Equal(buildsBefore + 1, root.Builds)
  // Remains mounted while close fade animates.
  Assert.True(flyout.IsVisible)

[<Fact>]
let ``MetroMessageDialogCell invokes command results via owner rule``() =
  use host = createHost(600, 400)
  let mutable isOpen = true
  let mutable lastResult: MetroMessageDialogResult voption = ValueNone

  let cmds = [|
    MetroMessageDialog.primaryCommand("delete", "Delete")
    MetroMessageDialog.command("cancel", "Cancel")
  |]

  // The host keeps the cell.
  let dialog =
    MetroMessageDialog.createCell(fun res ->
      lastResult <- ValueSome res
      isOpen <- false)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroMessageDialog.defaults(
            ValueSome "Confirm",
            "Delete item?",
            isOpen
          ) with
              Commands = cmds
        },
        Func<_>(fun () -> dialog),
        "msg"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.True(dialog.IsVisible)

  let mutable portal: Portal = null
  root.DuringBuild(host, fun () -> portal <- dialog.View :?> Portal)
  let buildsBefore = root.Builds
  portal.OnDismiss.Invoke(PopupDismissReason.Escape)
  pumpFrames(host, 2)

  Assert.Equal(ValueSome MetroMessageDialogResult.Dismissed, lastResult)

  Assert.False(isOpen)
  Assert.Equal(buildsBefore + 1, root.Builds)

  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  let buildsBeforeCmd = root.Builds
  dialog.Handle(MetroMessageDialogResult.CommandInvoked "delete")
  pumpFrames(host, 2)

  Assert.Equal(
    ValueSome(MetroMessageDialogResult.CommandInvoked "delete"),
    lastResult
  )

  Assert.False(isOpen)
  Assert.Equal(buildsBeforeCmd + 1, root.Builds)

[<Fact>]
let ``MetroMenuFlyout maps entries and MetroContextMenu.target reports the press position``
  ()
  =
  let entries = [|
    MetroMenuFlyout.iconItem("cut", "Cut", "content_cut")
    MetroMenuFlyout.separator "s1"
    MetroMenuFlyout.submenu(
      "more",
      "More",
      [| MetroMenuFlyout.item("about", "About") |]
    )
  |]

  let mapped = MetroMenuFlyout.mapEntries entries
  Assert.Equal(3, mapped.Length)

  Assert.True(
    match mapped[1] with
    | MetroMenuEntry.Separator _ -> true
    | _ -> false
  )

  let submenuChildren =
    match mapped[2] with
    | MetroMenuEntry.Submenu(_, children) -> children
    | _ -> Array.empty

  Assert.Equal(1, submenuChildren.Length)

  let mutable requestedAt = Point(X = 0.0, Y = 0.0)

  let surface =
    MetroContextMenu.target(Container(), fun pt -> requestedAt <- pt)
    :?> Container

  surface.OnPointerDown.Invoke(
    pointerEventWithButton(PointerButton.Secondary, 120.0, 240.0)
  )

  Assert.Equal(120.0, requestedAt.X, 3)
  Assert.Equal(240.0, requestedAt.Y, 3)

[<Fact>]
let ``MetroContextMenu closes on an outside press and on Escape``() =
  let items = [|
    MetroMenuFlyout.item("cut", "Cut")
    MetroMenuFlyout.item("copy", "Copy")
  |]

  let mutable isOpen = true
  let mutable closeRequests = 0

  // The host keeps the cell. The handler writes the state only. It has no
  // Rebuild call.
  let menu =
    MetroContextMenu.create(function
      | MetroMenuEvent.OpenChanged false ->
        isOpen <- false
        closeRequests <- closeRequests + 1
      | _ -> ())

  use host = createHost(640, 480)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroContextMenu.defaults(Point(X = 20.0, Y = 20.0), items, isOpen),
        Func<_>(fun () -> menu),
        "ctx"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let press(x: float, y: float) =
    PlatformInput
      .For(window)
      .PointerPress(
        1L,
        PointerDevice.Mouse,
        x,
        y,
        PointerButton.Primary,
        KeyModifiers.None,
        1.0f
      )

    PlatformInput
      .For(window)
      .PointerRelease(
        1L,
        PointerDevice.Mouse,
        x,
        y,
        PointerButton.Primary,
        KeyModifiers.None,
        1.0f
      )

  // A press inside the menu (no release, so no row activation) keeps it open.
  PlatformInput
    .For(window)
    .PointerPress(
      1L,
      PointerDevice.Mouse,
      30.0,
      30.0,
      PointerButton.Primary,
      KeyModifiers.None,
      1.0f
    )

  pumpFrames(host, 2)
  Assert.True(isOpen)

  // A press outside the menu closes it and rebuilds the host.
  let buildsBefore = root.Builds
  press(500.0, 400.0)
  pumpFrames(host, 2)
  Assert.False(isOpen)
  Assert.Equal(1, closeRequests)
  Assert.Equal(buildsBefore + 1, root.Builds)

  // Escape closes a reopened menu and rebuilds the host.
  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.True(isOpen)

  let buildsBeforeEscape = root.Builds
  PlatformInput.For(window).KeyPress(Key.Escape, KeyModifiers.None)
  pumpFrames(host, 2)
  Assert.False(isOpen)
  Assert.Equal(2, closeRequests)
  Assert.Equal(buildsBeforeEscape + 1, root.Builds)

[<Fact>]
let ``MetroTooltipCell supports controlled visibility and focus show or hide``
  ()
  =
  use host = createHost(400, 300)
  let mutable controlledOpen: bool voption = ValueNone
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              Open = controlledOpen
              DelayMs = 0.0
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.False(tip.IsVisible)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let targetWrapper =
    requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  targetWrapper.OnFocus.Invoke(FocusEvent())
  pumpFrames(host, 2)
  Assert.True(tip.IsVisible)

  targetWrapper.OnBlur.Invoke(FocusEvent())
  pumpFrames(host, 2)
  Assert.False(tip.IsVisible)

  controlledOpen <- ValueSome true
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.True(tip.IsVisible)

[<Fact>]
let ``the message dialog sends one result during the close animation``() =
  use host = createHost(600, 400)
  let mutable isOpen = true
  let mutable resultCount = 0
  // The host keeps the cell.
  let dialog =
    MetroMessageDialog.createCell(fun _ ->
      resultCount <- resultCount + 1
      isOpen <- false)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroMessageDialog.defaults(
          ValueSome "Confirm",
          "Delete item?",
          isOpen
        ),
        Func<_>(fun () -> dialog),
        "msg"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.True(dialog.IsVisible)

  dialog.Handle(MetroMessageDialogResult.CommandInvoked "delete")
  pumpFrames(host, 2)

  Assert.Equal(1, resultCount)
  Assert.False(isOpen)
  // The dialog stays mounted while its close animation runs.
  Assert.True(dialog.IsVisible)

  dialog.Handle(MetroMessageDialogResult.CommandInvoked "delete")
  dialog.Handle(MetroMessageDialogResult.Dismissed)
  pumpFrames(host, 2)

  Assert.Equal(1, resultCount)

[<Fact>]
let ``hover and focus keep the tooltip open on their own``() =
  use host = createHost(400, 300)
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              DelayMs = 0.0
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let target = requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  target.OnPointerEnter.Invoke(PointerEvent())
  Assert.True(tip.IsVisible)

  target.OnFocus.Invoke(FocusEvent())
  Assert.True(tip.IsVisible)

  target.OnPointerLeave.Invoke(PointerEvent())
  Assert.True(tip.IsVisible)

  target.OnBlur.Invoke(FocusEvent())
  Assert.False(tip.IsVisible)

  target.OnFocus.Invoke(FocusEvent())
  Assert.True(tip.IsVisible)

  target.OnPointerEnter.Invoke(PointerEvent())
  Assert.True(tip.IsVisible)

  target.OnBlur.Invoke(FocusEvent())
  Assert.True(tip.IsVisible)

  target.OnPointerLeave.Invoke(PointerEvent())
  Assert.False(tip.IsVisible)

[<Fact>]
let ``the tooltip stays hidden until the pointer returns after it is enabled again``
  ()
  =
  use host = createHost(400, 300)
  let mutable disabled = false
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              DelayMs = 0.0
              Disabled = disabled
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.False(tip.IsVisible)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let target = requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  target.OnPointerEnter.Invoke(PointerEvent())
  Assert.True(tip.IsVisible)

  disabled <- true
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.False(tip.IsVisible)

  disabled <- false
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.False(tip.IsVisible)

  target.OnPointerLeave.Invoke(PointerEvent())
  Assert.False(tip.IsVisible)

  target.OnPointerEnter.Invoke(PointerEvent())
  Assert.True(tip.IsVisible)

[<Fact>]
let ``a controlled tooltip ignores the pointer leave``() =
  use host = createHost(400, 300)
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              Open = ValueSome true
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.True(tip.IsVisible)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let target = requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  target.OnPointerLeave.Invoke(PointerEvent())
  Assert.True(tip.IsVisible)

[<Fact>]
let ``a warm build of the message dialog and of the flyout allocates below the ceiling``
  ()
  =
  use host = createHost(600, 400)
  let anchor = ElementHandle()

  // Measured 10488 B in Release and 10824 B in Debug on 2026-11-24.
  let dialogCeiling = 22528L

  // Measured 7184 B in Release and 7384 B in Debug on 2026-11-24.
  let flyoutCeiling = 15360L

  let mutable dialogAllocated = 0L
  let mutable flyoutAllocated = 0L

  let root =
    CaptureCell.create(fun () ->
      let measure(build: unit -> Blob) : int64 =
        for _ = 1 to 10 do
          build() |> ignore

        let before = GC.GetAllocatedBytesForCurrentThread()
        let _ = build()
        GC.GetAllocatedBytesForCurrentThread() - before

      dialogAllocated <-
        measure(fun () ->
          MetroMessageDialog.build(
            (fun _ -> ()),
            "Delete item?",
            true,
            dismissible = true,
            accessibilityName = "Confirm",
            title = "Confirm"
          ))

      flyoutAllocated <-
        measure(fun () ->
          MetroFlyout.build(
            ignore,
            (fun () -> MetroText.body "Flyout content"),
            anchor,
            true
          ))

      Container())

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 1)

  Assert.True(
    dialogAllocated <= dialogCeiling,
    $"Message dialog build allocated {dialogAllocated} B (ceiling {dialogCeiling} B)."
  )

  Assert.True(
    flyoutAllocated <= flyoutCeiling,
    $"Flyout build allocated {flyoutAllocated} B (ceiling {flyoutCeiling} B)."
  )

[<Fact>]
let ``the tooltip is not visible before the hover delay ends``() =
  use host = createHost(400, 300)
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              DelayMs = 200.0
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let target = requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  target.OnPointerEnter.Invoke(PointerEvent())
  Assert.False(tip.IsVisible)

  // A window timer uses the wall clock, thus the test waits in real time for
  // more than the delay. The next frames run the timer action.
  System.Threading.Thread.Sleep(600)
  pumpFrames(host, 4)

  Assert.True(tip.IsVisible)

[<Fact>]
let ``a controlled hidden tooltip ignores the focus``() =
  use host = createHost(400, 300)
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              Open = ValueSome false
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let target = requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  target.OnFocus.Invoke(FocusEvent())
  Assert.False(tip.IsVisible)

[<Fact>]
let ``an invalid delay shows the tooltip at once``() =
  use host = createHost(400, 300)
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              DelayMs = Double.PositiveInfinity
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let target = requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  target.OnPointerEnter.Invoke(PointerEvent())
  Assert.True(tip.IsVisible)

[<Fact>]
let ``a controlled state cancels the pending hover``() =
  use host = createHost(400, 300)
  let mutable controlledOpen: bool voption = ValueNone
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              Open = controlledOpen
              DelayMs = 200.0
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- tip.View)

  let target = requireBlobByKey(tree, "metro-tooltip-target") :?> Container

  target.OnPointerEnter.Invoke(PointerEvent())

  controlledOpen <- ValueSome false
  root.RebuildCell()
  pumpFrames(host, 2)

  // A window timer uses the wall clock, thus the test waits in real time past
  // the delay. The next frames would run a timer that was not cancelled.
  System.Threading.Thread.Sleep(600)
  pumpFrames(host, 4)

  controlledOpen <- ValueNone
  root.RebuildCell()
  pumpFrames(host, 4)

  Assert.False(tip.IsVisible)

[<Fact>]
let ``the tooltip hides when the controlled open state ends and no trigger is active``
  ()
  =
  use host = createHost(400, 300)
  let mutable controlledOpen: bool voption = ValueSome true
  let tip = MetroTooltip.create()

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTooltip.defaults(Button(), "Helpful hint") with
              Open = controlledOpen
              DelayMs = 200.0
        },
        Func<_>(fun () -> tip),
        "tip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.True(tip.IsVisible)

  controlledOpen <- ValueNone
  root.RebuildCell()
  pumpFrames(host, 4)

  Assert.False(tip.IsVisible)

[<Fact>]
let ``two results before the host rebuild give one result``() =
  use host = createHost(600, 400)
  let mutable message = "Delete item?"
  let mutable resultCount = 0
  // The host keeps the cell.
  let dialog =
    MetroMessageDialog.createCell(fun _ -> resultCount <- resultCount + 1)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroMessageDialog.defaults(ValueSome "Confirm", message, true),
        Func<_>(fun () -> dialog),
        "msg"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  dialog.Handle(MetroMessageDialogResult.Dismissed)
  dialog.Handle(MetroMessageDialogResult.Dismissed)
  pumpFrames(host, 2)

  Assert.Equal(1, resultCount)

  message <- "Deleted."
  root.RebuildCell()
  pumpFrames(host, 2)

  dialog.Handle(MetroMessageDialogResult.Dismissed)
  pumpFrames(host, 2)

  Assert.Equal(2, resultCount)
