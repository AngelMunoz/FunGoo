module FunGoo.Metro.Tests.NavigationAndOverlaysTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Metro
open FunGoo.Children
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

[<Fact>]
let ``MetroPivot handles selection keyboard loop clamp swipe and reduced motion``
  ()
  =
  let items = [|
    { Id = "one"; Header = "overview" }
    { Id = "two"; Header = "details" }
    { Id = "three"; Header = "history" }
  |]

  let mutable selected = "one"
  let mutable loopMode = true
  let mutable lastRenderedId = ""

  // The host keeps the cell. The handler writes the state only. The Pivot
  // gives each selection to the host cell, so the owner rule rebuilds the host.
  let pivotCell =
    MetroPivot.create(
      (fun nextId -> selected <- nextId),
      (fun id ->
        lastRenderedId <- id
        MetroText.body $"Panel-{id}")
    )

  use host = createHost(800, 600)

  let rootCell =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroPivot.defaults(items, selected) with
              Title = ValueSome "METRO APP"
              Loop = loopMode
        },
        Func<_>(fun () -> pivotCell),
        "main-pivot"
      ))

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.Equal("one", lastRenderedId)

  // Inspect built tree structure: title, header strip (all keyed), content.
  let mutable builtBlob: Blob = null
  rootCell.DuringBuild(host, fun () -> builtBlob <- pivotCell.View)
  let built = builtBlob :?> Container
  Assert.Equal(3, childCount built)
  let titleText = childAt(built, 0) :?> Text
  Assert.Equal("METRO APP", titleText.Content)

  let headerStrip = childAt(built, 1) :?> Container
  Assert.Equal(AccessibilityRole.TabList, headerStrip.Accessibility.Role)
  Assert.Equal(3, childCount headerStrip)

  let tab0 = childAt(headerStrip, 0) :?> Button
  let tab1 = childAt(headerStrip, 1) :?> Button
  let tab2 = childAt(headerStrip, 2) :?> Button
  Assert.Equal(AccessibilityRole.Tab, tab0.Accessibility.Role)
  Assert.Equal(Nullable true, tab0.Accessibility.Selected)
  Assert.Equal(Nullable false, tab1.Accessibility.Selected)
  Assert.Equal("pivot-tab-one", tab0.Key)
  Assert.Equal("pivot-tab-two", tab1.Key)

  let contentPanel = childAt(built, 2) :?> Container
  Assert.Equal(AccessibilityRole.TabPanel, contentPanel.Accessibility.Role)

  // A tab click selects the item and starts the entrance animation. The
  // handler has no Rebuild call: the owner rule rebuilds the host.
  let buildsBefore = rootCell.Builds
  tab1.OnClick.Invoke()
  pumpFrames(host, 1)
  Assert.Equal("two", selected)
  Assert.Equal("two", lastRenderedId)
  Assert.True(rootCell.Builds > buildsBefore)

  let mutable clickedBlob: Blob = null
  rootCell.DuringBuild(host, fun () -> clickedBlob <- pivotCell.View)

  let tabAfterClick = requireBlobByKey(clickedBlob, "pivot-tab-two") :?> Button

  Assert.Equal(Nullable true, tabAfterClick.Accessibility.Selected)

  // Keyboard navigation with Loop = true wraps across boundaries.
  pressKey(built, Key.Right) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("three", selected)

  pressKey(built, Key.Right) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("one", selected)

  pressKey(built, Key.Left) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("three", selected)

  pressKey(built, Key.Home) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("one", selected)

  pressKey(built, Key.End) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("three", selected)

  // With Loop = false, navigation clamps at both ends.
  loopMode <- false
  rootCell.RebuildCell()
  pumpFrames(host, 1)
  Assert.Equal("three", selected)

  pressKey(built, Key.Right) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("three", selected)

  pressKey(built, Key.Home) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("one", selected)

  pressKey(built, Key.Left) |> ignore
  pumpFrames(host, 1)
  Assert.Equal("one", selected)

  // Horizontal swipe gesture (>= 48px) navigates; short or vertical does not.
  let makePointerEvent(x: float, y: float) : PointerEvent = pointerEvent(x, y)

  let swipe(x0: float, y0: float, x1: float, y1: float) =
    contentPanel.OnPointerDown.Invoke(makePointerEvent(x0, y0))

    contentPanel.OnPointerMove.Invoke(
      makePointerEvent((x0 + x1) * 0.5, (y0 + y1) * 0.5)
    )

    contentPanel.OnPointerUp.Invoke(makePointerEvent(x1, y1))

  // Short swipe ignored.
  swipe(200.0, 100.0, 170.0, 102.0)
  pumpFrames(host, 1)
  Assert.Equal("one", selected)

  // Vertical swipe ignored.
  swipe(200.0, 100.0, 140.0, 220.0)
  pumpFrames(host, 1)
  Assert.Equal("one", selected)

  // Left swipe advances to "two".
  swipe(240.0, 100.0, 160.0, 104.0)
  pumpFrames(host, 1)
  Assert.Equal("two", selected)

  // Right swipe returns to "one".
  swipe(120.0, 100.0, 200.0, 102.0)
  pumpFrames(host, 1)
  Assert.Equal("one", selected)

  // ReducedMotion: the selection shows at once.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable true,
      HighContrast = Nullable true
    )
  )

  pumpFrames(host, 1)
  tab2.OnClick.Invoke()
  pumpFrames(host, 1)
  Assert.Equal("three", selected)
  Assert.Equal("three", lastRenderedId)

  let mutable selectedBlob: Blob = null
  rootCell.DuringBuild(host, fun () -> selectedBlob <- pivotCell.View)

  let selectedTab = requireBlobByKey(selectedBlob, "pivot-tab-three") :?> Button

  Assert.Equal(Nullable true, selectedTab.Accessibility.Selected)

