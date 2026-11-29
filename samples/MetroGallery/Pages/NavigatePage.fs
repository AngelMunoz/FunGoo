module MetroGallery.Pages.NavigatePage

open System
open Goo
open Goo.Widgets.Navigation
open FunGoo.Children
open FunGoo.Metro

/// Demo data of the navigate page. Crumbs, tabs, panorama sections, pivot
/// items, spacing values, ramp roles, and bitmaps keep the pixel-equal
/// values of the retired navigation and primitives tabs.
module Content =

  let initialCrumbs: MetroBreadcrumbItem array = [|
    MetroBreadcrumbBar.iconItem("root", "Start", "home")
    MetroBreadcrumbBar.item("apps", "Collection")
    MetroBreadcrumbBar.item("media", "Music + Video")
    MetroBreadcrumbBar.item("now", "Now Playing")
  |]

  let initialTabs: MetroTabItem array = [|
    MetroTabView.pinnedItem("overview", "Overview")
    MetroTabView.iconItem("queue", "Play Queue", "queue_music")
    MetroTabView.item("lyrics", "Lyrics")
  |]

  let panoramaSections: MetroPanoramaSection array = [|
    MetroPanorama.sizedSection("featured", "featured", 240.0)
    MetroPanorama.sizedSection("recent", "recent", 240.0)
    MetroPanorama.sizedSection("artists", "artists", 240.0)
  |]

  let pivotItems: MetroPivotItem array = [|
    { Id = "stops"; Header = "stops" }
    { Id = "lines"; Header = "lines" }
  |]

  let pivotTextOf(id: string) : string =
    match id with
    | "stops" ->
      "The frame of this gallery is a Pivot. Headers peek, content glides."
    | _ -> "One Pivot nests here to show the control; pages live in the shell."

  let spacing: (string * float) array = [|
    "xs · 4", MetroSpacing.xs
    "sm · 8", MetroSpacing.sm
    "md · 12", MetroSpacing.md
    "lg · 16", MetroSpacing.lg
    "xl · 24", MetroSpacing.xl
    "xxl · 40", MetroSpacing.xxl
  |]

  let ramp: (string * MetroTextRole) array = [|
    "hero", MetroTextRole.Hero
    "title", MetroTextRole.Title
    "header", MetroTextRole.Header
    "subheader", MetroTextRole.Subheader
    "header2", MetroTextRole.Header2
    "subtitle", MetroTextRole.Subtitle
    "medium", MetroTextRole.Medium
    "body", MetroTextRole.Body
    "caption", MetroTextRole.Caption
    "badge", MetroTextRole.Badge
  |]

module Assets =

  // Deterministic 48x48 geometric Metro bitmap for MetroImage showcase.
  let sampleBitmap: ImageSource =
    let w = 48
    let h = 48
    let px = Array.zeroCreate<byte>(w * h * 4)

    for y = 0 to h - 1 do
      for x = 0 to w - 1 do
        let idx = (y * w + x) * 4
        let quad = ((x / 12) + (y / 12)) % 3

        let r, g, b =
          match quad with
          | 0 -> 0uy, 120uy, 212uy
          | 1 -> 0uy, 171uy, 169uy
          | _ -> 216uy, 0uy, 115uy

        px[idx] <- r
        px[idx + 1] <- g
        px[idx + 2] <- b
        px[idx + 3] <- 255uy

    new ImageSource(w, h, px)

  let gridSpans: MetroGridSpan array = [|
    MetroVariableSizedWrapGrid.span(2, 2)
    MetroVariableSizedWrapGrid.span(2, 1)
    MetroVariableSizedWrapGrid.span(1, 1)
    MetroVariableSizedWrapGrid.span(1, 1)
    MetroVariableSizedWrapGrid.span(1, 2)
    MetroVariableSizedWrapGrid.span(2, 1)
    MetroVariableSizedWrapGrid.span(1, 1)
  |]

  let gridColors: (string * Color) array = [|
    "2x2", Color.Rgb(0, 120, 212)
    "2x1", Color.Rgb(0, 163, 0)
    "1x1", Color.Rgb(240, 150, 9)
    "1x1", Color.Rgb(162, 0, 255)
    "1x2", Color.Rgb(216, 0, 115)
    "2x1", Color.Rgb(0, 171, 169)
    "1x1", Color.Rgb(100, 118, 135)
  |]

