namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct>]
type MetroSplitViewMode =
  | Overlay
  | Inline
  | Compact

[<Struct>]
type MetroSplitViewPlacement =
  | Start
  | End

[<Struct; NoComparison>]
type MetroSplitViewInput = {
  Open: bool
  DisplayMode: MetroSplitViewMode
  PanePlacement: MetroSplitViewPlacement
  OpenPaneLength: float
  CompactPaneLength: float
  LightDismissOverlay: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

module SplitConverters =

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
type MetroSplitViewCell() =
  inherit Cell<MetroSplitViewInput>()

  abstract IsOverlayVisible: bool

  abstract PaneHandle: ElementHandle

  abstract DismissOverlay: unit -> unit

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), SplitConverters.pointConverter)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), SplitConverters.floatConverter)

  member this.RebuildCell() = this.Rebuild()

  member internal this.Raise(callback: bool -> unit, isOpen: bool) : unit =
    callback(isOpen)

module SplitViewInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroPoint = Point(X = 0.0, Y = 0.0)
  let scrimColor = Color.Rgba(0, 0, 0, 102)

  let resolveOpenLength(len: float) : float =
    if Double.IsFinite len && len > 0.0 then len else 280.0

  let resolveCompactLength(len: float) : float =
    if Double.IsFinite len && len >= 0.0 then len else 48.0

  let overlayClosedOffset
    (placement: MetroSplitViewPlacement, openWidth: float, rtl: bool)
    : Point =
    let sign =
      match placement, rtl with
      | MetroSplitViewPlacement.Start, false -> -1.0
      | MetroSplitViewPlacement.Start, true -> 1.0
      | MetroSplitViewPlacement.End, false -> 1.0
      | MetroSplitViewPlacement.End, true -> -1.0

    Point(X = sign * openWidth, Y = 0.0)

  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

