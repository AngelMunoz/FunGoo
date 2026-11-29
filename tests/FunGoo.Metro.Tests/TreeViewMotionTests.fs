module FunGoo.Metro.Tests.TreeViewMotionTests

open System
open Xunit
open Goo
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let private nodes() : MetroTreeNode array = [|
  MetroTreeView.branch(
    "root",
    "Root",
    [| MetroTreeView.leaf("a", "A"); MetroTreeView.leaf("b", "B") |]
  )
|]


[<Fact>]
let ``Collapsing and expanding through the widget callback rebuilds the host``
  ()
  =
  let treeNodes = nodes()
  let mutable selected: string array = Array.empty
  let mutable expanded: string array = [| "root" |]
  let mutable lastExpanded: string array = Array.empty

  // The host holds the expanded state, like the gallery: each build reads it
  // and the event handler updates it.
  let onEvent(event: MetroTreeViewEvent) =
    match event with
    | MetroTreeViewEvent.SelectionChanged ids -> selected <- ids
    | MetroTreeViewEvent.ExpandedChanged(id, isExp) ->
      expanded <- MetroTreeView.applyExpanded(expanded, id, isExp)

  let cell = MetroTreeView.create onEvent

  // The delegate that the cell gives to the host cell with each event.
  let treeEvent = Action<MetroTreeViewEvent>(onEvent)

  let root =
    CaptureCell.create(fun () ->
      lastExpanded <- expanded

      Cell.Mount(
        "tree",
        {
          MetroTreeView.defaults treeNodes with
              SelectedIds = selected
              ExpandedIds = expanded
        },
        fun () -> cell
      ))

  use host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  Assert.Equal<string array>([| "root" |], lastExpanded)

  let buildsBefore = root.Builds
  cell.Raise(treeEvent, MetroTreeViewEvent.ExpandedChanged("root", false))
  pumpFrames(host, 2)

  Assert.Empty(expanded)
  Assert.True(root.Builds > buildsBefore)
  Assert.Empty(lastExpanded)

  let buildsAfterCollapse = root.Builds
  cell.Raise(treeEvent, MetroTreeViewEvent.ExpandedChanged("root", true))
  pumpFrames(host, 2)

  Assert.Equal<string array>([| "root" |], expanded)
  Assert.True(root.Builds > buildsAfterCollapse)
  Assert.Equal<string array>([| "root" |], lastExpanded)

  cell.Raise(treeEvent, MetroTreeViewEvent.SelectionChanged [| "a" |])
  pumpFrames(host, 2)
  Assert.Equal<string array>([| "a" |], selected)
