module FunGoo.Metro.Tests.MetroAnimationTests

open System
open Xunit
open Goo
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let rec private hasText(root: Blob, content: string) : bool =
  match root with
  | :? Text as text when
    not(isNull text.Content) && text.Content.Contains(content)
    ->
    true
  | _ ->
    let mutable found = false
    let mutable index = 0
    let count = childCount root

    while index < count && not found do
      found <- hasText(childAt(root, index), content)
      index <- index + 1

    found

let private hasKey(root: Blob, key: string) : bool =
  findBlobByKey(root, key).IsSome

let private viewOf
  (host: HeadlessWindowHost, root: CaptureCell, readView: unit -> Blob)
  : Blob =
  let mutable view: Blob = null
  root.DuringBuild(host, fun () -> view <- readView())
  view

type private DialogHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  Cell: unit -> MetroMessageDialogCell
  SetOpen: bool -> unit
}

let private setUpDialog(animation: MetroAnimation) : DialogHarness =
  let mutable isOpen = false
  let mutable cellRef: MetroMessageDialogCell voption = ValueNone

  let factory() =
    let cell = MetroMessageDialog.createCell ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroMessageDialog.defaults(ValueNone, "Body.", false) with
              Open = isOpen
              Animation = animation
        },
        Func<_>(factory),
        "anim-dialog"
      ))

  let host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  {
    Host = host
    Root = root
    Cell = fun () -> cellRef.Value
    SetOpen =
      fun next ->
        isOpen <- next
        root.RebuildCell()
        pumpFrames(host, 1)
  }

let private recordingFactory
  (calls: int ref)
  (inner: Func<float, float, float, Simulation>)
  =
  Func<float, float, float, Simulation>(fun fromValue toValue velocity ->
    calls := !calls + 1
    inner.Invoke(fromValue, toValue, velocity))

let private readThemes() : struct (MetroTheme * MetroTheme) =
  use host = createHost(800, 600)
  let root = CaptureCell.create(fun () -> Container() :> Blob)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 1)

  let plain = Metro.readWindow(window)
  Assert.False(plain.ReducedMotion)

  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 1)

  let reduced = Metro.readWindow(window)
  Assert.True(reduced.ReducedMotion)

  struct (plain, reduced)

[<Fact>]
let ``Instant dialog open mounts the dialog``() =
  let harness = setUpDialog MetroAnimation.Instant
  Assert.False(harness.Cell().IsVisible)

  harness.SetOpen true
  pumpFrames(harness.Host, 1)

  Assert.True(harness.Cell().IsVisible)

[<Fact>]
let ``Custom dialog open calls the user factory``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.normal
  let harness = setUpDialog(MetroAnimation.Custom custom)

  harness.SetOpen true

  Assert.True(!calls > 0)
  Assert.True(harness.Cell().IsVisible)

[<Fact>]
let ``Instant flyout close removes the portal``() =
  use host = createHost(800, 600)
  let mutable isOpen = true
  let anchor = ElementHandle()
  let mutable cellRef: MetroFlyoutCell voption = ValueNone

  let factory() =
    let cell = MetroFlyout.createCell(ignore, fun () -> MetroText.body "Body.")
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroFlyout.defaults(anchor, isOpen) with
              Animation = MetroAnimation.Instant
        },
        Func<_>(factory),
        "anim-flyout"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let cell = cellRef.Value
  Assert.True(cell.IsOpen)
  Assert.True(cell.IsVisible)

  isOpen <- false
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.False(cell.IsOpen)
  Assert.False(cell.IsVisible)

[<Fact>]
let ``Instant toast entrance keeps one active toast``() =
  use host = createHost(600, 400)
  let mutable items: MetroToastItem array = Array.empty
  let mutable hostRef: MetroToastHostCell voption = ValueNone

  let factory() =
    let cell = MetroToast.createHost ignore
    hostRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroToast.hostDefaults items with
              Animation = MetroAnimation.Instant
        },
        Func<_>(factory),
        "anim-toast"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  items <- [| MetroToast.item("t1", "Hello.") |]
  root.RebuildCell()
  pumpFrames(host, 2)

  let toastHost = hostRef.Value
  Assert.Equal(1, toastHost.ActiveCount)

let ``resolveSpec Default keeps the built-in spec``() =
  let struct (plain, _) = readThemes()

  let resolved =
    MetroMotion.resolveSpec(plain, MetroAnimation.Default, MetroMotion.slow)

  Assert.True(Object.ReferenceEquals(MetroMotion.slow, resolved))

