namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open FunGoo.Children

[<Struct>]
type MetroTileSize =
  | Small
  | Medium
  | Wide
  | Large

/// The arguments of a tile grid layout.
type TileGridArgs = {
  /// Single-cell edge length in logical pixels.
  CellSize: float
  /// Gutter width between cells in logical pixels.
  Gap: float
  /// Column count of the grid.
  Columns: int
  /// The tile size of each child.
  Sizes: MetroTileSize array
}

/// The resolved values of a tile grid layout.
type TileGridSpec = {
  CellSize: float
  Gap: float
  Columns: int
  Sizes: MetroTileSize array
}

[<RequireQualifiedAccess>]
module MetroTileMetrics =

  let cellSpans(size: MetroTileSize) : struct (int * int) =
    match size with
    | MetroTileSize.Small -> struct (1, 1)
    | MetroTileSize.Medium -> struct (2, 2)
    | MetroTileSize.Wide -> struct (4, 2)
    | MetroTileSize.Large -> struct (4, 4)

  let pixelSize
    (cellSize: float, gap: float, size: MetroTileSize)
    : struct (float * float) =
    let c =
      if Double.IsFinite cellSize && cellSize > 0.0 then
        cellSize
      else
        72.0

    let g = if Double.IsFinite gap && gap >= 0.0 then gap else 0.0
    let struct (colSpan, rowSpan) = cellSpans size
    let w = float colSpan * c + float(colSpan - 1) * g
    let h = float rowSpan * c + float(rowSpan - 1) * g
    struct (w, h)

module TileInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroBorder = Edges(Length.Px 0.0)
  let hcBorder = Edges(Length.Px 2.0)
  let transparentBorder = Edges<Color>(Color.Transparent)
  let zeroPoint = Point(X = 0.0, Y = 0.0)
  let pressScaleTransform = Transform(Scale = 0.97)

  let resolveCellSize(cellSize: float) : float =
    if Double.IsFinite cellSize && cellSize > 0.0 then
      cellSize
    else
      72.0

  let resolveGap(gap: float) : float =
    if Double.IsFinite gap && gap >= 0.0 then gap else 8.0

  let resolveColumns(columns: int) : int = if columns >= 1 then columns else 4

  let resolveIntervalMs(intervalMs: float) : float =
    if Double.IsFinite intervalMs && intervalMs >= 100.0 then
      intervalMs
    else
      4500.0

  let iconSizeFor(size: MetroTileSize) : float =
    match size with
    | MetroTileSize.Small -> 28.0
    | MetroTileSize.Medium -> 40.0
    | MetroTileSize.Wide -> 44.0
    | MetroTileSize.Large -> 56.0

  let ensureRows(grid: List<bool array>, neededRows: int, cols: int) =
    while grid.Count < neededRows do
      grid.Add(Array.zeroCreate<bool> cols)

  let canPlace
    (grid: List<bool array>, row: int, col: int, spanW: int, spanH: int)
    : bool =
    let mutable ok = true
    let mutable r = row

    while r < row + spanH && ok do
      if r < grid.Count then
        let rowArr = grid[r]
        let mutable c = col

        while c < col + spanW && ok do
          if rowArr[c] then
            ok <- false

          c <- c + 1

      r <- r + 1

    ok

  let markOccupied
    (
      grid: List<bool array>,
      cols: int,
      row: int,
      col: int,
      spanW: int,
      spanH: int
    ) =
    ensureRows(grid, row + spanH, cols)

    for r = row to row + spanH - 1 do
      let rowArr = grid[r]

      for c = col to col + spanW - 1 do
        rowArr[c] <- true

  let packTiles
    (spec: TileGridSpec, childCount: int)
    : struct (ElementRect array * float * float) =
    if childCount <= 0 then
      struct (Array.empty, 0.0, 0.0)
    else
      let cellSize = spec.CellSize
      let gap = spec.Gap
      let cols = spec.Columns
      let sizes = spec.Sizes
      let rects = Array.zeroCreate<ElementRect> childCount
      let grid = List<bool array>()
      let step = cellSize + gap
      let mutable maxRowEnd = 0
      let mutable maxColEnd = 0

      for i = 0 to childCount - 1 do
        let tileSize =
          if i < sizes.Length then sizes[i] else MetroTileSize.Medium

        let struct (rawW, spanH) = MetroTileMetrics.cellSpans tileSize
        let spanW = Math.Min(rawW, cols)
        let mutable placed = false
        let mutable row = 0
        let mutable chosenRow = 0
        let mutable chosenCol = 0

        while not placed do
          let mutable col = 0

          while col <= cols - spanW && not placed do
            if canPlace(grid, row, col, spanW, spanH) then
              chosenRow <- row
              chosenCol <- col
              placed <- true

            col <- col + 1

          row <- row + 1

        markOccupied(grid, cols, chosenRow, chosenCol, spanW, spanH)

        let x = float chosenCol * step
        let y = float chosenRow * step
        let w = float spanW * cellSize + float(spanW - 1) * gap
        let h = float spanH * cellSize + float(spanH - 1) * gap
        rects[i] <- ElementRect(X = x, Y = y, Width = w, Height = h)

        if chosenCol + spanW > maxColEnd then
          maxColEnd <- chosenCol + spanW

        if chosenRow + spanH > maxRowEnd then
          maxRowEnd <- chosenRow + spanH

      let totalW =
        if maxColEnd > 0 then
          float maxColEnd * cellSize + float(maxColEnd - 1) * gap
        else
          0.0

      let totalH =
        if maxRowEnd > 0 then
          float maxRowEnd * cellSize + float(maxRowEnd - 1) * gap
        else
          0.0

      struct (rects, totalW, totalH)

[<RequireQualifiedAccess>]
module TileGridLayout =

  let resolve(args: TileGridArgs) : TileGridSpec = {
    CellSize = TileInternals.resolveCellSize args.CellSize
    Gap = TileInternals.resolveGap args.Gap
    Columns = TileInternals.resolveColumns args.Columns
    Sizes =
      if isNull args.Sizes then
        Array.empty
      else
        Array.copy args.Sizes
  }

  let measure(spec: TileGridSpec, context: LayoutContext) : LayoutSize =
    let struct (rects, totalW, totalH) =
      TileInternals.packTiles(spec, context.ChildCount)

    for i = 0 to rects.Length - 1 do
      let r = rects[i]
      context.MeasureChild(i, LayoutSize(r.Width, r.Height)) |> ignore

    LayoutSize(totalW, totalH)

  let arrange(spec: TileGridSpec, context: LayoutContext) : unit =
    let struct (rects, _, _) = TileInternals.packTiles(spec, context.ChildCount)

    for i = 0 to rects.Length - 1 do
      context.ArrangeChild(i, rects[i])

  let create(args: TileGridArgs) : LayoutAlgorithm =
    let spec = resolve args

    {
      new LayoutAlgorithm with
        member _.Measure
          (context: LayoutContext, _available: LayoutSize)
          : LayoutSize =
          measure(spec, context)

        member _.Arrange
          (context: LayoutContext, _finalSize: LayoutSize)
          : unit =
          arrange(spec, context)
    }

[<Struct; NoComparison>]
type MetroIconicTileProps = {
  Title: string
  IconName: string
  Count: int voption
  Size: MetroTileSize
  CellSize: float
  Gap: float
  AccentOverride: Color voption
  Disabled: bool
}

