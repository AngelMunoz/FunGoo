namespace FunGoo.Metro

open System
open Goo

/// Canonical Metro Start tile footprint presets expressed in grid cell spans.
[<Struct>]
type MetroTileSize =
  /// 1x1 cell square tile.
  | Small
  /// 2x2 cell square tile.
  | Medium
  /// 4x2 cell wide rectangular tile.
  | Wide
  /// 4x4 cell large square tile.
  | Large

/// Grid span and pixel geometry calculations for Metro tiles.
[<RequireQualifiedAccess>]
module MetroTileMetrics =

  /// Returns the <c>(columns, rows)</c> cell span for <paramref name="size"/>.
  val cellSpans: size: MetroTileSize -> struct (int * int)

  /// Computes the logical pixel <c>(width, height)</c> for
  /// <paramref name="size"/> given a single cell edge length and inter-cell
  /// gutter.
  val pixelSize:
    cellSize: float * gap: float * size: MetroTileSize -> struct (float * float)

/// The arguments of a tile grid layout.
[<NoComparison; NoEquality>]
type TileGridArgs = {
  /// Single-cell edge length in logical pixels. A value that is not finite or
  /// not positive gives <c>72.0</c>.
  CellSize: float
  /// Gutter width between cells in logical pixels. A value that is not finite
  /// or is negative gives <c>8.0</c>.
  Gap: float
  /// Column count of the grid. A value below <c>1</c> gives <c>4</c>.
  Columns: int
  /// The tile size of each child. A child past the end of the array is
  /// <see cref="MetroTileSize.Medium"/>.
  Sizes: MetroTileSize array
}

/// The resolved values of a tile grid layout.
[<NoComparison; NoEquality>]
type TileGridSpec = {
  /// The single-cell edge length in logical pixels.
  CellSize: float
  /// The gutter width between cells in logical pixels.
  Gap: float
  /// The column count of the grid.
  Columns: int
  /// A copy of the tile size of each child.
  Sizes: MetroTileSize array
}

/// Immutable Metro tile grid bin-packing <see cref="LayoutAlgorithm"/> placing
/// mixed-size tiles without overlap and with exact gutters.
[<RequireQualifiedAccess>]
module TileGridLayout =

  /// Resolves the arguments of a tile grid layout into the values that the
  /// layout uses, with a copy of the tile sizes.
  val resolve: args: TileGridArgs -> TileGridSpec

  /// Creates an immutable tile grid layout for
  /// <see cref="TileGridArgs.CellSize"/>, <see cref="TileGridArgs.Gap"/>,
  /// <see cref="TileGridArgs.Columns"/>, and <see cref="TileGridArgs.Sizes"/>.
  val create: args: TileGridArgs -> LayoutAlgorithm

/// Data-only properties for a static iconic Metro tile with optional count
/// badge.
[<Struct; NoComparison>]
type MetroIconicTileProps = {
  /// Bottom-left tile title label.
  Title: string
  /// Material symbol icon name rendered in the center of the tile.
  IconName: string
  /// Optional numeric badge displayed beside the tile icon.
  Count: int voption
  /// Tile footprint preset (defaults to <see cref="MetroTileSize.Medium"/>).
  Size: MetroTileSize
  /// Single-cell edge length in logical pixels (defaults to <c>72.0</c>).
  CellSize: float
  /// Gutter width between cells in logical pixels (defaults to <c>8.0</c>).
  Gap: float
  /// Optional accent color overriding <see cref="MetroTheme.Accent"/>.
  AccentOverride: Color voption
  /// Disables pointer and keyboard activation when <c>true</c>.
  Disabled: bool
}

/// Square, solid-fill Metro iconic tile builders.
[<RequireQualifiedAccess>]
module MetroIconicTile =

  /// Creates default <see cref="MetroIconicTileProps"/> for
  /// <paramref name="title"/> and <paramref name="iconName"/> using medium size
  /// (<c>CellSize = 72.0</c>, <c>Gap = 8.0</c>).
  val defaults: title: string * iconName: string -> MetroIconicTileProps

  /// Builds the iconic tile from <paramref name="props"/>. The tile calls
  /// <paramref name="onClick"/> when the user activates it.
  val create: props: MetroIconicTileProps * onClick: (unit -> unit) -> Button