[<Fact>]
let ``A host of the Pivot rebuilds through the owner rule``() =
  let items = [|
    { Id = "one"; Header = "one" }
    { Id = "two"; Header = "two" }
  |]

  let mutable selected = "one"

  // The host keeps the cell. The handler writes the state only. It has no
  // Rebuild call.
  let pivotCell =
    MetroPivot.create(
      (fun nextId -> selected <- nextId),
      (fun id -> MetroText.body id)
    )

  use host = createHost(640, 480)

  // The host cell counts its builds.
  let rootCell =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroPivot.defaults(items, selected),
        Func<_>(fun () -> pivotCell),
        "pivot"
      ))

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  rootCell.DuringBuild(host, fun () -> tree <- pivotCell.View)

  let tab =
    match findBlobByKey(tree, "pivot-tab-two") with
    | ValueSome blob -> blob :?> Button
    | ValueNone -> failwith "Expected the tab button of 'two'."

  let buildsBefore = rootCell.Builds
  tab.OnClick.Invoke()
  pumpFrames(host, 2)

  Assert.Equal("two", selected)
  Assert.Equal(buildsBefore + 1, rootCell.Builds)

[<Fact>]
let ``MetroHub scrolls through its handle without section rebuilds``() =
  let sections = [|
    {
      Id = "start"
      Header = "start"
      Width = 360.0
    }
    {
      Id = "recent"
      Header = "recent"
      Width = 360.0
    }
    {
      Id = "tools"
      Header = "tools"
      Width = 360.0
    }
  |]

  let mutable renderCalls = 0
  let mutable mountHub = true

  // The host keeps the cell: no search of the retained tree.
  let hubCell =
    MetroHub.create(fun id ->
      renderCalls <- renderCalls + 1
      MetroText.body $"Section {id}")

  use host = createHost(600, 480)

  let rootCell =
    CaptureCell.create(fun () ->
      if mountHub then
        Cell.Mount(
          {
            MetroHub.defaults("workspace", sections) with
                ParallaxFactor = 0.4
                SectionGap = 32.0
          },
          Func<_>(fun () -> hubCell),
          "hub"
        )
      else
        Container())

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.True(renderCalls >= 3)
  Assert.True(hubCell.ScrollHandle.ScrollRange.X > 0.0)

  // A scroll jump through the handle causes no section render.
  let callsBeforeScroll = renderCalls
  let jumped = hubCell.ScrollHandle.JumpTo(Nullable 200.0, Nullable())
  Assert.True(jumped)
  pumpFrames(host, 2)
  Assert.Equal(callsBeforeScroll, renderCalls)

  // A second jump also causes no section render.
  let jumpedAgain = hubCell.ScrollHandle.JumpTo(Nullable 120.0, Nullable())
  Assert.True(jumpedAgain)
  pumpFrames(host, 1)
  Assert.Equal(callsBeforeScroll, renderCalls)

  // Unmounting the hub stops the section renders.
  mountHub <- false
  rootCell.RebuildCell()
  pumpFrames(host, 1)
  Assert.Equal(callsBeforeScroll, renderCalls)

[<Fact>]
let ``MetroHub pans its sections on a vertical wheel``() =
  let sections = [|
    {
      Id = "start"
      Header = "start"
      Width = 360.0
    }
    {
      Id = "recent"
      Header = "recent"
      Width = 360.0
    }
    {
      Id = "tools"
      Header = "tools"
      Width = 360.0
    }
  |]

  let hubCell = MetroHub.create(fun id -> MetroText.body $"Section {id}")

  use host = createHost(600, 480)

  let rootCell =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroHub.defaults("workspace", sections),
        Func<_>(fun () -> hubCell),
        "hub"
      ))

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.True(hubCell.ScrollHandle.ScrollRange.X > 0.0)
  Assert.Equal(0.0, hubCell.ScrollHandle.ScrollOffset.X, 3)

  // One wheel step over the hub pans the section strip sideways.
  PlatformInput
    .For(window)
    .PointerWheel(300.0, 240.0, 0.0, -2.0, KeyModifiers.None)

  pumpFrames(host, 2)

  Assert.True(
    hubCell.ScrollHandle.ScrollOffset.X > 0.0,
    $"Expected the wheel to pan the hub, got {hubCell.ScrollHandle.ScrollOffset.X}."
  )

[<Fact>]
let ``MetroPivot bounds its content height so a scrollable tab page scrolls vertically``
  ()
  =
  let pageHandle = ElementHandle()

  let pivotItems = [|
    { Id = "type"; Header = "type" }
    { Id = "other"; Header = "other" }
  |]

  let mutable activeTab = "type"

  let pivotCell =
    MetroPivot.create(
      (fun id -> activeTab <- id),
      fun _ ->
        let col =
          Container(
            Handle = pageHandle,
            FlexDirection = FlexDirection.Column,
            FlexGrow = 1.0,
            OverflowY = Overflow.Scroll,
            OverflowX = Overflow.Hidden,
            Gap = Length.Px 14.0
          )

        for _ = 1 to 40 do
          col.Add(Container(Height = Length.Px 40.0, FlexShrink = 0.0))

        col :> Blob
    )

  use host = createHost(1200, 800)

  let rootCell =
    CaptureCell.create(fun () ->
      let workspace =
        Container(
          FlexDirection = FlexDirection.Column,
          FlexGrow = 1.0,
          Width = Length.Percent 100.0,
          Padding =
            Edges(
              Length.Px 24.0,
              Length.Px 32.0,
              Length.Px 12.0,
              Length.Px 32.0
            ),
          Overflow = Overflow.Hidden
        )
          .Children(
            Cell.Mount(
              {
                MetroPivot.defaults(pivotItems, activeTab) with
                    Title = ValueSome "FUNGOO METRO"
              },
              Func<_>(fun () -> pivotCell),
              "gallery-pivot"
            )
          )

      let bar = Container(FlexShrink = 0.0, Height = Length.Px 64.0)

      Container(
        FlexDirection = FlexDirection.Column,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        Overflow = Overflow.Hidden
      )
        .Children(workspace, bar))

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  Assert.True(
    pageHandle.BorderBox.Height > 0.0 && pageHandle.BorderBox.Height < 700.0,
    $"Expected bounded page height inside Pivot, got {pageHandle.BorderBox.Height}."
  )

  Assert.True(
    pageHandle.ScrollRange.Y > 500.0,
    $"Expected positive vertical scroll range, got {pageHandle.ScrollRange.Y}."
  )

  Assert.True(pageHandle.JumpTo(y = Nullable 120.0))
  pumpFrames(host, 2)
  Assert.Equal(120.0, pageHandle.ScrollOffset.Y, 3)

