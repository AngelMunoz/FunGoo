module FunGoo.Metro.Tests.SemanticZoomTests

open System
open Xunit
open Goo
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

[<Fact>]
let ``MetroSemanticZoom shows one view and a zoom toggle``() =
  let events = ResizeArray<MetroSemanticZoomEvent>()
  let rendered = ResizeArray<bool>()

  let render(isZoomedOut: bool) : Blob =
    rendered.Add isZoomedOut
    Container(Key = (if isZoomedOut then "overview" else "detail"))

  let mutable isZoomedOut = false
  let mutable showToggle = true
  let mutable cellRef: MetroSemanticZoomCell voption = ValueNone

  let factory() : MetroSemanticZoomCell =
    let cell = MetroSemanticZoom.create(events.Add, render)
    cellRef <- ValueSome cell
    cell

  let input() : MetroSemanticZoomInput = {
    MetroSemanticZoom.defaults isZoomedOut with
        ShowToggleButton = showToggle
        AccessibilityName = ValueSome "Apps"
  }

  let root =
    CaptureCell.create(fun () ->
      MetroSemanticZoom.mount("zoom", input(), factory))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The view of a mounted cell reads only inside a build.
  let mutable tree: Blob = null

  let view() : Blob =
    root.DuringBuild(host, fun () -> tree <- cellRef.Value.View)
    tree

  // Zoomed in: the detail view and a toggle that offers to zoom out.
  let first = view() :?> Container
  Assert.Equal(AccessibilityRole.Group, first.Accessibility.Role)
  Assert.Equal("Apps", first.Accessibility.Name)
  Assert.Equal(2, childCount first)

  let viewPanel = requireBlobByKey(first, "zoom-view") :?> Container
  Assert.Equal(1, childCount viewPanel)
  Assert.Equal("detail", (childAt(viewPanel, 0)).Key)
  // The view read causes one more build, so the active view renders twice.
  assertListEqual([ false ], List.distinct(List.ofSeq rendered))

  let toggle = requireBlobByKey(first, "zoom-toggle") :?> Button
  Assert.Equal(AccessibilityRole.Button, toggle.Accessibility.Role)
  Assert.Equal("Zoom out", toggle.Accessibility.Name)
  toggle.OnClick.Invoke()
  assertListEqual([ MetroSemanticZoomEvent.ZoomOut ], List.ofSeq events)

  // Zoomed out: the overview view and a toggle that offers to zoom in.
  isZoomedOut <- true
  root.Rebuild()
  pumpFrames(host, 1)

  let zoomedTree = view()
  let zoomedView = requireBlobByKey(zoomedTree, "zoom-view") :?> Container
  Assert.Equal("overview", (childAt(zoomedView, 0)).Key)
  assertListEqual([ false; true ], List.distinct(List.ofSeq rendered))

  let zoomedInToggle = requireBlobByKey(zoomedTree, "zoom-toggle") :?> Button
  Assert.Equal("Zoom in", zoomedInToggle.Accessibility.Name)
  zoomedInToggle.OnClick.Invoke()

  assertListEqual(
    [ MetroSemanticZoomEvent.ZoomOut; MetroSemanticZoomEvent.ZoomIn ],
    List.ofSeq events
  )

  // A hidden toggle leaves the view only.
  showToggle <- false
  root.Rebuild()
  pumpFrames(host, 1)
  Assert.Equal(1, childCount(view()))