/// Static form of the Metro iconic tile. `build` takes the data of a common
/// call as direct arguments and calls `MetroIconicTile.create` in the module.
/// An optional argument that the host does not supply keeps the value of
/// <c>MetroIconicTile.defaults</c>.
[<Sealed; AbstractClass>]
type MetroIconicTile =
  /// Builds the iconic tile for <paramref name="title"/> and
  /// <paramref name="iconName"/>. The tile calls <paramref name="onClick"/>
  /// when the user activates it.
  static member inline build:
    [<InlineIfLambda>] onClick: (unit -> unit) *
    title: string *
    iconName: string *
    [<Struct>] ?count: int *
    [<Struct>] ?size: MetroTileSize *
    [<Struct>] ?cellSize: float *
    [<Struct>] ?gap: float *
    [<Struct>] ?accentOverride: Color *
    [<Struct>] ?disabled: bool ->
      Button

[<Struct; NoComparison>]
type MetroLiveTileFace = {
  /// Primary title rendered at the bottom-left of the tile face.
  Title: string
  /// Optional secondary descriptive line displayed in the tile body.
  Subtitle: string voption
  /// Optional glanceable metric value rendered prominently above the title.
  Metric: string voption
  /// Optional accent color overriding <see cref="MetroTheme.Accent"/> for this
  /// face.
  AccentOverride: Color voption
}

/// Data-only input snapshot for <see cref="MetroLiveTileCell"/>.
[<Struct; NoComparison>]
type MetroLiveTileInput = {
  /// Ordered faces cycled by the live tile.
  Faces: MetroLiveTileFace array
  /// Tile footprint preset (defaults to <see cref="MetroTileSize.Wide"/>).
  Size: MetroTileSize
  /// Single-cell edge length in logical pixels (defaults to <c>72.0</c>).
  CellSize: float
  /// Gutter width between cells in logical pixels (defaults to <c>8.0</c>).
  Gap: float
  /// Cycle interval in milliseconds between face transitions (defaults to
  /// <c>4500.0</c>).
  IntervalMs: float
  /// Disables pointer and keyboard activation when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding the active face title.
  AccessibilityName: string voption
  /// Motion override selecting the face spec. <c>Default</c> keeps the
  /// built-in 250 ms decelerate face slide with a fade.
  Animation: MetroAnimation
}

/// Stateful cycling Metro live tile cell driven by <c>Cell.Every</c> and
/// paint-bound slide/fade animations, honoring reduced motion.
/// <c>MetroLiveTile.create</c> makes the cell. The type holds the surface
/// that hosts use.
[<AbstractClass>]
type MetroLiveTileCell =
  inherit Cell<MetroLiveTileInput>

  /// Zero-based index of the currently displayed face.
  abstract ActiveFaceIndex: int

  /// <c>true</c> while an automatic face-cycling timer is active. A host window
  /// that is not open, such as a <c>goo render</c> frame, never starts the timer.
  abstract IsTimerActive: bool

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// The number of builds of this live tile cell.
  abstract Builds: int

  /// Gives one click of this cell to the host cell, as a Goo.Widgets control
  /// does. The owner rule then rebuilds the host cell, so a host does not
  /// call <c>Rebuild</c> on itself in the click callback.
  member Raise: callback: (unit -> unit) -> unit

/// Helpers for the <see cref="MetroLiveTileCell"/>.
[<RequireQualifiedAccess>]
module MetroLiveTile =

  /// Creates default <see cref="MetroLiveTileInput"/> for
  /// <paramref name="faces"/> using wide size, <c>72.0</c> px cell unit,
  /// <c>8.0</c> px gap, and <c>4500.0</c> ms interval.
  val defaults: faces: MetroLiveTileFace array -> MetroLiveTileInput

  /// Creates a live tile cell. The cell gives each activation to
  /// <paramref name="onClick"/>, and the owner rule then rebuilds the host
  /// cell. The cell uses the embedded 3D perspective shader for press tilt
  /// when it is available, or the 2D fallback path. The cell reads its input
  /// at each mount and at each build. A host that keeps the cell mounts it
  /// with the Goo call <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create: onClick: (unit -> unit) -> MetroLiveTileCell