[<Fact>]
let ``MetroHub scrolls vertically when a section exceeds the viewport height``
  ()
  =
  let hubSections = [|
    {
      Id = "start"
      Header = "start tiles"
      Width = 340.0
    }
    {
      Id = "status"
      Header = "at a glance"
      Width = 320.0
    }
    {
      Id = "principles"
      Header = "metro ethos"
      Width = 340.0
    }
  |]

  let hubCell =
    MetroHub.create(fun id ->
      if id = "start" then
        Container(Width = Length.Px 312.0, Height = Length.Px 632.0) :> Blob
      else
        MetroText.body id)

  use host = createHost(1200, 600)

  let rootCell =
    CaptureCell.create(fun () ->
      Container(
        FlexDirection = FlexDirection.Column,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        Overflow = Overflow.Hidden
      )
        .Children(
          Cell.Mount(
            MetroHub.defaults("metro gallery", hubSections),
            Func<_>(fun () -> hubCell),
            "gallery-hub"
          )
        ))

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  Assert.True(
    hubCell.ScrollHandle.ScrollRange.Y > 100.0,
    $"Expected positive vertical scroll range on Hub, got {hubCell.ScrollHandle.ScrollRange.Y}."
  )

  Assert.True(hubCell.ScrollHandle.JumpTo(y = Nullable 80.0))
  pumpFrames(host, 2)
  Assert.Equal(80.0, hubCell.ScrollHandle.ScrollOffset.Y, 3)

  // When both axes overflow, a plain vertical wheel must not hijack vertical
  // scrolling into a horizontal pan.
  host.Resize(600, 480, 600, 480)
  pumpFrames(host, 3)

  Assert.True(hubCell.ScrollHandle.ScrollRange.X > 0.0)
  Assert.True(hubCell.ScrollHandle.ScrollRange.Y > 0.0)
  Assert.Equal(0.0, hubCell.ScrollHandle.ScrollOffset.X, 3)

  PlatformInput
    .For(window)
    .PointerWheel(200.0, 240.0, 0.0, -2.0, KeyModifiers.None)

  pumpFrames(host, 2)

  Assert.Equal(0.0, hubCell.ScrollHandle.ScrollOffset.X, 3)

[<Fact>]
let ``TileGridLayout packs mixed tiles without overlap and exact gutters``() =
  Assert.Equal(struct (1, 1), MetroTileMetrics.cellSpans MetroTileSize.Small)
  Assert.Equal(struct (2, 2), MetroTileMetrics.cellSpans MetroTileSize.Medium)
  Assert.Equal(struct (4, 2), MetroTileMetrics.cellSpans MetroTileSize.Wide)
  Assert.Equal(struct (4, 4), MetroTileMetrics.cellSpans MetroTileSize.Large)

  Assert.Equal(
    struct (72.0, 72.0),
    MetroTileMetrics.pixelSize(72.0, 8.0, MetroTileSize.Small)
  )

  Assert.Equal(
    struct (152.0, 152.0),
    MetroTileMetrics.pixelSize(72.0, 8.0, MetroTileSize.Medium)
  )

  Assert.Equal(
    struct (312.0, 152.0),
    MetroTileMetrics.pixelSize(72.0, 8.0, MetroTileSize.Wide)
  )

  Assert.Equal(
    struct (312.0, 312.0),
    MetroTileMetrics.pixelSize(72.0, 8.0, MetroTileSize.Large)
  )

  let sizes = [|
    MetroTileSize.Wide
    MetroTileSize.Small
    MetroTileSize.Small
    MetroTileSize.Medium
    MetroTileSize.Large
    MetroTileSize.Small
  |]

  // 7th child exceeds sizes.Length and defaults to Medium.
  let expectedSizes = Array.append sizes [| MetroTileSize.Medium |]
  let handles = Array.init expectedSizes.Length (fun _ -> ElementHandle())

  let layout =
    TileGridLayout.create {
      CellSize = 72.0
      Gap = 8.0
      Columns = 4
      Sizes = sizes
    }

  use host = createHost(800, 900)

  let rootCell = {
    new Cell() with
      override _.Build() : Blob =
        let grid = Container(Layout = layout)

        for i = 0 to handles.Length - 1 do
          grid.Add(Container(Handle = handles[i]))

        grid
  }

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let boxes = handles |> Array.map(fun h -> h.BorderBox)

  for i = 0 to boxes.Length - 1 do
    let b = boxes[i]

    let struct (ew, eh) =
      MetroTileMetrics.pixelSize(72.0, 8.0, expectedSizes[i])

    Assert.True(Double.IsFinite b.X && b.X >= 0.0)
    Assert.True(Double.IsFinite b.Y && b.Y >= 0.0)
    Assert.Equal(ew, b.Width, 2)
    Assert.Equal(eh, b.Height, 2)

  // Verify zero overlap across all pairs.
  for i = 0 to boxes.Length - 1 do
    for j = i + 1 to boxes.Length - 1 do
      let a = boxes[i]
      let b = boxes[j]

      let separated =
        a.X + a.Width <= b.X + 0.01
        || b.X + b.Width <= a.X + 0.01
        || a.Y + a.Height <= b.Y + 0.01
        || b.Y + b.Height <= a.Y + 0.01

      Assert.True(separated, $"Tiles {i} and {j} overlap.")

  // Verify exact 8px gutters on known placements.
  Assert.Equal(0.0, boxes[0].X, 2)
  Assert.Equal(0.0, boxes[0].Y, 2)
  Assert.Equal(0.0, boxes[1].X, 2)
  Assert.Equal(160.0, boxes[1].Y, 2)
  Assert.Equal(8.0, boxes[1].Y - (boxes[0].Y + boxes[0].Height), 2)
  Assert.Equal(80.0, boxes[2].X, 2)
  Assert.Equal(8.0, boxes[2].X - (boxes[1].X + boxes[1].Width), 2)
  Assert.Equal(160.0, boxes[3].X, 2)
  Assert.Equal(8.0, boxes[3].X - (boxes[2].X + boxes[2].Width), 2)