[<RequireQualifiedAccess>]
module MetroIconicTile =

  let defaults(title: string, iconName: string) : MetroIconicTileProps = {
    Title = title
    IconName = iconName
    Count = ValueNone
    Size = MetroTileSize.Medium
    CellSize = 72.0
    Gap = 8.0
    AccentOverride = ValueNone
    Disabled = false
  }

  let create(props: MetroIconicTileProps, onClick: unit -> unit) : Button =
    let theme = Metro.read()
    let p = theme.Palette

    let accent =
      props.AccentOverride
      |> ValueOption.map MetroAccent.fromColor
      |> ValueOption.defaultValue theme.Accent

    let struct (w, h) =
      MetroTileMetrics.pixelSize(props.CellSize, props.Gap, props.Size)

    let title = if isNull props.Title then "" else props.Title
    let iconName = if isNull props.IconName then "apps" else props.IconName
    let iconSize = TileInternals.iconSizeFor props.Size

    let icon = MetroIcons.Create(iconName, iconSize, accent.OnAccent)

    let hoverBg = if theme.IsDark then accent.Light else accent.Dark
    let hoverStyle = Style(BackgroundColor = hoverBg)
    let activeStyle = Style(BackgroundColor = accent.Dark)

    if not theme.ReducedMotion then
      activeStyle.Transform <- TileInternals.pressScaleTransform

    let disabledStyle =
      Style(
        Color = accent.OnAccent,
        Opacity = (if theme.HighContrast then 1.0 else 0.4)
      )

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px 2.0
      )

    let borderWidth =
      if theme.HighContrast then
        TileInternals.hcBorder
      else
        TileInternals.zeroBorder

    let borderColor =
      if theme.HighContrast then
        Edges<Color>(p.Foreground)
      else
        TileInternals.transparentBorder

    let pad = if props.Size = MetroTileSize.Small then 6.0 else 12.0

    let accName =
      props.Count
      |> ValueOption.map(fun c ->
        if String.IsNullOrEmpty title then
          $"{c}"
        else
          $"{title}, {c}")
      |> ValueOption.defaultValue title

    let centerRow =
      Container(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.Center,
        FlexGrow = 1.0,
        Gap = Length.Px 10.0
      )
        .Children([| icon :> Blob |])

    props.Count
    |> ValueOption.iter(fun count ->
      let countSize = if props.Size = MetroTileSize.Small then 18.0 else 32.0

      centerRow.Add(
        Text(
          Content = string count,
          Color = accent.OnAccent,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px(countSize * theme.TextScaleFactor),
          FontWeight = 300.0,
          TextWrap = TextWrap.NoWrap
        )
      ))

    let tileBtn =
      Button(
        Width = Length.Px w,
        Height = Length.Px h,
        FlexDirection = FlexDirection.Column,
        JustifyContent = JustifyContent.SpaceBetween,
        AlignItems = AlignItems.Stretch,
        FlexShrink = 0.0,
        Padding = Edges(Length.Px pad),
        BorderRadius = TileInternals.zeroRadius,
        BoxShadows = TileInternals.emptyShadows,
        BorderWidth = borderWidth,
        BorderColor = borderColor,
        BackgroundColor = accent.Base,
        Color = accent.OnAccent,
        HoverStyle = hoverStyle,
        ActiveStyle = activeStyle,
        DisabledStyle = disabledStyle,
        FocusStyle = focusStyle,
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if props.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not props.Disabled,
        TabStop = not props.Disabled,
        Disabled = props.Disabled,
        Overflow = Overflow.Hidden,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Button, Name = accName)
      )

    if not props.Disabled then
      let clickAction = onClick
      tileBtn.OnClick <- Callback(clickAction)

      tileBtn.OnKeyDown <-
        fun e ->
          if e.Key = Key.Enter || e.Key = Key.Space then
            clickAction()
            true
          else
            false

    tileBtn.Add(centerRow)

    if props.Size <> MetroTileSize.Small && not(String.IsNullOrEmpty title) then
      tileBtn.Add(
        Text(
          Content = title,
          Color = accent.OnAccent,
          FontFamily = theme.FontFamily,
          FontSize =
            Length.Px(
              MetroTypography.size MetroTextRole.Caption * theme.TextScaleFactor
            ),
          FontWeight = 400.0,
          TextWrap = TextWrap.NoWrap,
          TextTrimming = TextTrimming.Ellipsis
        )
      )

    tileBtn


[<Sealed; AbstractClass>]
type MetroIconicTile =
  static member inline build
    (
      [<InlineIfLambda>] onClick: unit -> unit,
      title: string,
      iconName: string,
      [<Struct>] ?count: int,
      [<Struct>] ?size: MetroTileSize,
      [<Struct>] ?cellSize: float,
      [<Struct>] ?gap: float,
      [<Struct>] ?accentOverride: Color,
      [<Struct>] ?disabled: bool
    ) : Button =
    MetroIconicTile.create(
      {
        MetroIconicTile.defaults(title, iconName) with
            Count = count
            Size = ValueOption.defaultValue MetroTileSize.Medium size
            CellSize = ValueOption.defaultValue 72.0 cellSize
            Gap = ValueOption.defaultValue 8.0 gap
            AccentOverride = accentOverride
            Disabled = ValueOption.defaultValue false disabled
      },
      onClick
    )

[<Struct; NoComparison>]
type MetroLiveTileFace = {
  Title: string
  Subtitle: string voption
  Metric: string voption
  AccentOverride: Color voption
}

[<Struct; NoComparison>]
type MetroLiveTileInput = {
  Faces: MetroLiveTileFace array
  Size: MetroTileSize
  CellSize: float
  Gap: float
  IntervalMs: float
  Disabled: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

module TileConverters =

  let floatConverter =
    MotionConverter<float>(
      1,
      (fun value arr -> arr[0] <- value),
      fun arr -> arr[0]
    )

  let pointConverter =
    MotionConverter<Point>(
      2,
      (fun p arr ->
        arr[0] <- p.X
        arr[1] <- p.Y),
      fun arr -> Point(X = arr[0], Y = arr[1])
    )

[<AbstractClass>]
type MetroLiveTileCell() =
  inherit Cell<MetroLiveTileInput>()

  abstract ActiveFaceIndex: int

  abstract IsTimerActive: bool

  abstract View: Blob

  abstract Builds: int

  // Gives a click of the host to the host cell. The owner rule then
  // rebuilds the host cell.
  member this.Raise(callback: unit -> unit) = callback()

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), TileConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), TileConverters.pointConverter)

  member this.AnimateTilt(onChange: Point -> unit) : Anim<Point> =
    this.Animate(
      TileInternals.zeroPoint,
      (onChange),
      TileConverters.pointConverter
    )

  member this.RebuildCell() = this.Rebuild()

  member internal this.CellLifetime: Threading.CancellationToken = this.Lifetime

  // Runs an action again and again on the window timer of this cell. `Every`
  // is a protected member of the cell, and F# does not permit a call to it
  // from a function outside the type.
  member internal this.ScheduleEvery
    (intervalMs: float, action: unit -> unit)
    : WindowTimer =
    this.Every(intervalMs, action)