/// State of the page. One mutable field per concern.
type NavigateState = {
  mutable Crumbs: MetroBreadcrumbItem array
  mutable Tabs: MetroTabItem array
  mutable ActiveSubTab: string
  mutable NextTabSeq: int
  mutable PivotSelected: string
  mutable SplitOpen: bool
  mutable SplitMode: MetroSplitViewMode
  mutable SplitPlacement: MetroSplitViewPlacement
  mutable PinChecked: bool
  mutable ShuffleChecked: bool
  mutable ExpanderOpen: bool
  mutable GridOrientation: MetroWrapOrientation
  mutable ViewboxStretch: MetroStretch
  mutable PanoramaRef: MetroPanoramaCell voption
  mutable ViewboxRef: MetroViewboxCell voption
  mutable TabRef: MetroTabViewCell voption
  mutable BreadcrumbRef: MetroBreadcrumbCell voption
  mutable LastAction: string
  mutable Builds: int
}

/// The factories of the panorama cell and of the responsive viewbox cell.
/// Goo disposes a cell when this page unmounts, so each mount makes a fresh
/// cell. `create` makes each factory once.
type NavigateFactories = {
  Panorama: unit -> MetroPanoramaCell
  Viewbox: unit -> MetroViewboxCell
  TabView: unit -> MetroTabViewCell
  Breadcrumb: unit -> MetroBreadcrumbCell
}

/// The navigate page. The headless check of the gallery reads the move and
/// the arrange state through these members.
[<AbstractClass>]
type NavigatePageCell() =
  inherit Cell()

  /// The mounted panorama.
  abstract Panorama: MetroPanoramaCell voption

  /// The mounted document tab view cell. The headless check gives events to
  /// it.
  abstract TabCell: MetroTabViewCell voption

  /// The delegate of the tab view events, for the headless check.
  abstract TabHandler: Action<MetroTabViewEvent>

  /// The mounted breadcrumb bar cell. The headless check gives events to it.
  abstract BreadcrumbCell: MetroBreadcrumbCell voption

  /// The delegate of the breadcrumb events, for the headless check.
  abstract BreadcrumbHandler: Action<string>

  /// Identifier of the active document tab.
  abstract ActiveSubTab: string

  /// The number of open document tabs.
  abstract TabCount: int

  /// Text of the last action, for the headless check of the gallery.
  abstract LastAction: string

  /// <c>true</c> when the arrange expander is open.
  abstract ExpanderOpen: bool

  /// The packing flow of the variable grid.
  abstract GridOrientation: MetroWrapOrientation

  /// The stretch of both viewboxes.
  abstract ViewboxStretch: MetroStretch

  /// The mounted responsive viewbox.
  abstract ViewboxCell: MetroViewboxCell voption

  /// The number of builds, for the headless check of the gallery.
  abstract Builds: int

  /// Opens or closes the arrange expander.
  abstract SetExpanderOpen: expanded: bool -> unit

  /// Sets the packing flow of the variable grid.
  abstract SetGridOrientation: orientation: MetroWrapOrientation -> unit

  /// Sets the stretch of both viewboxes.
  abstract SetViewboxStretch: stretch: MetroStretch -> unit

/// One block of the page: a subheader in the type ramp, then the content.
let block(title: string, content: Blob) : Blob =
  Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 12.0)
    .Children(MetroText.subheader title, content)

/// One column of a two-column flow: a subheader above the content.
let column(title: string, content: Blob) : Blob =
  Container(
    FlexDirection = FlexDirection.Column,
    FlexGrow = 1.0,
    FlexBasis = Length.Pixels 0.0,
    MinWidth = Length.Pixels 0.0,
    Gap = Length.Pixels 12.0
  )
    .Children(MetroText.subheader title, content)

let buildSplitPane(state: NavigateState, onSelectNav: string -> unit) : Blob =
  Container(
    FlexDirection = FlexDirection.Column,
    Padding = Edges(Length.Pixels 8.0),
    Gap = Length.Pixels 6.0
  )
    .Children(
      MetroButton.subtle("H  Home", fun () -> onSelectNav "Home"),
      MetroButton.subtle("L  Library", fun () -> onSelectNav "Library"),
      MetroButton.subtle("R  Radio", fun () -> onSelectNav "Radio")
    )

