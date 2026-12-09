module FunGoo.Metro.Tests.NavigationControlsTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

[<Fact>]
let ``MetroSplitViewCell sizes Compact, Inline, and Overlay panes and flips Start/End in RTL``
  ()
  =
  use host = createHost(600, 400)
  let mutable isOpen = false
  let mutable mode = MetroSplitViewMode.Compact
  let mutable placement = MetroSplitViewPlacement.Start
  let mutable rtl = false
  // The host keeps the cell and mounts it with the input of each build.
  let splitCell: MetroSplitViewCell =
    MetroSplitView.create(
      (fun next -> isOpen <- next),
      (fun () -> MetroText.body "Pane"),
      fun () -> MetroText.body "Content"
    )

  let root =
    CaptureCell.create(fun () ->
      let input = {
        MetroSplitView.defaults isOpen with
            DisplayMode = mode
            PanePlacement = placement
            OpenPaneLength = 200.0
            CompactPaneLength = 48.0
      }

      // Direction reaches a build through the nearest core Theme scope in
      // Goo 0.33.0, so the test carries it with Theme.Scope. An element
      // Direction property only steers layout and stays unreadable here.
      let direction =
        if rtl then Direction.RightToLeft else Direction.LeftToRight

      Container(Width = Length.Percent 100.0, Height = Length.Percent 100.0)
        .Children(
          [|
            Theme.Scope(
              Theme(Direction = Nullable direction),
              fun () ->
                Cell.Mount(input, Func<_>(fun () -> splitCell), "split")
            )
            :> Blob
          |]
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let split = splitCell

  // Closed Compact at Start in LTR: 48 px on the left (X = 0).
  Assert.Equal(48.0, split.PaneHandle.BorderBox.Width, 1)
  Assert.Equal(0.0, split.PaneHandle.BorderBox.X, 1)

  // Flip to RTL: Start moves to the right edge (X = 600 - 48 = 552)!
  rtl <- true
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.Equal(552.0, split.PaneHandle.BorderBox.X, 1)

  // Compact closed at End in RTL: End flips to the left edge (X = 0).
  placement <- MetroSplitViewPlacement.End
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.Equal(0.0, split.PaneHandle.BorderBox.X, 1)
  Assert.Equal(48.0, split.PaneHandle.BorderBox.Width, 1)

  placement <- MetroSplitViewPlacement.Start

  // Inline closed -> 0 px; Inline open -> 200 px (ReducedMotion snaps layout).
  rtl <- false
  mode <- MetroSplitViewMode.Inline

  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.Equal(0.0, split.PaneHandle.BorderBox.Width, 1)

  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.Equal(200.0, split.PaneHandle.BorderBox.Width, 1)

  // Overlay mode dismisses via InvokeInputCallback and rebuilds host via owner rule.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable false
    )
  )

  mode <- MetroSplitViewMode.Overlay
  root.RebuildCell()
  pumpFrames(host, 2)
  Assert.True split.IsOverlayVisible

  let buildsBefore = root.Builds
  split.DismissOverlay()
  pumpFrames(host, 2)

  Assert.False isOpen
  Assert.Equal(buildsBefore + 1, root.Builds)

/// Mounts an Overlay split view in <c>host</c>. The pane builder counts its
/// builds. Returns the cell and the count of pane builds.
let private mountOverlay
  (host: EmbeddedWindowHost, isOpen: bool)
  : MetroSplitViewCell * (unit -> int) =
  let mutable paneBuilds = 0
  // The host keeps the cell and mounts it with the input of each build.
  let splitCell: MetroSplitViewCell =
    MetroSplitView.create(
      (fun _ -> ()),
      (fun () ->
        paneBuilds <- paneBuilds + 1
        MetroText.body "Pane"),
      fun () -> MetroText.body "Content"
    )

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroSplitView.defaults isOpen with
              DisplayMode = MetroSplitViewMode.Overlay
        },
        Func<_>(fun () -> splitCell),
        "split"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  splitCell, (fun () -> paneBuilds)

[<Fact>]
let ``a split view that starts open in Overlay mode shows the pane at rest``() =
  use host = createHost(600, 400)
  let split, paneBuilds = mountOverlay(host, true)

  // The fresh mount shows the open state: the pane is built.
  Assert.True split.IsOverlayVisible
  Assert.Equal(1, paneBuilds())

[<Fact>]
let ``the overlay becomes visible after open and dismiss reports to the host``
  ()
  =
  use host = createHost(600, 400)
  let mutable isOpen = false
  // The host keeps the cell and mounts it with the input of each build.
  let splitCell: MetroSplitViewCell =
    MetroSplitView.create(
      (fun next -> isOpen <- next),
      (fun () -> MetroText.body "Pane"),
      fun () -> MetroText.body "Content"
    )

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroSplitView.defaults isOpen,
        Func<_>(fun () -> splitCell),
        "split"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  let split = splitCell

  // The fresh mount shows the closed state.
  Assert.False split.IsOverlayVisible

  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 3)
  Assert.True split.IsOverlayVisible

  // Dismiss reports the close to the host. The overlay stays visible until
  // its close motion ends, and a headless host advances no motion.
  split.DismissOverlay()
  pumpFrames(host, 3)
  Assert.False isOpen