/// Static form of the <see cref="MetroLiveTileCell"/>. `mount` takes the data
/// of a common call as direct arguments and calls `MetroLiveTile.create` in
/// the module. An optional argument that the host does not supply keeps the
/// value of <c>MetroLiveTile.defaults</c>.
[<Sealed; AbstractClass>]
type MetroLiveTile =
  /// Mounts a <see cref="MetroLiveTileCell"/> under <paramref name="key"/>. The tile calls
  /// <paramref name="onClick"/> when the user activates it.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onClick: (unit -> unit) *
    faces: MetroLiveTileFace array *
    [<Struct>] ?size: MetroTileSize *
    [<Struct>] ?cellSize: float *
    [<Struct>] ?gap: float *
    [<Struct>] ?intervalMs: float *
    [<Struct>] ?disabled: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

[<Struct; NoComparison>]
type MetroCycleTileInput = {
  /// Ordered faces cycled by the cycle tile.
  Faces: MetroLiveTileFace array
  /// Tile footprint preset (defaults to <see cref="MetroTileSize.Medium"/>).
  Size: MetroTileSize
  /// Single-cell edge length in logical pixels (defaults to <c>72.0</c>).
  CellSize: float
  /// Gutter width between cells in logical pixels (defaults to <c>8.0</c>).
  Gap: float
  /// Cycle interval in milliseconds between face transitions (defaults to
  /// <c>3000.0</c>).
  IntervalMs: float
  /// Disables pointer and keyboard activation when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding the active face title.
  AccessibilityName: string voption
  /// Motion override selecting the face spec. <c>Default</c> keeps the
  /// built-in 250 ms decelerate face slide with a fade.
  Animation: MetroAnimation
}

/// Stateful cycling Metro cycle tile cell driven by <c>Cell.Every</c> and
/// paint-bound slide/fade animations, honoring reduced motion.
/// <c>MetroCycleTile.create</c> makes the cell. The type holds the surface
/// that hosts use.
[<AbstractClass>]
type MetroCycleTileCell =
  inherit Cell<MetroCycleTileInput>

  /// Zero-based index of the currently displayed face.
  abstract ActiveFaceIndex: int

  /// <c>true</c> while an automatic face-cycling timer is active. A host
  /// window that is not open, such as a <c>goo render</c> frame, never starts
  /// the timer.
  abstract IsTimerActive: bool

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// The number of builds of this cycle tile cell.
  abstract Builds: int

  /// Gives one click of this cell to the host cell, as a Goo.Widgets control
  /// does. The owner rule then rebuilds the host cell, so a host does not
  /// call <c>Rebuild</c> on itself in the click callback.
  member Raise: callback: (unit -> unit) -> unit

/// Helpers for the <see cref="MetroCycleTileCell"/>.
[<RequireQualifiedAccess>]
module MetroCycleTile =

  /// Creates default <see cref="MetroCycleTileInput"/> for
  /// <paramref name="faces"/> using medium size, <c>72.0</c> px cell unit,
  /// <c>8.0</c> px gap, and <c>3000.0</c> ms interval.
  val defaults: faces: MetroLiveTileFace array -> MetroCycleTileInput

  /// Creates a cycle tile cell. The cell gives each activation to
  /// <paramref name="onClick"/>, and the owner rule then rebuilds the host
  /// cell. The cell uses the embedded 3D perspective shader for press tilt
  /// when it is available, or the 2D fallback path. The cell reads its input
  /// at each mount and at each build. A host that keeps the cell mounts it
  /// with the Goo call <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create: onClick: (unit -> unit) -> MetroCycleTileCell

