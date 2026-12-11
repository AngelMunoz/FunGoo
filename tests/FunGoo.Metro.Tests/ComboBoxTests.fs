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

  Assert.Equal(3, combo.Options.Length)
  Assert.Equal("medium", combo.Options[1].Id)

  // An empty label stays empty. The control shows the identifier.
  Assert.Equal("", combo.Options[1].Label)
  Assert.True(combo.Options[2].Disabled)
  Assert.Equal("medium", combo.SelectedId)
  Assert.False(combo.Searchable)
  Assert.Equal("", combo.Query)
  Assert.Equal(ValueSome "size", combo.Placeholder)
  Assert.Equal(ValueSome(Length.Px 160.0), combo.Width)
  Assert.Equal(ValueSome "Size", combo.AccessibilityName)

  let suggest = MetroComboBox.autoSuggest(options, "me")

  Assert.True(suggest.Searchable)
  Assert.Equal("me", suggest.Query)
  Assert.Equal("", suggest.SelectedId)

  // A null query becomes an empty controlled query.
  let empty = MetroComboBox.autoSuggest(options, null)
  Assert.Equal("", empty.Query)

[<Fact>]
let ``MetroComboBox mounts a combo box and an auto-suggest box in a window``() =
  let events = ResizeArray<MetroComboBoxEvent>()

  let comboProps = MetroComboBox.defaults(options, "small")

  // Each window mounts a fresh cell: Goo forbids remounting a disposed cell.
  Assert.NotNull(
    mountInWindow(fun () ->
      Cell.Mount<MetroComboBoxProps, MetroComboBoxCell>(
        comboProps,
        Func<MetroComboBoxCell>(fun () -> MetroComboBox.create events.Add),
        "combo"
      ))
  )

  Assert.NotNull(
    mountInWindow(fun () ->
      Cell.Mount<MetroComboBoxProps, MetroComboBoxCell>(
        MetroComboBox.autoSuggest(options, "m"),
        Func<MetroComboBoxCell>(fun () -> MetroComboBox.create events.Add),
        "suggest"
      ))
  )

  // The host receives no event until a user operates the control.
  assertListEqual([], List.ofSeq events)

[<Fact>]
let ``MetroComboBoxCell open change rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable isOpen = false

  // The host keeps the cell. Its handler writes state only, with no
  // Rebuild call.
  let comboCell =
    MetroComboBox.create(fun event ->
      match event with
      | MetroComboBoxEvent.OpenChanged o -> isOpen <- o
      | _ -> ())

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroComboBox.defaults(options, "small"),
        Func<_>(fun () -> comboCell),
        "combo"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- comboCell.View)

  let trigger =
    match findBlobByKey(tree, "trigger") with
    | ValueSome blob -> blob :?> Button
    | ValueNone -> failwith "Expected the combo trigger button."

  let buildsBefore = root.Builds
  trigger.OnClick.Invoke()
  pumpFrames(host, 2)

  Assert.True(isOpen)
  Assert.Equal(buildsBefore + 1, root.Builds)
