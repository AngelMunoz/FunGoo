module FunGoo.Metro.Tests.ListViewTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let private items = [|
  {
    Id = "mail"
    Label = "Mail"
    Caption = ValueSome "3 new"
    Count = ValueSome 3
    Disabled = false
  }
  {
    Id = "photos"
    Label = "Photos"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
  {
    Id = "maps"
    Label = ""
    Caption = ValueNone
    Count = ValueNone
    Disabled = true
  }
|]

[<Fact>]
let ``MetroListView maps props to the Metro list input``() =
  let props = {
    MetroListView.defaults items with
        Mode = MetroListSelectionMode.Multiple
        SelectedIds = [| "photos"; "maps" |]
        RowHeight = 52.0
        Height = ValueSome(Length.Px 240.0)
        AccessibilityName = ValueSome "Apps"
  }

  let input = MetroListView.toInput props
  Assert.Equal(3, input.Items.Length)

  let first = input.Items[0]
  Assert.Equal("mail", first.Id)
  Assert.Equal("Mail", first.Label)
  Assert.Equal(ValueSome "3 new", first.Caption)
  Assert.Equal(ValueSome 3, first.Count)
  Assert.False(first.Disabled)

  // An empty label stays empty. The control shows the identifier.
  let third = input.Items[2]
  Assert.Equal("", third.Label)
  Assert.Equal(ValueNone, third.Caption)
  Assert.Equal(ValueNone, third.Count)
  Assert.True(third.Disabled)

  Assert.True(input.Multiple)
  Assert.True([| "photos"; "maps" |] = input.SelectedIds)
  Assert.Equal(52.0, input.RowHeight)
  Assert.Equal(ValueSome(Length.Px 240.0), input.Height)
  Assert.Equal(ValueSome "Apps", input.AccessibilityName)

  // Defaults: single selection, no selection, the default row height.
  let defaults = MetroListView.toInput(MetroListView.defaults items)
  Assert.False(defaults.Multiple)
  Assert.Equal(0, defaults.SelectedIds.Length)
  Assert.Equal(MetroListView.defaultRowHeightPx, defaults.RowHeight)
  Assert.True(defaults.Height = ValueNone)
  Assert.Equal(ValueNone, defaults.AccessibilityName)

  // A row height that is not finite and positive selects the default.
  let invalidHeight =
    MetroListView.toInput { props with RowHeight = Double.NaN }

  Assert.Equal(MetroListView.defaultRowHeightPx, invalidHeight.RowHeight)

let private groupItems = [|
  {
    Id = "photos"
    Label = "Photos"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
  {
    Id = "mail"
    Label = "Mail"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
  {
    Id = "maps"
    Label = "Maps"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
  {
    Id = "news"
    Label = "News"
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
  {
    Id = "mystery"
    Label = ""
    Caption = ValueNone
    Count = ValueNone
    Disabled = false
  }
|]

let private groupOf(item: MetroListItem) : string =
  match item.Id with
  | "mail"
  | "maps" -> "Work"
  | "photos" -> "Personal"
  | "news" -> null
  | _ -> ""

[<Fact>]
let ``MetroListView flat props carry no sections``() =
  let input = MetroListView.toInput(MetroListView.defaults items)
  Assert.Equal(0, input.Sections.Length)
  Assert.Equal(3, input.Items.Length)

[<Fact>]
let ``MetroListView GroupKey files rows into sorted sections``() =
  let props = {
    MetroListView.defaults groupItems with
        GroupKey = ValueSome groupOf
        SelectedIds = [| "mail" |]
  }

  let input = MetroListView.toInput props

  // Grouped rows move to sections, so the flat row list stays empty and the
  // selection still names the selected row.
  Assert.Equal(0, input.Items.Length)
  Assert.True([| "mail" |] = input.SelectedIds)

  // Keys sort with the current culture: "#" before letters, then Personal
  // before Work. The null and empty keys share the "#" section.
  Assert.Equal(3, input.Sections.Length)
  Assert.Equal("#", input.Sections[0].Id)
  Assert.Equal("#", input.Sections[0].Label)
  Assert.Equal("Personal", input.Sections[1].Id)
  Assert.Equal("Personal", input.Sections[1].Label)
  Assert.Equal("Work", input.Sections[2].Id)
  Assert.Equal("Work", input.Sections[2].Label)

  Assert.True(
    [| "news"; "mystery" |] =
      (input.Sections[0].Items |> Array.map(fun row -> row.Id))
  )

  Assert.True(
    [| "photos" |] = (input.Sections[1].Items |> Array.map(fun row -> row.Id))
  )

  Assert.True(
    [| "mail"; "maps" |] =
      (input.Sections[2].Items |> Array.map(fun row -> row.Id))
  )

[<Fact>]
let ``MetroListView mounts a held cell inside a build``() =
  let cell = MetroListView.create ignore

  let props = {
    MetroListView.defaults items with
        SelectedIds = [| "photos" |]
        Height = ValueSome(Length.Px 220.0)
  }

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(props, Func<_>(fun () -> cell), "list"))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  Assert.NotNull(root.Captured)
  Assert.Equal("list", root.Captured.Key)

[<Fact>]
let ``MetroListView raises its events to the host callback``() =
  let events = ResizeArray<MetroListEvent>()
  let cell = MetroListView.create events.Add
  let listEvent = events.Add

  // The cell gives each event to the host cell through the host callback.
  cell.Raise(listEvent, MetroListEvent.SelectionChanged [| "photos" |])
  cell.Raise(listEvent, MetroListEvent.ItemClick "maps")

  assertListEqual(
    [
      MetroListEvent.SelectionChanged [| "photos" |]
      MetroListEvent.ItemClick "maps"
    ],
    List.ofSeq events
  )

[<Fact>]
let ``MetroListViewCell row click rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable selected: string array = Array.empty

  let cell =
    MetroListView.create(fun event ->
      match event with
      | MetroListEvent.SelectionChanged ids -> selected <- ids
      | _ -> ())

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(MetroListView.defaults items, Func<_>(fun () -> cell), "list"))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  // The rows are realized items, so a real pointer click at the laid-out
  // position of the second row drives its click handler.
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
  clickAt(100.0, MetroListView.defaultRowHeightPx * 1.5)
  pumpFrames(host, 2)

  Assert.True([| "photos" |] = selected)
  Assert.Equal(buildsBefore + 1, root.Builds)
