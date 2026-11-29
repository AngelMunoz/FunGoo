module MetroGallery.Pages.HubPage

open Goo
open FunGoo.Children
open FunGoo.Metro

/// The hub values owned by the shell model: the tile taps, the mail count,
/// the last action, and the slider value that the hub shows as progress. The
/// sections own their fields; the shell mirrors only this cross-page read.
type HubData = {
  TileTaps: int
  MailCount: int
  LastAction: string
  SliderValue: float
}

/// The callbacks of the hub: the hub owns no shell state, so each action
/// reaches the shell through one of these callbacks.
type HubCallbacks = {
  OpenTab: string -> unit
  OpenSettings: unit -> unit
  OpenDialog: unit -> unit
  TileOpened: string -> unit
  MailOpened: unit -> unit
}

let hubSections = [|
  {
    Id = "start"
    Header = "start tiles"
    Width = 340.0
  }
  {
    Id = "status"
    Header = "at a glance"
    Width = 320.0
  }
  {
    Id = "principles"
    Header = "metro ethos"
    Width = 340.0
  }
|]

/// The layout of the start section of the hub. It holds no state. The sizes
/// follow the mount order of `startTiles`: the live tile, the cycle tile,
/// the flip tile, the mail tile, four small tiles, and the controls tile.
let tileGrid =
  TileGridLayout.create {
    CellSize = 72.0
    Gap = 8.0
    Columns = 4
    Sizes = [|
      MetroTileSize.Wide
      MetroTileSize.Medium
      MetroTileSize.Medium
      MetroTileSize.Medium
      MetroTileSize.Small
      MetroTileSize.Small
      MetroTileSize.Small
      MetroTileSize.Small
      MetroTileSize.Wide
    |]
  }

let liveFaces = [|
  {
    Title = "System Telemetry"
    Subtitle = ValueSome "Vulkan retained compositor"
    Metric = ValueSome "60 fps"
    AccentOverride = ValueNone
  }
  {
    Title = "System Telemetry"
    Subtitle = ValueSome "Zero-rebuild paint animations"
    Metric = ValueSome "0 ms"
    AccentOverride = ValueSome(Color.Rgb(0, 171, 169))
  }
  {
    Title = "System Telemetry"
    Subtitle = ValueSome "21 authentic Metro accents"
    Metric = ValueSome "21"
    AccentOverride = ValueSome(Color.Rgb(216, 0, 115))
  }
|]

let cycleFaces = [|
  {
    Title = "Build"
    Subtitle = ValueSome "Release green"
    Metric = ValueSome "0"
    AccentOverride = ValueNone
  }
  {
    Title = "Build"
    Subtitle = ValueSome "Tests passing"
    Metric = ValueSome "100%"
    AccentOverride = ValueSome(Color.Rgb(0, 163, 0))
  }
|]

let flipFront: MetroLiveTileFace = {
  Title = "Store"
  Subtitle = ValueSome "Tap to flip"
  Metric = ValueSome "S"
  AccentOverride = ValueNone
}

let flipBack: MetroLiveTileFace = {
  Title = "Store"
  Subtitle = ValueSome "Back again"
  Metric = ValueSome "B"
  AccentOverride = ValueSome(Color.Rgb(0, 80, 239))
}

/// Notifies the shell that one iconic tile opened. The Hub cell builds the
/// tile, so it owns the callback of the tile: the owner rule rebuilds the
/// Hub cell, and its sections read the shell model again.
let openTile(cb: HubCallbacks, tile: string) : unit = cb.TileOpened tile

/// Notifies the shell that the Mail tile opened.
let openMailTile(cb: HubCallbacks) : unit = cb.MailOpened()

/// Notifies the shell that the live tile was tapped. The live tile gives
/// each click to the Hub cell through `InvokeInputCallback`, so the owner
/// rule rebuilds the Hub cell.
let tapLiveTile(cb: HubCallbacks) : unit = cb.TileOpened "live"

/// Notifies the shell that the cycle tile was tapped.
let tapCycleTile(cb: HubCallbacks) : unit = cb.TileOpened "cycle"

/// Notifies the shell that the flip tile was tapped.
let tapFlipTile(cb: HubCallbacks) : unit = cb.TileOpened "flip"