[<Fact>]
let ``MetroSemanticZoomCell zooms on request and honors reduced motion``() =
  let mutable zoomedOut = false
  let mutable zoomRef: MetroSemanticZoomCell voption = ValueNone
  let events = ResizeArray<MetroSemanticZoomEvent>()

  // The handler writes the state only. The zoom cell gives each zoom
  // request to the host cell, so the owner rule rebuilds the host.
  let onEvent(event: MetroSemanticZoomEvent) =
    events.Add event
    zoomedOut <- (event = MetroSemanticZoomEvent.ZoomOut)

  let render(isZoomedOut: bool) : Blob =
    Container(Key = (if isZoomedOut then "overview" else "detail"))

  let factory() : MetroSemanticZoomCell =
    let cell = MetroSemanticZoom.create(onEvent, render)
    zoomRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      MetroSemanticZoom.mount(
        "zoom",
        MetroSemanticZoom.defaults zoomedOut,
        factory
      ))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let cell = zoomRef.Value
  Assert.False(cell.IsZoomedOut)

  let mutable tree: Blob = null

  // Each view read causes one more build of the host.
  let view() : Blob =
    root.DuringBuild(host, fun () -> tree <- cell.View)
    tree

  let toggle() : Button =
    view() |> ignore
    requireBlobByKey(tree, "zoom-toggle") :?> Button

  // The key of the view content that the tree shows.
  let shownView() : string =
    view() |> ignore
    (childAt(requireBlobByKey(tree, "zoom-view"), 0)).Key

  // The toggle zooms out, and the view transition starts on paint. The host
  // rebuilds through the owner rule.
  let buildsBefore = root.Builds
  toggle().OnClick.Invoke()
  pumpFrames(host, 1)

  Assert.True(cell.IsZoomedOut)
  Assert.Equal("overview", shownView())
  Assert.True(root.Builds > buildsBefore)
  assertListEqual([ MetroSemanticZoomEvent.ZoomOut ], List.ofSeq events)

  // A request for the view that is already active raises nothing.
  cell.Handle(MetroSemanticZoomEvent.ZoomOut)
  assertListEqual([ MetroSemanticZoomEvent.ZoomOut ], List.ofSeq events)

  cell.Handle(MetroSemanticZoomEvent.ZoomIn)
  pumpFrames(host, 1)
  Assert.False(cell.IsZoomedOut)
  Assert.Equal("detail", shownView())

  assertListEqual(
    [ MetroSemanticZoomEvent.ZoomOut; MetroSemanticZoomEvent.ZoomIn ],
    List.ofSeq events
  )

  // Reduced motion: the view changes at once.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 1)
  toggle().OnClick.Invoke()
  pumpFrames(host, 1)

  Assert.True(cell.IsZoomedOut)
  Assert.Equal("overview", shownView())

[<Fact>]
let ``A tile of a zoom view belongs to the zoom cell so the host rebuilds itself``
  ()
  =
  // The host cell owns the zoom state. Its render callback builds one tile
  // whose click asks for the detail view.
  let mutable hostZoomedOut = false
  let mutable hostRebuildsItself = false
  let mutable hostRef: CaptureCell voption = ValueNone
  let mutable zoomRef: MetroSemanticZoomCell voption = ValueNone
  let mutable lastTile: Blob = null

  // The handler writes the state only. The zoom cell gives each zoom request
  // to the host cell, so the owner rule rebuilds the host.
  let onEvent(event: MetroSemanticZoomEvent) =
    hostZoomedOut <- (event = MetroSemanticZoomEvent.ZoomOut)

  // The zoom cell calls this callback inside its own Build.
  let render(_isZoomedOut: bool) : Blob =
    let tile =
      Button(
        Key = "pick",
        OnClick =
          (fun () ->
            hostZoomedOut <- false

            if hostRebuildsItself then
              hostRef |> ValueOption.iter(fun host -> host.Rebuild()))
      )

    lastTile <- tile
    tile

  let factory() : MetroSemanticZoomCell =
    let cell = MetroSemanticZoom.create(onEvent, render)
    zoomRef <- ValueSome cell
    cell

  let host =
    CaptureCell.create(fun () ->
      MetroSemanticZoom.mount(
        "zoom",
        MetroSemanticZoom.defaults hostZoomedOut,
        factory
      ))

  hostRef <- ValueSome host

  use windowHost = createHost(800, 600)
  let window = Window(Root = host)
  Metro.attach(window, darkConfig)
  window.Attach(windowHost) |> ignore
  pumpFrames(windowHost, 2)

  let cell = zoomRef.Value
  cell.Handle(MetroSemanticZoomEvent.ZoomOut)
  pumpFrames(windowHost, 1)
  Assert.True(cell.IsZoomedOut)

  // The zoom cell creates the tile, so it owns the callback. Without a
  // rebuild of the host, the zoom cell keeps its input.
  (lastTile :?> Button).OnClick.Invoke()
  pumpFrames(windowHost, 1)
  Assert.False(hostZoomedOut)
  Assert.True(cell.IsZoomedOut)

  // The host follows the contract and rebuilds itself. The zoom cell follows.
  hostRebuildsItself <- true
  (lastTile :?> Button).OnClick.Invoke()
  pumpFrames(windowHost, 1)
  Assert.False(cell.IsZoomedOut)