let buildSplitContent(state: NavigateState) : Blob =
  Container(
    FlexDirection = FlexDirection.Column,
    Padding = Edges(Length.Pixels 12.0),
    Gap = Length.Pixels 6.0
  )
    .Children(
      MetroText.subtitle $"Mode: {state.SplitMode}",
      MetroText.secondary
        $"Pane open: {state.SplitOpen} ({state.SplitPlacement})"
    )

let buildPanoramaBackground() : Blob =
  let theme = Metro.read()

  Container(
    FlexDirection = FlexDirection.Row,
    AlignItems = AlignItems.Center,
    Gap = Length.Pixels 24.0,
    Padding = Edges(Length.Pixels 16.0)
  )
    .Children(
      Container(
        Width = Length.Pixels 120.0,
        Height = Length.Pixels 120.0,
        BackgroundColor = theme.Accent.Base
      ),
      Container(
        Width = Length.Pixels 180.0,
        Height = Length.Pixels 120.0,
        BackgroundColor = theme.Accent.Light
      ),
      Container(
        Width = Length.Pixels 140.0,
        Height = Length.Pixels 120.0,
        BackgroundColor = theme.Accent.Dark
      )
    )
  :> Blob

let buildPanoramaSection(secId: string) : Blob =
  let theme = Metro.read()
  let p = theme.Palette

  let copy =
    match secId with
    | "featured" -> "Background 0.15x, Hero title 0.35x, section strip 1.0x."
    | "recent" -> "Scroll horizontally with wheel or touch with zero rebuilds."
    | _ -> "Peeking adjacent sections invite horizontal exploration."

  Container(
    Padding = Edges(Length.Pixels 12.0),
    BackgroundColor = p.BackgroundAlt
  )
    .Children(MetroText.body copy)
  :> Blob

/// The pivot demo of the move section: the shell frame at glance size.
let pivotBlock(state: NavigateState) : Blob =
  block(
    "pivot",
    Container(
      FlexDirection = FlexDirection.Column,
      Width = Length.Percent 100.0,
      Height = Length.Pixels 240.0,
      FlexShrink = 0.0
    )
      .Children(
        MetroPivot.mount(
          "navigate-pivot-demo",
          (fun id ->
            state.PivotSelected <- id
            state.LastAction <- $"Pivot: {id}"),
          (fun tabId -> MetroText.body(Content.pivotTextOf tabId) :> Blob),
          Content.pivotItems,
          state.PivotSelected
        )
      )
  )

/// Applies one selection of the breadcrumb bar. The bar keeps the crumbs
/// up to the selected one.
let breadcrumbSelect(state: NavigateState) : string -> unit =
  fun id ->
    let idxOpt = state.Crumbs |> Array.tryFindIndex(fun c -> c.Id = id)

    idxOpt
    |> Option.iter(fun idx ->
      state.Crumbs <- state.Crumbs[0..idx]
      state.LastAction <- $"Breadcrumb: {id}")

/// The breadcrumb and app bar strip of the move section.
let stripBlock(state: NavigateState, factories: NavigateFactories) : Blob =
  let theme = Metro.read()
  let p = theme.Palette

  block(
    "breadcrumb & app bar",
    Container(
      Width = Length.Percent 100.0,
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.Center,
      JustifyContent = JustifyContent.SpaceBetween,
      Gap = Length.Pixels 16.0,
      Padding = Edges(Length.Pixels 8.0, Length.Pixels 12.0),
      BackgroundColor = p.BackgroundAlt
    )
      .Children(
        Container(FlexGrow = 1.0, MinWidth = Length.Pixels 0.0)
          .Children(
            // The headless check gives events to the breadcrumb cell.
            Cell.Mount(
              "gallery-breadcrumb",
              MetroBreadcrumbBar.defaults state.Crumbs,
              factories.Breadcrumb
            )
          ),
        Container(
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          FlexShrink = 0.0,
          Gap = Length.Pixels 4.0
        )
          .Children(
            MetroAppBarButton.build(
              (fun () -> state.LastAction <- "AppBar: Play"),
              "Play",
              "play_arrow"
            ),
            MetroAppBarButton.build(
              (fun () -> state.LastAction <- "AppBar: Skip"),
              "Skip",
              "skip_next",
              compact = true
            ),
            MetroAppBarSeparator.standard(),
            MetroAppBarToggleButton.build(
              (fun next ->
                state.PinChecked <- next
                state.LastAction <- $"Pin toggled: {next}"),
              "Pin",
              "push_pin",
              state.PinChecked
            ),
            MetroAppBarToggleButton.build(
              (fun next ->
                state.ShuffleChecked <- next
                state.LastAction <- $"Shuffle toggled: {next}"),
              "Shuffle",
              "shuffle",
              state.ShuffleChecked
            )
          )
      )
  )