[<Fact>]
let ``MetroIconicTile and MetroLiveTile raise commands and manage the timer``
  ()
  =
  let mutable iconicClicks = 0
  let mutable liveClicks = 0
  let mutable mountLive = true

  let faces = [|
    {
      Title = "Weather"
      Subtitle = ValueSome "Mostly sunny"
      Metric = ValueSome "72°"
      AccentOverride = ValueNone
    }
    {
      Title = "Weather"
      Subtitle = ValueSome "Evening breeze"
      Metric = ValueSome "64°"
      AccentOverride = ValueNone
    }
  |]

  // The host keeps the cell: no search of the retained tree.
  let liveCell = MetroLiveTile.create(fun () -> liveClicks <- liveClicks + 1)

  use host = createHost(800, 600)

  let capture =
    CaptureCell.create(fun () ->
      let root = Container()

      root.Add(
        MetroIconicTile.build(
          (fun () -> iconicClicks <- iconicClicks + 1),
          "Mail",
          "mail",
          count = 14
        )
      )

      if mountLive then
        root.Add(
          Container()
            .Children(
              [|
                Cell.Mount(
                  {
                    MetroLiveTile.defaults faces with
                        IntervalMs = 200.0
                  },
                  Func<_>(fun () -> liveCell),
                  "live-weather"
                )

              |]
            )
        )

      root)

  let window = Window(Root = capture)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // Verify iconic tile visuals and interaction.
  let root = capture.Captured :?> Container
  let iconicBtn = childAt(root, 0) :?> Button
  Assert.Equal(AccessibilityRole.Button, iconicBtn.Accessibility.Role)
  Assert.Equal("Mail, 14", iconicBtn.Accessibility.Name)
  iconicBtn.OnClick.Invoke()
  pressKey(iconicBtn, Key.Enter) |> ignore
  Assert.Equal(2, iconicClicks)

  // Verify live tile mounting, active timer, face content, and click.
  Assert.Equal(0, liveCell.ActiveFaceIndex)
  Assert.True(liveCell.IsTimerActive)

  let mutable liveBlob: Blob = null
  capture.DuringBuild(host, fun () -> liveBlob <- liveCell.View)
  let liveBtn = liveBlob :?> Button
  Assert.Equal(AccessibilityRole.Button, liveBtn.Accessibility.Role)
  liveBtn.OnClick.Invoke()
  Assert.Equal(1, liveClicks)

  // ReducedMotion disables timer cycling immediately.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable true,
      HighContrast = Nullable true
    )
  )

  pumpFrames(host, 2)
  Assert.False(liveCell.IsTimerActive)

  // Restoring standard motion resumes timer; unmounting cancels it cleanly.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable false
    )
  )

  pumpFrames(host, 2)
  Assert.True(liveCell.IsTimerActive)

  mountLive <- false
  capture.RebuildCell()
  pumpFrames(host, 1)
  Assert.False(liveCell.IsTimerActive)