[<RequireQualifiedAccess>]
module MetroSplitView =

  let defaults(isOpen: bool) : MetroSplitViewInput = {
    Open = isOpen
    DisplayMode = MetroSplitViewMode.Overlay
    PanePlacement = MetroSplitViewPlacement.Start
    OpenPaneLength = 280.0
    CompactPaneLength = 48.0
    LightDismissOverlay = true
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  type SplitState = {
    mutable PaneHandle: ElementHandle
    ContentHandle: ElementHandle
    mutable Input: MetroSplitViewInput
    mutable Theme: MetroTheme
    mutable LastOverlayOpen: bool voption
    mutable OverlayClosing: bool
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable RightToLeft: bool
    mutable PaneTranslate: Anim<Point>
    mutable BackdropOpacity: Anim<float>
  }

  type SplitContext = {
    State: SplitState
    RenderPane: unit -> Blob
    RenderContent: unit -> Blob
    BackdropPress: PointerEvent -> unit
    EscapeAction: unit -> unit
  }

  let snapOverlayOpen(state: SplitState) : unit =
    state.OverlayClosing <- false
    state.PaneTranslate.Snap(SplitViewInternals.zeroPoint)
    state.BackdropOpacity.Snap(1.0)

  let snapOverlayClosed(state: SplitState) : unit =
    state.OverlayClosing <- false
    state.PaneTranslate.Snap(SplitViewInternals.zeroPoint)
    state.BackdropOpacity.Snap(0.0)

  let buildView(ctx: SplitContext, theme: MetroTheme) : Blob =
    let state = ctx.State
    let input = state.Input
    let p = theme.Palette
    let openW = SplitViewInternals.resolveOpenLength input.OpenPaneLength

    let compactW =
      SplitViewInternals.resolveCompactLength input.CompactPaneLength

    let dividerColor = if theme.HighContrast then p.Foreground else p.Border

    let a11yName =
      input.AccessibilityName |> ValueOption.defaultValue "Split pane"

    let contentHost =
      Container(
        Key = "metro-splitview-content",
        Handle = state.ContentHandle,
        FlexDirection = FlexDirection.Column,
        FlexGrow = 1.0,
        MinWidth = Length.Px 0.0,
        Height = Length.Percent 100.0,
        Overflow = Overflow.Hidden,
        BackgroundColor = p.Background
      )

    let builtContent = ctx.RenderContent()

    if not(isNull builtContent) then
      contentHost.Add(builtContent)

    let innerPaneContent =
      Container(
        Width = Length.Px openW,
        Height = Length.Percent 100.0,
        FlexShrink = 0.0,
        FlexDirection = FlexDirection.Column,
        OverflowY = Overflow.Scroll,
        OverflowX = Overflow.Hidden
      )

    match input.DisplayMode with
    | MetroSplitViewMode.Inline
    | MetroSplitViewMode.Compact ->
      let targetW =
        if input.Open then
          openW
        elif input.DisplayMode = MetroSplitViewMode.Compact then
          compactW
        else
          0.0

      let showDivider =
        input.Open || input.DisplayMode = MetroSplitViewMode.Compact

      let builtPane = ctx.RenderPane()

      if not(isNull builtPane) then
        innerPaneContent.Add(builtPane)

      let pane =
        Container(
          Key = "metro-splitview-pane",
          Handle = state.PaneHandle,
          Width = Length.Px targetW,
          Height = Length.Percent 100.0,
          FlexShrink = 0.0,
          Overflow = Overflow.Hidden,
          BorderRadius = SplitViewInternals.zeroRadius,
          BoxShadows = SplitViewInternals.emptyShadows,
          BackgroundColor = p.BackgroundAlt,
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.slowMs),
          TransitionEasing = Easing.EaseOut,
          Accessibility =
            Accessibility(Role = AccessibilityRole.Group, Name = a11yName)
        )
          .Children([| innerPaneContent :> Blob |])

      if showDivider then
        match input.PanePlacement with
        | MetroSplitViewPlacement.Start ->
          pane.BorderEndWidth <- Length.Px 1.0
          pane.BorderEndColor <- dividerColor
        | MetroSplitViewPlacement.End ->
          pane.BorderStartWidth <- Length.Px 1.0
          pane.BorderStartColor <- dividerColor

      let root =
        Container(
          Key = "metro-splitview-root",
          Width = Length.Percent 100.0,
          Height = Length.Percent 100.0,
          FlexDirection = FlexDirection.Row,
          Overflow = Overflow.Hidden
        )

      match input.PanePlacement with
      | MetroSplitViewPlacement.Start ->
        root.Add(pane)
        root.Add(contentHost)
      | MetroSplitViewPlacement.End ->
        root.Add(contentHost)
        root.Add(pane)

      root

    | MetroSplitViewMode.Overlay ->
      let root =
        Container(
          Key = "metro-splitview-root",
          Position = PositionType.Relative,
          Width = Length.Percent 100.0,
          Height = Length.Percent 100.0,
          FlexDirection = FlexDirection.Row,
          Overflow = Overflow.Hidden
        )
          .Children([| contentHost :> Blob |])

      if input.Open && input.LightDismissOverlay then
        root.OnKeyDown <-
          fun e ->
            if e.Key = Key.Escape && e.Modifiers = KeyModifiers.None then
              ctx.EscapeAction()
              true
            else
              false

      if input.Open || state.OverlayClosing then
        let canDismiss = input.Open && input.LightDismissOverlay
        let builtPane = ctx.RenderPane()

        if not(isNull builtPane) then
          innerPaneContent.Add(builtPane)

        let backdrop: Container =
          Container(
            Key = "metro-splitview-backdrop",
            Position = PositionType.Absolute,
            Top = Length.Px 0.0,
            Right = Length.Px 0.0,
            Bottom = Length.Px 0.0,
            Left = Length.Px 0.0,
            BackgroundColor = SplitViewInternals.scrimColor,
            HitTestSelf = canDismiss
          )

        backdrop.Animated <- AnimatedStyle(Opacity = state.BackdropOpacity)

        if canDismiss then
          backdrop.OnPointerDown <-
            Callback<PointerEvent>(fun e -> ctx.BackdropPress e)


        let pane =
          Container(
            Key = "metro-splitview-pane",
            Position = PositionType.Absolute,
            Top = Length.Px 0.0,
            Bottom = Length.Px 0.0,
            Width = Length.Px openW,
            Overflow = Overflow.Hidden,
            BorderRadius = SplitViewInternals.zeroRadius,
            BoxShadows = SplitViewInternals.emptyShadows,
            BackgroundColor = p.BackgroundAlt,
            HitTestSelf = true,
            Accessibility =
              Accessibility(Role = AccessibilityRole.Group, Name = a11yName)
          )
            .Children([| innerPaneContent :> Blob |])

        pane.Animated <- AnimatedStyle(Translate = state.PaneTranslate)
        pane.Handle <- state.PaneHandle

        match input.PanePlacement with
        | MetroSplitViewPlacement.Start ->
          pane.Start <- Length.Px 0.0
          pane.BorderEndWidth <- Length.Px 1.0
          pane.BorderEndColor <- dividerColor
        | MetroSplitViewPlacement.End ->
          pane.End <- Length.Px 0.0
          pane.BorderStartWidth <- Length.Px 1.0
          pane.BorderStartColor <- dividerColor

        root.Add(backdrop)
        root.Add(pane)

      root

  let syncOverlayMotion
    (state: SplitState, input: MetroSplitViewInput, reducedMotion: bool)
    : unit =
    let isOverlay = input.DisplayMode = MetroSplitViewMode.Overlay
    let nextOpen = isOverlay && input.Open

    let spec =
      MetroMotion.resolveSpec(
        {
          state.Theme with
              ReducedMotion = reducedMotion
        },
        input.Animation,
        MetroMotion.slow
      )

    if not isOverlay then
      state.LastOverlayOpen <- ValueSome false
      snapOverlayClosed state
    else
      match state.LastOverlayOpen with
      | ValueNone ->
        // First input of a fresh mount: show the input state at once.
        state.LastOverlayOpen <- ValueSome nextOpen

        if nextOpen then
          snapOverlayOpen state
        else
          snapOverlayClosed state

      | ValueSome wasOpen ->
        if nextOpen <> wasOpen then
          state.LastOverlayOpen <- ValueSome nextOpen
          let openW = SplitViewInternals.resolveOpenLength input.OpenPaneLength

          let offset =
            SplitViewInternals.overlayClosedOffset(
              input.PanePlacement,
              openW,
              state.RightToLeft
            )

          if nextOpen then
            if reducedMotion then
              snapOverlayOpen state
            elif state.OverlayClosing then
              // The pane is still in the tree: continue the slide from the
              // current offset instead of restarting it at the closed edge.
              state.OverlayClosing <- false

              state.PaneTranslate.To(SplitViewInternals.zeroPoint, spec)

              state.BackdropOpacity.To(1.0, spec)
            else
              state.OverlayClosing <- false

              state.PaneTranslate.Play(
                offset,
                SplitViewInternals.zeroPoint,
                spec
              )

              state.BackdropOpacity.Play(0.0, 1.0, spec)
          elif reducedMotion then
            snapOverlayClosed state
          else
            state.OverlayClosing <- true
            state.PaneTranslate.To(offset, spec)
            state.BackdropOpacity.To(0.0, spec)

  let create
    (
      onOpenChange: bool -> unit,
      renderPane: unit -> Blob,
      renderContent: unit -> Blob
    ) : MetroSplitViewCell =
    let state: SplitState = {
      PaneHandle = ElementHandle()
      ContentHandle = ElementHandle()
      Input = defaults false
      Theme = Unchecked.defaultof<MetroTheme>
      LastOverlayOpen = ValueNone
      OverlayClosing = false
      LastReducedMotion = false
      ScopedReducedMotion = false
      RightToLeft = false
      PaneTranslate = Unchecked.defaultof<Anim<Point>>
      BackdropOpacity = Unchecked.defaultof<Anim<float>>
    }

    let mutable self: MetroSplitViewCell voption = ValueNone
    let onChangeAction = onOpenChange

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<bool> voption = ValueNone

    let requestClose() =
      if state.Input.Open then
        match hostCallback with
        | ValueSome callback -> callback.Invoke(false)
        | ValueNone ->
          self
          |> ValueOption.iter(fun cell -> cell.Raise(onChangeAction, false))

    let escapeAction = fun () -> requestClose()

    let ctx: SplitContext = {
      State = state
      RenderPane = renderPane
      RenderContent = renderContent
      BackdropPress =
        fun e ->
          if e.IsPrimary then
            requestClose()
      EscapeAction = escapeAction
    }

    let cell = {
      new MetroSplitViewCell() with
        override _.IsOverlayVisible =
          state.Input.DisplayMode = MetroSplitViewMode.Overlay
          && (state.Input.Open || state.OverlayClosing)

        override _.PaneHandle = state.PaneHandle
        override _.DismissOverlay() = requestClose()

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<bool>(onChangeAction))

          let input = this.Props
          state.Input <- input

          let reducedMotion =
            state.ScopedReducedMotion
            || ValueOption.defaultValue
              state.LastReducedMotion
              (SplitViewInternals.reducedMotionOf this.Host)

          syncOverlayMotion(state, input, reducedMotion)

        override this.Build() : Blob =
          let input = this.Props
          state.Input <- input
          let theme = Metro.read()
          state.Theme <- theme

          let windowReduced =
            SplitViewInternals.reducedMotionOf this.Host
            |> ValueOption.defaultValue false

          state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced

          state.LastReducedMotion <- theme.ReducedMotion

          state.RightToLeft <-
            match Goo.Theme.Read() with
            | null -> false
            | theme ->
              (theme.Direction |> ValueOption.ofNullable) =
                ValueSome Direction.RightToLeft

          if theme.ReducedMotion then
            if input.DisplayMode = MetroSplitViewMode.Overlay && input.Open then
              snapOverlayOpen state
            else
              snapOverlayClosed state

          buildView(ctx, theme)
    }

    state.PaneTranslate <- cell.AnimatePoint(SplitViewInternals.zeroPoint)
    state.BackdropOpacity <- cell.AnimateFloat(0.0)

    state.BackdropOpacity.add_Completed(
      (fun _ ->
        if not state.Input.Open && state.OverlayClosing then
          state.OverlayClosing <- false
          self |> ValueOption.iter(fun c -> c.RebuildCell()))
    )

    self <- ValueSome cell
    cell