/// Applies one event of the document tab view to the page state.
let tabViewEvent(state: NavigateState) : MetroTabViewEvent -> unit =
  function
  | MetroTabViewEvent.Selected id ->
    state.ActiveSubTab <- id
    state.LastAction <- $"Tab selected: {id}"
  | MetroTabViewEvent.Closed id ->
    let remaining = state.Tabs |> Array.filter(fun t -> t.Id <> id)

    if remaining.Length > 0 then
      state.Tabs <- remaining

      if state.ActiveSubTab = id then
        state.ActiveSubTab <- remaining[remaining.Length - 1].Id

      state.LastAction <- $"Tab closed: {id}"
  | MetroTabViewEvent.AddRequested ->
    let n = state.NextTabSeq
    state.NextTabSeq <- n + 1
    let id = $"tab-{n}"

    state.Tabs <-
      Array.append state.Tabs [| MetroTabView.item(id, $"Tab {n}") |]

    state.ActiveSubTab <- id
    state.LastAction <- $"Tab added: {id}"

/// The split view and tab view content of the move section.
let splitContent
  (
    state: NavigateState,
    factories: NavigateFactories,
    onSelectSplitNav: string -> unit
  ) : Blob =
  Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 12.0)
    .Children(
      Container(
        Key = "gallery-split-controls",
        FlexDirection = FlexDirection.Row,
        FlexWrap = FlexWrap.Wrap,
        Gap = Length.Pixels 8.0
      )
        .Children(
          MetroButton.accent(
            (if state.SplitOpen then "Close Pane" else "Open Pane"),
            fun () -> state.SplitOpen <- not state.SplitOpen
          ),
          MetroButton.standard(
            "Compact",
            fun () -> state.SplitMode <- MetroSplitViewMode.Compact
          ),
          MetroButton.standard(
            "Inline",
            fun () -> state.SplitMode <- MetroSplitViewMode.Inline
          ),
          MetroButton.standard(
            "Overlay",
            fun () -> state.SplitMode <- MetroSplitViewMode.Overlay
          ),
          MetroButton.standard(
            "Flip Edge",
            fun () ->
              state.SplitPlacement <-
                match state.SplitPlacement with
                | MetroSplitViewPlacement.Start -> MetroSplitViewPlacement.End
                | MetroSplitViewPlacement.End -> MetroSplitViewPlacement.Start
          )
        ),
      Container(
        Key = "gallery-split-frame",
        Width = Length.Percent 100.0,
        Height = Length.Pixels 164.0,
        BackgroundColor = (Metro.read()).Palette.BackgroundAlt
      )
        .Children(
          MetroSplitView.mount(
            "gallery-split-view",
            (fun isOpen ->
              state.SplitOpen <- isOpen
              state.LastAction <- $"SplitView open: {isOpen}"),
            (fun () -> buildSplitPane(state, onSelectSplitNav)),
            (fun () -> buildSplitContent state),
            state.SplitOpen,
            displayMode = state.SplitMode,
            panePlacement = state.SplitPlacement,
            openPaneLength = 180.0,
            compactPaneLength = 44.0
          )
        ),
      // The headless check gives events to the tab view cell.
      Cell.Mount(
        "gallery-tab-view",
        {
          MetroTabView.defaults(state.Tabs, state.ActiveSubTab) with
              ShowAddButton = true
        },
        factories.TabView
      )
    )