[<Fact>]
let ``MetroCycleTile cycles faces on a window timer and MetroFlipTile flips on click and props``
  ()
  =
  let mutable cycleClicks = 0
  let mutable flipClicks = 0
  let mutable mountCycle = true

  let cycleFaces = [|
    {
      Title = "News"
      Subtitle = ValueSome "Morning edition"
      Metric = ValueSome "12"
      AccentOverride = ValueNone
    }
    {
      Title = "News"
      Subtitle = ValueSome "Evening edition"
      Metric = ValueSome "8"
      AccentOverride = ValueNone
    }
  |]

  let frontFace: MetroLiveTileFace = {
    Title = "Mail"
    Subtitle = ValueSome "3 unread"
    Metric = ValueSome "3"
    AccentOverride = ValueNone
  }

  let backFace: MetroLiveTileFace = {
    Title = "Photos"
    Subtitle = ValueSome "New album"
    Metric = ValueSome "24"
    AccentOverride = ValueNone
  }

  let mutable flipInput = {
    MetroFlipTile.defaults(frontFace, backFace) with
        Animation = MetroAnimation.Instant
  }

  // The host keeps the cells: no search of the retained tree.
  let mutable cycleCell = Unchecked.defaultof<MetroCycleTileCell>

  let cycleFactory() : MetroCycleTileCell =
    cycleCell <- MetroCycleTile.create(fun () -> cycleClicks <- cycleClicks + 1)
    cycleCell

  let flipCell = MetroFlipTile.create(fun () -> flipClicks <- flipClicks + 1)

  use host = createHost(800, 600)

  let capture =
    CaptureCell.create(fun () ->
      let root = Container(FlexDirection = FlexDirection.Row)

      if mountCycle then
        root.Add(
          Container(Key = "cycle-host")
            .Children(
              [|
                Cell.Mount(
                  {
                    MetroCycleTile.defaults cycleFaces with
                        IntervalMs = 200.0
                  },
                  Func<_>(cycleFactory),
                  "cycle-weather"
                )

              |]
            )
        )

      root.Add(
        Container(Key = "flip-host")
          .Children(
            [|
              Cell.Mount(flipInput, Func<_>(fun () -> flipCell), "flip-mail")

            |]
          )
      )

      root)

  let window = Window(Root = capture)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // Verify cycle tile mounting, active timer, face content, and click.
  Assert.Equal(0, cycleCell.ActiveFaceIndex)
  Assert.True(cycleCell.IsTimerActive)

  let mutable cycleBlob: Blob = null
  capture.DuringBuild(host, fun () -> cycleBlob <- cycleCell.View)
  let cycleBtn = cycleBlob :?> Button
  Assert.Equal(AccessibilityRole.Button, cycleBtn.Accessibility.Role)
  cycleBtn.OnClick.Invoke()
  pressKey(cycleBtn, Key.Enter) |> ignore
  Assert.Equal(2, cycleClicks)

  // ReducedMotion disables timer cycling immediately.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable true,
      HighContrast = Nullable true
    )
  )

  pumpFrames(host, 2)
  Assert.False(cycleCell.IsTimerActive)

  // Restoring standard motion resumes timer; unmounting cancels it cleanly.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable false
    )
  )

  pumpFrames(host, 2)
  Assert.True(cycleCell.IsTimerActive)

  mountCycle <- false
  capture.RebuildCell()
  pumpFrames(host, 1)
  Assert.False(cycleCell.IsTimerActive)

  // The flip tile shows the front face first.
  Assert.False(flipCell.Flipped)

  let flipName() : string =
    let mutable flipBlob: Blob = null
    capture.DuringBuild(host, fun () -> flipBlob <- flipCell.View)
    (flipBlob :?> Button).Accessibility.Name

  let flipButton() : Button =
    let mutable flipBlob: Blob = null
    capture.DuringBuild(host, fun () -> flipBlob <- flipCell.View)
    flipBlob :?> Button

  Assert.Equal(AccessibilityRole.Button, (flipButton()).Accessibility.Role)
  Assert.Equal("Mail", flipName())

  // A click gives the host callback exactly once and shows the other side.
  (flipButton()).OnClick.Invoke()
  Assert.Equal(1, flipClicks)
  Assert.True(flipCell.Flipped)
  Assert.Equal("Photos", flipName())

  // A second click shows the front face again.
  (flipButton()).OnClick.Invoke()
  Assert.Equal(2, flipClicks)
  Assert.False(flipCell.Flipped)
  Assert.Equal("Mail", flipName())

  // A props change to the other side shows the back face.
  flipInput <- { flipInput with Flipped = true }
  capture.RebuildCell()
  pumpFrames(host, 2)
  Assert.True(flipCell.Flipped)
  Assert.Equal("Photos", flipName())
  Assert.Equal(2, flipClicks)

  // A props change to the front side shows the front face again.
  flipInput <- { flipInput with Flipped = false }
  capture.RebuildCell()
  pumpFrames(host, 2)
  Assert.False(flipCell.Flipped)
  Assert.Equal("Mail", flipName())

  // ReducedMotion swaps the side at once, with the standard animation.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 2)

  flipInput <- {
    flipInput with
        Flipped = true
        Animation = MetroAnimation.Default
  }

  capture.RebuildCell()
  pumpFrames(host, 2)
  Assert.True(flipCell.Flipped)
  Assert.Equal("Photos", flipName())
  Assert.Equal(2, flipClicks)

[<Fact>]
let ``A timer action of a cell rebuilds the cell through the owner rule``() =
  use host = createHost(400, 300)
  let probe = TimerProbeCell.create()

  let rootCell =
    CaptureCell.create(fun () ->
      Cell.Mount<TimerProbeCell>(
        Func<TimerProbeCell>(fun () -> probe),
        "probe"
      ))

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The action counts its run. It does not rebuild the cell.
  probe.Start(100.0)
  pumpFrames(host, 2)
  let buildsBefore = probe.Builds

  // A window timer uses the wall clock, thus the test waits in real time for
  // more than the interval. The next frames run the timer action.
  System.Threading.Thread.Sleep(150)
  pumpFrames(host, 3)

  Assert.True(probe.Actions >= 1, "The timer action did not run.")
  Assert.True(probe.Builds > buildsBefore, "Goo did not rebuild the cell.")

