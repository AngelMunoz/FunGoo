namespace FunGoo.Metro

open Goo

/// One build snapshot of fixed-height virtual rows. The host replaces the
/// snapshot at each build. Goo retains one state for the mounted element
/// and places the rows near the viewport, with
/// <see cref="MetroVirtual.overscanRows"/> extra rows on each side and the
/// focused row kept mounted. A row whose value is equal to the value of
/// the last realized row with the same key keeps its mounted content, so
/// the builder runs only for changed rows. A context change, such as a
/// theme change, rebuilds every realized row. Keys must be nonempty and
/// unique in the snapshot. <see cref="RowHeight"/> must be finite and
/// positive. The tree view flattens its visible rows into this snapshot;
/// the grid view adds a tile placer beside the row placer.
type internal MetroRows<'T> = {
  /// Rows in display order.
  Items: 'T array
  /// Fixed height of each row in logical pixels.
  RowHeight: float
  /// Stable, nonempty, unique key of one row.
  KeyOf: 'T -> string
  /// Builds the content of one row. The content key must be empty or
  /// equal to the row key.
  Build: 'T -> Blob
}

/// One build snapshot of fixed-extent tiles in reading order. The host
/// replaces the snapshot at each build. Goo retains one state for the
/// mounted element and places the tiles in row flow: the column count
/// follows the viewport width, and only the tile rows near the viewport
/// are realized, with
/// <see cref="MetroVirtual.overscanRows"/> extra rows on each side and
/// the focused tile kept mounted. A tile whose value is equal to the
/// value of the last realized tile with the same key keeps its mounted
/// content, so the builder runs only for changed tiles. A context
/// change, such as a theme change, rebuilds every realized tile. Keys
/// must be nonempty and unique in the snapshot. <see cref="TileWidth"/>
/// and <see cref="TileHeight"/> must be finite and positive.
type internal MetroTiles<'T> = {
  /// Tiles in reading order.
  Items: 'T array
  /// Fixed width of each tile in logical pixels.
  TileWidth: float
  /// Fixed height of each tile in logical pixels.
  TileHeight: float
  /// Stable, nonempty, unique key of one tile.
  KeyOf: 'T -> string
  /// Builds the content of one tile. The content key must be empty or
  /// equal to the tile key.
  Build: 'T -> Blob
}

/// Fixed-height virtual rows and fixed-extent virtual tiles on core Goo
/// types.
module internal MetroVirtual =

  /// Extra rows realized on each side of the viewport.
  val overscanRows: int

  /// Makes the virtual element for one snapshot of fixed-height rows.
  /// The element stacks rows in a column without wrap and scrolls
  /// vertically. A row height that is not finite and positive throws
  /// <see cref="System.ArgumentOutOfRangeException"/>.
  val element: rows: MetroRows<'T> -> Virtual

  /// Makes the virtual element for one snapshot of fixed-extent tiles.
  /// The element lays the tiles out in wrapped row flow, so the host
  /// sets the flex direction, wrap, and gap on the element. A tile
  /// width or height that is not finite and positive throws
  /// <see cref="System.ArgumentOutOfRangeException"/>.
  val tiles: tiles: MetroTiles<'T> -> Virtual
