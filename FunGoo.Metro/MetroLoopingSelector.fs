namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroLoopingItem = {
  Id: string
  PrimaryText: string
  SecondaryText: string voption
}

[<Struct; NoComparison>]
type MetroLoopingSelectorInput = {
  Items: MetroLoopingItem array
  SelectedId: string
  Loop: bool
  VisibleNeighbors: int
  ItemWidth: float
  ItemHeight: float
  Disabled: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

[<Struct; NoComparison>]
type MetroLoopingStepArgs = {
  Current: int
  Delta: int
  Count: int
  Loop: bool
}

module LoopConverters =

  let pointConverter =
    MotionConverter<Point>(
      2,
      (fun p arr ->
        arr[0] <- p.X
        arr[1] <- p.Y),
      fun arr -> Point(X = arr[0], Y = arr[1])
    )

[<AbstractClass>]
type MetroLoopingSelectorCell() =
  inherit Cell<MetroLoopingSelectorInput>()

  abstract SelectedId: string

  abstract SelectedIndex: int

  abstract View: Blob

  abstract Step: delta: int -> unit

  // Gives one selection to the host cell, so the owner rule rebuilds the
  // host cell.
  member this.Raise(callback: string -> unit, value: string) = callback value

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), LoopConverters.pointConverter)

module LoopingInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroBorder = Edges(Length.Px 0.0)
  let zeroPoint = Point(X = 0.0, Y = 0.0)

  [<Literal>]
  let defaultWidthPx = 84.0

  [<Literal>]
  let defaultHeightPx = 44.0

  [<Literal>]
  let gapPx = 6.0

  let resolveWidth(value: float) : float =
    if Double.IsFinite value && value >= 36.0 then
      value
    else
      defaultWidthPx

  let resolveHeight(value: float) : float =
    if Double.IsFinite value && value >= 32.0 then
      value
    else
      defaultHeightPx

  let resolveNeighbors(value: int) : int = Math.Clamp(value, 1, 3)

  let findIndex(items: MetroLoopingItem array, selectedId: string) : int =
    if isNull items || items.Length = 0 then
      -1
    else
      let mutable found = -1
      let mutable i = 0

      while i < items.Length && found < 0 do
        if items[i].Id = selectedId then
          found <- i

        i <- i + 1

      if found >= 0 then found else 0

  [<Struct; NoComparison>]
  type TransitionArgs = {
    PrevIndex: int
    NextIndex: int
    Count: int
    Loop: bool
  }

  [<Struct; NoComparison>]
  type SlotArgs = {
    SlotKey: string
    Item: MetroLoopingItem voption
    IsCenter: bool
    Width: float
    Height: float
    Disabled: bool
  }

  let resolveOffsetIndex(args: MetroLoopingStepArgs) : int =
    if args.Count <= 0 || args.Current < 0 then
      -1
    elif args.Loop then
      ((args.Current + args.Delta) % args.Count + args.Count) % args.Count
    else
      let target = args.Current + args.Delta
      if target >= 0 && target < args.Count then target else -1

  let stepClamped(args: MetroLoopingStepArgs) : int =
    if args.Count <= 0 || args.Current < 0 then
      -1
    elif args.Loop then
      ((args.Current + args.Delta) % args.Count + args.Count) % args.Count
    else
      Math.Clamp(args.Current + args.Delta, 0, args.Count - 1)

  let transitionDirection(args: TransitionArgs) : float =
    if
      args.PrevIndex < 0 || args.Count <= 1 || args.PrevIndex = args.NextIndex
    then
      0.0
    elif args.Loop && args.PrevIndex = args.Count - 1 && args.NextIndex = 0 then
      1.0
    elif args.Loop && args.PrevIndex = 0 && args.NextIndex = args.Count - 1 then
      -1.0
    elif args.NextIndex > args.PrevIndex then
      1.0
    else
      -1.0

  let buildSlot(args: SlotArgs, onSelect: string -> unit) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let isCenter = args.IsCenter
    let width = args.Width
    let height = args.Height
    let disabled = args.Disabled
    let slotKey = args.SlotKey

    match args.Item with
    | ValueNone ->
      // Empty spacer slot when Loop = false and the neighbor is past the start
      // or end of the list. Keeps the active center slot vertically aligned.
      Container(
        Key = slotKey,
        Width = Length.Px width,
        Height = Length.Px height,
        FlexShrink = 0.0
      )
    | ValueSome item ->
      let primary = if isNull item.PrimaryText then "" else item.PrimaryText

      let fg = if isCenter then p.Foreground else p.ForegroundSecondary

      let focusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = p.Foreground,
          OutlineOffset = Length.Px 2.0
        )

      let canFocus = isCenter && not disabled

      let slot =
        Button(
          Key = slotKey,
          Width = Length.Px width,
          Height = Length.Px height,
          FlexShrink = 0.0,
          FlexDirection = FlexDirection.Column,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          Padding = Edges(Length.Px 6.0, Length.Px 8.0),
          BorderRadius = zeroRadius,
          BorderWidth = zeroBorder,
          BoxShadows = emptyShadows,
          BackgroundColor = Color.Transparent,
          FocusStyle = focusStyle,
          DisabledStyle =
            Style(Opacity = (if theme.HighContrast then 1.0 else 0.4)),
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          Cursor =
            (if disabled || isCenter then
               Cursor.Default
             else
               Cursor.Pointer),
          Focusable = canFocus,
          TabStop = canFocus,
          Disabled = disabled,
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.ListItem,
              Name =
                (item.SecondaryText
                 |> ValueOption.map(fun sec -> $"{primary} {sec}")
                 |> ValueOption.defaultValue primary),
              Selected = Nullable isCenter
            )
        )

      if not disabled && not isCenter then
        let targetId = item.Id
        slot.OnClick <- Callback(fun () -> onSelect targetId)

      slot.Add(
        Text(
          Content = primary,
          Color = fg,
          FontFamily = theme.FontFamily,
          FontSize =
            Length.Px((if isCenter then 22.0 else 18.0) * theme.TextScaleFactor),
          FontWeight = (if isCenter then 600.0 else 300.0)
        )
      )

      item.SecondaryText
      |> ValueOption.iter(fun secondary ->
        if not(String.IsNullOrEmpty secondary) then
          slot.Add(
            Text(
              Content = secondary,
              Color = fg,
              FontFamily = theme.FontFamily,
              FontSize =
                Length.Px(
                  MetroTypography.size MetroTextRole.Badge
                  * theme.TextScaleFactor
                ),
              FontWeight = 400.0
            )
          ))

      slot

