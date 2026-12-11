namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo

type MetroRows<'T> = {
  Items: 'T array
  RowHeight: float
  KeyOf: 'T -> string
  Build: 'T -> Blob
}

type MetroTiles<'T> = {
  Items: 'T array
  TileWidth: float
  TileHeight: float
  KeyOf: 'T -> string
  Build: 'T -> Blob
}

[<Struct>]
type RowsWindow = {
  Start: int
  Count: int
  Total: int
  ContentHeight: float
  ViewportHeight: float
  Stride: float
  RowGap: float
  Width: float
}

[<Struct>]
type TilesWindow = {
  Start: int
  Count: int
  Total: int
  ContentWidth: float
  ContentHeight: float
  Columns: int
  RowCount: int
  TileWidth: float
  TileHeight: float
  RowGap: float
  ColumnGap: float
}

module MetroVirtualInternals =

  let overscanRows: int = 2

  let indexOfKey(rows: MetroRows<'T>, key: string) : int =
    if isNull key then
      -1
    else
      let mutable found = -1
      let mutable i = 0

      while i < rows.Items.Length && found < 0 do
        if rows.KeyOf(rows.Items[i]) = key then
          found <- i

        i <- i + 1

      found

  let windowOf
    (rows: MetroRows<'T>, viewport: VirtualViewport, scrollY: float)
    : RowsWindow =
    let gap = viewport.RowGap
    let stride = rows.RowHeight + gap

    if not(Double.IsFinite stride) || stride <= 0.0 then
      raise(
        InvalidOperationException(
          "Virtual row stride must be finite and positive"
        )
      )

    let count = rows.Items.Length
    let viewportHeight = viewport.Size.Height

    let contentHeight =
      if count = 0 then
        0.0
      else
        float count * rows.RowHeight + float(count - 1) * gap

    let first =
      int(Math.Floor(scrollY / stride)) - overscanRows |> max 0 |> min count

    let last =
      int(Math.Ceiling((scrollY + viewportHeight) / stride)) + overscanRows
      |> max first
      |> min count

    {
      Start = first
      Count = last - first
      Total = count
      ContentHeight = contentHeight
      ViewportHeight = viewportHeight
      Stride = stride
      RowGap = gap
      Width = viewport.Size.Width
    }

  let indexOfTileKey(tiles: MetroTiles<'T>, key: string) : int =
    if isNull key then
      -1
    else
      let mutable found = -1
      let mutable i = 0

      while i < tiles.Items.Length && found < 0 do
        if tiles.KeyOf(tiles.Items[i]) = key then
          found <- i

        i <- i + 1

      found

  let columnsOf
    (tiles: MetroTiles<'T>, viewportWidth: float, columnGap: float)
    : int =
    let stride = tiles.TileWidth + columnGap

    if not(Double.IsFinite stride) || stride <= 0.0 then
      raise(
        InvalidOperationException(
          "Virtual tile stride must be finite and positive"
        )
      )

    int(Math.Floor((viewportWidth + columnGap) / stride)) |> max 1

  let tilesWindowOf
    (tiles: MetroTiles<'T>, viewport: VirtualViewport, scroll: Point)
    : TilesWindow =
    let rowGap = viewport.RowGap
    let columnGap = viewport.ColumnGap

    let strideY = tiles.TileHeight + rowGap

    if not(Double.IsFinite strideY) || strideY <= 0.0 then
      raise(
        InvalidOperationException(
          "Virtual tile stride must be finite and positive"
        )
      )

    let columns = columnsOf(tiles, viewport.Size.Width, columnGap)

    let count = tiles.Items.Length

    let rowCount = if count = 0 then 0 else (count + columns - 1) / columns

    let contentWidth =
      if count = 0 then
        0.0
      else
        let fitted = min count columns
        float fitted * tiles.TileWidth + float(fitted - 1) * columnGap

    let contentHeight =
      if count = 0 then
        0.0
      else
        float rowCount * tiles.TileHeight + float(rowCount - 1) * rowGap

    let firstRow =
      int(Math.Floor(scroll.Y / strideY)) - overscanRows
      |> max 0
      |> min rowCount

    let lastRow =
      int(Math.Ceiling((scroll.Y + viewport.Size.Height) / strideY))
      + overscanRows
      |> max firstRow
      |> min rowCount

    let start = firstRow * columns

    {
      Start = start
      Count = min count (lastRow * columns) - start
      Total = count
      ContentWidth = contentWidth
      ContentHeight = contentHeight
      Columns = columns
      RowCount = rowCount
      TileWidth = tiles.TileWidth
      TileHeight = tiles.TileHeight
      RowGap = rowGap
      ColumnGap = columnGap
    }

  let placeOf(window: TilesWindow, index: int) : Point =
    Point(
      X = float(index % window.Columns) * (window.TileWidth + window.ColumnGap),
      Y = float(index / window.Columns) * (window.TileHeight + window.RowGap)
    )

type MetroFixedRowsState<'T>() =
  inherit VirtualState()

  member val CurrentItems =
    Dictionary<string, 'T>(StringComparer.Ordinal) with get, set

  member val NextItems =
    Dictionary<string, 'T>(StringComparer.Ordinal) with get, set

  member val Committed: MetroRows<'T> voption = ValueNone with get, set
  member val Pending: MetroRows<'T> voption = ValueNone with get, set

  member val Window: RowsWindow = Unchecked.defaultof<RowsWindow> with get, set

  member val PendingWindow: RowsWindow =
    Unchecked.defaultof<RowsWindow> with get, set

  member val ContextVersion: int64 = -1L with get, set
  member val PendingContextVersion: int64 = 0L with get, set
  member val HasWindow: bool = false with get, set

  member this.RowsOrRaise() : MetroRows<'T> =
    match this.Pending |> ValueOption.orElse this.Committed with
    | ValueSome rows -> rows
    | ValueNone ->
      raise(InvalidOperationException("Virtual rows state was not prepared"))

  override this.Realize(viewport: VirtualViewport, output: VirtualOutput) =
    this.NextItems.Clear()
    let rows = this.RowsOrRaise()
    let count = rows.Items.Length
    let scrollX = viewport.ScrollOffset.X
    let mutable scrollY = viewport.ScrollOffset.Y

    let inserted =
      match this.Committed with
      | ValueSome committed ->
        not(obj.ReferenceEquals(committed.Items, rows.Items))
      | ValueNone -> false

    // Keep the first visible row at the same viewport position when a
    // new snapshot inserts or removes rows above it.
    let anchor = viewport.VisibleAnchor

    if inserted && anchor.HasValue then
      let anchorKey = anchor.Value.Key

      if not(String.IsNullOrEmpty anchorKey) then
        let anchorIndex = MetroVirtualInternals.indexOfKey(rows, anchorKey)

        if anchorIndex >= 0 then
          let stride = rows.RowHeight + viewport.RowGap
          let before = scrollY + anchor.Value.Offset.Y
          scrollY <- max 0.0 (scrollY + float anchorIndex * stride - before)

    let window = MetroVirtualInternals.windowOf(rows, viewport, scrollY)

    let maximumScroll = max 0.0 (window.ContentHeight - window.ViewportHeight)

    scrollY <- min scrollY maximumScroll
    this.PendingWindow <- window
    this.PendingContextVersion <- viewport.ContextVersion

    let sameContext = this.ContextVersion = viewport.ContextVersion

    let sameHeight =
      match this.Committed with
      | ValueSome committed -> committed.RowHeight = rows.RowHeight
      | ValueNone -> false

    let addItem(index: int) : unit =
      let item = rows.Items[index]
      let key = rows.KeyOf item

      if String.IsNullOrEmpty(key) then
        raise(InvalidOperationException("Virtual row keys must be nonempty"))

      let mutable previous: 'T = Unchecked.defaultof<'T>

      let unchanged =
        sameContext
        && sameHeight
        && this.CurrentItems.TryGetValue(key, &previous)
        && EqualityComparer<'T>.Default.Equals(previous, item)

      let mutable content: Blob = null

      if not unchanged then
        content <- rows.Build item

        if isNull content then
          raise(InvalidOperationException("Virtual row builder returned null"))

      output.Add(
        VirtualItem(
          key,
          index,
          0.0,
          float index * window.Stride,
          content,
          Nullable window.Width,
          Nullable rows.RowHeight
        )
      )

      this.NextItems.Add(key, item)

    let focusedIndex =
      if
        viewport.FocusedChild < 0
        || viewport.FocusedChild >= viewport.ChildCount
      then
        -1
      else
        MetroVirtualInternals.indexOfKey(
          rows,
          viewport.Child(viewport.FocusedChild).Key
        )

    if focusedIndex >= 0 && focusedIndex < window.Start then
      addItem focusedIndex

    for index in window.Start .. window.Start + window.Count - 1 do
      addItem index

    if focusedIndex >= window.Start + window.Count && focusedIndex < count then
      addItem focusedIndex

    output.ContentSize <- LayoutSize(window.Width, window.ContentHeight)

    output.ItemCount <- count
    output.ScrollOffset <- Nullable(Point(X = scrollX, Y = scrollY))

  override this.NeedsRealize(viewport: VirtualViewport) : bool =
    if not this.HasWindow then
      true
    elif this.ContextVersion <> viewport.ContextVersion then
      true
    else
      match this.Committed with
      | ValueNone -> true
      | ValueSome rows ->
        let target =
          MetroVirtualInternals.windowOf(
            rows,
            viewport,
            viewport.ScrollOffset.Y
          )

        target <> this.Window

  override this.OffsetOf
    (viewport: VirtualViewport, key: string)
    : Nullable<Point> =
    match this.Pending |> ValueOption.orElse this.Committed with
    | ValueNone -> Nullable()
    | ValueSome rows ->
      let index = MetroVirtualInternals.indexOfKey(rows, key)

      if index < 0 then
        Nullable()
      else
        let stride = rows.RowHeight + viewport.RowGap

        Nullable(Point(X = viewport.ScrollOffset.X, Y = float index * stride))

  override this.BoundsOf
    (viewport: VirtualViewport, key: string)
    : Nullable<ElementRect> =
    match this.Pending |> ValueOption.orElse this.Committed with
    | ValueNone -> Nullable()
    | ValueSome rows ->
      let index = MetroVirtualInternals.indexOfKey(rows, key)

      if index < 0 then
        Nullable()
      else
        let stride = rows.RowHeight + viewport.RowGap

        Nullable(
          ElementRect(
            0.0,
            float index * stride,
            viewport.Size.Width,
            rows.RowHeight
          )
        )

  override this.Commit() =
    let previous = this.CurrentItems
    this.CurrentItems <- this.NextItems
    this.NextItems <- previous
    this.NextItems.Clear()

    match this.Pending with
    | ValueSome pending -> this.Committed <- ValueSome pending
    | ValueNone -> ()

    this.Pending <- ValueNone
    this.Window <- this.PendingWindow
    this.ContextVersion <- this.PendingContextVersion
    this.HasWindow <- true

  override this.Cancel() =
    this.NextItems.Clear()
    this.Pending <- ValueNone

  override this.Dispose() =
    this.NextItems.Clear()
    this.Pending <- ValueNone
    this.CurrentItems.Clear()
    this.Committed <- ValueNone
    this.HasWindow <- false

type MetroFixedTilesState<'T>() =
  inherit VirtualState()

  member val CurrentItems =
    Dictionary<string, 'T>(StringComparer.Ordinal) with get, set

  member val NextItems =
    Dictionary<string, 'T>(StringComparer.Ordinal) with get, set

  member val Committed: MetroTiles<'T> voption = ValueNone with get, set
  member val Pending: MetroTiles<'T> voption = ValueNone with get, set

  member val Window: TilesWindow =
    Unchecked.defaultof<TilesWindow> with get, set

  member val PendingWindow: TilesWindow =
    Unchecked.defaultof<TilesWindow> with get, set

  member val ContextVersion: int64 = -1L with get, set
  member val PendingContextVersion: int64 = 0L with get, set
  member val HasWindow: bool = false with get, set

  member this.TilesOrRaise() : MetroTiles<'T> =
    match this.Pending |> ValueOption.orElse this.Committed with
    | ValueSome tiles -> tiles
    | ValueNone ->
      raise(InvalidOperationException("Virtual tiles state was not prepared"))

  override this.Realize(viewport: VirtualViewport, output: VirtualOutput) =
    this.NextItems.Clear()
    let tiles = this.TilesOrRaise()
    let count = tiles.Items.Length
    let mutable scrollX = viewport.ScrollOffset.X
    let mutable scrollY = viewport.ScrollOffset.Y

    let inserted =
      match this.Committed with
      | ValueSome committed ->
        not(obj.ReferenceEquals(committed.Items, tiles.Items))
      | ValueNone -> false

    // Keep the first visible tile at the same viewport position when a
    // new snapshot inserts or removes tiles above or before it.
    let anchor = viewport.VisibleAnchor

    if inserted && anchor.HasValue then
      let anchorKey = anchor.Value.Key

      if not(String.IsNullOrEmpty anchorKey) then
        let anchorIndex = MetroVirtualInternals.indexOfTileKey(tiles, anchorKey)

        if anchorIndex >= 0 then
          let columns =
            MetroVirtualInternals.columnsOf(
              tiles,
              viewport.Size.Width,
              viewport.ColumnGap
            )

          let placedX =
            float(anchorIndex % columns)
            * (tiles.TileWidth + viewport.ColumnGap)

          let placedY =
            float(anchorIndex / columns) * (tiles.TileHeight + viewport.RowGap)

          scrollX <- max 0.0 (placedX - anchor.Value.Offset.X)
          scrollY <- max 0.0 (placedY - anchor.Value.Offset.Y)

    let window =
      MetroVirtualInternals.tilesWindowOf(
        tiles,
        viewport,
        Point(X = scrollX, Y = scrollY)
      )

    let maximumScrollX = max 0.0 (window.ContentWidth - viewport.Size.Width)

    let maximumScrollY = max 0.0 (window.ContentHeight - viewport.Size.Height)

    scrollX <- min scrollX maximumScrollX
    scrollY <- min scrollY maximumScrollY
    this.PendingWindow <- window
    this.PendingContextVersion <- viewport.ContextVersion

    let sameContext = this.ContextVersion = viewport.ContextVersion

    let sameSize =
      match this.Committed with
      | ValueSome committed ->
        committed.TileWidth = tiles.TileWidth
        && committed.TileHeight = tiles.TileHeight
      | ValueNone -> false

    let addItem(index: int) : unit =
      let item = tiles.Items[index]
      let key = tiles.KeyOf item

      if String.IsNullOrEmpty(key) then
        raise(InvalidOperationException("Virtual tile keys must be nonempty"))

      let mutable previous: 'T = Unchecked.defaultof<'T>

      let unchanged =
        sameContext
        && sameSize
        && this.CurrentItems.TryGetValue(key, &previous)
        && EqualityComparer<'T>.Default.Equals(previous, item)

      let mutable content: Blob = null

      if not unchanged then
        content <- tiles.Build item

        if isNull content then
          raise(InvalidOperationException("Virtual tile builder returned null"))

      let place = MetroVirtualInternals.placeOf(window, index)

      output.Add(
        VirtualItem(
          key,
          index,
          place.X,
          place.Y,
          content,
          Nullable tiles.TileWidth,
          Nullable tiles.TileHeight
        )
      )

      this.NextItems.Add(key, item)

    let focusedIndex =
      if
        viewport.FocusedChild < 0
        || viewport.FocusedChild >= viewport.ChildCount
      then
        -1
      else
        MetroVirtualInternals.indexOfTileKey(
          tiles,
          viewport.Child(viewport.FocusedChild).Key
        )

    if focusedIndex >= 0 && focusedIndex < window.Start then
      addItem focusedIndex

    for index in window.Start .. window.Start + window.Count - 1 do
      addItem index

    if focusedIndex >= window.Start + window.Count && focusedIndex < count then
      addItem focusedIndex

    output.ContentSize <- LayoutSize(window.ContentWidth, window.ContentHeight)

    output.ItemCount <- count
    output.ScrollOffset <- Nullable(Point(X = scrollX, Y = scrollY))

  override this.NeedsRealize(viewport: VirtualViewport) : bool =
    if not this.HasWindow then
      true
    elif this.ContextVersion <> viewport.ContextVersion then
      true
    else
      match this.Committed with
      | ValueNone -> true
      | ValueSome tiles ->
        let target =
          MetroVirtualInternals.tilesWindowOf(
            tiles,
            viewport,
            viewport.ScrollOffset
          )

        target <> this.Window

  override this.OffsetOf
    (viewport: VirtualViewport, key: string)
    : Nullable<Point> =
    match this.Pending |> ValueOption.orElse this.Committed with
    | ValueNone -> Nullable()
    | ValueSome tiles ->
      let index = MetroVirtualInternals.indexOfTileKey(tiles, key)

      if index < 0 then
        Nullable()
      else
        let columns =
          MetroVirtualInternals.columnsOf(
            tiles,
            viewport.Size.Width,
            viewport.ColumnGap
          )

        Nullable(
          Point(
            X = float(index % columns) * (tiles.TileWidth + viewport.ColumnGap),
            Y = float(index / columns) * (tiles.TileHeight + viewport.RowGap)
          )
        )

  override this.BoundsOf
    (viewport: VirtualViewport, key: string)
    : Nullable<ElementRect> =
    match this.Pending |> ValueOption.orElse this.Committed with
    | ValueNone -> Nullable()
    | ValueSome tiles ->
      let index = MetroVirtualInternals.indexOfTileKey(tiles, key)

      if index < 0 then
        Nullable()
      else
        let columns =
          MetroVirtualInternals.columnsOf(
            tiles,
            viewport.Size.Width,
            viewport.ColumnGap
          )

        Nullable(
          ElementRect(
            float(index % columns) * (tiles.TileWidth + viewport.ColumnGap),
            float(index / columns) * (tiles.TileHeight + viewport.RowGap),
            tiles.TileWidth,
            tiles.TileHeight
          )
        )

  override this.Commit() =
    let previous = this.CurrentItems
    this.CurrentItems <- this.NextItems
    this.NextItems <- previous
    this.NextItems.Clear()

    match this.Pending with
    | ValueSome pending -> this.Committed <- ValueSome pending
    | ValueNone -> ()

    this.Pending <- ValueNone
    this.Window <- this.PendingWindow
    this.ContextVersion <- this.PendingContextVersion
    this.HasWindow <- true

  override this.Cancel() =
    this.NextItems.Clear()
    this.Pending <- ValueNone

  override this.Dispose() =
    this.NextItems.Clear()
    this.Pending <- ValueNone
    this.CurrentItems.Clear()
    this.Committed <- ValueNone
    this.HasWindow <- false

type MetroRowsSource<'T>(rows: MetroRows<'T>) =
  interface VirtualSource with
    member _.State(current: VirtualState) : VirtualState =
      let state =
        match current with
        | :? MetroFixedRowsState<'T> as existing -> existing
        | _ -> new MetroFixedRowsState<'T>()

      state.Pending <- ValueSome rows
      state :> VirtualState

type MetroTilesSource<'T>(tiles: MetroTiles<'T>) =
  interface VirtualSource with
    member _.State(current: VirtualState) : VirtualState =
      let state =
        match current with
        | :? MetroFixedTilesState<'T> as existing -> existing
        | _ -> new MetroFixedTilesState<'T>()

      state.Pending <- ValueSome tiles
      state :> VirtualState

module MetroVirtual =

  let overscanRows: int = MetroVirtualInternals.overscanRows

  let element(rows: MetroRows<'T>) : Virtual =
    if not(Double.IsFinite rows.RowHeight) || rows.RowHeight <= 0.0 then
      raise(ArgumentOutOfRangeException("RowHeight"))

    let items = if isNull rows.Items then Array.empty else rows.Items

    let snapshot = { rows with Items = items }
    Virtual(MetroRowsSource(snapshot))

  let tiles(tiles: MetroTiles<'T>) : Virtual =
    if not(Double.IsFinite tiles.TileWidth) || tiles.TileWidth <= 0.0 then
      raise(ArgumentOutOfRangeException("TileWidth"))

    if not(Double.IsFinite tiles.TileHeight) || tiles.TileHeight <= 0.0 then
      raise(ArgumentOutOfRangeException("TileHeight"))

    let items = if isNull tiles.Items then Array.empty else tiles.Items

    let snapshot = { tiles with Items = items }
    Virtual(MetroTilesSource(snapshot))