[<RequireQualifiedAccess>]
module MetroLiveTile =

  let defaults(faces: MetroLiveTileFace array) : MetroLiveTileInput = {
    Faces = faces
    Size = MetroTileSize.Wide
    CellSize = 72.0
    Gap = 8.0
    IntervalMs = 4500.0
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  /// State of a live tile cell. One mutable field per concern.
  type LiveTileState = {
    mutable Input: MetroLiveTileInput
    mutable Theme: MetroTheme
    mutable AttachedHost: Window voption
    mutable FaceIndex: int
    mutable Timer: WindowTimer voption
    mutable ActiveIntervalMs: float
    mutable IsMounted: bool
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable Builds: int
    // Slots for the two animation values. `create` fills them after the cell
    // exists.
    mutable Translate: Anim<Point>
    mutable Opacity: Anim<float>
  }

  /// The values that the functions of a live tile cell work on.
  type LiveTileContext = {
    State: LiveTileState
    Tilt: TiltEngine
    /// Gives one click to the host cell.
    Click: unit -> unit
    /// The Enter and Space key handler. `create` makes it once.
    Keys: KeyEvent -> bool
  }

  /// The host window with the handler of its preferences.
  type HostAttachment = {
    Host: Window voption
    Handler: PlatformPreferences -> unit
  }

  let emptyInput: MetroLiveTileInput = {
    Faces = Array.empty
    Size = MetroTileSize.Wide
    CellSize = 72.0
    Gap = 8.0
    IntervalMs = 4500.0
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let initialState() : LiveTileState = {
    Input = emptyInput
    Theme = Unchecked.defaultof<MetroTheme>
    AttachedHost = ValueNone
    FaceIndex = 0
    Timer = ValueNone
    ActiveIntervalMs = 0.0
    IsMounted = false
    LastReducedMotion = false
    ScopedReducedMotion = false
    Builds = 0
    Translate = Unchecked.defaultof<Anim<Point>>
    Opacity = Unchecked.defaultof<Anim<float>>
  }

  let stopTimer(state: LiveTileState) : unit =
    state.Timer |> ValueOption.iter(fun timer -> timer.Dispose())
    state.Timer <- ValueNone
    state.ActiveIntervalMs <- 0.0

  /// <c>true</c> when a scope or the host window asks for reduced motion.
  let isReducedMotion(state: LiveTileState) : bool =
    state.ScopedReducedMotion
    || (state.AttachedHost
        |> ValueOption.map(fun w -> Metro.readWindow(w).ReducedMotion)
        |> ValueOption.defaultValue state.LastReducedMotion)

  let isTimerActive(state: LiveTileState) : bool =
    state.Timer
    |> ValueOption.map(fun timer -> timer.IsActive)
    |> ValueOption.defaultValue false

  /// Puts the face at rest: no translation and fully opaque.
  let snapToRest(state: LiveTileState) : unit =
    state.Translate.Snap(TileInternals.zeroPoint)
    state.Opacity.Snap(1.0)

  /// Moves to the next face with a slide. It stops the cycle when there is
  /// one face or reduced motion. The timer action of the cell runs this
  /// function. Goo rebuilds the cell after a timer action, so the function
  /// does not call `Rebuild()`.
  let advanceFace(ctx: LiveTileContext) : unit =
    let state = ctx.State
    let faces = state.Input.Faces

    if isNull faces || faces.Length <= 1 || isReducedMotion state then
      stopTimer state
      snapToRest state
    else
      state.FaceIndex <- (state.FaceIndex + 1) % faces.Length

      let spec =
        MetroMotion.resolveSpec(
          {
            state.Theme with
                ReducedMotion = isReducedMotion state
          },
          state.Input.Animation,
          MetroMotion.normal
        )

      state.Translate.Play(
        Point(X = 0.0, Y = 24.0),
        TileInternals.zeroPoint,
        spec
      )

      state.Opacity.Play(0.0, 1.0, spec)

  /// Starts, keeps, or stops the cycle timer for the input.
  let syncTimer
    (cell: MetroLiveTileCell, ctx: LiveTileContext, input: MetroLiveTileInput)
    : unit =
    let state = ctx.State
    let faceCount = if isNull input.Faces then 0 else input.Faces.Length
    let interval = TileInternals.resolveIntervalMs input.IntervalMs

    // A mounted window that is not open, such as a `goo render` frame,
    // rejects window timers, so an open host window is required to cycle.
    let hostOpen =
      state.AttachedHost
      |> ValueOption.map(fun w -> w.IsOpen)
      |> ValueOption.defaultValue false

    let shouldRun =
      state.IsMounted && hostOpen && faceCount > 1 && not(isReducedMotion state)

    if not shouldRun then
      stopTimer state
    elif state.Timer.IsNone || state.ActiveIntervalMs <> interval then
      stopTimer state
      state.ActiveIntervalMs <- interval

      let advance = fun () -> advanceFace ctx
      state.Timer <- ValueSome(cell.ScheduleEvery(interval, advance))

  /// Keeps the index of the face inside the new faces, then syncs the timer.
  let inputChanged
    (cell: MetroLiveTileCell, ctx: LiveTileContext, input: MetroLiveTileInput)
    : unit =
    let state = ctx.State
    state.Input <- input
    let count = if isNull input.Faces then 0 else input.Faces.Length

    if count = 0 then
      state.FaceIndex <- 0
    elif state.FaceIndex >= count then
      state.FaceIndex <- 0

    if state.IsMounted then
      syncTimer(cell, ctx, input)

  /// Subscribes the handler to the preferences of the host window, then
  /// syncs the timer.
  let mounted
    (cell: MetroLiveTileCell, ctx: LiveTileContext, attachment: HostAttachment)
    : unit =
    let state = ctx.State
    state.IsMounted <- true
    state.AttachedHost <- attachment.Host

    attachment.Host
    |> ValueOption.iter(fun w -> w.add_PreferencesChanged attachment.Handler)

    syncTimer(cell, ctx, state.Input)

  /// Unsubscribes the handler, stops the timer, and puts the face at rest.
  let unmount
    (ctx: LiveTileContext, handler: PlatformPreferences -> unit)
    : unit =
    let state = ctx.State
    state.IsMounted <- false

    state.AttachedHost
    |> ValueOption.iter(fun w -> w.remove_PreferencesChanged handler)

    state.AttachedHost <- ValueNone
    state.ScopedReducedMotion <- false
    stopTimer state
    snapToRest state
    TiltEngine.snapToRest ctx.Tilt

  let view
    (ctx: LiveTileContext, input: MetroLiveTileInput, theme: MetroTheme)
    : Blob =
    let state = ctx.State
    let p = theme.Palette
    let faces = if isNull input.Faces then Array.empty else input.Faces

    let faceOpt =
      if faces.Length = 0 then
        ValueNone
      else
        let idx = Math.Clamp(state.FaceIndex, 0, faces.Length - 1)
        ValueSome faces[idx]

    let accent =
      faceOpt
      |> ValueOption.bind(fun f -> f.AccentOverride)
      |> ValueOption.map MetroAccent.fromColor
      |> ValueOption.defaultValue theme.Accent

    let struct (w, h) =
      MetroTileMetrics.pixelSize(input.CellSize, input.Gap, input.Size)

    let hoverBg = if theme.IsDark then accent.Light else accent.Dark
    let hoverStyle = Style(BackgroundColor = hoverBg)
    let activeStyle = Style(BackgroundColor = accent.Dark)

    let disabledStyle =
      Style(
        Color = accent.OnAccent,
        Opacity = (if theme.HighContrast then 1.0 else 0.4)
      )

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px 2.0
      )

    let borderWidth =
      if theme.HighContrast then
        TileInternals.hcBorder
      else
        TileInternals.zeroBorder

    let borderColor =
      if theme.HighContrast then
        Edges<Color>(p.Foreground)
      else
        TileInternals.transparentBorder

    let activeTitle =
      faceOpt
      |> ValueOption.map(fun f -> if isNull f.Title then "" else f.Title)
      |> ValueOption.defaultValue ""

    let accName =
      input.AccessibilityName |> ValueOption.defaultValue activeTitle

    let faceContainer =
      Container(
        FlexDirection = FlexDirection.Column,
        JustifyContent = JustifyContent.SpaceBetween,
        AlignItems = AlignItems.Stretch,
        FlexGrow = 1.0,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0
      )

    faceContainer.Animated <-
      AnimatedStyle(Translate = state.Translate, Opacity = state.Opacity)

    faceOpt
    |> ValueOption.iter(fun face ->
      let bodyGroup =
        Container(
          FlexDirection = FlexDirection.Column,
          Gap = Length.Px 4.0,
          FlexGrow = 1.0
        )

      face.Metric
      |> ValueOption.iter(fun metric ->
        bodyGroup.Add(
          Text(
            Content = metric,
            Color = accent.OnAccent,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px(34.0 * theme.TextScaleFactor),
            FontWeight = 300.0,
            LineHeight = 1.05,
            TextWrap = TextWrap.NoWrap,
            TextTrimming = TextTrimming.Ellipsis
          )
        ))

      face.Subtitle
      |> ValueOption.iter(fun subtitle ->
        bodyGroup.Add(
          Text(
            Content = subtitle,
            Color = accent.OnAccent,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px(13.0 * theme.TextScaleFactor),
            FontWeight = 400.0,
            TextMaxLines = 2,
            TextTrimming = TextTrimming.Ellipsis
          )
        ))

      faceContainer.Add(bodyGroup)

      if not(String.IsNullOrEmpty activeTitle) then
        faceContainer.Add(
          Text(
            Content = activeTitle,
            Color = accent.OnAccent,
            FontFamily = theme.FontFamily,
            FontSize =
              Length.Px(
                MetroTypography.size MetroTextRole.Caption
                * theme.TextScaleFactor
              ),
            FontWeight = 400.0,
            TextWrap = TextWrap.NoWrap,
            TextTrimming = TextTrimming.Ellipsis
          )
        ))

    let tileBtn =
      Button(
        Width = Length.Px w,
        Height = Length.Px h,
        FlexDirection = FlexDirection.Column,
        AlignItems = AlignItems.Stretch,
        FlexShrink = 0.0,
        Padding = Edges(Length.Px 12.0),
        BorderRadius = TileInternals.zeroRadius,
        BoxShadows = TileInternals.emptyShadows,
        BorderWidth = borderWidth,
        BorderColor = borderColor,
        BackgroundColor = accent.Base,
        Color = accent.OnAccent,
        HoverStyle = hoverStyle,
        ActiveStyle = activeStyle,
        DisabledStyle = disabledStyle,
        FocusStyle = focusStyle,
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if input.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not input.Disabled,
        TabStop = not input.Disabled,
        Disabled = input.Disabled,
        Overflow = Overflow.Hidden,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Button, Name = accName)
      )

    if not input.Disabled then
      tileBtn.OnClick <- Callback(ctx.Click)
      tileBtn.OnKeyDown <- ctx.Keys

    TiltEngine.applyToBlob(ctx.Tilt, tileBtn)
    tileBtn.Children([| faceContainer :> Blob |])

  /// Reads the theme, stops the cycle and the animations under reduced
  /// motion, then builds the tree.
  let build
    (ctx: LiveTileContext, input: MetroLiveTileInput, hostReduced: bool voption)
    : Blob =
    let state = ctx.State
    state.Input <- input
    state.Builds <- state.Builds + 1
    let theme = Metro.read()
    state.Theme <- theme
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    if theme.ReducedMotion then
      stopTimer state
      snapToRest state

    TiltEngine.sync(
      ctx.Tilt,
      {
        MetroTilt.defaultConfig with
            Disabled = input.Disabled
            Animation = input.Animation
      },
      theme.ReducedMotion
    )

    view(ctx, input, theme)

  /// The reduced motion preference of the host window. <c>ValueNone</c> when
  /// the cell has no window.
  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  /// The window of a cell with the handler of its preferences.
  let attachmentOf
    (host: Window, handler: PlatformPreferences -> unit)
    : HostAttachment = {
    Host = (if isNull host then ValueNone else ValueSome host)
    Handler = handler
  }

  let createWithEffect
    (effect: ShaderEffect voption, onClick: unit -> unit)
    : MetroLiveTileCell =
    let state = initialState()
    let tilt = TiltEngine.create effect

    // The slot of the cell: the click delegate is made before the cell exists.
    let mutable self: MetroLiveTileCell voption = ValueNone
    let onClickAction = onClick

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback voption = ValueNone

    // One delegate for the life of the cell. It gives each click to the host
    // cell, so the owner rule rebuilds the host.
    let click =
      fun () ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke()
        | ValueNone ->
          self |> ValueOption.iter(fun cell -> cell.Raise(onClickAction))

    let keys: KeyEvent -> bool =
      fun e ->
        if e.Key = Key.Enter || e.Key = Key.Space then
          click()
          true
        else
          false

    let context: LiveTileContext = {
      State = state
      Tilt = tilt
      Click = click
      Keys = keys
    }

    // One delegate for the life of the cell. The host window subscribes to it.
    let onPreferencesChanged =
      fun _ ->
        self
        |> ValueOption.iter(fun cell -> syncTimer(cell, context, state.Input))

    let cell = {
      new MetroLiveTileCell() with
        override _.ActiveFaceIndex = state.FaceIndex
        override _.IsTimerActive = isTimerActive state

        override _.View = view(context, state.Input, Metro.read())

        override _.Builds = state.Builds

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback(onClickAction))

          if not state.IsMounted then
            mounted(
              this,
              context,
              attachmentOf(this.Host, onPreferencesChanged)
            )

            this.CellLifetime.Register(
              (fun () -> unmount(context, onPreferencesChanged))
            )
            |> ignore

          let input = this.Props
          inputChanged(this, context, input)

        override this.Build() : Blob =
          let input = this.Props
          build(context, input, reducedMotionOf this.Host)
    }

    // The cell exists now: Goo ties each animation to it.
    state.Translate <- cell.AnimatePoint(TileInternals.zeroPoint)
    state.Opacity <- cell.AnimateFloat(1.0)

    TiltEngine.attach(
      tilt,
      cell.AnimateFloat,
      cell.AnimatePoint,
      cell.AnimateTilt,
      cell.RebuildCell
    )

    self <- ValueSome cell
    cell

  let create(onClick: unit -> unit) : MetroLiveTileCell =
    createWithEffect(MetroPerspective.tryCreateDefault(), onClick)