[<RequireQualifiedAccess>]
module MetroLoopingSelector =

  let defaultWidthPx = LoopingInternals.defaultWidthPx
  let defaultHeightPx = LoopingInternals.defaultHeightPx

  let item(id: string, primaryText: string) : MetroLoopingItem = {
    Id = id
    PrimaryText = primaryText
    SecondaryText = ValueNone
  }

  let itemWithCaption
    (id: string, primaryText: string, secondaryText: string)
    : MetroLoopingItem = {
    Id = id
    PrimaryText = primaryText
    SecondaryText = ValueSome secondaryText
  }

  let defaults
    (items: MetroLoopingItem array, selectedId: string)
    : MetroLoopingSelectorInput = {
    Items = items
    SelectedId = selectedId
    Loop = true
    VisibleNeighbors = 1
    ItemWidth = defaultWidthPx
    ItemHeight = defaultHeightPx
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let resolveOffsetIndex(args: MetroLoopingStepArgs) : int =
    LoopingInternals.resolveOffsetIndex args

  type RollerInternalState = {
    mutable Input: MetroLoopingSelectorInput
    mutable Theme: MetroTheme
    mutable LastSelectedId: string voption
    mutable LastSelectedIndex: int
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable DragActive: bool
    mutable DragPointerId: int64
    mutable DragAnchorY: float
    mutable Track: Anim<Point>
  }

  type RollerDelegates = {
    NavKeys: KeyEvent -> bool
    Wheel: WheelEvent -> unit
    PointerDown: Callback<PointerEvent>
    PointerMove: PointerEvent -> unit
    PointerUp: Callback<PointerEvent>
    PointerCancel: Callback<PointerEvent>
  }

  type RollerContext = {
    State: RollerInternalState
    Select: string -> unit
    Delegates: RollerDelegates
  }

  let initialState() : RollerInternalState = {
    Input = defaults(Array.empty, "")
    Theme = Unchecked.defaultof<MetroTheme>
    LastSelectedId = ValueNone
    LastSelectedIndex = -1
    LastReducedMotion = false
    ScopedReducedMotion = false
    DragActive = false
    DragPointerId = 0L
    DragAnchorY = 0.0
    Track = Unchecked.defaultof<Anim<Point>>
  }

  let snapToRest(state: RollerInternalState) : unit =
    state.Track.Snap(LoopingInternals.zeroPoint)

  let stepBy
    (state: RollerInternalState, select: string -> unit, delta: int)
    : unit =
    let input = state.Input
    let items = if isNull input.Items then Array.empty else input.Items

    if not input.Disabled && items.Length > 1 && delta <> 0 then
      let curIdx = LoopingInternals.findIndex(items, input.SelectedId)

      let nextIdx =
        LoopingInternals.stepClamped {
          Current = curIdx
          Delta = delta
          Count = items.Length
          Loop = input.Loop
        }

      if nextIdx >= 0 && nextIdx <> curIdx then
        select(items[nextIdx].Id)

  let selectBoundary
    (state: RollerInternalState, select: string -> unit, toEnd: bool)
    : unit =
    let input = state.Input
    let items = if isNull input.Items then Array.empty else input.Items

    if not input.Disabled && items.Length > 1 then
      let curIdx = LoopingInternals.findIndex(items, input.SelectedId)
      let targetIdx = if toEnd then items.Length - 1 else 0

      if targetIdx <> curIdx then
        select(items[targetIdx].Id)

  let onWheel
    (state: RollerInternalState, select: string -> unit, e: WheelEvent)
    : unit =
    if not state.Input.Disabled && abs e.Delta.Y > 0.01 then
      let delta = if e.Delta.Y < 0.0 then 1 else -1
      stepBy(state, select, delta)
      e.PreventDefault()

  let pointerDown(state: RollerInternalState, e: PointerEvent) : unit =
    if not state.Input.Disabled && e.IsPrimary then
      state.DragActive <- true
      state.DragPointerId <- e.PointerId
      state.DragAnchorY <- e.Position.Y
      e.Capture()

  let pointerMove
    (state: RollerInternalState, select: string -> unit, e: PointerEvent)
    : unit =
    if state.DragActive && e.PointerId = state.DragPointerId then
      e.PreventDefault()
      let stepPx = LoopingInternals.resolveHeight state.Input.ItemHeight * 0.55

      let dy = e.Position.Y - state.DragAnchorY

      if abs dy >= stepPx then
        // Dragging upward (negative dy) advances to the next item below.
        let steps = if dy < 0.0 then 1 else -1
        state.DragAnchorY <- e.Position.Y
        stepBy(state, select, steps)

  let pointerEnd(state: RollerInternalState, e: PointerEvent) : unit =
    if state.DragActive && e.PointerId = state.DragPointerId then
      state.DragActive <- false
      e.ReleaseCapture()

  let delegatesOf
    (state: RollerInternalState, select: string -> unit)
    : RollerDelegates =
    let keyUp = (fun () -> stepBy(state, select, -1))
    let keyDown = (fun () -> stepBy(state, select, 1))
    let keyPageUp = (fun () -> stepBy(state, select, -5))
    let keyPageDown = (fun () -> stepBy(state, select, 5))
    let keyHome = (fun () -> selectBoundary(state, select, false))
    let keyEnd = (fun () -> selectBoundary(state, select, true))

    {
      NavKeys =
        fun e ->
          match e.Key with
          | Key.Up ->
            keyUp()
            true
          | Key.Down ->
            keyDown()
            true
          | Key.PageUp ->
            keyPageUp()
            true
          | Key.PageDown ->
            keyPageDown()
            true
          | Key.Home ->
            keyHome()
            true
          | Key.End ->
            keyEnd()
            true
          | _ -> false
      Wheel = (fun e -> onWheel(state, select, e))

      PointerDown = Callback<PointerEvent>((fun e -> pointerDown(state, e)))

      PointerMove = (fun e -> pointerMove(state, select, e))

      PointerUp = Callback<PointerEvent>((fun e -> pointerEnd(state, e)))

      PointerCancel = Callback<PointerEvent>((fun e -> pointerEnd(state, e)))
    }

  let buildViewWith
    (
      input: MetroLoopingSelectorInput,
      track: Anim<Point>,
      onSelect: string -> unit,
      delegates: RollerDelegates voption
    ) : Blob =
    if isNull track then
      raise(ArgumentNullException(nameof track))

    let items = if isNull input.Items then Array.empty else input.Items
    let curIdx = LoopingInternals.findIndex(items, input.SelectedId)
    let neighbors = LoopingInternals.resolveNeighbors input.VisibleNeighbors
    let width = LoopingInternals.resolveWidth input.ItemWidth
    let height = LoopingInternals.resolveHeight input.ItemHeight
    let slotCount = neighbors * 2 + 1

    let totalHeight =
      float slotCount * height + float(slotCount - 1) * LoopingInternals.gapPx

    let theme = Metro.read()
    let bandTop = float neighbors * (height + LoopingInternals.gapPx)

    let band =
      Container(
        Key = "looping-selection-band",
        Position = PositionType.Absolute,
        Left = Length.Px 0.0,
        Top = Length.Px bandTop,
        Width = Length.Px width,
        Height = Length.Px height,
        BorderWidth =
          Edges(Length.Px 2.0, Length.Px 0.0, Length.Px 2.0, Length.Px 0.0),
        BorderColor = Edges<Color>(theme.Accent.Base),
        HitTestSelf = false
      )

    let trackAnim = track

    let track =
      Container(
        Key = "looping-track",
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px LoopingInternals.gapPx,
        Width = Length.Px width
      )

    track.Animated <- AnimatedStyle(Translate = trackAnim)

    for offset = -neighbors to neighbors do
      let idx =
        LoopingInternals.resolveOffsetIndex {
          Current = curIdx
          Delta = offset
          Count = items.Length
          Loop = input.Loop
        }

      let maybeItem =
        if idx >= 0 && idx < items.Length then
          ValueSome items[idx]
        else
          ValueNone

      let slotKey =
        if offset = 0 then "looping-slot-center"
        elif offset < 0 then $"looping-slot-prev-{-offset}"
        else $"looping-slot-next-{offset}"

      track.Add(
        LoopingInternals.buildSlot(
          {
            SlotKey = slotKey
            Item = maybeItem
            IsCenter = offset = 0
            Width = width
            Height = height
            Disabled = input.Disabled
          },
          onSelect
        )
      )

    let root =
      Container(
        Position = PositionType.Relative,
        Width = Length.Px width,
        Height = Length.Px totalHeight,
        FlexShrink = 0.0,
        Overflow = Overflow.Hidden,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.List,
            Name =
              (input.AccessibilityName
               |> ValueOption.defaultValue "Looping selector")
          )
      )
        .Children(track, band)

    delegates
    |> ValueOption.iter(fun d ->
      if not input.Disabled then
        root.OnKeyDown <- d.NavKeys
        root.OnWheel <- d.Wheel
        root.OnPointerDown <- d.PointerDown
        root.OnPointerMove <- d.PointerMove
        root.OnPointerUp <- d.PointerUp
        root.OnPointerCancel <- d.PointerCancel)

    root

  let inputChanged
    (
      ctx: RollerContext,
      input: MetroLoopingSelectorInput,
      hostReduced: bool voption
    ) : unit =
    let state = ctx.State
    state.Input <- input
    let items = if isNull input.Items then Array.empty else input.Items
    let nextIdx = LoopingInternals.findIndex(items, input.SelectedId)

    let changed =
      state.LastSelectedId
      |> ValueOption.map(fun prevId -> prevId <> input.SelectedId)
      |> ValueOption.defaultValue false

    if changed && nextIdx >= 0 then
      let reducedMotion =
        state.ScopedReducedMotion
        || ValueOption.defaultValue state.LastReducedMotion hostReduced

      let spec =
        MetroMotion.resolveSpec(
          {
            state.Theme with
                ReducedMotion = reducedMotion
          },
          input.Animation,
          MetroMotion.fast
        )

      if reducedMotion then
        snapToRest state
      else
        let dir =
          LoopingInternals.transitionDirection {
            PrevIndex = state.LastSelectedIndex
            NextIndex = nextIdx
            Count = items.Length
            Loop = input.Loop
          }

        let travel = dir * LoopingInternals.resolveHeight input.ItemHeight * 0.4

        state.Track.Play(
          Point(X = 0.0, Y = travel),
          LoopingInternals.zeroPoint,
          spec
        )
    elif state.LastSelectedId.IsNone then
      snapToRest state

    state.LastSelectedId <- ValueSome input.SelectedId
    state.LastSelectedIndex <- nextIdx

  let build
    (
      ctx: RollerContext,
      input: MetroLoopingSelectorInput,
      hostReduced: bool voption
    ) : Blob =
    let state = ctx.State
    state.Input <- input
    let theme = Metro.read()
    state.Theme <- theme
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    if theme.ReducedMotion then
      snapToRest state

    buildViewWith(
      state.Input,
      state.Track,
      (fun id -> ctx.Select(id)),
      ValueSome ctx.Delegates
    )

  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  let create(onSelect: string -> unit) : MetroLoopingSelectorCell =
    let state = initialState()
    let mutable self: MetroLoopingSelectorCell voption = ValueNone
    let onSelectAction = onSelect

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<string> voption = ValueNone

    let select =
      (fun id ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke(id)
        | ValueNone ->
          self |> ValueOption.iter(fun cell -> cell.Raise(onSelectAction, id)))

    let context: RollerContext = {
      State = state
      Select = select
      Delegates = delegatesOf(state, select)
    }

    let cell = {
      new MetroLoopingSelectorCell() with
        override _.SelectedId = state.Input.SelectedId

        override _.SelectedIndex =
          let items =
            if isNull state.Input.Items then
              Array.empty
            else
              state.Input.Items

          LoopingInternals.findIndex(items, state.Input.SelectedId)

        override _.View =
          buildViewWith(
            context.State.Input,
            context.State.Track,
            (fun id -> context.Select(id)),
            ValueSome context.Delegates
          )

        override _.Step(delta) = stepBy(state, select, delta)

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<string>(onSelectAction))

          let input = this.Props
          inputChanged(context, input, reducedMotionOf this.Host)

        override this.Build() : Blob =
          let input = this.Props
          build(context, input, reducedMotionOf this.Host)
    }

    state.Track <- cell.AnimatePoint(LoopingInternals.zeroPoint)
    self <- ValueSome cell
    cell

[<Sealed; AbstractClass>]
type MetroLoopingSelector =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onSelect: (string -> unit),
      items: MetroLoopingItem array,
      ?selectedId: string,
      [<Struct>] ?loop: bool,
      [<Struct>] ?visibleNeighbors: int,
      [<Struct>] ?itemWidth: float,
      [<Struct>] ?itemHeight: float,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    Cell.Mount<MetroLoopingSelectorInput, MetroLoopingSelectorCell>(
      {
        MetroLoopingSelector.defaults(items, Option.defaultValue "" selectedId) with
            Loop = ValueOption.defaultValue true loop
            VisibleNeighbors = ValueOption.defaultValue 1 visibleNeighbors
            ItemWidth =
              ValueOption.defaultValue
                MetroLoopingSelector.defaultWidthPx
                itemWidth
            ItemHeight =
              ValueOption.defaultValue
                MetroLoopingSelector.defaultHeightPx
                itemHeight
            Disabled = ValueOption.defaultValue false disabled
            AccessibilityName = accessibilityName |> Option.toValueOption
            Animation =
              ValueOption.defaultValue MetroAnimation.Default animation
      },
      factory = (fun () -> MetroLoopingSelector.create onSelect),
      key = key
    )