[<Fact>]
let ``MetroAppBar MetroSettingsFlyout and MetroContentDialog wire commands portals and dismiss``
  ()
  =
  let mutable lastCommand = ""
  let mutable toggled = 0
  let mutable expanded = false
  let mutable flyoutOpen = false
  let mutable flyoutDismissed = 0
  let mutable dialogOpen = false
  let mutable dialogDismissible = true
  let mutable primaryClicks = 0
  let mutable secondaryClicks = 0
  let mutable dialogDismissed = 0

  let primaryCmds = [|
    {
      Id = "theme"
      Label = "Theme"
      IconName = "brightness_6"
      Disabled = false
    }
    {
      Id = "settings"
      Label = "Settings"
      IconName = "settings"
      Disabled = false
    }
  |]

  let secondaryCmds = [|
    {
      Id = "about"
      Label = "About Metro"
      IconName = "info"
      Disabled = false
    }
  |]

  use host = createHost(800, 600)

  let capture =
    CaptureCell.create(fun () ->
      Container(Width = Length.Percent 100.0, Height = Length.Percent 100.0)
        .Children(
          MetroAppBar.build(
            (fun id -> lastCommand <- id),
            (fun () -> toggled <- toggled + 1),
            primaryCmds,
            secondary = secondaryCmds,
            expanded = expanded
          ),
          MetroSettingsFlyout.build(
            (fun () -> flyoutDismissed <- flyoutDismissed + 1),
            (fun () -> MetroText.body "Flyout body"),
            "Settings",
            flyoutOpen
          ),
          MetroContentDialog.build(
            (fun () -> primaryClicks <- primaryClicks + 1),
            (fun () -> secondaryClicks <- secondaryClicks + 1),
            (fun () -> dialogDismissed <- dialogDismissed + 1),
            (fun () -> MetroText.body "Dialog body"),
            "Confirm Action",
            dialogOpen,
            primaryText = "Proceed",
            secondaryText = "Cancel",
            dismissible = dialogDismissible
          )
        ))

  let window = Window(Root = capture)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // 1. AppBar collapsed: primary commands + ellipsis toggle; overlays closed.
  let root0 = capture.Captured :?> Container
  let bar0 = childAt(root0, 0) :?> Container
  Assert.Equal(AccessibilityRole.Toolbar, bar0.Accessibility.Role)
  Assert.Equal(1, childCount bar0)

  let primaryRow = childAt(bar0, 0) :?> Container
  let primaryStrip = childAt(primaryRow, 0) :?> Container
  let moreBtn = childAt(primaryRow, 1) :?> Button
  let firstCmdBtn = childAt(primaryStrip, 0) :?> Button
  Assert.True(childCount firstCmdBtn > 0)

  firstCmdBtn.OnClick.Invoke()
  Assert.Equal("theme", lastCommand)
  moreBtn.OnClick.Invoke()
  Assert.Equal(1, toggled)

  // Closed overlays render a plain container, not a portal.
  Assert.True(childAt(root0, 1) :? Container)
  Assert.True(childAt(root0, 2) :? Container)

  // 2. Expand AppBar + open Flyout + open Dialog.
  expanded <- true
  flyoutOpen <- true
  dialogOpen <- true
  capture.RebuildCell()
  pumpFrames(host, 2)

  let root1 = capture.Captured :?> Container
  let bar1 = childAt(root1, 0) :?> Container
  Assert.Equal(2, childCount bar1)
  let secList = childAt(bar1, 1) :?> Container
  let secCmd = childAt(secList, 0) :?> Button
  secCmd.OnClick.Invoke()
  Assert.Equal("about", lastCommand)

  // SettingsFlyout: a modal portal with a scrim and a dismiss handler.
  let flyoutPortal = childAt(root1, 1) :?> Portal
  Assert.True(flyoutPortal.FocusScope.HasValue)
  Assert.True(flyoutPortal.FocusScope.Value.Modal)
  Assert.True(flyoutPortal.Scrim.HasValue)
  Assert.NotNull(flyoutPortal.OnDismiss)

  flyoutPortal.OnDismiss.Invoke(PopupDismissReason.Escape)
  Assert.Equal(1, flyoutDismissed)

  // ContentDialog: a modal portal with a scrim and a dismiss handler.
  let dialogPortal = childAt(root1, 2) :?> Portal
  Assert.True(dialogPortal.FocusScope.HasValue)
  Assert.True(dialogPortal.FocusScope.Value.Modal)
  Assert.True(dialogPortal.Scrim.HasValue)
  Assert.NotNull(dialogPortal.OnDismiss)

  dialogPortal.OnDismiss.Invoke(PopupDismissReason.OutsideInteraction)
  Assert.Equal(1, dialogDismissed)
  Assert.Equal(0, primaryClicks)
  Assert.Equal(0, secondaryClicks)

  // Non-dismissible dialog omits Portal.OnDismiss.
  dialogDismissible <- false
  capture.RebuildCell()
  pumpFrames(host, 1)
  let nonDismissPortal = childAt(capture.Captured :?> Container, 2) :?> Portal
  Assert.Null(nonDismissPortal.OnDismiss)

  // HighContrast keeps the three overlays open.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, HighContrast = Nullable true)
  )

  pumpFrames(host, 2)
  let hcRoot = capture.Captured :?> Container

  Assert.Equal(
    AccessibilityRole.Toolbar,
    ((childAt(hcRoot, 0)) :?> Element).Accessibility.Role
  )

  Assert.True(childAt(hcRoot, 1) :? Portal)
  Assert.True(childAt(hcRoot, 2) :? Portal)


[<Fact>]
let ``TileGridLayout handles empty children and clamped column counts``() =
  let emptyHandle = ElementHandle()

  let emptyLayout =
    TileGridLayout.create {
      CellSize = 72.0
      Gap = 8.0
      Columns = 4
      Sizes = Array.empty
    }

  // A column count below 1 gives 4.
  let fallback =
    TileGridLayout.resolve {
      CellSize = 72.0
      Gap = 8.0
      Columns = 0
      Sizes = Array.empty
    }

  Assert.Equal(4, fallback.Columns)

  let narrowSizes = [|
    MetroTileSize.Wide
    MetroTileSize.Large
    MetroTileSize.Small
    MetroTileSize.Medium
  |]

  let narrowHandles = Array.init narrowSizes.Length (fun _ -> ElementHandle())

  let narrowArgs: TileGridArgs = {
    CellSize = 72.0
    Gap = 8.0
    Columns = 2
    Sizes = narrowSizes
  }

  Assert.Equal(2, (TileGridLayout.resolve narrowArgs).Columns)
  let narrowLayout = TileGridLayout.create narrowArgs

  use host = createHost(800, 900)

  let rootCell = {
    new Cell() with
      override _.Build() : Blob =
        let narrowGrid = Container(Layout = narrowLayout)

        for i = 0 to narrowHandles.Length - 1 do
          narrowGrid.Add(Container(Handle = narrowHandles[i]))

        Container(
          FlexDirection = FlexDirection.Column,
          AlignItems = AlignItems.Start
        )
          .Children(
            Container(Handle = emptyHandle, Layout = emptyLayout),
            narrowGrid
          )
  }

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.Equal(0.0, emptyHandle.BorderBox.Width, 2)
  Assert.Equal(0.0, emptyHandle.BorderBox.Height, 2)

  let boxes = narrowHandles |> Array.map(fun h -> h.BorderBox)
  let maxAllowedWidth = 2.0 * 72.0 + 8.0

  for b in boxes do
    Assert.True(Double.IsFinite b.X && b.X >= 0.0)
    Assert.True(Double.IsFinite b.Y && b.Y >= 0.0)
    Assert.True(b.Width > 0.0 && b.Width <= maxAllowedWidth + 0.01)
    Assert.True(b.Height > 0.0)

  for i = 0 to boxes.Length - 1 do
    for j = i + 1 to boxes.Length - 1 do
      let a = boxes[i]
      let b = boxes[j]

      let separated =
        a.X + a.Width <= b.X + 0.01
        || b.X + b.Width <= a.X + 0.01
        || a.Y + a.Height <= b.Y + 0.01
        || b.Y + b.Height <= a.Y + 0.01

      Assert.True(separated, $"Clamped tiles {i} and {j} overlap.")

