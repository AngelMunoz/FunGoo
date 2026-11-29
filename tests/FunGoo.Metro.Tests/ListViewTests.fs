module FunGoo.Metro.Tests.ListViewTests

open System
open Xunit
open Goo
open Goo.Widgets.Data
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
let ``MetroListView maps props to widget data without callbacks``() =
  let props = {
    MetroListView.defaults items with
        Mode = MetroListSelectionMode.Multiple
        SelectedIds = [| "photos"; "maps" |]
        RowHeight = 52.0
        Height = ValueSome(Length.Pixels 240.0)
        AccessibilityName = ValueSome "Apps"
  }

  let input = MetroListView.toInput props
  Assert.Equal(3, input.Items.Length)

  let first = input.Items[0]
  Assert.Equal("mail", first.Id)
  Assert.Equal("Mail", first.Label)
  Assert.Equal("3 new", first.Caption)
  Assert.Equal(Nullable 3, first.Count)
  Assert.False(first.Disabled)

  // An empty label, no caption, and no count pass as null. The widget shows
  // the identifier for a null label.
  let third = input.Items[2]
  Assert.Null(third.Label)
  Assert.Null(third.Caption)
  Assert.Null(third.Count)
  Assert.True(third.Disabled)

  Assert.True(input.Multiple)
  Assert.True([| "photos"; "maps" |] = input.SelectedIds)
  Assert.Equal(Nullable 52.0, input.RowHeight)
  Assert.Equal(Nullable(Length.Pixels 240.0), input.Height)
  Assert.Equal("Apps", input.AccessibilityName)

  // The pure mapping carries no callbacks.
  Assert.Null(input.OnSelectionChange)
  Assert.Null(input.OnClick)
  Assert.Null(input.ConfigureRow)
  Assert.Null(input.ConfigureRoot)

  // Defaults: single selection, no selection, the default row height.
  let defaults = MetroListView.toInput(MetroListView.defaults items)
  Assert.False(defaults.Multiple)
  Assert.Equal(0, defaults.SelectedIds.Length)
  Assert.Equal(Nullable MetroListView.defaultRowHeightPx, defaults.RowHeight)
  Assert.True(defaults.Height = Nullable())
  Assert.Null(defaults.AccessibilityName)

  // A row height that is not finite and positive selects the default.
  let invalidHeight =
    MetroListView.toInput { props with RowHeight = Double.NaN }

  Assert.Equal(
    Nullable MetroListView.defaultRowHeightPx,
    invalidHeight.RowHeight
  )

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

  // The pure mapping carries no callbacks.
  Assert.Null(input.OnSelectionChange)
  Assert.Null(input.OnClick)

[<Fact>]
let ``MetroListView mounts a held cell inside a build``() =
  let cell = MetroListView.create ignore

  let props = {
    MetroListView.defaults items with
        SelectedIds = [| "photos" |]
        Height = ValueSome(Length.Pixels 220.0)
  }

  let root =
    CaptureCell.create(fun () -> Cell.Mount("list", props, fun () -> cell))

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
  let listEvent = Action<MetroListEvent>(events.Add)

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