/// The start section of the hub: the live tile and six iconic tiles.
let startTiles(data: HubData, cb: HubCallbacks) : Blob =
  Container(Layout = tileGrid)
    .Children(
      MetroLiveTile.mount(
        "gallery-live-tile",
        (fun () -> tapLiveTile cb),
        liveFaces
      ),
      MetroCycleTile.mount(
        "gallery-cycle-tile",
        // The secondary cycler runs calmer than the telemetry live tile, so
        // the two cycling tiles do not fight on the start section. It stays
        // medium: a second wide tile pushes the small tiles out of the frame.
        (fun () -> tapCycleTile cb),
        cycleFaces,
        intervalMs = 6000.0
      ),
      MetroFlipTile.mount(
        "gallery-flip-tile",
        (fun () -> tapFlipTile cb),
        flipFront,
        flipBack
      ),
      MetroTilt.mount(
        "tile-mail",
        MetroIconicTile.build(
          (fun () -> openMailTile cb),
          "Mail",
          "mail",
          count = data.MailCount,
          size = MetroTileSize.Medium
        )
      ),
      MetroTilt.mount(
        "tile-calendar",
        MetroIconicTile.build(
          (fun () -> openTile(cb, "Calendar")),
          "Calendar",
          "calendar_today",
          size = MetroTileSize.Small,
          accentOverride = Color.Rgb(0, 163, 0)
        )
      ),
      MetroTilt.mount(
        "tile-music",
        MetroIconicTile.build(
          (fun () -> openTile(cb, "Music")),
          "Music",
          "music_note",
          size = MetroTileSize.Small,
          accentOverride = Color.Rgb(250, 104, 0)
        )
      ),
      MetroTilt.mount(
        "tile-photos",
        MetroIconicTile.build(
          (fun () -> openTile(cb, "Photos")),
          "Photos",
          "photo",
          size = MetroTileSize.Small,
          accentOverride = Color.Rgb(162, 0, 255)
        )
      ),
      MetroTilt.mount(
        "tile-settings",
        MetroIconicTile.build(
          (fun () -> cb.OpenSettings()),
          "Settings",
          "settings",
          size = MetroTileSize.Small,
          accentOverride = Color.Rgb(100, 118, 135)
        )
      ),
      MetroTilt.mount(
        "tile-controls",
        MetroIconicTile.build(
          (fun () -> cb.OpenTab "input"),
          "Explore Input",
          "tune",
          size = MetroTileSize.Wide,
          accentOverride = Color.Rgb(0, 80, 239)
        )
      )
    )

/// The status section of the hub: the last action, the slider value as a
/// progress bar, and two buttons.
let statusSection(data: HubData, cb: HubCallbacks) : Blob =
  Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 16.0)
    .Children(
      MetroText.subtitle "Glance and go",
      MetroText.secondary
        $"Last action: {data.LastAction}. Tile taps: {data.TileTaps}.",
      MetroText.caption "LIVE PROGRESS",
      Container()
        .Children(
          MetroProgressBar.build("hub-det-bar", data.SliderValue / 100.0)
        ),
      Container(
        FlexDirection = FlexDirection.Row,
        Gap = Length.Pixels 12.0,
        AlignItems = AlignItems.Center
      )
        .Children(
          MetroTilt.mount(
            "hub-customize-theme",
            MetroButton.accent("Customize Theme", fun () -> cb.OpenSettings())
          ),
          MetroTilt.mount(
            "hub-show-dialog",
            MetroButton.standard("Show Dialog", fun () -> cb.OpenDialog())
          )
        )
    )

/// The principles section of the hub: two short texts.
let principlesSection() : Blob =
  Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 12.0)
    .Children(
      MetroText.subtitle "Fierce reduction",
      MetroText.body(
        "Typography, whitespace, and alignment replace "
        + "card boxes and drop shadows."
      ),
      MetroText.subtitle "Authentically digital",
      MetroText.secondary(
        "Sharp 0 px corners, 2 px borders, and fast "
        + "cubic Bezier deceleration."
      )
    )

/// Builds one section of the hub. The Hub cell calls this function inside its
/// own `Build`, so it owns the callbacks of the section.
let hubSection
  (getData: unit -> HubData, cb: HubCallbacks, sectionId: string)
  : Blob =
  match sectionId with
  | "start" -> startTiles(getData(), cb)
  | "status" -> statusSection(getData(), cb)
  | _ -> principlesSection()

/// Creates the hub cell of the gallery. The cell renders each section through
/// `hubSection`. The data getter reads the shell model on each build, so a
/// mirrored slider commit shows on the hub after one hub rebuild.
let createHub(getData: unit -> HubData, cb: HubCallbacks) : MetroHubCell =
  MetroHub.create(fun sectionId -> hubSection(getData, cb, sectionId))

/// Mounts the hub of the gallery: the full-bleed `MetroHub` itself. Goo
/// disposes the hub when the tab changes, so each mount makes a fresh cell.
/// The shell keeps that cell for a rebuild of its sections.
let mountHub(hubFactory: unit -> MetroHubCell) : Blob =
  Cell.Mount(
    "gallery-hub",
    MetroHub.defaults("metro gallery", hubSections),
    hubFactory
  )