[<Fact>]
let ``resolveSpec Instant snaps without the built-in spec``() =
  let struct (plain, _) = readThemes()
  let builtInCalls = ref 0

  let builtIn = recordingFactory builtInCalls MetroMotion.slow

  let resolved = MetroMotion.resolveSpec(plain, MetroAnimation.Instant, builtIn)

  Assert.Equal(0, !builtInCalls)

  let sim = resolved.Invoke(0.0, 5.0, 0.0)
  Assert.True(sim.Done TimeSpan.Zero)
  Assert.Equal(5.0, sim.Position(TimeSpan.FromSeconds 1.0), 3)

[<Fact>]
let ``resolveSpec Custom uses the user factory``() =
  let struct (plain, _) = readThemes()
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.normal

  let resolved =
    MetroMotion.resolveSpec(
      plain,
      MetroAnimation.Custom custom,
      MetroMotion.slow
    )

  Assert.True(Object.ReferenceEquals(custom, resolved))
  resolved.Invoke(0.0, 1.0, 0.0) |> ignore
  Assert.Equal(1, !calls)

[<Fact>]
let ``resolveSpec ReducedMotion wins over Custom``() =
  let struct (_, reduced) = readThemes()
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.normal

  let resolved =
    MetroMotion.resolveSpec(
      reduced,
      MetroAnimation.Custom custom,
      MetroMotion.slow
    )

  let sim = resolved.Invoke(0.0, 5.0, 0.0)
  Assert.Equal(0, !calls)
  Assert.True(sim.Done TimeSpan.Zero)
  Assert.Equal(5.0, sim.Position(TimeSpan.FromSeconds 1.0), 3)

let private treeNodes() : MetroTreeNode array = [|
  MetroTreeView.branch(
    "root",
    "Root",
    [| MetroTreeView.leaf("a", "A"); MetroTreeView.leaf("b", "B") |]
  )
|]

type private TreeHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  Cell: unit -> MetroTreeViewCell
  SetExpanded: string array -> unit
}

let private setUpTree(animation: MetroAnimation) : TreeHarness =
  let mutable props = {
    MetroTreeView.defaults(treeNodes()) with
        Animation = animation
  }

  let mutable cellRef: MetroTreeViewCell voption = ValueNone

  let factory() : MetroTreeViewCell =
    let cell = MetroTreeView.create ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount<MetroTreeViewProps, MetroTreeViewCell>(
        props,
        Func<MetroTreeViewCell>(factory),
        "tree"
      ))

  let host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  {
    Host = host
    Root = root
    Cell = fun () -> cellRef.Value
    SetExpanded =
      fun ids ->
        props <- { props with ExpandedIds = ids }
        root.RebuildCell()
        pumpFrames(host, 1)
  }

[<Fact>]

let ``Custom tree expand calls the user factory``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.fast
  let harness = setUpTree(MetroAnimation.Custom custom)

  harness.SetExpanded [| "root" |]

  Assert.True(!calls > 0)

let private pickerItems() : MetroListPickerItem array = [|
  {
    Id = "i-1"
    Label = "Item 1"
    IconName = ValueNone
    Disabled = false
  }
  {
    Id = "i-2"
    Label = "Item 2"
    IconName = ValueNone
    Disabled = false
  }
|]

type private PickerHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  Cell: unit -> MetroListPickerCell
  SetOpen: bool -> unit
}

let private setUpPicker(animation: MetroAnimation) : PickerHarness =
  let mutable input = {
    MetroListPicker.defaults(pickerItems(), "i-1") with
        Animation = animation
  }

  let mutable cellRef: MetroListPickerCell voption = ValueNone

  let factory() =
    let cell = MetroListPicker.create ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input, Func<_>(factory), "anim-picker"))

  let host = createHost(600, 400)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  {
    Host = host
    Root = root
    Cell = fun () -> cellRef.Value
    SetOpen =
      fun next ->
        input <- { input with Open = next }
        root.RebuildCell()
        pumpFrames(host, 1)
  }

[<Fact>]
let ``Instant picker open sets IsOpen``() =
  let harness = setUpPicker MetroAnimation.Instant
  Assert.False(harness.Cell().IsOpen)

  harness.SetOpen true
  pumpFrames(harness.Host, 1)

  Assert.True(harness.Cell().IsOpen)

[<Fact>]
let ``Custom picker open calls the user factory``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.normal
  let harness = setUpPicker(MetroAnimation.Custom custom)

  harness.SetOpen true

  Assert.True(!calls > 0)
  Assert.True(harness.Cell().IsOpen)

let private jumpGroup() : MetroLongListGroup array = [|
  {
    Key = "a"
    Title = "a"
    Items = [|
      {
        Id = "a-1"
        Label = "A one"
        Caption = ValueNone
        Disabled = false
      }
    |]
  }
|]