[<Sealed; AbstractClass>]
type MetroLiveTile =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onClick: unit -> unit,
      faces: MetroLiveTileFace array,
      [<Struct>] ?size: MetroTileSize,
      [<Struct>] ?cellSize: float,
      [<Struct>] ?gap: float,
      [<Struct>] ?intervalMs: float,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    let props = {
      MetroLiveTile.defaults(faces) with
          Size = ValueOption.defaultValue MetroTileSize.Wide size
          CellSize = ValueOption.defaultValue 72.0 cellSize
          Gap = ValueOption.defaultValue 8.0 gap
          IntervalMs = ValueOption.defaultValue 4500.0 intervalMs
          Disabled = ValueOption.defaultValue false disabled
          AccessibilityName = accessibilityName |> ValueOption.ofOption
          Animation = ValueOption.defaultValue MetroAnimation.Default animation
    }

    Cell.Mount<MetroLiveTileInput, MetroLiveTileCell>(
      props,
      factory = (fun () -> MetroLiveTile.create(onClick)),
      key = key
    )

/// Arguments for rendering one tile face.
type FaceRenderArgs = {
  FaceContainer: Container
  Face: MetroLiveTileFace
  Theme: MetroTheme
  Accent: MetroAccent
}

/// Adds the metric, subtitle, and title of one face to its container.
module TileFaceContent =

  let render(args: FaceRenderArgs) : unit =
    let face = args.Face
    let theme = args.Theme
    let accent = args.Accent

    let bodyGroup =
      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px 4.0,
        FlexGrow = 1.0
      )

    face.Metric
    |> ValueOption.iter(fun metric ->
      bodyGroup.Add(
        Text(
          Content = metric,
          Color = accent.OnAccent,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px(34.0 * theme.TextScaleFactor),
          FontWeight = 300.0,
          LineHeight = 1.05,
          TextWrap = TextWrap.NoWrap,
          TextTrimming = TextTrimming.Ellipsis
        )
      ))

    face.Subtitle
    |> ValueOption.iter(fun subtitle ->
      bodyGroup.Add(
        Text(
          Content = subtitle,
          Color = accent.OnAccent,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px(13.0 * theme.TextScaleFactor),
          FontWeight = 400.0,
          TextMaxLines = 2,
          TextTrimming = TextTrimming.Ellipsis
        )
      ))

    args.FaceContainer.Add(bodyGroup)

    let title = if isNull face.Title then "" else face.Title

    if not(String.IsNullOrEmpty title) then
      args.FaceContainer.Add(
        Text(
          Content = title,
          Color = accent.OnAccent,
          FontFamily = theme.FontFamily,
          FontSize =
            Length.Px(
              MetroTypography.size MetroTextRole.Caption * theme.TextScaleFactor
            ),
          FontWeight = 400.0,
          TextWrap = TextWrap.NoWrap,
          TextTrimming = TextTrimming.Ellipsis
        )
      )

