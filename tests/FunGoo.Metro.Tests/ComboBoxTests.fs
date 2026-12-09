module FunGoo.Metro.Tests.ComboBoxTests

open System
open Xunit
open Goo
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let private options = [|
  {
    Id = "small"
    Label = "Small"
    Disabled = false
  }
  {
    Id = "medium"
    Label = ""
    Disabled = false
  }
  {
    Id = "large"
    Label = "Large"
    Disabled = true
  }
|]

/// Mounts `build` in a headless window and returns the built tree.
let private mountInWindow(build: unit -> Blob) : Blob =
  let root = CaptureCell.create(build)

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)
  root.Captured

[<Fact>]
let ``MetroComboBox maps props for a combo box and for an auto-suggest box``() =
  let combo = {
    MetroComboBox.defaults(options, "medium") with
        Placeholder = ValueSome "size"
        Width = ValueSome(Length.Px 160.0)
        AccessibilityName = ValueSome "Size"
  }

  let data = MetroComboBox.toData combo
  Assert.Equal(3, data.Items.Length)
  Assert.Equal("medium", data.Items[1].Id)

  // An empty label passes as null. The widget shows the identifier.
  Assert.Null(data.Items[1].Label)
  Assert.True(data.Items[2].Disabled)
  Assert.Equal("medium", data.SelectedId)
  Assert.False(data.Searchable)

  // A combo box without the search entry leaves the query to the widget.
  Assert.Null(data.Query)
  Assert.Equal("size", data.Placeholder)
  Assert.Equal(Nullable(Length.Px 160.0), data.Width)
  Assert.Equal("Size", data.AccessibilityName)
  Assert.Null(data.OnSelect)
  Assert.Null(data.OnQueryChange)
  Assert.Null(data.OnOpenChange)

  let suggest = MetroComboBox.toData(MetroComboBox.autoSuggest(options, "me"))

  Assert.True(suggest.Searchable)
  Assert.Equal("me", suggest.Query)
  Assert.Null(suggest.SelectedId)

  // A null query becomes an empty controlled query.
  let empty = MetroComboBox.toData(MetroComboBox.autoSuggest(options, null))
  Assert.Equal("", empty.Query)

[<Fact>]
let ``MetroComboBox mounts a combo box and an auto-suggest box in a window``() =
  let events = ResizeArray<MetroComboBoxEvent>()
  let cell = MetroComboBox.create events.Add
  let comboProps = MetroComboBox.defaults(options, "small")

  // The host keeps the cell and mounts it with the props of each variant.
  Assert.NotNull(
    mountInWindow(fun () ->
      Cell.Mount<MetroComboBoxProps, MetroComboBoxCell>(
        comboProps,
        Func<MetroComboBoxCell>(fun () -> cell),
        "combo"
      ))
  )

  Assert.NotNull(
    mountInWindow(fun () ->
      Cell.Mount<MetroComboBoxProps, MetroComboBoxCell>(
        MetroComboBox.autoSuggest(options, "m"),
        Func<MetroComboBoxCell>(fun () -> cell),
        "suggest"
      ))
  )

  // The host receives no event until a user operates the control.
  assertListEqual([], List.ofSeq events)