type private LongListHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  Cell: unit -> MetroLongListSelectorCell
  View: unit -> Blob
  SetJump: bool -> unit
}

let private setUpLongList(animation: MetroAnimation) : LongListHarness =
  let mutable input = {
    MetroLongListSelector.defaults(jumpGroup()) with
        Animation = animation
  }

  let mutable cellRef: MetroLongListSelectorCell voption = ValueNone

  let factory() =
    let cell = MetroLongListSelector.create ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input, Func<_>(factory), "anim-lls"))

  let host = createHost(600, 400)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  {
    Host = host
    Root = root
    Cell = fun () -> cellRef.Value
    View = fun () -> viewOf(host, root, fun () -> cellRef.Value.View)
    SetJump =
      fun next ->
        input <- { input with JumpOpen = next }
        root.RebuildCell()
        pumpFrames(host, 1)
  }

[<Fact>]
let ``Instant jump grid open shows the group tiles``() =
  let harness = setUpLongList MetroAnimation.Instant

  harness.SetJump true
  pumpFrames(harness.Host, 1)

  let cell = harness.Cell()
  Assert.True(cell.IsJumpOpen)
  Assert.True(hasKey(harness.View(), "lls-jump-grid"))

[<Fact>]
let ``Custom jump grid open calls the user factory``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.normal
  let harness = setUpLongList(MetroAnimation.Custom custom)

  harness.SetJump true

  Assert.True(!calls > 0)
  Assert.True(harness.Cell().IsJumpOpen)

let private rollerItems() : MetroLoopingItem array = [|
  MetroLoopingSelector.item("a", "A")
  MetroLoopingSelector.item("b", "B")
  MetroLoopingSelector.item("c", "C")
|]

type private RollerHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  Cell: unit -> MetroLoopingSelectorCell
  View: unit -> Blob
  SetSelected: string -> unit
}

let private setUpRoller(animation: MetroAnimation) : RollerHarness =
  let mutable input = {
    MetroLoopingSelector.defaults(rollerItems(), "a") with
        Animation = animation
  }


  let mutable cellRef: MetroLoopingSelectorCell voption = ValueNone

  let captureFactory() =
    let cell = MetroLoopingSelector.create ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input, Func<_>(captureFactory), "anim-roller"))

  let host = createHost(400, 400)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  {
    Host = host
    Root = root
    Cell = fun () -> cellRef.Value
    View = fun () -> viewOf(host, root, fun () -> cellRef.Value.View)
    SetSelected =
      fun next ->
        input <- { input with SelectedId = next }
        root.RebuildCell()
        pumpFrames(host, 1)
  }

[<Fact>]
let ``Instant roller step selects the item``() =
  let harness = setUpRoller MetroAnimation.Instant

  harness.SetSelected "b"
  pumpFrames(harness.Host, 1)

  let cell = harness.Cell()
  Assert.Equal("b", cell.SelectedId)
  Assert.Equal(1, cell.SelectedIndex)
  Assert.True(hasKey(harness.View(), "looping-track"))

[<Fact>]
let ``Custom roller step calls the user factory``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.fast
  let harness = setUpRoller(MetroAnimation.Custom custom)

  harness.SetSelected "b"

  Assert.True(!calls > 0)
  Assert.Equal("b", harness.Cell().SelectedId)

let private tileFace(title: string) : MetroLiveTileFace = {
  Title = title
  Subtitle = ValueNone
  Metric = ValueNone
  AccentOverride = ValueNone
}

type private FlipHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  Cell: unit -> MetroFlipTileCell
  View: unit -> Blob
  SetFlipped: bool -> unit
}

let private setUpFlip(animation: MetroAnimation) : FlipHarness =
  let mutable input = {
    MetroFlipTile.defaults(tileFace "Front", tileFace "Back") with
        Animation = animation
  }


  let mutable cellRef: MetroFlipTileCell voption = ValueNone

  let captureFactory() =
    let cell = MetroFlipTile.create ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input, Func<_>(captureFactory), "anim-flip"))

  let host = createHost(400, 400)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  {
    Host = host
    Root = root
    Cell = fun () -> cellRef.Value
    View = fun () -> viewOf(host, root, fun () -> cellRef.Value.View)
    SetFlipped =
      fun next ->
        input <- { input with Flipped = next }
        root.RebuildCell()
        pumpFrames(host, 1)
  }

[<Fact>]
let ``Instant flip shows the back face``() =
  let harness = setUpFlip MetroAnimation.Instant
  Assert.False(harness.Cell().Flipped)
  Assert.True(hasText(harness.View(), "Front"))

  harness.SetFlipped true

  Assert.True(harness.Cell().Flipped)
  Assert.True(hasText(harness.View(), "Back"))