[<Struct; NoComparison>]
type MetroCycleTileInput = {
  Faces: MetroLiveTileFace array
  Size: MetroTileSize
  CellSize: float
  Gap: float
  IntervalMs: float
  Disabled: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

[<AbstractClass>]
type MetroCycleTileCell() =
  inherit Cell<MetroCycleTileInput>()

  abstract ActiveFaceIndex: int

  abstract IsTimerActive: bool

  abstract View: Blob

  abstract Builds: int

  // Gives a click of the host to the host cell. The owner rule then
  // rebuilds the host cell.
  member this.Raise(callback: unit -> unit) = callback()

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), TileConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), TileConverters.pointConverter)

  member this.AnimateTilt(onChange: Point -> unit) : Anim<Point> =
    this.Animate(
      TileInternals.zeroPoint,
      (onChange),
      TileConverters.pointConverter
    )

  member this.RebuildCell() = this.Rebuild()

  member internal this.CellLifetime: Threading.CancellationToken = this.Lifetime

  // Runs an action again and again on the window timer of this cell. `Every`
  // is a protected member of the cell, and F# does not permit a call to it
  // from a function outside the type.
  member internal this.ScheduleEvery
    (intervalMs: float, action: unit -> unit)
    : WindowTimer =
    this.Every(intervalMs, action)