[<Fact>]
let ``a closed overlay pane does not build its content``() =
  use host = createHost(600, 400)
  let mutable isOpen = false
  let mutable paneBuilds = 0
  // The host keeps the cell and mounts it with the input of each build.
  let splitCell: MetroSplitViewCell =
    MetroSplitView.create(
      (fun next -> isOpen <- next),
      (fun () ->
        paneBuilds <- paneBuilds + 1
        MetroText.body "Pane"),
      fun () -> MetroText.body "Content"
    )

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroSplitView.defaults isOpen with
              DisplayMode = MetroSplitViewMode.Overlay
        },
        Func<_>(fun () -> splitCell),
        "split"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  Assert.Equal(0, paneBuilds)

  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 3)

  Assert.Equal(1, paneBuilds)

[<Fact>]
let ``MetroSplitViewCell opens the overlay under scoped ReducedMotion``() =
  use host = createHost(600, 400)
  let mutable isOpen = false
  // The host keeps the cell and mounts it with the input of each build.
  let splitCell: MetroSplitViewCell =
    MetroSplitView.create(
      (fun next -> isOpen <- next),
      (fun () -> MetroText.body "Pane"),
      fun () -> MetroText.body "Content"
    )

  let root =
    CaptureCell.create(fun () ->
      let baseTheme = Metro.read()
      let scopedTheme = { baseTheme with ReducedMotion = true }

      Metro.scope(
        scopedTheme,
        fun () ->
          Cell.Mount(
            {
              MetroSplitView.defaults isOpen with
                  DisplayMode = MetroSplitViewMode.Overlay
            },
            Func<_>(fun () -> splitCell),
            "split"
          )
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  let split = splitCell

  // The host window does not ask for reduced motion, the Metro scope does.
  // The open change shows the overlay.
  isOpen <- true
  root.RebuildCell()
  pumpFrames(host, 3)

  Assert.True split.IsOverlayVisible

[<Fact>]
let ``MetroPanoramaCell scrolls through its handle with zero section rebuilds``
  ()
  =
  use host = createHost(500, 360)
  let mutable sectionBuilds = 0

  let sections = [|
    MetroPanorama.sizedSection("s1", "one", 400.0)
    MetroPanorama.sizedSection("s2", "two", 400.0)
    MetroPanorama.sizedSection("s3", "three", 400.0)
  |]

  // The host keeps the cell and mounts it with the input of each build.
  let panCell =
    MetroPanorama.create(
      ValueSome(fun () ->
        Container(Width = Length.Px 600.0, Height = Length.Px 200.0) :> Blob),
      fun id ->
        sectionBuilds <- sectionBuilds + 1
        MetroText.body id
    )

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroPanorama.defaults("panorama", sections),
        Func<_>(fun () -> panCell),
        "pan"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let pan = panCell

  let buildsBefore = sectionBuilds
  let jumped = pan.ScrollHandle.JumpTo(x = Nullable 200.0)
  Assert.True jumped
  pumpFrames(host, 2)

  Assert.Equal(buildsBefore, sectionBuilds)

[<Fact>]
let ``MetroTabView and MetroBreadcrumbBar raise their events to the host callback``
  ()
  =
  let events = ResizeArray<MetroTabViewEvent>()
  let tabCell = MetroTabView.create(events.Add, fun _ -> Container() :> Blob)
  let tabEvent = events.Add

  // The cell gives each event to the host cell through the host callback.
  tabCell.Raise(tabEvent, MetroTabViewEvent.Selected "doc1")
  tabCell.Raise(tabEvent, MetroTabViewEvent.Closed "doc1")
  tabCell.Raise(tabEvent, MetroTabViewEvent.AddRequested)
  Assert.Contains(MetroTabViewEvent.Selected "doc1", events)
  Assert.Contains(MetroTabViewEvent.Closed "doc1", events)
  Assert.Contains(MetroTabViewEvent.AddRequested, events)

  let mutable selectedCrumb = ""
  let crumbCell = MetroBreadcrumbBar.create(fun id -> selectedCrumb <- id)
  let crumbEvent = fun id -> selectedCrumb <- id

  crumbCell.Raise(crumbEvent, "a")
  Assert.Equal("a", selectedCrumb)

[<Fact>]
let ``MetroAppBarButton, MetroAppBarToggleButton, and MetroAppBarSeparator wire click, toggle, and visibility``
  ()
  =
  use host = createHost(500, 200)
  let mutable clicks = 0
  let mutable checkedState = false

  let root =
    CaptureCell.create(fun () ->
      let btn =
        MetroAppBarButton.build(
          (fun () -> clicks <- clicks + 1),
          "Play",
          "play_arrow"
        )

      btn.Key <- "ab-play"

      let tog =
        MetroAppBarToggleButton.build(
          (fun next -> checkedState <- next),
          "Pin",
          "push_pin",
          checkedState
        )

      tog.Key <- "ab-pin"

      Container(FlexDirection = FlexDirection.Row)
        .Children(btn, MetroAppBarSeparator.create false, tog))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let playBtn = requireBlobByKey(root.Captured, "ab-play") :?> Button
  playBtn.OnClick.Invoke()
  Assert.Equal(1, clicks)

  let pinBtn = requireBlobByKey(root.Captured, "ab-pin") :?> Button
  pinBtn.OnClick.Invoke()
  Assert.True checkedState

  // The separator sits between the two commands in the tree, hidden.
  Assert.Equal(3, childCount root.Captured)

  let sep = childAt(root.Captured, 1) :?> Container
  Assert.Equal(AccessibilityRole.Separator, sep.Accessibility.Role)
  Assert.Equal(Nullable true, sep.Accessibility.Hidden)