[<Fact>]
let ``MetroAppBar disabled commands have no input handlers``() =
  let primary = [|
    {
      Id = "disabled-primary"
      Label = "Save"
      IconName = "save"
      Disabled = true
    }
  |]

  let secondary = [|
    {
      Id = "disabled-secondary"
      Label = "Export"
      IconName = "download"
      Disabled = true
    }
  |]

  use host = createHost(800, 600)

  let capture =
    CaptureCell.create(fun () ->
      MetroAppBar.build(
        ignore,
        ignore,
        primary,
        secondary = secondary,
        expanded = true
      ))

  let window = Window(Root = capture)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let assertDisabled(button: Button) : unit =
    Assert.True(button.Disabled)
    Assert.Null(button.OnClick)
    Assert.Null(button.OnKeyDown)

  let bar = capture.Captured :?> Container
  let primaryStrip = childAt(childAt(bar, 0), 0) :?> Container
  let pBtn = childAt(primaryStrip, 0) :?> Button
  let sBtn = childAt(childAt(bar, 1), 0) :?> Button
  assertDisabled pBtn
  assertDisabled sBtn

  // HighContrast keeps the disabled commands without input handlers.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, HighContrast = Nullable true)
  )

  pumpFrames(host, 2)
  let hcBar = capture.Captured :?> Container
  let hcPBtn = childAt(childAt(childAt(hcBar, 0), 0), 0) :?> Button
  let hcSBtn = childAt(childAt(hcBar, 1), 0) :?> Button
  assertDisabled hcPBtn
  assertDisabled hcSBtn

[<Fact>]
let ``MetroLiveTile starts no timer under scoped ReducedMotion``() =
  let sections = [|
    {
      Id = "a"
      Header = "section a"
      Width = 420.0
    }
    {
      Id = "b"
      Header = "section b"
      Width = 420.0
    }
  |]

  let faces = [|
    {
      Title = "One"
      Subtitle = ValueNone
      Metric = ValueSome "1"
      AccentOverride = ValueNone
    }
    {
      Title = "Two"
      Subtitle = ValueNone
      Metric = ValueSome "2"
      AccentOverride = ValueNone
    }
  |]

  // The host keeps the cells: no search of the retained tree.
  let hubCell = MetroHub.create(fun id -> MetroText.body id)

  let liveCell = MetroLiveTile.create ignore

  use host = createHost(600, 480)

  let rootCell = {
    new Cell() with
      override _.Build() : Blob =
        let baseTheme = Metro.read()
        let scopedTheme = { baseTheme with ReducedMotion = true }

        Metro.scope(
          scopedTheme,
          fun () ->
            Container(FlexDirection = FlexDirection.Column)
              .Children(
                Container(Height = Length.Px 240.0)
                  .Children(
                    Cell.Mount(
                      MetroHub.defaults("scoped", sections),
                      Func<_>(fun () -> hubCell),
                      "scoped-hub"
                    )
                  ),
                Container()
                  .Children(
                    Cell.Mount(
                      {
                        MetroLiveTile.defaults faces with
                            IntervalMs = 200.0
                      },
                      Func<_>(fun () -> liveCell),
                      "scoped-live"
                    )
                  )
              )
        )
  }

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.False(liveCell.IsTimerActive)
  let jumped = hubCell.ScrollHandle.JumpTo(Nullable 150.0, Nullable())
  Assert.True(jumped)
  pumpFrames(host, 2)
  Assert.True(hubCell.ScrollHandle.ScrollRange.X > 0.0)