/// The panorama content of the move section. It keeps the half-width flex
/// column of the retired tab, so the sections overflow the viewport and
/// the parallax demo stays scrollable.
let panoramaContent(factories: NavigateFactories) : Blob =
  let theme = Metro.read()

  Container(
    Width = Length.Percent 100.0,
    Height = Length.Pixels 296.0,
    BackgroundColor = theme.Palette.BackgroundAlt
  )
    .Children(
      // The headless check reads the scroll handle of the cell, so the
      // mount gives the cell of the current mount to Goo.
      Cell.Mount(
        "gallery-panorama",
        MetroPanorama.defaults("zune media", Content.panoramaSections),
        factories.Panorama
      )
    )
  :> Blob

/// One spacing tile of the rules strip: accent bars at Metro spacing
/// widths, captioned in the caption role.
let spacingTile(theme: MetroTheme, width: float, height: float) : Blob =
  let bars =
    Container(
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.FlexEnd,
      Gap = Length.Pixels 12.0
    )

  for label, value in Content.spacing do
    bars.Add(
      Container(
        FlexDirection = FlexDirection.Column,
        AlignItems = AlignItems.FlexStart,
        Gap = Length.Pixels 4.0
      )
        .Children(
          Container(
            Width = Length.Pixels value,
            Height = Length.Pixels 12.0,
            BackgroundColor = theme.Accent.Base
          ),
          MetroText.caption label
        )
    )

  Container(
    Width = Length.Pixels width,
    Height = Length.Pixels height,
    FlexDirection = FlexDirection.Column,
    JustifyContent = JustifyContent.Center,
    Gap = Length.Pixels 8.0
  )
    .Children(MetroText.caption "SPACING SCALE · 4 PX BASE", bars)
  :> Blob

/// One ramp tile of the rules strip: one specimen in its ramp role,
/// captioned with its pixel size.
let rampTile(roleName: string, role: MetroTextRole) : Blob =
  let struct (cell, _) =
    MetroTileMetrics.pixelSize(104.0, 8.0, MetroTileSize.Small)

  let px = int (MetroTypography.spec role).FontSize

  Container(
    Width = Length.Pixels cell,
    Height = Length.Pixels cell,
    FlexDirection = FlexDirection.Column,
    AlignItems = AlignItems.Center,
    JustifyContent = JustifyContent.Center,
    Gap = Length.Pixels 4.0
  )
    .Children(
      MetroText.build("Ag", role),
      MetroText.caption $"{roleName} · {px}"
    )
  :> Blob

/// The rules strip that opens the arrange section. It shows the 8 px
/// spacing scale and the type ramp through MetroText and MetroTokens
/// values, lays the rule tiles out through TileGridLayout, and captions
/// each rule in ramp type. No decorative boxes.
let rulesStrip() : Blob =
  let theme = Metro.read()

  let struct (wideW, wideH) =
    MetroTileMetrics.pixelSize(104.0, 8.0, MetroTileSize.Wide)

  let grid =
    TileGridLayout.create {
      CellSize = 104.0
      Gap = 8.0
      Columns = 5
      Sizes =
        Array.append
          [| MetroTileSize.Wide |]
          (Array.create Content.ramp.Length MetroTileSize.Small)
    }

  let tiles = Container(Layout = grid)
  tiles.Add(spacingTile(theme, wideW, wideH))

  for roleName, role in Content.ramp do
    tiles.Add(rampTile(roleName, role))

  block(
    "metro rules",
    Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 8.0)
      .Children(
        MetroText.secondary
          "Fierce reduction: whitespace and alignment instead of boxes. The \
           spacing scale steps in 4 px units; the ramp sets every title.",
        tiles :> Blob
      )
  )

let chip(label: string) : Blob =
  let theme = Metro.read()

  MetroBorder.build(
    MetroText.caption label,
    thickness = Edges(Length.Pixels 1.0),
    borderColor = theme.Palette.Border,
    background = theme.Palette.BackgroundAlt,
    padding = Edges(Length.Pixels 4.0, Length.Pixels 10.0)
  )

let chipRounded(label: string) : Blob =
  let theme = Metro.read()

  MetroBorder.build(
    MetroText.caption label,
    thickness = Edges(Length.Pixels 1.0),
    borderColor = theme.Palette.Border,
    background = theme.Palette.BackgroundAlt,
    padding = Edges(Length.Pixels 4.0, Length.Pixels 10.0),
    cornerRadius = 8.0
  )

