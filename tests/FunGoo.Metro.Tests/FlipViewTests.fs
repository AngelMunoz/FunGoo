module FunGoo.Metro.Tests.FlipViewTests

open System
open System.Diagnostics
open System.Threading
open Xunit
open Goo
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let private items = [|
  {
    Id = "alpha"
    AccessibilityName = "Alpha"
  }
  {
    Id = "beta"
    AccessibilityName = "Beta"
  }
  { Id = "gamma"; AccessibilityName = "" }
|]

let private darkConfig = {
  MetroConfig.defaultConfig with
      Mode = MetroMode.Dark
      Accent = MetroAccentKind.Blue
}

let private pointer(x: float, y: float) : PointerEvent = pointerEvent(x, y)

[<Fact>]
let ``MetroFlipView builds one panel edge buttons and indicator dots``() =
  let rendered = ResizeArray<string>()
  // Each navigation request gives the identifier of the requested item.
  let selected = ResizeArray<string>()

  let render(id: string) : Blob =
    rendered.Add id
    Container(Key = $"content-{id}")

  let mutable source: MetroFlipViewItem array = items
  let mutable selectedId = "alpha"
  let mutable showNavigation = true
  let mutable showIndicators = true
  let cell = MetroFlipView.create(selected.Add, render)

  let input() : MetroFlipViewInput = {
    MetroFlipView.defaults(source, selectedId) with
        ShowNavigation = showNavigation
        ShowIndicators = showIndicators
        AccessibilityName = ValueSome "Highlights"
  }

  // The host keeps the cell and mounts it with the input of each build.
  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input(), Func<_>(fun () -> cell), "flip"))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The view of a mounted cell reads only inside a build.
  let mutable tree: Blob = null

  let view() : Blob =
    root.DuringBuild(host, fun () -> tree <- cell.View)
    tree

  // A change of the selected item starts a slide. Its timer follows the wall
  // clock, so the test waits in real time.
  let waitForSlideEnd() =
    let watch = Stopwatch.StartNew()

    while cell.IsSliding && watch.ElapsedMilliseconds < 2000L do
      Thread.Sleep 10
      host.RenderFrame(TimeSpan.FromSeconds 0.016)

    Assert.False(cell.IsSliding)

  // First item: one active panel, two edge buttons, one indicator row.
  let viewport = childAt(view(), 0) :?> Container
  Assert.Equal(AccessibilityRole.List, viewport.Accessibility.Role)
  Assert.Equal("Highlights", viewport.Accessibility.Name)
  Assert.Equal(4, childCount viewport)

  let active = requireBlobByKey(viewport, "flip-active") :?> Container
  Assert.Equal(AccessibilityRole.ListItem, active.Accessibility.Role)
  Assert.Equal("Alpha", active.Accessibility.Name)
  Assert.Equal(Nullable true, active.Accessibility.Selected)
  Assert.Equal(1, childCount active)

  // The view read causes one more build, so the active item renders twice.
  assertListEqual([ "alpha" ], List.distinct(List.ofSeq rendered))

  // The previous button is disabled on the first item and raises no event.
  let previous = requireBlobByKey(viewport, "flip-previous") :?> Button
  let next = requireBlobByKey(viewport, "flip-next") :?> Button
  Assert.Equal(AccessibilityRole.Button, previous.Accessibility.Role)
  Assert.True(previous.Disabled)
  Assert.False(previous.Focusable)
  Assert.Null(previous.OnClick)
  Assert.False(next.Disabled)
  next.OnClick.Invoke()
  assertListEqual([ "beta" ], List.ofSeq selected)

  // Indicator dots report the item names and raise navigation requests.
  let dots = requireBlobByKey(viewport, "flip-indicators") :?> Container
  Assert.Equal(AccessibilityRole.TabList, dots.Accessibility.Role)
  Assert.Equal(3, childCount dots)
  let secondDot = childAt(dots, 1) :?> Button
  let thirdDot = childAt(dots, 2) :?> Button
  Assert.Equal(AccessibilityRole.Tab, secondDot.Accessibility.Role)
  Assert.Equal("Beta", secondDot.Accessibility.Name)
  Assert.Equal(Nullable false, secondDot.Accessibility.Selected)
  Assert.Equal("gamma", thirdDot.Accessibility.Name)
  secondDot.OnClick.Invoke()
  thirdDot.OnClick.Invoke()

  // Keys: Home, End, PageUp, PageDown, Left, Right.
  let firstTree = view()

  Assert.NotNull(box((firstTree :?> Element).OnKeyDown))

  pressKey(firstTree :?> Element, Key.PageDown) |> ignore
  pressKey(firstTree :?> Element, Key.End) |> ignore
  pressKey(firstTree :?> Element, Key.Home) |> ignore
  pressKey(firstTree :?> Element, Key.Left) |> ignore
  pressKey(firstTree :?> Element, Key.Right) |> ignore

  // The host does not change the selection here, so the active item stays.
  // On the first item, Home and Left raise no request.
  assertListEqual(
    [ "beta"; "beta"; "gamma"; "beta"; "gamma"; "beta" ],
    List.ofSeq selected
  )

  // On the last item, Home goes to the first item, Right raises no event,
  // and Left goes back one item.
  selectedId <- "gamma"
  selected.Clear()
  root.RebuildCell()
  pumpFrames(host, 1)

  let lastTree = view()

  pressKey(lastTree :?> Element, Key.Home) |> ignore
  pressKey(lastTree :?> Element, Key.Right) |> ignore
  pressKey(lastTree :?> Element, Key.Left) |> ignore

  assertListEqual([ "alpha"; "beta" ], List.ofSeq selected)

  Assert.True(
    (requireBlobByKey(childAt(lastTree, 0), "flip-next") :?> Button).Disabled
  )

  Assert.False(
    (requireBlobByKey(childAt(lastTree, 0), "flip-previous") :?> Button)
      .Disabled
  )

  // The slide to the new item ends before the next step.
  waitForSlideEnd()

  // Hidden chrome leaves the content panel only.
  showNavigation <- false
  showIndicators <- false
  root.RebuildCell()
  pumpFrames(host, 1)
  Assert.Equal(1, childCount(childAt(view(), 0)))

  // A single item shows no edge buttons and no dots.
  showNavigation <- true
  showIndicators <- true
  source <- [| items[0] |]
  root.RebuildCell()
  pumpFrames(host, 1)
  let singleViewport = childAt(view(), 0) :?> Container
  Assert.Equal(1, childCount singleViewport)
  Assert.True(findBlobByKey(singleViewport, "flip-next").IsNone)

  // No items: an empty viewport that renders no item.
  source <- Array.empty
  rendered.Clear()
  root.RebuildCell()
  pumpFrames(host, 1)
  Assert.Equal(0, childCount(childAt(view(), 0)))
  Assert.Equal(0, rendered.Count)