[<Fact>]
let ``A host of the live tile rebuilds through the owner rule``() =
  let faces = [|
    {
      Title = "One"
      Subtitle = ValueNone
      Metric = ValueNone
      AccentOverride = ValueNone
    }
    {
      Title = "Two"
      Subtitle = ValueNone
      Metric = ValueNone
      AccentOverride = ValueNone
    }
  |]

  let mutable clicks = 0

  // The host keeps the cell. The handler writes the state only. It has no
  // Rebuild call.
  let liveCell = MetroLiveTile.create(fun () -> clicks <- clicks + 1)

  use host = createHost(400, 300)

  // The host cell counts its builds.
  let hostCell =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroLiveTile.defaults faces,
        Func<_>(fun () -> liveCell),
        "live"
      ))

  let window = Window(Root = hostCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  hostCell.DuringBuild(host, fun () -> tree <- liveCell.View)

  let tile = tree :?> Button
  let buildsBefore = hostCell.Builds
  tile.OnClick.Invoke()
  pumpFrames(host, 2)

  Assert.Equal(1, clicks)
  Assert.Equal(buildsBefore + 1, hostCell.Builds)

[<Fact>]
let ``MetroPivot remounts child cells cleanly across repeated tab visits``() =
  use host = HeadlessWindowHost.create()
  host.Resize(900, 600, 900, 600)

  let mutable mountCount = 0
  let mutable selectedId = "first"

  let items = [|
    { Id = "first"; Header = "first" }
    { Id = "second"; Header = "second" }
  |]

  let childFactory =
    Func<Cell>(fun () ->
      mountCount <- mountCount + 1
      let instanceNumber = mountCount

      {
        new Cell() with
          override _.Build() : Blob =
            MetroText.body $"Mounted instance {instanceNumber}"
      })

  // The host keeps the cell: no search of the retained tree.
  let pivotCell =
    MetroPivot.create(
      (fun id -> selectedId <- id),
      (fun id ->
        match id with
        | "first" -> Cell.Mount<Cell>(childFactory, "first-child")
        | _ -> MetroText.body "Second tab")
    )

  let rootCell =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroPivot.defaults(items, selectedId),
        Func<_>(fun () -> pivotCell),
        "revisit-pivot"
      ))

  let window = Window(Root = rootCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)
  Assert.Equal(1, mountCount)

  // Visit second tab, then return to first tab twice, through the tab
  // buttons of the tree. The handler has no Rebuild call.
  for target in [| "second"; "first"; "second"; "first" |] do
    let mutable tree: Blob = null
    rootCell.DuringBuild(host, fun () -> tree <- pivotCell.View)

    let tab =
      match findBlobByKey(tree, $"pivot-tab-{target}") with
      | ValueSome blob -> blob :?> Button
      | ValueNone -> failwith $"Expected the tab button of '{target}'."

    tab.OnClick.Invoke()
    pumpFrames(host, 2)
    Assert.Equal(target, selectedId)

  Assert.Equal(3, mountCount)

[<Fact>]
let ``MetroLiveTileCell click rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable clicks = 0

  let faces = [|
    {
      Title = "Weather"
      Subtitle = ValueSome "Mostly sunny"
      Metric = ValueSome "72"
      AccentOverride = ValueNone
    }
    {
      Title = "Weather"
      Subtitle = ValueSome "Evening breeze"
      Metric = ValueSome "64"
      AccentOverride = ValueNone
    }
  |]

  let cell = MetroLiveTile.create(fun () -> clicks <- clicks + 1)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(MetroLiveTile.defaults faces, Func<_>(fun () -> cell), "live"))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // A real pointer click at the laid-out tile position drives its click
  // handler. A View read inside a build would give the button to the host.
  let buildsBefore = root.Builds

  PlatformInput
    .For(window)
    .PointerPress(
      1L,
      PointerDevice.Mouse,
      36.0,
      36.0,
      PointerButton.Primary,
      KeyModifiers.None,
      1.0f
    )

  PlatformInput
    .For(window)
    .PointerRelease(
      1L,
      PointerDevice.Mouse,
      36.0,
      36.0,
      PointerButton.Primary,
      KeyModifiers.None,
      1.0f
    )

  pumpFrames(host, 2)

  Assert.Equal(1, clicks)
  Assert.Equal(buildsBefore + 1, root.Builds)

[<Fact>]
let ``MetroCycleTileCell click rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable clicks = 0

  let faces = [|
    {
      Title = "News"
      Subtitle = ValueSome "Morning edition"
      Metric = ValueSome "12"
      AccentOverride = ValueNone
    }
    {
      Title = "News"
      Subtitle = ValueSome "Evening edition"
      Metric = ValueSome "8"
      AccentOverride = ValueNone
    }
  |]

  let cell = MetroCycleTile.create(fun () -> clicks <- clicks + 1)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroCycleTile.defaults faces,
        Func<_>(fun () -> cell),
        "cycle"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // A real pointer click at the laid-out tile position drives its click
  // handler. A View read inside a build would give the button to the host.
  let buildsBefore = root.Builds

  PlatformInput
    .For(window)
    .PointerPress(
      1L,
      PointerDevice.Mouse,
      36.0,
      36.0,
      PointerButton.Primary,
      KeyModifiers.None,
      1.0f
    )

  PlatformInput
    .For(window)
    .PointerRelease(
      1L,
      PointerDevice.Mouse,
      36.0,
      36.0,
      PointerButton.Primary,
      KeyModifiers.None,
      1.0f
    )

  pumpFrames(host, 2)

  Assert.Equal(1, clicks)
  Assert.Equal(buildsBefore + 1, root.Builds)

[<Fact>]
let ``MetroFlipTileCell click rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable clicks = 0

  let frontFace: MetroLiveTileFace = {
    Title = "Mail"
    Subtitle = ValueSome "3 unread"
    Metric = ValueSome "3"
    AccentOverride = ValueNone
  }

  let backFace: MetroLiveTileFace = {
    Title = "Photos"
    Subtitle = ValueSome "New album"
    Metric = ValueSome "24"
    AccentOverride = ValueNone
  }

  let cell = MetroFlipTile.create(fun () -> clicks <- clicks + 1)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroFlipTile.defaults(frontFace, backFace),
        Func<_>(fun () -> cell),
        "flip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // A real pointer click at the laid-out tile position drives its click
  // handler. A View read inside a build would give the button to the host.
  let buildsBefore = root.Builds

  PlatformInput
    .For(window)
    .PointerPress(
      1L,
      PointerDevice.Mouse,
      36.0,
      36.0,
      PointerButton.Primary,
      KeyModifiers.None,
      1.0f
    )

  PlatformInput
    .For(window)
    .PointerRelease(
      1L,
      PointerDevice.Mouse,
      36.0,
      36.0,
      PointerButton.Primary,
      KeyModifiers.None,
      1.0f
    )

  pumpFrames(host, 2)

  Assert.Equal(1, clicks)
  Assert.Equal(buildsBefore + 1, root.Builds)
