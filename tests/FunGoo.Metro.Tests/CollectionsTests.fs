module FunGoo.Metro.Tests.CollectionsTests

open System
open Xunit
open Goo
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
        .Children(
          [| Cell.Mount(props, Func<_>(fun () -> cell), "grid") :> Blob |]
        ))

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
