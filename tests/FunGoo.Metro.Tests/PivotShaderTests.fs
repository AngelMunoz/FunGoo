module FunGoo.Metro.Tests.PivotShaderTests

open System
open Xunit
open Goo
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let private darkConfig = {
  MetroConfig.defaultConfig with
      Mode = MetroMode.Dark
      Accent = MetroAccentKind.Blue
}

let private items = [|
  { Id = "one"; Header = "overview" }
  { Id = "two"; Header = "details" }
|]

/// A Pivot mounted in <c>host</c>. <c>SelectedId</c> holds the last selection
/// that the cell gave to the host.
type private MountedPivot = {
  mutable Root: CaptureCell
  mutable Cell: MetroPivotCell
  mutable SelectedId: string
}

let private mountPivot(host: HeadlessWindowHost) : MountedPivot =
  let mounted = {
    Root = Unchecked.defaultof<CaptureCell>
    Cell = Unchecked.defaultof<MetroPivotCell>
    SelectedId = "one"
  }

  let pivotFactory() =
    let cell =
      MetroPivot.create(
        (fun nextId -> mounted.SelectedId <- nextId),
        fun id -> MetroText.body $"Panel-{id}"
      )

    mounted.Cell <- cell
    cell

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroPivot.defaults(items, mounted.SelectedId),
        Func<_>(pivotFactory),
        "pivot-shader"
      ))

  mounted.Root <- root
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)
  mounted

let private contentPanel
  (mounted: MountedPivot, host: HeadlessWindowHost)
  : Container =
  let mutable tree: Blob = null
  mounted.Root.DuringBuild(host, fun () -> tree <- mounted.Cell.View)
  requireBlobByKey(tree, "pivot-content") :?> Container

let private selectTab
  (mounted: MountedPivot, host: HeadlessWindowHost, id: string)
  : unit =
  let mutable tree: Blob = null
  mounted.Root.DuringBuild(host, fun () -> tree <- mounted.Cell.View)
  let tab = requireBlobByKey(tree, $"pivot-tab-{id}") :?> Button
  tab.OnClick.Invoke()
  pumpFrames(host, 2)

[<Fact>]
let ``Pivot tab click reports the selection and shows the content panel``() =
  use host = createHost(800, 600)
  let mounted = mountPivot(host)

  selectTab(mounted, host, "two")

  Assert.Equal("two", mounted.SelectedId)
  Assert.NotNull(contentPanel(mounted, host))

[<Fact>]
let ``Pivot attaches no shader under reduced motion``() =
  use host = createHost(800, 600)
  let mounted = mountPivot(host)

  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 2)
  selectTab(mounted, host, "two")

  Assert.False(mounted.Cell.IsShaderAttached)
  Assert.Equal("two", mounted.SelectedId)
  Assert.NotNull(contentPanel(mounted, host))