[<RequireQualifiedAccess>]
module MetroCycleTile =

  /// State of a cycle tile cell. One mutable field per concern.
  type CycleTileState = {
    mutable Input: MetroCycleTileInput
    mutable Theme: MetroTheme
    mutable AttachedHost: Window voption
    mutable FaceIndex: int
    mutable Timer: WindowTimer voption
    mutable ActiveIntervalMs: float
    mutable IsMounted: bool
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable Builds: int
    // Slots for the two animation values. `create` fills them after the cell
    // exists.
    mutable Translate: Anim<Point>
    mutable Opacity: Anim<float>
  }

  /// The values that the functions of a cycle tile cell work on.
  type CycleTileContext = {
    State: CycleTileState
    Tilt: TiltEngine
    /// Gives one click to the host cell.
    Click: unit -> unit
    /// The Enter and Space key handler. `create` makes it once.
    Keys: KeyEvent -> bool
  }

  /// The host window with the handler of its preferences.
  type HostAttachment = {
    Host: Window voption
    Handler: PlatformPreferences -> unit
  }

  let emptyInput: MetroCycleTileInput = {
    Faces = Array.empty
    Size = MetroTileSize.Medium
    CellSize = 72.0
    Gap = 8.0
    IntervalMs = 3000.0
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let defaults(faces: MetroLiveTileFace array) : MetroCycleTileInput = {
    Faces = faces
    Size = MetroTileSize.Medium
    CellSize = 72.0
    Gap = 8.0
    IntervalMs = 3000.0
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let initialState() : CycleTileState = {
    Input = emptyInput
    Theme = Unchecked.defaultof<MetroTheme>
    AttachedHost = ValueNone
    FaceIndex = 0
    Timer = ValueNone
    ActiveIntervalMs = 0.0
    IsMounted = false
    LastReducedMotion = false
    ScopedReducedMotion = false
    Builds = 0
    Translate = Unchecked.defaultof<Anim<Point>>
    Opacity = Unchecked.defaultof<Anim<float>>
  }

  let stopTimer(state: CycleTileState) : unit =
    state.Timer |> ValueOption.iter(fun timer -> timer.Dispose())
    state.Timer <- ValueNone
    state.ActiveIntervalMs <- 0.0

  /// <c>true</c> when a scope or the host window asks for reduced motion.
  let isReducedMotion(state: CycleTileState) : bool =
    state.ScopedReducedMotion
    || (state.AttachedHost
        |> ValueOption.map(fun w -> Metro.readWindow(w).ReducedMotion)
        |> ValueOption.defaultValue state.LastReducedMotion)

  let isTimerActive(state: CycleTileState) : bool =
    state.Timer
    |> ValueOption.map(fun timer -> timer.IsActive)
    |> ValueOption.defaultValue false

  /// Puts the face at rest: no translation and fully opaque.
  let snapToRest(state: CycleTileState) : unit =
    state.Translate.Snap(TileInternals.zeroPoint)
    state.Opacity.Snap(1.0)

  /// Moves to the next face with a slide. It stops the cycle when there is
  /// one face or reduced motion. The timer action of the cell runs this
  /// function. Goo rebuilds the cell after a timer action, so the function
  /// does not call `Rebuild()`.
  let advanceFace(ctx: CycleTileContext) : unit =
    let state = ctx.State
    let faces = state.Input.Faces

    if isNull faces || faces.Length <= 1 || isReducedMotion state then
      stopTimer state
      snapToRest state
    else
      state.FaceIndex <- (state.FaceIndex + 1) % faces.Length

      let spec =
        MetroMotion.resolveSpec(
          {
            state.Theme with
                ReducedMotion = isReducedMotion state
          },
          state.Input.Animation,
          MetroMotion.normal
        )

      state.Translate.Play(
        Point(X = 0.0, Y = 24.0),
        TileInternals.zeroPoint,
        spec
      )

      state.Opacity.Play(0.0, 1.0, spec)

  /// Starts, keeps, or stops the cycle timer for the input.
  let syncTimer
    (cell: MetroCycleTileCell, ctx: CycleTileContext, input: MetroCycleTileInput) : unit =
    let state = ctx.State
    let faceCount = if isNull input.Faces then 0 else input.Faces.Length
    let interval = TileInternals.resolveIntervalMs input.IntervalMs

    // A mounted window that is not open, such as a `goo render` frame,
    // rejects window timers, so an open host window is required to cycle.
    let hostOpen =
      state.AttachedHost
      |> ValueOption.map(fun w -> w.IsOpen)
      |> ValueOption.defaultValue false

    let shouldRun =
      state.IsMounted && hostOpen && faceCount > 1 && not(isReducedMotion state)

    if not shouldRun then
      stopTimer state
    elif state.Timer.IsNone || state.ActiveIntervalMs <> interval then
      stopTimer state
      state.ActiveIntervalMs <- interval

      let advance = fun () -> advanceFace ctx
      state.Timer <- ValueSome(cell.ScheduleEvery(interval, advance))

  /// Keeps the index of the face inside the new faces, then syncs the timer.
  let inputChanged
    (cell: MetroCycleTileCell, ctx: CycleTileContext, input: MetroCycleTileInput) : unit =
    let state = ctx.State
    state.Input <- input
    let count = if isNull input.Faces then 0 else input.Faces.Length

    if count = 0 then
      state.FaceIndex <- 0
    elif state.FaceIndex >= count then
      state.FaceIndex <- 0

    if state.IsMounted then
      syncTimer(cell, ctx, input)

  /// Subscribes the handler to the preferences of the host window, then
  /// syncs the timer.
  let mounted
    (cell: MetroCycleTileCell, ctx: CycleTileContext, attachment: HostAttachment) : unit =
    let state = ctx.State
    state.IsMounted <- true
    state.AttachedHost <- attachment.Host

    attachment.Host
    |> ValueOption.iter(fun w -> w.add_PreferencesChanged attachment.Handler)

    syncTimer(cell, ctx, state.Input)

  /// Unsubscribes the handler, stops the timer, and puts the face at rest.
  let unmount
    (ctx: CycleTileContext, handler: PlatformPreferences -> unit)
    : unit =
    let state = ctx.State
    state.IsMounted <- false

    state.AttachedHost
    |> ValueOption.iter(fun w -> w.remove_PreferencesChanged handler)

    state.AttachedHost <- ValueNone
    state.ScopedReducedMotion <- false
    stopTimer state
    snapToRest state
    TiltEngine.snapToRest ctx.Tilt

  let faceTitle(face: MetroLiveTileFace) : string =
    if isNull face.Title then "" else face.Title

  let view
    (ctx: CycleTileContext, input: MetroCycleTileInput, theme: MetroTheme)
    : Blob =
    let state = ctx.State
    let p = theme.Palette
    let faces = if isNull input.Faces then Array.empty else input.Faces

    let faceOpt =
      if faces.Length = 0 then
        ValueNone
      else
        let idx = Math.Clamp(state.FaceIndex, 0, faces.Length - 1)
        ValueSome faces[idx]

    let accent =
      faceOpt
      |> ValueOption.bind(fun f -> f.AccentOverride)
      |> ValueOption.map MetroAccent.fromColor
      |> ValueOption.defaultValue theme.Accent

    let struct (w, h) =
      MetroTileMetrics.pixelSize(input.CellSize, input.Gap, input.Size)

    let hoverBg = if theme.IsDark then accent.Light else accent.Dark
    let hoverStyle = Style(BackgroundColor = hoverBg)
    let activeStyle = Style(BackgroundColor = accent.Dark)

    let disabledStyle =
      Style(
        Color = accent.OnAccent,
        Opacity = (if theme.HighContrast then 1.0 else 0.4)
      )

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px 2.0
      )

    let borderWidth =
      if theme.HighContrast then
        TileInternals.hcBorder
      else
        TileInternals.zeroBorder

    let borderColor =
      if theme.HighContrast then
        Edges<Color>(p.Foreground)
      else
        TileInternals.transparentBorder

    let activeTitle =
      faceOpt |> ValueOption.map faceTitle |> ValueOption.defaultValue ""

    let accName =
      input.AccessibilityName |> ValueOption.defaultValue activeTitle

    let faceContainer =
      Container(
        FlexDirection = FlexDirection.Column,
        JustifyContent = JustifyContent.SpaceBetween,
        AlignItems = AlignItems.Stretch,
        FlexGrow = 1.0,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0
      )

    faceContainer.Animated <-
      AnimatedStyle(Translate = state.Translate, Opacity = state.Opacity)

    faceOpt
    |> ValueOption.iter(fun face ->
      TileFaceContent.render {
        FaceContainer = faceContainer
        Face = face
        Theme = theme
        Accent = accent
      })

    let tileBtn =
      Button(
        Width = Length.Px w,
        Height = Length.Px h,
        FlexDirection = FlexDirection.Column,
        AlignItems = AlignItems.Stretch,
        FlexShrink = 0.0,
        Padding = Edges(Length.Px 12.0),
        BorderRadius = TileInternals.zeroRadius,
        BoxShadows = TileInternals.emptyShadows,
        BorderWidth = borderWidth,
        BorderColor = borderColor,
        BackgroundColor = accent.Base,
        Color = accent.OnAccent,
        HoverStyle = hoverStyle,
        ActiveStyle = activeStyle,
        DisabledStyle = disabledStyle,
        FocusStyle = focusStyle,
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if input.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not input.Disabled,
        TabStop = not input.Disabled,
        Disabled = input.Disabled,
        Overflow = Overflow.Hidden,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Button, Name = accName)
      )

    if not input.Disabled then
      tileBtn.OnClick <- Callback(ctx.Click)
      tileBtn.OnKeyDown <- ctx.Keys

    TiltEngine.applyToBlob(ctx.Tilt, tileBtn)
    tileBtn.Children([| faceContainer :> Blob |])

  /// Reads the theme, stops the cycle and the animations under reduced
  /// motion, then builds the tree.
  let build
    (
      ctx: CycleTileContext,
      input: MetroCycleTileInput,
      hostReduced: bool voption
    ) : Blob =
    let state = ctx.State
    state.Input <- input
    state.Builds <- state.Builds + 1
    let theme = Metro.read()
    state.Theme <- theme
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    if theme.ReducedMotion then
      stopTimer state
      snapToRest state

    TiltEngine.sync(
      ctx.Tilt,
      {
        MetroTilt.defaultConfig with
            Disabled = input.Disabled
            Animation = input.Animation
      },
      theme.ReducedMotion
    )

    view(ctx, input, theme)

  /// The reduced motion preference of the host window. <c>ValueNone</c> when
  /// the cell has no window.
  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  /// The window of a cell with the handler of its preferences.
  let attachmentOf
    (host: Window, handler: PlatformPreferences -> unit)
    : HostAttachment = {
    Host = (if isNull host then ValueNone else ValueSome host)
    Handler = handler
  }

  let createWithEffect
    (effect: ShaderEffect voption, onClick: unit -> unit)
    : MetroCycleTileCell =
    let state = initialState()
    let tilt = TiltEngine.create effect

    // The slot of the cell: the click delegate is made before the cell exists.
    let mutable self: MetroCycleTileCell voption = ValueNone
    let onClickAction = onClick

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback voption = ValueNone

    // One delegate for the life of the cell. It gives each click to the host
    // cell, so the owner rule rebuilds the host.
    let click =
      fun () ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke()
        | ValueNone ->
          self |> ValueOption.iter(fun cell -> cell.Raise(onClickAction))

    let keys: KeyEvent -> bool =
      fun e ->
        if e.Key = Key.Enter || e.Key = Key.Space then
          click()
          true
        else
          false

    let context: CycleTileContext = {
      State = state
      Tilt = tilt
      Click = click
      Keys = keys
    }

    // One delegate for the life of the cell. The host window subscribes to it.
    let onPreferencesChanged =
      fun _ ->
        self
        |> ValueOption.iter(fun cell -> syncTimer(cell, context, state.Input))

    let cell = {
      new MetroCycleTileCell() with
        override _.ActiveFaceIndex = state.FaceIndex
        override _.IsTimerActive = isTimerActive state

        override _.View = view(context, state.Input, Metro.read())

        override _.Builds = state.Builds

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback(onClickAction))

          if not state.IsMounted then
            mounted(
              this,
              context,
              attachmentOf(this.Host, onPreferencesChanged)
            )

            this.CellLifetime.Register(
              (fun () -> unmount(context, onPreferencesChanged))
            )
            |> ignore

          let input = this.Props
          inputChanged(this, context, input)

        override this.Build() : Blob =
          let input = this.Props
          build(context, input, reducedMotionOf this.Host)
    }

    // The cell exists now: Goo ties each animation to it.
    state.Translate <- cell.AnimatePoint(TileInternals.zeroPoint)
    state.Opacity <- cell.AnimateFloat(1.0)

    TiltEngine.attach(
      tilt,
      cell.AnimateFloat,
      cell.AnimatePoint,
      cell.AnimateTilt,
      cell.RebuildCell
    )

    self <- ValueSome cell
    cell


  let create(onClick: unit -> unit) : MetroCycleTileCell =
    createWithEffect(MetroPerspective.tryCreateDefault(), onClick)

[<Sealed; AbstractClass>]
type MetroCycleTile =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onClick: unit -> unit,
      faces: MetroLiveTileFace array,
      [<Struct>] ?size: MetroTileSize,
      [<Struct>] ?cellSize: float,
      [<Struct>] ?gap: float,
      [<Struct>] ?intervalMs: float,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    let props = {
      MetroCycleTile.defaults(faces) with
          Size = ValueOption.defaultValue MetroTileSize.Medium size
          CellSize = ValueOption.defaultValue 72.0 cellSize
          Gap = ValueOption.defaultValue 8.0 gap
          IntervalMs = ValueOption.defaultValue 3000.0 intervalMs
          Disabled = ValueOption.defaultValue false disabled
          AccessibilityName = accessibilityName |> ValueOption.ofOption
          Animation = ValueOption.defaultValue MetroAnimation.Default animation
    }

    Cell.Mount<MetroCycleTileInput, MetroCycleTileCell>(
      props,
      factory = (fun () -> MetroCycleTile.create(onClick)),
      key = key
    )

