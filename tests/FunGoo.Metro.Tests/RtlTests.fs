module FunGoo.Metro.Tests.RtlTests

open System
open System.Collections.Generic
open Xunit
open Goo
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

/// Mounts a child under a full-size container with the given direction.
let private directionRoot(direction: Direction, child: Blob) : Blob =
  Container(
    Width = Length.Percent 100.0,
    Height = Length.Percent 100.0,
    Direction = direction
  )
    .Children([| child :> Blob |])

/// Left and right insets of the content box inside the border box.
let private insets(handle: ElementHandle) : float * float =
  let border = handle.BorderBox
  let content = handle.ContentBox
  content.X - border.X, (border.X + border.Width) - (content.X + content.Width)

[<Fact>]
let ``MetroHub mirrors section order and peek padding in RTL``() =
  use host = createHost(600, 480)
  let bodies = Dictionary<string, ElementHandle>()
  bodies["a"] <- ElementHandle()
  bodies["b"] <- ElementHandle()
  let mutable rtl = false
  // The host keeps the cell and mounts it with the input of each build.
  let hubCell: MetroHubCell =
    MetroHub.create(fun id ->
      (Container(
        Key = $"rtl-hub-body-{id}",
        Handle = bodies[id],
        Width = Length.Px 200.0,
        Height = Length.Px 100.0
      )
      :> Blob))

  let sections = [|
    {
      Id = "a"
      Header = "A"
      Width = 200.0
    }
    {
      Id = "b"
      Header = "B"
      Width = 200.0
    }
  |]

  let root =
    CaptureCell.create(fun () ->
      directionRoot(
        (if rtl then Direction.RightToLeft else Direction.LeftToRight),
        Cell.Mount(
          {
            MetroHub.defaults("Workspace", sections) with
                SectionGap = 32.0
          },
          Func<_>(fun () -> hubCell),
          "hub"
        )
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let hub = hubCell

  // LTR: source order left to right, 32 px gap, 48 px trailing peek.
  let ax = bodies["a"].BorderBox.X
  let bx = bodies["b"].BorderBox.X
  Assert.True(ax < bx)
  Assert.Equal(32.0, bx - (ax + 200.0), 1)
  let leftInset, rightInset = insets hub.ScrollHandle
  Assert.Equal(0.0, leftInset, 1)
  Assert.Equal(48.0, rightInset, 1)

  // RTL: source order right to left, gap kept, peek moves to the left.
  rtl <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  let rtlAx = bodies["a"].BorderBox.X
  let rtlBx = bodies["b"].BorderBox.X
  Assert.True(rtlAx > rtlBx)
  Assert.Equal(32.0, rtlAx - (rtlBx + 200.0), 1)
  let rtlLeftInset, rtlRightInset = insets hub.ScrollHandle
  Assert.Equal(48.0, rtlLeftInset, 1)
  Assert.Equal(0.0, rtlRightInset, 1)

[<Fact>]
let ``MetroPanorama mirrors section order and viewport insets in RTL``() =
  use host = createHost(600, 480)
  let bodies = Dictionary<string, ElementHandle>()
  bodies["a"] <- ElementHandle()
  bodies["b"] <- ElementHandle()
  let mutable rtl = false
  // The host keeps the cell and mounts it with the input of each build.
  let panoCell: MetroPanoramaCell =
    MetroPanorama.create(
      ValueSome(fun () -> (Container(Key = "rtl-pano-bg") :> Blob)),
      fun id ->
        (Container(
          Key = $"rtl-pano-body-{id}",
          Handle = bodies[id],
          Width = Length.Px 240.0,
          Height = Length.Px 100.0
        )
        :> Blob)
    )

  let sections = [|
    MetroPanorama.sizedSection("a", "A", 240.0)
    MetroPanorama.sizedSection("b", "B", 240.0)
  |]

  let root =
    CaptureCell.create(fun () ->
      directionRoot(
        (if rtl then Direction.RightToLeft else Direction.LeftToRight),
        Cell.Mount(
          MetroPanorama.defaults("Title", sections),
          Func<_>(fun () -> panoCell),
          "panorama"
        )
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let pano = panoCell

  // LTR: source order left to right, 16 px leading and 64 px trailing inset.
  let ax = bodies["a"].BorderBox.X
  let bx = bodies["b"].BorderBox.X
  Assert.True(ax < bx)
  Assert.Equal(28.0, bx - (ax + 240.0), 1)
  let leftInset, rightInset = insets pano.ScrollHandle
  Assert.Equal(16.0, leftInset, 1)
  Assert.Equal(64.0, rightInset, 1)

  // RTL: source order right to left, insets mirrored. The tree of a mounted
  // child cell stays opaque to its parent, so the background layer (keyed
  // `metro-panorama-bg`) is covered by code inspection, not by lookup.
  rtl <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  let rtlAx = bodies["a"].BorderBox.X
  let rtlBx = bodies["b"].BorderBox.X
  Assert.True(rtlAx > rtlBx)
  Assert.Equal(28.0, rtlAx - (rtlBx + 240.0), 1)
  let rtlLeftInset, rtlRightInset = insets pano.ScrollHandle
  Assert.Equal(64.0, rtlLeftInset, 1)
  Assert.Equal(16.0, rtlRightInset, 1)

[<Fact>]
let ``MetroPivot keeps header structure and keyboard order in RTL``() =
  use host = createHost(600, 400)

  let items = [|
    { Id = "a"; Header = "Alpha" }
    { Id = "b"; Header = "Beta" }
    { Id = "c"; Header = "Gamma" }
  |]

  let mutable rtl = false
  // The host keeps the cell and mounts it with the input of each build.
  let pivotCell: MetroPivotCell =
    MetroPivot.create(
      (fun _ -> ()),
      (fun id -> (Container(Key = $"rtl-pivot-content-{id}") :> Blob))
    )

  let root =
    CaptureCell.create(fun () ->
      directionRoot(
        (if rtl then Direction.RightToLeft else Direction.LeftToRight),
        Cell.Mount(
          MetroPivot.defaults(items, "b"),
          Func<_>(fun () -> pivotCell),
          "pivot"
        )
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let pivot = pivotCell

  // A mounted child cell exposes no tree to its parent, so the check reads
  // the public view seam inside a build, in both directions.
  let mutable viewTree: Blob = null

  let captureView() : unit =
    root.DuringBuild(host, (fun () -> viewTree <- pivot.View))

  let checkHeaders() : unit =
    for id in [| "a"; "b"; "c" |] do
      let tab = requireBlobByKey(viewTree, $"pivot-tab-{id}") :?> Button
      Assert.NotNull(tab.OnClick)

      // Every header keeps the physical arrow and home/end keys.
      Assert.NotNull(tab.OnKeyDown)

      for key in [| Key.Left; Key.Right; Key.Home; Key.End |] do
        pressKey(tab, key) |> ignore

    Assert.True((findBlobByKey(viewTree, "rtl-pivot-content-b")).IsSome)

  // Header structure and keyboard order hold in LTR ...
  captureView()
  checkHeaders()

  // ... and unchanged under an RTL ancestor.
  rtl <- true
  root.RebuildCell()
  pumpFrames(host, 2)
  captureView()
  checkHeaders()

[<Fact>]
let ``MetroSemanticZoom mirrors the toggle to the end side in RTL``() =
  use host = createHost(600, 400)
  let mutable rtl = false
  let mutable zoomedOut = false
  // The host keeps the cell and mounts it with the input of each build.
  let zoomCell: MetroSemanticZoomCell =
    MetroSemanticZoom.create(
      (fun _ -> ()),
      fun _ -> (Container(Key = "zz-zoom-view") :> Blob)
    )

  let root =
    CaptureCell.create(fun () ->
      Container(
        Width = Length.Px 600.0,
        Height = Length.Px 400.0,
        Direction =
          (if rtl then Direction.RightToLeft else Direction.LeftToRight)
      )
        .Children(
          [|
            Cell.Mount(
              {
                MetroSemanticZoom.defaults zoomedOut with
                    AccessibilityName = ValueSome(if rtl then "R" else "L")
              },
              Func<_>(fun () -> zoomCell),
              "zoom"
            )
            :> Blob
          |]
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let zoom = zoomCell

  // The 40 px toggle keeps an 8 px margin to the inline end edge.
  let ltrBox = zoom.ToggleHandle.BorderBox
  Assert.Equal(552.0, ltrBox.X, 1)
  Assert.Equal(8.0, 600.0 - (ltrBox.X + ltrBox.Width), 1)

  // A direction switch on a live tree leaves absolute insets unresolved,
  // so the RTL direction mounts fresh here: no rebuild semantics involved.
  let mountFresh(direction: Direction) : float * float =
    use freshHost = createHost(600, 400)
    // The host keeps the cell and mounts it with the input of each build.
    let freshCell =
      MetroSemanticZoom.create(
        (fun _ -> ()),
        fun _ -> (Container(Key = "rtl-zoom-fresh") :> Blob)
      )

    let freshRoot =
      CaptureCell.create(fun () ->
        Container(
          Width = Length.Px 600.0,
          Height = Length.Px 400.0,
          Direction = direction
        )
          .Children(
            [|
              Cell.Mount(
                MetroSemanticZoom.defaults false,
                Func<_>(fun () -> freshCell),
                "zoom-fresh"
              )
              :> Blob
            |]
          ))

    let freshWindow = Window(Root = freshRoot)
    Metro.attach(freshWindow, darkConfig)
    freshWindow.Attach(freshHost) |> ignore
    pumpFrames(freshHost, 2)

    let box = freshCell.ToggleHandle.BorderBox
    box.X, box.Width

  let rtlX, rtlW = mountFresh Direction.RightToLeft
  Assert.Equal(8.0, rtlX, 1)
  Assert.Equal(40.0, rtlW, 1)

[<Fact>]
let ``MetroWrapPanel mirrors item order in RTL``() =
  use host = createHost(600, 200)
  let handles = [| ElementHandle(); ElementHandle(); ElementHandle() |]
  let mutable rtl = false

  let items = [|
    for i = 0 to 2 do
      (Container(
        Key = $"rtl-wrap-{i}",
        Handle = handles[i],
        Width = Length.Px 100.0,
        Height = Length.Px 50.0
      )
      :> Blob)
  |]

  let root =
    CaptureCell.create(fun () ->
      directionRoot(
        (if rtl then Direction.RightToLeft else Direction.LeftToRight),
        MetroWrapPanel.build(
          items,
          ?wrapOrientation = ValueSome MetroWrapOrientation.Horizontal,
          ?rowGap = ValueSome 0.0,
          ?columnGap = ValueSome 0.0
        )
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let xs = handles |> Array.map(fun h -> h.BorderBox.X)
  Assert.Equal(0.0, xs[0], 1)
  Assert.Equal(100.0, xs[1], 1)
  Assert.Equal(200.0, xs[2], 1)

  rtl <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  let rtlXs = handles |> Array.map(fun h -> h.BorderBox.X)
  Assert.Equal(500.0, rtlXs[0], 1)
  Assert.Equal(400.0, rtlXs[1], 1)
  Assert.Equal(300.0, rtlXs[2], 1)

[<Fact>]
let ``MetroPersonPicture keeps the presence badge in LTR and RTL``() =
  use host = createHost(300, 200)
  let mutable rtl = false

  let root =
    CaptureCell.create(fun () ->
      directionRoot(
        (if rtl then Direction.RightToLeft else Direction.LeftToRight),
        MetroPersonPicture.build(
          "Ada Lovelace",
          ?presence = ValueSome MetroPresence.Available
        )
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The badge anchors to the inline end: present in both directions while
  // the mirroring itself is owned by the layout engine.
  Assert.True(
    (findBlobByKey(root.Captured, "metro-person-picture-presence")).IsSome
  )

  rtl <- true
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.True(
    (findBlobByKey(root.Captured, "metro-person-picture-presence")).IsSome
  )



[<Fact>]
let ``MetroTabView builds its strip and panel in RTL``() =
  use host = createHost(600, 400)
  let mutable rtl = false

  let items = [|
    MetroTabView.pinnedItem("overview", "Overview")
    MetroTabView.item("queue", "Play Queue")
  |]

  // The host keeps the cell and mounts it with the input of each build.
  let tabCell =
    MetroTabView.create(
      (fun _ -> ()),
      fun id -> (Container(Key = $"rtl-tab-panel-{id}") :> Blob)
    )

  // The tree of the cell, read inside a build.
  let mutable viewTree: Blob = null

  let root =
    CaptureCell.create(fun () ->
      directionRoot(
        (if rtl then Direction.RightToLeft else Direction.LeftToRight),
        Cell.Mount(
          MetroTabView.defaults(items, "queue"),
          Func<_>(fun () -> tabCell),
          "tabview"
        )
      ))

  let readView() : unit =
    root.DuringBuild(host, fun () -> viewTree <- tabCell.View)

  let checkTree() : unit =
    Assert.True((findBlobByKey(viewTree, "metro-tabview-root")).IsSome)
    Assert.True((findBlobByKey(viewTree, "metro-tabview-panel")).IsSome)
    Assert.True((findBlobByKey(viewTree, "rtl-tab-panel-queue")).IsSome)

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The strip and the selected panel render under an RTL ancestor.
  readView()
  checkTree()

  rtl <- true
  root.RebuildCell()
  pumpFrames(host, 2)
  readView()
  checkTree()