// The natural 200x48 stamp that both viewboxes scale. A plain function, so
// the responsive viewbox cell can rebuild it inside its own build.
// Typography alone carries the demo: no border or fill wrapper.
let viewboxStamp() : Blob =
  Container(
    Width = Length.Pixels 200.0,
    Height = Length.Pixels 48.0,
    AlignItems = AlignItems.Center,
    JustifyContent = JustifyContent.Center
  )
    .Children(
      MetroText.build(
        "METRO VIEWBOX",
        MetroTextRole.Subtitle,
        wrap = TextWrap.NoWrap
      )
    )
  :> Blob

/// The primitives column of the arrange section.
let primitivesCol(state: NavigateState) : Blob =
  let iconAndAvatarRow =
    Container(
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.Center,
      FlexWrap = FlexWrap.Wrap,
      Gap = Length.Pixels 14.0
    )
      .Children(
        MetroIcon.build("explore", size = MetroIconSize.Small),
        MetroIcon.build("bolt", size = MetroIconSize.Normal),
        MetroIcon.build(
          "verified",
          size = MetroIconSize.Large,
          tone = MetroTextTone.Accent
        ),
        MetroIcon.build("auto_awesome", size = MetroIconSize.XLarge),
        MetroPersonPicture.build(
          "Ada Lovelace",
          avatarSize = MetroAvatarSize.Small,
          presence = MetroPresence.Available
        ),
        MetroPersonPicture.build(
          "Grace Hopper",
          avatarSize = MetroAvatarSize.Normal,
          presence = MetroPresence.Busy,
          accentOverride = Color.Rgb(216, 0, 115)
        ),
        MetroPersonPicture.build(
          "Alan Turing",
          avatarSize = MetroAvatarSize.Large,
          presence = MetroPresence.Away,
          accentOverride = Color.Rgb(0, 163, 0)
        ),
        MetroImage.build(
          (Assets.sampleBitmap :> ImageSourceProvider),
          width = Length.Pixels 64.0,
          height = Length.Pixels 64.0,
          bordered = true,
          accessibilityLabel = "Metro mosaic sample"
        ),
        MetroImage.build(
          width = Length.Pixels 64.0,
          height = Length.Pixels 64.0,
          bordered = true,
          placeholder = MetroIcon.named "image",
          fallback = MetroIcon.named "broken_image"
        )
      )

  let richBlock =
    MetroRichTextBlock.build(
      [|
        MetroRichTextBlock.bold "Fierce reduction: "
        MetroRichTextBlock.plain "combine "
        MetroRichTextBlock.italic "expressive typography"
        MetroRichTextBlock.plain ", "
        MetroRichTextBlock.accent "accent links"
        MetroRichTextBlock.plain ", and inline "
        MetroRichTextBlock.code "TextSpan[]"
        MetroRichTextBlock.plain " runs in one layout pass."
      |]
    )

  let expander =
    MetroExpander.build(
      (MetroText.secondary
        "Sharp 0 px disclosure container preserving mounted child state while collapsed."
      :> Blob),
      (fun next ->
        state.ExpanderOpen <- next
        state.LastAction <- $"Expander expanded: {next}"),
      "Metro Design Metadata (Expander)",
      state.ExpanderOpen
    )

  column(
    "primitives & rich text",
    Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 12.0)
      .Children(
        MetroText.caption "ICONS, PERSON PICTURES, & IMAGES",
        iconAndAvatarRow,
        MetroText.caption "RICH TEXT BLOCK",
        richBlock,
        MetroText.caption "EXPANDER",
        expander
      )
  )

