module FunGoo.Metro.Tests.PivotShaderTests

open System
open System.IO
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

let private writeMinimalEffectBytes() : byte array =
  use ms = new MemoryStream()
  use bw = new BinaryWriter(ms)
  // Header: Magic ("GEFF"), Schema 2, 1 artifact.
  bw.Write(0x46464547u)
  bw.Write(2u)
  bw.Write(1u)
  // Artifact record: Vulkan SPIR-V kind, 20-byte header payload.
  bw.Write(0x56505356u)
  bw.Write(20u)
  // Minimal valid SPIR-V 1.5 header (magic, version, generator, bound, schema).
  bw.Write(0x07230203u)
  bw.Write(0x00010500u)
  bw.Write(0u)
  bw.Write(1u)
  bw.Write(0u)
  bw.Flush()
  ms.ToArray()

let private createSyntheticEffect() : ShaderEffect =
  ShaderEffect(ShaderEffectProgram(writeMinimalEffectBytes()))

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

let private mountPivot
  (host: HeadlessWindowHost, effect: ShaderEffect voption)
  : MountedPivot =
  let mounted = {
    Root = Unchecked.defaultof<CaptureCell>
    Cell = Unchecked.defaultof<MetroPivotCell>
    SelectedId = "one"
  }

  let pivotFactory() =
    let cell =
      MetroPivot.createWithEffect(
        effect,
        (fun nextId -> mounted.SelectedId <- nextId),
        fun id -> MetroText.body $"Panel-{id}"
      )

    mounted.Cell <- cell
    cell

  let root =
    CaptureCell.create(fun () ->
      MetroPivot.mount(
        "pivot-shader",
        MetroPivot.defaults(items, mounted.SelectedId),
        pivotFactory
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
let ``Pivot turnstile engages the injected effect and skips the 2D slide``() =
  use host = createHost(800, 600)
  let effect = createSyntheticEffect()
  let mounted = mountPivot(host, ValueSome effect)

  selectTab(mounted, host, "two")

  // The 3D path attaches the injected effect to the content panel.
  Assert.Equal(MetroTiltMode.Perspective3D, mounted.Cell.Mode)
  Assert.True(mounted.Cell.IsShaderAttached)
  Assert.Equal("two", mounted.SelectedId)
  Assert.NotNull(contentPanel(mounted, host))

[<Fact>]
let ``Pivot without an effect keeps the 2D slide``() =
  use host = createHost(800, 600)
  let mounted = mountPivot(host, ValueNone)

  selectTab(mounted, host, "two")

  Assert.Equal(MetroTiltMode.Fallback2D, mounted.Cell.Mode)
  Assert.False(mounted.Cell.IsShaderAttached)
  Assert.Equal("two", mounted.SelectedId)
  Assert.NotNull(contentPanel(mounted, host))

[<Fact>]
let ``Pivot with an effect attaches no shader under reduced motion``() =
  use host = createHost(800, 600)
  let effect = createSyntheticEffect()
  let mounted = mountPivot(host, ValueSome effect)

  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 2)
  selectTab(mounted, host, "two")

  Assert.Equal(MetroTiltMode.Perspective3D, mounted.Cell.Mode)
  Assert.False(mounted.Cell.IsShaderAttached)
  Assert.Equal("two", mounted.SelectedId)
  Assert.NotNull(contentPanel(mounted, host))