[<Struct; NoComparison>]
type MetroFlipTileInput = {
  Front: MetroLiveTileFace
  Back: MetroLiveTileFace
  Size: MetroTileSize
  CellSize: float
  Gap: float
  Flipped: bool
  Disabled: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

[<AbstractClass>]
type MetroFlipTileCell() =
  inherit Cell<MetroFlipTileInput>()

  /// <c>true</c> when the back face is displayed.
  abstract Flipped: bool

  abstract View: Blob

  abstract Builds: int

  // Gives a click of the host to the host cell. The owner rule then
  // rebuilds the host cell.
  member this.Raise(callback: unit -> unit) = callback()

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), TileConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), TileConverters.pointConverter)

  member this.AnimateTilt(onChange: Point -> unit) : Anim<Point> =
    this.Animate(
      TileInternals.zeroPoint,
      (onChange),
      TileConverters.pointConverter
    )

  member this.RebuildCell() = this.Rebuild()

  member internal this.CellLifetime: Threading.CancellationToken = this.Lifetime



[<RequireQualifiedAccess>]
module MetroFlipTile =

  /// State of a flip tile cell. One mutable field per concern.
  type FlipTileState = {
    mutable Input: MetroFlipTileInput
    mutable Theme: MetroTheme
    mutable AttachedHost: Window voption
    mutable Flipped: bool
    mutable BuiltFlipped: bool
    mutable FlipTarget: bool
    mutable FlipShrinking: bool
    mutable FlipSubscribed: bool
    mutable FlipHandler: MotionCompletionReason -> unit
    mutable IsMounted: bool
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable Builds: int
    // Slots for the three animation values. `create` fills them after the
    // cell exists.
    mutable Translate: Anim<Point>
    mutable Opacity: Anim<float>
    mutable Scale: Anim<float>
  }

  /// The values that the functions of a flip tile cell work on.
  type FlipTileContext = {
    State: FlipTileState
    Tilt: TiltEngine
    /// Gives one click to the host cell.
    Click: unit -> unit
    /// The Enter and Space key handler. `create` makes it once.
    Keys: KeyEvent -> bool
  }

  /// The host window with the handler of its preferences.
  type HostAttachment = {
    Host: Window voption
    Handler: PlatformPreferences -> unit
  }

  let emptyFace: MetroLiveTileFace = {
    Title = ""
    Subtitle = ValueNone
    Metric = ValueNone
    AccentOverride = ValueNone
  }

  let emptyInput: MetroFlipTileInput = {
    Front = emptyFace
    Back = emptyFace
    Size = MetroTileSize.Medium
    CellSize = 72.0
    Gap = 8.0
    Flipped = false
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let defaults
    (front: MetroLiveTileFace, back: MetroLiveTileFace)
    : MetroFlipTileInput = {
    Front = front
    Back = back
    Size = MetroTileSize.Medium
    CellSize = 72.0
    Gap = 8.0
    Flipped = false
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let initialState() : FlipTileState = {
    Input = emptyInput
    Theme = Unchecked.defaultof<MetroTheme>
    AttachedHost = ValueNone
    Flipped = false
    BuiltFlipped = false
    FlipTarget = false
    FlipShrinking = false
    FlipSubscribed = false
    FlipHandler = Unchecked.defaultof<MotionCompletionReason -> unit>
    IsMounted = false
    LastReducedMotion = false
    ScopedReducedMotion = false
    Builds = 0
    Translate = Unchecked.defaultof<Anim<Point>>
    Opacity = Unchecked.defaultof<Anim<float>>
    Scale = Unchecked.defaultof<Anim<float>>
  }

  /// <c>true</c> when a scope or the host window asks for reduced motion.
  let isReducedMotion(state: FlipTileState) : bool =
    state.ScopedReducedMotion
    || (state.AttachedHost
        |> ValueOption.map(fun w -> Metro.readWindow(w).ReducedMotion)
        |> ValueOption.defaultValue state.LastReducedMotion)

  // Puts the face at rest: full scale, no translation, fully opaque.
  let snapToRest(state: FlipTileState) : unit =
    state.Translate.Snap(TileInternals.zeroPoint)
    state.Opacity.Snap(1.0)
    state.Scale.Snap(1.0)

  let faceSpecOf(state: FlipTileState) : Func<float, float, float, Simulation> =
    MetroMotion.resolveSpec(
      {
        state.Theme with
            ReducedMotion = isReducedMotion state
      },
      state.Input.Animation,
      MetroMotion.fast
    )

  // Requests one side with a scale shrink/grow flip, or with a snap under
  // reduced motion. The shrink completion swaps the side and grows back, so
  // a request during the shrink only moves the target and restarts cleanly.
  let requestFlip(state: FlipTileState, target: bool) : unit =
    state.FlipTarget <- target

    if isReducedMotion state then
      state.FlipShrinking <- false
      state.Flipped <- target
      snapToRest state
    else
      match state.Input.Animation with
      | MetroAnimation.Instant ->
        state.FlipShrinking <- false
        state.Flipped <- target
        snapToRest state
      | _ ->
        if state.Flipped <> target || state.FlipShrinking then
          state.FlipShrinking <- true
          state.Scale.Play(1.0, 0.0, faceSpecOf state)

  /// Stores the input. `build` adopts a changed `Flipped` value, because only
  /// a build reads the theme for the reduced-motion snap.
  let inputChanged(ctx: FlipTileContext, input: MetroFlipTileInput) : unit =
    ctx.State.Input <- input

  // Subscribes the handler to the preferences of the host window, and the
  // flip completion handler to the scale animation.
  let mounted(ctx: FlipTileContext, attachment: HostAttachment) : unit =
    let state = ctx.State
    state.IsMounted <- true
    state.AttachedHost <- attachment.Host

    attachment.Host
    |> ValueOption.iter(fun w -> w.add_PreferencesChanged attachment.Handler)

    if not state.FlipSubscribed && not(isNull state.Scale) then
      state.FlipSubscribed <- true
      state.Scale.add_Completed(state.FlipHandler)

  // Unsubscribes the handlers, drops a pending flip, and puts the face at
  // rest.
  let unmount
    (ctx: FlipTileContext, handler: PlatformPreferences -> unit)
    : unit =
    let state = ctx.State
    state.IsMounted <- false
    state.FlipShrinking <- false

    if state.FlipSubscribed && not(isNull state.Scale) then
      state.FlipSubscribed <- false
      state.Scale.remove_Completed(state.FlipHandler)

    state.AttachedHost
    |> ValueOption.iter(fun w -> w.remove_PreferencesChanged handler)

    state.AttachedHost <- ValueNone
    state.ScopedReducedMotion <- false
    snapToRest state
    TiltEngine.snapToRest ctx.Tilt

  // Stops the flip animation under reduced motion. The host window calls the
  // handler of its preferences after `UpdatePreferences`, so the cell rests
  // without waiting for its next build.
  let syncMotion(ctx: FlipTileContext) : unit =
    if isReducedMotion ctx.State then
      ctx.State.FlipShrinking <- false
      snapToRest ctx.State

    TiltEngine.sync(
      ctx.Tilt,
      {
        MetroTilt.defaultConfig with
            Disabled = ctx.State.Input.Disabled
      },
      isReducedMotion ctx.State
    )

  let faceTitle(face: MetroLiveTileFace) : string =
    if isNull face.Title then "" else face.Title

  let view
    (ctx: FlipTileContext, input: MetroFlipTileInput, theme: MetroTheme)
    : Blob =
    let state = ctx.State
    let p = theme.Palette
    let face = if state.Flipped then input.Back else input.Front

    let accent =
      face.AccentOverride
      |> ValueOption.map MetroAccent.fromColor
      |> ValueOption.defaultValue theme.Accent

    let struct (w, h) =
      MetroTileMetrics.pixelSize(input.CellSize, input.Gap, input.Size)

    let hoverBg = if theme.IsDark then accent.Light else accent.Dark
    let hoverStyle = Style(BackgroundColor = hoverBg)
    let activeStyle = Style(BackgroundColor = accent.Dark)

    let disabledStyle =
      Style(
        Color = accent.OnAccent,
        Opacity = (if theme.HighContrast then 1.0 else 0.4)
      )

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px 2.0
      )

    let borderWidth =
      if theme.HighContrast then
        TileInternals.hcBorder
      else
        TileInternals.zeroBorder

    let borderColor =
      if theme.HighContrast then
        Edges<Color>(p.Foreground)
      else
        TileInternals.transparentBorder

    let title = faceTitle face
    let accName = input.AccessibilityName |> ValueOption.defaultValue title

    let faceContainer =
      Container(
        FlexDirection = FlexDirection.Column,
        JustifyContent = JustifyContent.SpaceBetween,
        AlignItems = AlignItems.Stretch,
        FlexGrow = 1.0,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0
      )

    faceContainer.Animated <- AnimatedStyle(Scale = state.Scale)

    TileFaceContent.render {
      FaceContainer = faceContainer
      Face = face
      Theme = theme
      Accent = accent
    }

    let tileBtn =
      Button(
        Width = Length.Px w,
        Height = Length.Px h,
        FlexDirection = FlexDirection.Column,
        AlignItems = AlignItems.Stretch,
        FlexShrink = 0.0,
        Padding = Edges(Length.Px 12.0),
        BorderRadius = TileInternals.zeroRadius,
        BoxShadows = TileInternals.emptyShadows,
        BorderWidth = borderWidth,
        BorderColor = borderColor,
        BackgroundColor = accent.Base,
        Color = accent.OnAccent,
        HoverStyle = hoverStyle,
        ActiveStyle = activeStyle,
        DisabledStyle = disabledStyle,
        FocusStyle = focusStyle,
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if input.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not input.Disabled,
        TabStop = not input.Disabled,
        Disabled = input.Disabled,
        Overflow = Overflow.Hidden,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Button, Name = accName)
      )

    if not input.Disabled then
      tileBtn.OnClick <- Callback(ctx.Click)
      tileBtn.OnKeyDown <- ctx.Keys

    TiltEngine.applyToBlob(ctx.Tilt, tileBtn)
    tileBtn.Children([| faceContainer :> Blob |])

  // Reads the theme, starts a flip for a changed `Flipped` value, rests the
  // face under reduced motion, then builds the tree.
  let build
    (ctx: FlipTileContext, input: MetroFlipTileInput, hostReduced: bool voption)
    : Blob =
    let state = ctx.State
    // `InputChanged` stores the input before a build runs, so the change is
    // detected against the last built value and not against the stored input.
    let flipChanged = input.Flipped <> state.BuiltFlipped
    state.Input <- input
    state.BuiltFlipped <- input.Flipped
    state.Builds <- state.Builds + 1
    let theme = Metro.read()
    state.Theme <- theme
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    if flipChanged then
      requestFlip(state, input.Flipped)
    elif theme.ReducedMotion then
      snapToRest state

    TiltEngine.sync(
      ctx.Tilt,
      {
        MetroTilt.defaultConfig with
            Disabled = input.Disabled
            Animation = input.Animation
      },
      theme.ReducedMotion
    )

    view(ctx, input, theme)

  /// The reduced motion preference of the host window. <c>ValueNone</c> when
  /// the cell has no window.
  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  /// The window of a cell with the handler of its preferences.
  let attachmentOf
    (host: Window, handler: PlatformPreferences -> unit)
    : HostAttachment = {
    Host = (if isNull host then ValueNone else ValueSome host)
    Handler = handler
  }

  let createWithEffect
    (effect: ShaderEffect voption, onClick: unit -> unit)
    : MetroFlipTileCell =
    let state = initialState()
    let tilt = TiltEngine.create effect

    // The slot of the cell: the click delegate is made before the cell exists.
    let mutable self: MetroFlipTileCell voption = ValueNone
    let onClickAction = onClick

    // One delegate for the life of the cell. It flips the tile, then gives
    // each click to the host cell, so the owner rule rebuilds the host. The
    // tile owns the click callback, so Goo rebuilds the tile as well. A
    // click during the shrink reverses the pending target and restarts.
    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback voption = ValueNone

    let click =
      fun () ->
        self
        |> ValueOption.iter(fun cell ->
          let target =
            if state.FlipShrinking then
              not state.FlipTarget
            else
              not state.Flipped

          requestFlip(state, target)

          match hostCallback with
          | ValueSome callback -> callback.Invoke()
          | ValueNone -> cell.Raise(onClickAction))

    let keys: KeyEvent -> bool =
      fun e ->
        if e.Key = Key.Enter || e.Key = Key.Space then
          click()
          true
        else
          false

    let context: FlipTileContext = {
      State = state
      Tilt = tilt
      Click = click
      Keys = keys
    }

    // One delegate for the life of the cell. The host window subscribes to it.
    let onPreferencesChanged =
      fun _ -> self |> ValueOption.iter(fun _ -> syncMotion context)

    // One handler for the life of the cell. The shrink completion swaps the
    // side and grows back; completions outside the shrink phase are ignored.
    let onFlipCompleted =
      fun _ ->
        if state.FlipShrinking then
          state.FlipShrinking <- false
          state.Flipped <- state.FlipTarget
          state.Scale.Play(0.0, 1.0, faceSpecOf state)
          self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let cell = {
      new MetroFlipTileCell() with
        override _.Flipped = state.Flipped
        override _.View = view(context, state.Input, Metro.read())
        override _.Builds = state.Builds

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback(onClickAction))

          if not state.IsMounted then
            mounted(context, attachmentOf(this.Host, onPreferencesChanged))

            this.CellLifetime.Register(
              (fun () -> unmount(context, onPreferencesChanged))
            )
            |> ignore

          let input = this.Props
          inputChanged(context, input)

        override this.Build() : Blob =
          let input = this.Props
          build(context, input, reducedMotionOf this.Host)
    }

    // The cell exists now: Goo ties each animation to it.
    state.Translate <- cell.AnimatePoint(TileInternals.zeroPoint)
    state.Opacity <- cell.AnimateFloat(1.0)
    state.Scale <- cell.AnimateFloat(1.0)
    state.FlipHandler <- onFlipCompleted
    state.FlipSubscribed <- true
    state.Scale.add_Completed(onFlipCompleted)

    TiltEngine.attach(
      tilt,
      cell.AnimateFloat,
      cell.AnimatePoint,
      cell.AnimateTilt,
      cell.RebuildCell
    )

    self <- ValueSome cell
    cell

  let create(onClick: unit -> unit) : MetroFlipTileCell =
    createWithEffect(MetroPerspective.tryCreateDefault(), onClick)

[<Sealed; AbstractClass>]
type MetroFlipTile =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onClick: unit -> unit,
      front: MetroLiveTileFace,
      back: MetroLiveTileFace,
      [<Struct>] ?size: MetroTileSize,
      [<Struct>] ?cellSize: float,
      [<Struct>] ?gap: float,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation,
      [<Struct>] ?flipped: bool
    ) : Blob =
    let props = {
      MetroFlipTile.defaults(front, back) with
          Flipped = ValueOption.defaultValue false flipped
          Size = ValueOption.defaultValue MetroTileSize.Medium size
          CellSize = ValueOption.defaultValue 72.0 cellSize
          Gap = ValueOption.defaultValue 8.0 gap
          Disabled = ValueOption.defaultValue false disabled
          AccessibilityName = accessibilityName |> ValueOption.ofOption
          Animation = ValueOption.defaultValue MetroAnimation.Default animation
    }

    Cell.Mount<MetroFlipTileInput, MetroFlipTileCell>(
      props,
      factory = (fun () -> MetroFlipTile.create(onClick)),
      key = key
    )