/// The layout column of the arrange section.
let layoutCol(state: NavigateState, factories: NavigateFactories) : Blob =
  let gridItems =
    Assets.gridColors
    |> Array.mapi(fun idx (lbl, col) ->
      Container(
        Key = $"varg-tile-{idx}",
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        AlignItems = AlignItems.FlexStart,
        JustifyContent = JustifyContent.FlexEnd,
        Padding = Edges(Length.Pixels 8.0),
        BackgroundColor = col
      )
        .Children(
          MetroText.build(
            lbl,
            MetroTextRole.Caption,
            tone = MetroTextTone.Custom(Color.Rgb(255, 255, 255))
          )
        )
      :> Blob)

  let gridArgs = {
    MetroVariableSizedWrapGrid.defaults(56.0, 48.0, Assets.gridSpans) with
        Orientation = state.GridOrientation
        Gap = 6.0
        MaximumRowsOrColumns =
          ValueSome(
            match state.GridOrientation with
            | MetroWrapOrientation.Horizontal -> 4
            | MetroWrapOrientation.Vertical -> 3
          )
  }

  let viewboxBox =
    MetroViewbox.build(
      viewboxStamp(),
      viewportSize = LayoutSize(260.0, 76.0),
      contentSize = LayoutSize(200.0, 48.0),
      stretch = state.ViewboxStretch
    )

  // The headless check reads the scale of the cell, so the mount gives the
  // cell of the current mount to Goo.
  let responsiveViewbox =
    Cell.Mount(
      "navigate-viewbox-responsive",
      {
        MetroViewbox.inputDefaults(LayoutSize(200.0, 48.0)) with
            Stretch = state.ViewboxStretch
            Width = Length.Pixels 260.0
            Height = Length.Pixels 76.0
      },
      factories.Viewbox
    )

  column(
    "variable grid, wrap, & viewbox",
    Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 12.0)
      .Children(
        Container(
          FlexDirection = FlexDirection.Row,
          FlexWrap = FlexWrap.Wrap,
          Gap = Length.Pixels 8.0
        )
          .Children(
            MetroButton.standard(
              $"Grid: {state.GridOrientation}",
              fun () ->
                state.GridOrientation <-
                  match state.GridOrientation with
                  | MetroWrapOrientation.Horizontal ->
                    MetroWrapOrientation.Vertical
                  | MetroWrapOrientation.Vertical ->
                    MetroWrapOrientation.Horizontal

                state.LastAction <- $"Grid flow: {state.GridOrientation}"
            ),
            MetroButton.standard(
              "Uniform",
              fun () ->
                state.ViewboxStretch <- MetroStretch.Uniform
                state.LastAction <- "Viewbox: Uniform"
            ),
            MetroButton.standard(
              "Fill",
              fun () ->
                state.ViewboxStretch <- MetroStretch.Fill
                state.LastAction <- "Viewbox: Fill"
            ),
            MetroButton.standard(
              "None",
              fun () ->
                state.ViewboxStretch <- MetroStretch.None
                state.LastAction <- "Viewbox: None"
            )
          ),
        MetroVariableSizedWrapGrid.buildWith(gridArgs, gridItems),
        MetroText.caption "WRAP PANEL",
        MetroWrapPanel.build(
          [|
            chip " SHARP 0 PX "
            chip " TYPOGRAPHY "
            chip " MOTION "
            chip " CONTENT OVER CHROME "
            chipRounded " ROUNDED 8 PX "
          |]
        ),
        MetroText.caption $"VIEWBOX ({state.ViewboxStretch})",
        Container(FlexDirection = FlexDirection.Row).Children(viewboxBox),
        MetroText.caption "VIEWBOX (RESPONSIVE)",
        Container(FlexDirection = FlexDirection.Row).Children(responsiveViewbox)
      )
  )

/// The tree of the page: the page title, the move section, then the
/// arrange section. The controls keep their sizes, order, and demo data.
/// <paramref name="onSelectSplitNav"/> applies one navigation item of the
/// split view pane.
let view
  (
    state: NavigateState,
    factories: NavigateFactories,
    onSelectSplitNav: string -> unit
  ) : Blob =
  state.Builds <- state.Builds + 1

  // The page scrolls vertically only.
  MetroScrollViewer.build(
    Container(
      FlexDirection = FlexDirection.Column,
      Width = Length.Percent 100.0,
      Gap = Length.Pixels 24.0,
      Padding =
        Edges(
          Length.Pixels 4.0,
          Length.Pixels 12.0,
          Length.Pixels 24.0,
          Length.Pixels 0.0
        )
    )
      .Children(
        MetroText.title "navigate",
        MetroText.header "move",
        pivotBlock state,
        stripBlock(state, factories),
        Container(
          FlexDirection = FlexDirection.Row,
          Width = Length.Percent 100.0,
          FlexShrink = 0.0,
          Gap = Length.Pixels 28.0
        )
          .Children(
            column(
              "split view & tab view",
              splitContent(state, factories, onSelectSplitNav)
            ),
            column("panorama parallax", panoramaContent factories)
          ),
        MetroText.header "arrange",
        rulesStrip(),
        Container(
          FlexDirection = FlexDirection.Row,
          Width = Length.Percent 100.0,
          FlexShrink = 0.0,
          Gap = Length.Pixels 32.0
        )
          .Children(primitivesCol state, layoutCol(state, factories)),
        MetroText.caption state.LastAction
      ),
    horizontalMode = MetroScrollMode.Disabled
  )