[<Fact>]
let ``MetroFlipViewCell slides on navigation and honors reduced motion``() =
  let mutable selectedId = "alpha"
  let rendered = ResizeArray<string>()

  // The handler writes the state only. The flip view gives each navigation
  // request to the host cell, so the owner rule rebuilds the host.
  let onSelect(id: string) = selectedId <- id

  let renderItem(id: string) : Blob =
    rendered.Add id
    Container(Key = $"content-{id}")

  // The host keeps the cell and mounts it with the input of each build.
  let cell = MetroFlipView.create(onSelect, renderItem)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroFlipView.defaults(items, selectedId),
        Func<_>(fun () -> cell),
        "flip"
      ))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)


  Assert.False(cell.IsSliding)
  assertListEqual([ "alpha" ], List.ofSeq rendered)

  let mutable tree: Blob = null

  let viewport() : Container =
    root.DuringBuild(host, fun () -> tree <- cell.View)
    childAt(tree, 0) :?> Container

  // Slide timers follow the wall clock, so the test waits in real time.
  let stopwatch = Stopwatch.StartNew()

  let waitForSlideEnd() =
    let started = stopwatch.ElapsedMilliseconds

    while cell.IsSliding && stopwatch.ElapsedMilliseconds - started < 2000L do
      Thread.Sleep 10
      host.RenderFrame(TimeSpan.FromSeconds 0.016)

    if cell.IsSliding then
      failwith "The slide did not end within two seconds."

  // Next: the outgoing item leads. The host rebuilds through the owner rule.
  let buildsBefore = root.Builds
  (requireBlobByKey(viewport(), "flip-next") :?> Button).OnClick.Invoke()
  pumpFrames(host, 1)

  Assert.Equal("beta", selectedId)
  Assert.True(root.Builds > buildsBefore)
  Assert.True(cell.IsSliding)
  Assert.Equal(ValueSome "alpha", cell.OutgoingId)

  let sliding = viewport()
  Assert.Equal("flip-outgoing", (childAt(sliding, 0) :?> Container).Key)
  Assert.Equal("flip-active", (childAt(sliding, 1) :?> Container).Key)

  // Frames pass without a rebuild of the cell or of the item content.
  let buildsDuringSlide = rendered.Count

  for _ = 1 to 6 do
    host.RenderFrame(TimeSpan.FromSeconds 0.016)

  Assert.Equal(buildsDuringSlide, rendered.Count)
  Assert.True(cell.IsSliding)

  // The slide timer ends the slide and the tree holds the active panel only.
  waitForSlideEnd()
  Assert.False(cell.IsSliding)
  Assert.Equal(ValueNone, cell.OutgoingId)

  let settled = viewport()
  let settledPanel = childAt(settled, 0) :?> Container
  Assert.Equal("flip-active", settledPanel.Key)
  Assert.Equal("Beta", settledPanel.Accessibility.Name)
  Assert.Equal(4, childCount settled)

  // Previous: the active item leads and the old item slides out after it.
  (requireBlobByKey(settled, "flip-previous") :?> Button).OnClick.Invoke()
  pumpFrames(host, 1)

  Assert.Equal("alpha", selectedId)
  Assert.Equal(ValueSome "beta", cell.OutgoingId)

  let backward = viewport()
  Assert.Equal("flip-active", (childAt(backward, 0) :?> Container).Key)
  Assert.Equal("flip-outgoing", (childAt(backward, 1) :?> Container).Key)
  waitForSlideEnd()

  // A left swipe shows the next item. A right swipe shows the previous item.
  let atAlpha = viewport()
  atAlpha.OnPointerDown.Invoke(pointer(240.0, 100.0))
  atAlpha.OnPointerMove.Invoke(pointer(200.0, 102.0))
  atAlpha.OnPointerUp.Invoke(pointer(160.0, 104.0))
  pumpFrames(host, 1)
  Assert.Equal("beta", selectedId)
  waitForSlideEnd()

  let atBeta = viewport()
  atBeta.OnPointerDown.Invoke(pointer(120.0, 100.0))
  atBeta.OnPointerMove.Invoke(pointer(160.0, 102.0))
  atBeta.OnPointerUp.Invoke(pointer(200.0, 102.0))
  pumpFrames(host, 1)
  Assert.Equal("alpha", selectedId)
  waitForSlideEnd()

  // A short swipe and a vertical swipe do not navigate.
  let stillAlpha = viewport()
  stillAlpha.OnPointerDown.Invoke(pointer(200.0, 100.0))
  stillAlpha.OnPointerUp.Invoke(pointer(170.0, 102.0))
  stillAlpha.OnPointerDown.Invoke(pointer(200.0, 100.0))
  stillAlpha.OnPointerMove.Invoke(pointer(170.0, 160.0))
  stillAlpha.OnPointerUp.Invoke(pointer(160.0, 220.0))
  pumpFrames(host, 1)
  Assert.Equal("alpha", selectedId)

  // A canceled gesture does not navigate.
  let canceledFrom = viewport()
  canceledFrom.OnPointerDown.Invoke(pointer(240.0, 100.0))
  canceledFrom.OnPointerMove.Invoke(pointer(200.0, 102.0))
  canceledFrom.OnPointerCancel.Invoke(pointer(200.0, 102.0))
  canceledFrom.OnPointerUp.Invoke(pointer(160.0, 104.0))
  pumpFrames(host, 1)
  Assert.Equal("alpha", selectedId)

  // Reduced motion: navigation is instant and no slide runs.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 1)

  (requireBlobByKey(viewport(), "flip-next") :?> Button).OnClick.Invoke()
  pumpFrames(host, 1)

  Assert.Equal("beta", selectedId)
  Assert.False(cell.IsSliding)
  Assert.Equal(ValueNone, cell.OutgoingId)

  // The tree shows the new active item and no outgoing item.
  let instant = viewport()

  let activePanel = requireBlobByKey(instant, "flip-active") :?> Container
  Assert.Equal("Beta", activePanel.Accessibility.Name)
  Assert.True(findBlobByKey(instant, "flip-outgoing").IsNone)

  // An unknown identifier activates the first item.
  selectedId <- "unknown"
  rendered.Clear()
  root.RebuildCell()
  pumpFrames(host, 1)
  assertListEqual([ "alpha" ], List.ofSeq rendered)

[<Fact>]
let ``MetroFlipViewCell navigation rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable selectedId = "alpha"

  let cell =
    MetroFlipView.create(
      (fun id -> selectedId <- id),
      (fun id -> Container(Key = $"content-{id}") :> Blob)
    )

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroFlipView.defaults(items, "alpha"),
        Func<_>(fun () -> cell),
        "flip"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let buildsBefore = root.Builds
  cell.Handle(MetroFlipViewEvent.Navigate 1)
  pumpFrames(host, 2)

  Assert.Equal("beta", selectedId)
  Assert.Equal(buildsBefore + 1, root.Builds)