[<Sealed; AbstractClass>]
type MetroSplitView =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onOpenChange: bool -> unit,
      [<InlineIfLambda>] renderPane: unit -> Blob,
      [<InlineIfLambda>] renderContent: unit -> Blob,
      isOpen: bool,
      [<Struct>] ?displayMode: MetroSplitViewMode,
      [<Struct>] ?panePlacement: MetroSplitViewPlacement,
      [<Struct>] ?openPaneLength: float,
      [<Struct>] ?compactPaneLength: float,
      [<Struct>] ?lightDismissOverlay: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    let props = {
      MetroSplitView.defaults(isOpen) with
          DisplayMode =
            ValueOption.defaultValue MetroSplitViewMode.Overlay displayMode
          PanePlacement =
            ValueOption.defaultValue MetroSplitViewPlacement.Start panePlacement
          OpenPaneLength = ValueOption.defaultValue 280.0 openPaneLength
          CompactPaneLength = ValueOption.defaultValue 48.0 compactPaneLength
          LightDismissOverlay =
            ValueOption.defaultValue true lightDismissOverlay
          AccessibilityName = accessibilityName |> Option.toValueOption
          Animation = ValueOption.defaultValue MetroAnimation.Default animation
    }

    Cell.Mount<MetroSplitViewInput, MetroSplitViewCell>(
      props,
      factory =
        (fun () ->
          MetroSplitView.create(onOpenChange, renderPane, renderContent)),
      key = key
    )