/// Creates the navigate page. The page owns the move and the arrange state.
let create() : NavigatePageCell =
  let state: NavigateState = {
    Crumbs = Content.initialCrumbs
    Tabs = Content.initialTabs
    ActiveSubTab = "overview"
    NextTabSeq = 4
    PivotSelected = "stops"
    SplitOpen = true
    SplitMode = MetroSplitViewMode.Compact
    SplitPlacement = MetroSplitViewPlacement.Start
    PinChecked = true
    ShuffleChecked = false
    ExpanderOpen = true
    GridOrientation = MetroWrapOrientation.Horizontal
    ViewboxStretch = MetroStretch.Uniform
    PanoramaRef = ValueNone
    ViewboxRef = ValueNone
    TabRef = ValueNone
    BreadcrumbRef = ValueNone
    LastAction = "Ready"
    Builds = 0
  }

  let mutable self: NavigatePageCell voption = ValueNone

  // SplitView builds its pane inside its own Build, so selecting an item
  // inside the pane rebuilds this page explicitly via `self`.
  let onSelectSplitNav(name: string) =
    state.LastAction <- $"SplitView nav: {name}"
    self |> ValueOption.iter(fun page -> page.Rebuild())

  // The cell and the headless check give each event through the same
  // delegate.
  let tabHandler = Action<MetroTabViewEvent>(tabViewEvent state)

  let breadcrumbHandler = Action<string>(breadcrumbSelect state)

  // Each factory makes a fresh cell at each mount and keeps it for the
  // headless check.
  let factories: NavigateFactories = {
    TabView =
      fun () ->
        let c =
          MetroTabView.create(
            tabHandler.Invoke,
            fun selectedId ->
              MetroText.body
                $"Active document tab: '{selectedId}' ({state.Tabs.Length} open tabs)."
          )

        state.TabRef <- ValueSome c
        c
    Breadcrumb =
      fun () ->
        let c = MetroBreadcrumbBar.create breadcrumbHandler.Invoke
        state.BreadcrumbRef <- ValueSome c
        c
    Panorama =
      fun () ->
        let c =
          MetroPanorama.create(
            ValueSome buildPanoramaBackground,
            buildPanoramaSection
          )

        state.PanoramaRef <- ValueSome c
        c
    Viewbox =
      fun () ->
        let c = MetroViewbox.createCell viewboxStamp
        state.ViewboxRef <- ValueSome c
        c
  }

  let page = {
    new NavigatePageCell() with
      override _.Panorama = state.PanoramaRef
      override _.TabCell = state.TabRef
      override _.TabHandler = tabHandler
      override _.BreadcrumbCell = state.BreadcrumbRef
      override _.BreadcrumbHandler = breadcrumbHandler
      override _.ActiveSubTab = state.ActiveSubTab
      override _.TabCount = state.Tabs.Length
      override _.LastAction = state.LastAction
      override _.ExpanderOpen = state.ExpanderOpen
      override _.GridOrientation = state.GridOrientation
      override _.ViewboxStretch = state.ViewboxStretch
      override _.ViewboxCell = state.ViewboxRef
      override _.Builds = state.Builds

      override _.SetExpanderOpen(expanded) =
        state.ExpanderOpen <- expanded
        self |> ValueOption.iter(fun page -> page.Rebuild())

      override _.SetGridOrientation(orientation) =
        state.GridOrientation <- orientation
        self |> ValueOption.iter(fun page -> page.Rebuild())

      override _.SetViewboxStretch(stretch) =
        state.ViewboxStretch <- stretch
        self |> ValueOption.iter(fun page -> page.Rebuild())

      override _.Build() : Blob =
        view(state, factories, onSelectSplitNav)
  }

  self <- ValueSome page
  page