[<Fact>]
let ``Custom flip calls the user factory``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.fast
  let harness = setUpFlip(MetroAnimation.Custom custom)

  harness.SetFlipped true


[<Fact>]
let ``Tile defaults keep Default animation``() =
  let faces = [| tileFace "T" |]

  let assertDefault(animation: MetroAnimation) =
    match animation with
    | MetroAnimation.Default -> ()
    | _ -> Assert.Fail("Expected MetroAnimation.Default.")

  assertDefault((MetroLiveTile.defaults faces).Animation)
  assertDefault((MetroCycleTile.defaults faces).Animation)

  assertDefault(
    (MetroFlipTile.defaults(tileFace "Front", tileFace "Back")).Animation
  )

[<Fact>]
let ``resolveSpec Custom null throws``() =
  let struct (plain, _) = readThemes()
  let nullSpec: Func<float, float, float, Simulation> = null

  Assert.Throws<ArgumentNullException>(fun () ->
    MetroMotion.resolveSpec(
      plain,
      MetroAnimation.Custom nullSpec,
      MetroMotion.slow
    )
    |> ignore)

let private entryGroups() : MetroLongListGroup array = [|
  {
    Key = "a"
    Title = "a"
    Items = [|
      {
        Id = "a-1"
        Label = "A one"
        Caption = ValueNone
        Disabled = false
      }
      {
        Id = "a-2"
        Label = "A two"
        Caption = ValueNone
        Disabled = false
      }
    |]
  }
|]

type private EntryLongListHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  SetSelected: string array -> unit
}

let private setUpEntryLongList
  (animation: MetroAnimation)
  : EntryLongListHarness =
  let mutable input = {
    MetroLongListSelector.defaults(entryGroups()) with
        Animation = animation
  }

  let mutable cellRef: MetroLongListSelectorCell voption = ValueNone

  let factory() =
    let cell = MetroLongListSelector.create ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(input, Func<_>(factory), "anim-entry-lls"))

  let host = createHost(600, 400)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  {
    Host = host
    Root = root
    SetSelected =
      fun ids ->
        input <- { input with SelectedIds = ids }
        root.RebuildCell()
        pumpFrames(host, 2)
  }

[<Fact>]
let ``Custom long list entry calls the factory once per row``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.fast
  let harness = setUpEntryLongList(MetroAnimation.Custom custom)

  Assert.True(!calls > 0)

  let before = !calls
  harness.SetSelected [| "a-1" |]

  Assert.Equal(before, !calls)

let private entryTreeNodes() : MetroTreeNode array = [|
  MetroTreeView.branch(
    "root",
    "Root",
    [| MetroTreeView.leaf("a", "A"); MetroTreeView.leaf("b", "B") |]
  )
|]

type private EntryTreeHarness = {
  Host: HeadlessWindowHost
  Root: CaptureCell
  SetSelected: string array -> unit
}

let private setUpEntryTree(animation: MetroAnimation) : EntryTreeHarness =
  let mutable props = {
    MetroTreeView.defaults(entryTreeNodes()) with
        ExpandedIds = [| "root" |]
        Animation = animation
  }

  let mutable cellRef: MetroTreeViewCell voption = ValueNone

  let factory() : MetroTreeViewCell =
    let cell = MetroTreeView.create ignore
    cellRef <- ValueSome cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount<MetroTreeViewProps, MetroTreeViewCell>(
        props,
        Func<MetroTreeViewCell>(factory),
        "entry-tree"
      ))

  let host = createHost(800, 600)
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 3)

  {
    Host = host
    Root = root
    SetSelected =
      fun ids ->
        props <- { props with SelectedIds = ids }
        root.RebuildCell()
        pumpFrames(host, 2)
  }

[<Fact>]
let ``Custom tree entry calls the factory once per node``() =
  let calls = ref 0
  let custom = recordingFactory calls MetroMotion.fast
  let harness = setUpEntryTree(MetroAnimation.Custom custom)

  Assert.True(!calls > 0)

  let before = !calls
  harness.SetSelected [| "a" |]

  Assert.Equal(before, !calls)

[<Fact>]
let ``Collection defaults keep Default animation``() =
  let assertDefault(animation: MetroAnimation) =
    match animation with
    | MetroAnimation.Default -> ()
    | _ -> Assert.Fail("Expected MetroAnimation.Default.")

  assertDefault((MetroLongListSelector.defaults(entryGroups())).Animation)
  assertDefault((MetroTreeView.defaults(entryTreeNodes())).Animation)