/// Static form of the <see cref="MetroCycleTileCell"/>. `mount` takes the data
/// of a common call as direct arguments and calls `MetroCycleTile.create` in
/// the module. An optional argument that the host does not supply keeps the
/// value of <c>MetroCycleTile.defaults</c>.
[<Sealed; AbstractClass>]
type MetroCycleTile =
  /// Mounts a <see cref="MetroCycleTileCell"/> under <paramref name="key"/>. The tile calls
  /// <paramref name="onClick"/> when the user activates it.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onClick: (unit -> unit) *
    faces: MetroLiveTileFace array *
    [<Struct>] ?size: MetroTileSize *
    [<Struct>] ?cellSize: float *
    [<Struct>] ?gap: float *
    [<Struct>] ?intervalMs: float *
    [<Struct>] ?disabled: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

[<Struct; NoComparison>]
type MetroFlipTileInput = {
  /// Face displayed while the tile is not flipped.
  Front: MetroLiveTileFace
  /// Face displayed while the tile is flipped.
  Back: MetroLiveTileFace
  /// Tile footprint preset (defaults to <see cref="MetroTileSize.Medium"/>).
  Size: MetroTileSize
  /// Single-cell edge length in logical pixels (defaults to <c>72.0</c>).
  CellSize: float
  /// Gutter width between cells in logical pixels (defaults to <c>8.0</c>).
  Gap: float
  /// <c>true</c> selects the back face. The cell flips when this value
  /// changes, and a click flips the tile.
  Flipped: bool
  /// Disables pointer and keyboard activation when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding the displayed face title.
  AccessibilityName: string voption
  /// Motion override selecting the flip spec. <c>Default</c> keeps the
  /// built-in 167 ms decelerate scale shrink and grow.
  Animation: MetroAnimation
}

/// Stateful Metro flip tile cell showing one of two faces with a tile flip
/// motion, honoring reduced motion with a snap. <c>MetroFlipTile.create</c>
/// makes the cell. The type holds the surface that hosts use.
[<AbstractClass>]
type MetroFlipTileCell =
  inherit Cell<MetroFlipTileInput>

  /// <c>true</c> when the back face is displayed.
  abstract Flipped: bool

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// The number of builds of this flip tile cell.
  abstract Builds: int

  /// Gives one click of this cell to the host cell, as a Goo.Widgets control
  /// does. The owner rule then rebuilds the host cell, so a host does not
  /// call <c>Rebuild</c> on itself in the click callback.
  member Raise: callback: (unit -> unit) -> unit

/// Helpers for the <see cref="MetroFlipTileCell"/>.
[<RequireQualifiedAccess>]
module MetroFlipTile =

  /// Creates default <see cref="MetroFlipTileInput"/> for
  /// <paramref name="front"/> and <paramref name="back"/> using medium size,
  /// <c>72.0</c> px cell unit, and <c>8.0</c> px gap.
  val defaults:
    front: MetroLiveTileFace * back: MetroLiveTileFace -> MetroFlipTileInput

  /// Creates a flip tile cell. The cell flips on each activation and gives
  /// the activation to <paramref name="onClick"/>, and the owner rule then
  /// rebuilds the host cell. The cell uses the embedded 3D perspective shader
  /// for press tilt when it is available, or the 2D fallback path. The cell
  /// reads its input at each mount and at each build. A host that keeps the
  /// cell mounts it with the Goo call
  /// <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create: onClick: (unit -> unit) -> MetroFlipTileCell

/// Static form of the <see cref="MetroFlipTileCell"/>. `mount` takes the data
/// of a common call as direct arguments and calls `MetroFlipTile.create` in
/// the module. An optional argument that the host does not supply keeps the
/// value of <c>MetroFlipTile.defaults</c>.
[<Sealed; AbstractClass>]
type MetroFlipTile =
  /// Mounts a <see cref="MetroFlipTileCell"/> under <paramref name="key"/>. The tile calls
  /// <paramref name="onClick"/> when the user activates it.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onClick: (unit -> unit) *
    front: MetroLiveTileFace *
    back: MetroLiveTileFace *
    [<Struct>] ?size: MetroTileSize *
    [<Struct>] ?cellSize: float *
    [<Struct>] ?gap: float *
    [<Struct>] ?disabled: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation *
    [<Struct>] ?flipped: bool ->
      Blob
