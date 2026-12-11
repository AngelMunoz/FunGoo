module FunGoo.Metro.Tests.ListPickerFixTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let pickerItems(count: int) : MetroListPickerItem array =
  [| 1..count |]
  |> Array.map(fun i -> {
    Id = $"i-{i}"
    Label = $"Item {i}"
    IconName = ValueNone
    Disabled = false
  })

// The content of the first text below the blob that is one of the labels.
// Fails when no such text exists.
let findText(blob: Blob, labels: string list) : string =
  let rec find(blob: Blob) : string voption =
    match blob with
    | :? Text as text when List.contains text.Content labels ->
      ValueSome text.Content
    | _ ->
      let mutable found = ValueNone

      for i in 0 .. childCount blob - 1 do
        found <-
          (match found with
           | ValueSome _ -> found
           | ValueNone -> find(childAt(blob, i)))

      found

  match find blob with
  | ValueSome content -> content
  | ValueNone -> failwith $"Expected a text with one of {labels}."

// Ceiling in bytes for one view read of an open overlay with 1000 items. Two
// times the measured 22104 B in Release and 23072 B in Debug on 2026-11-24.
let overlayViewAllocationCeiling = 47104L

// Ceiling in bytes for one warm read of the inline view with five items. Two
// times the measured 26792 B in Release and 27960 B in Debug on 2026-11-24.
let inlineViewAllocationCeiling = 56320L

let mountPicker
  (
    host: EmbeddedWindowHost,
    input: MetroListPickerInput,
    onEvent: MetroListPickerEvent -> unit
  ) : CaptureCell * MetroListPickerCell =
  // The host keeps the cell and mounts it.
  let picker = MetroListPicker.create onEvent

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input, Func<_>(fun () -> picker), "picker"))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 4)

  (root, picker)

[<Fact>]
let ``the overlay sheet stays inside a small window``() =
  use host = createHost(600, 400)

  let _, picker =
    mountPicker(
      host,
      {
        MetroListPicker.defaults(pickerItems 1000, "i-1") with
            Mode = MetroListPickerMode.Overlay
            Open = true
      },
      fun _ -> ()
    )

  let box = picker.SheetHandle.BorderBox

  Assert.True(box.Y >= 0.0, $"Expected the sheet top at Y >= 0, got {box.Y}.")

  Assert.True(
    box.Y + box.Height <= 400.0,
    $"Expected the sheet bottom at Y + Height <= 400, got {box.Y + box.Height}."
  )

[<Fact>]
let ``an open overlay mounts its portal and its sheet with many items``() =
  use host = createHost(600, 400)

  let input = {
    MetroListPicker.defaults(pickerItems 1000, "i-1") with
        Mode = MetroListPickerMode.Overlay
        Open = true
  }

  let root, picker = mountPicker(host, input, fun _ -> ())

  Assert.True(picker.IsOpen)
  Assert.Equal(MetroListPickerMode.Overlay, picker.ResolvedMode)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- picker.View)

  requireBlobByKey(tree, "list-picker-portal") |> ignore

  // The sheet is mounted and has a visible box inside the window.
  let box = picker.SheetHandle.BorderBox

  Assert.True(
    box.Height > 0.0,
    $"Expected a sheet height > 0, got {box.Height}."
  )

  Assert.True(box.Width > 0.0, $"Expected a sheet width > 0, got {box.Width}.")
  Assert.True(box.Y >= 0.0, $"Expected the sheet top at Y >= 0, got {box.Y}.")

  Assert.True(
    box.Y + box.Height <= 400.0,
    $"Expected the sheet bottom at Y + Height <= 400, got {box.Y + box.Height}."
  )

[<Fact>]
let ``one view of an open overlay with 1000 items allocates below its ceiling``
  ()
  =
  use host = createHost(600, 400)

  let root, picker =
    mountPicker(
      host,
      {
        MetroListPicker.defaults(pickerItems 1000, "i-1") with
            Mode = MetroListPickerMode.Overlay
            Open = true
      },
      fun _ -> ()
    )

  let mutable allocated = 0L

  root.DuringBuild(
    host,
    fun () ->
      let before = GC.GetAllocatedBytesForCurrentThread()
      let _ = picker.View
      allocated <- GC.GetAllocatedBytesForCurrentThread() - before
  )

  Assert.True(
    allocated <= overlayViewAllocationCeiling,
    $"Expected <= {overlayViewAllocationCeiling} B for one overlay view, allocated {allocated} B."
  )

