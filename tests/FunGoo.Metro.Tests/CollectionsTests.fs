module FunGoo.Metro.Tests.CollectionsTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let private choices = [|
  {
    Id = "small"
    Label = "Small"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
  {
    Id = "medium"
    Label = "Medium"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
  {
    Id = "large"
    Label = "Large"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
|]

let private tiles = [|
  {
    Id = "photos"
    Label = "Photos"
    IconName = ValueSome "photo"
  }
  {
    Id = "maps"
    Label = "Maps"
    IconName = ValueSome "map"
  }
  {
    Id = "music"
    Label = "Music"
    IconName = ValueNone
  }
|]

[<Fact>]
let ``MetroListBox builds one box that holds the Metro list``() =
  let events = ResizeArray<MetroListEvent>()

  let root =
    CaptureCell.create(fun () ->
      MetroListBox.build(
        events.Add,
        "box-list",
        choices,
        ?height = ValueSome(Length.Px 200.0)
      ))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  let box = root.Captured :?> Container
  Assert.Equal(1, childCount box)

[<Fact>]
let ``MetroGridView mounts a held cell inside a build``() =
  let cell = MetroGridView.create ignore
  let props = MetroGridView.defaults tiles

  let root =
    CaptureCell.create(fun () ->
      Container()
        .Children([| Cell.Mount(props, Func<_>(fun () -> cell), "grid") |]))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  // The grid is one element in the children of the container.
  let container = root.Captured :?> Container
  Assert.Equal(1, childCount container)
  Assert.Equal("grid", childAt(container, 0).Key)

[<Fact>]
let ``MetroGridView defaults select multiple selection and the default tile size``
  ()
  =
  let props = MetroGridView.defaults tiles
  Assert.Equal(MetroListSelectionMode.Multiple, props.Mode)
  Assert.Equal(0, props.SelectedIds.Length)
  Assert.Equal(MetroGridView.defaultTilePx, props.TileSize)
  Assert.True(props.Height = ValueNone)
  Assert.True(props.AccessibilityName = ValueNone)

[<Fact>]
let ``MetroGridViewCell tile click rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable selected: string array = Array.empty

  let cell =
    MetroGridView.create(fun event ->
      match event with
      | MetroListEvent.SelectionChanged ids -> selected <- ids
      | _ -> ())

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroGridView.defaults tiles with
              Height = ValueSome(Length.Px 300.0)
        },
        Func<_>(fun () -> cell),
        "grid"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The tiles are realized items, so a real pointer click at the laid-out
  // position of the second tile drives its click handler.
  let clickAt(x: float, y: float) : unit =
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

  let buildsBefore = root.Builds
  clickAt(188.0, 60.0)
  pumpFrames(host, 2)

  Assert.True([| "maps" |] = selected)
  Assert.Equal(buildsBefore + 1, root.Builds)