[<Fact>]
let ``an overlay option reports the selection and closes the picker``() =
  use host = createHost(600, 400)
  let root = CaptureCell.create(fun () -> Container() :> Blob)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 1)

  let item: MetroListPickerItem = {
    Id = "b"
    Label = "Beta"
    IconName = ValueNone
    Disabled = false
  }

  let mutable received: MetroListPickerEvent list = []

  let mutable row: Blob = null

  root.DuringBuild(
    host,
    fun () ->
      row <-
        MetroListPicker.buildOverlayRow(
          item,
          "",
          fun ev -> received <- received @ [ ev ]
        )
  )

  let button = row :?> Button
  button.OnClick.Invoke()

  assertListEqual(
    [
      MetroListPickerEvent.Selected "b"
      MetroListPickerEvent.OpenChanged false
    ],
    received
  )

[<Fact>]
let ``the trigger closes the inline list on escape``() =
  use host = createHost(480, 400)
  let mutable received: MetroListPickerEvent voption = ValueNone

  let root, picker =
    mountPicker(
      host,
      {
        MetroListPicker.defaults(pickerItems 5, "i-1") with
            Mode = MetroListPickerMode.Inline
            Open = true
      },
      fun ev -> received <- ValueSome ev
    )

  Assert.True(picker.IsOpen)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- picker.View)

  let trigger = requireBlobByKey(tree, "list-picker-trigger") :?> Button
  pressKey(trigger, Key.Escape) |> ignore

  Assert.Equal(ValueSome(MetroListPickerEvent.OpenChanged false), received)

  // A closed picker gives the trigger no Escape binding.
  use host2 = createHost(480, 400)

  let root2, picker2 =
    mountPicker(
      host2,
      {
        MetroListPicker.defaults(pickerItems 5, "i-1") with
            Mode = MetroListPickerMode.Inline
            Open = false
      },
      fun _ -> ()
    )

  let mutable tree2: Blob = null
  root2.DuringBuild(host2, fun () -> tree2 <- picker2.View)

  let trigger2 = requireBlobByKey(tree2, "list-picker-trigger") :?> Button

  let escapeHandled =
    if isNull trigger2.OnKeyDown then
      false
    else
      pressKey(trigger2, Key.Escape)

  Assert.False(
    escapeHandled,
    "Expected no Escape handling on the trigger while the picker is closed."
  )

[<Fact>]
let ``changing SelectedId while the overlay is open updates the trigger label``
  ()
  =
  use host = createHost(600, 400)
  let items = pickerItems 10
  let mutable selectedId = "i-1"
  // The host keeps the cell and mounts it.
  let cell = MetroListPicker.create(fun _ -> ())

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroListPicker.defaults(items, selectedId) with
              Mode = MetroListPickerMode.Overlay
              Open = true
        },
        Func<_>(fun () -> cell),
        "picker"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 4)

  // The trigger shows the label of the selected item.
  let triggerLabel() =
    let mutable tree: Blob = null
    root.DuringBuild(host, fun () -> tree <- cell.View)
    let trigger = requireBlobByKey(tree, "list-picker-trigger")
    findText(trigger, [ "Item 1"; "Item 2" ])

  Assert.Equal("Item 1", triggerLabel())

  // The same Items array stays mounted; only the selection changes.
  selectedId <- "i-2"
  root.RebuildCell()
  pumpFrames(host, 4)

  Assert.Equal("Item 2", triggerLabel())
  Assert.True(cell.IsOpen)

[<Fact>]
let ``one warm inline view with five items allocates below its ceiling``() =
  use host = createHost(480, 400)

  let root, picker =
    mountPicker(
      host,
      {
        MetroListPicker.defaults(pickerItems 5, "i-1") with
            Mode = MetroListPickerMode.Inline
            Open = true
      },
      fun _ -> ()
    )

  let mutable allocated = 0L

  root.DuringBuild(
    host,
    fun () ->
      // Ten warm reads come before the measured read.
      for _ = 1 to 10 do
        let _ = picker.View
        ()

      let before = GC.GetAllocatedBytesForCurrentThread()
      let _ = picker.View
      allocated <- GC.GetAllocatedBytesForCurrentThread() - before
  )

  Assert.True(
    allocated <= inlineViewAllocationCeiling,
    $"Expected <= {inlineViewAllocationCeiling} B for one inline view, allocated {allocated} B."
  )

[<Fact>]
let ``MetroListPickerCell selection rebuilds its host``() =
  use host = createHost(800, 600)
  let mutable picked = ""

  let picker =
    MetroListPicker.create(fun event ->
      match event with
      | MetroListPickerEvent.Selected id -> picked <- id
      | _ -> ())

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroListPicker.defaults(pickerItems 5, "i-1"),
        Func<_>(fun () -> picker),
        "picker"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let buildsBefore = root.Builds
  picker.Handle(MetroListPickerEvent.Selected "i-2")
  pumpFrames(host, 2)

  Assert.Equal("i-2", picked)
  Assert.Equal(buildsBefore + 1, root.Builds)
