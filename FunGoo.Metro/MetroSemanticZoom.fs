namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroSemanticZoomInput = {
  IsZoomedOut: bool
  ShowToggleButton: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

[<Struct; NoComparison>]
type MetroSemanticZoomEvent =
  | ZoomOut
  | ZoomIn

module ZoomConverters =

  let floatConverter =
    MotionConverter<float>(
      1,
      (fun value arr -> arr[0] <- value),
      fun arr -> arr[0]
    )

[<AbstractClass>]
type MetroSemanticZoomCell() =
  inherit Cell<MetroSemanticZoomInput>()

  abstract IsZoomedOut: bool

  abstract ToggleHandle: ElementHandle

  abstract View: Blob

  abstract Handle: event: MetroSemanticZoomEvent -> unit

  // Gives a zoom request of the host to the host cell, as a Goo.Widgets
  // control does. The owner rule then rebuilds the host cell.
  member this.Raise
    (callback: MetroSemanticZoomEvent -> unit, value: MetroSemanticZoomEvent)
    =
    callback(value)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), ZoomConverters.floatConverter)

module ZoomInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroBorder = Edges(Length.Px 0.0)
  let hcBorder = Edges(Length.Px 2.0)
  let transparentBorder = Edges<Color>(Color.Transparent)
  let zeroPadding = Edges(Length.Px 0.0)
  let cornerMargin = Edges(Length.Px 8.0)

  [<Literal>]
  let toggleKey = "zoom-toggle"

  [<Literal>]
  let viewKey = "zoom-view"

  let buildView
    (
      input: MetroSemanticZoomInput,
      scale: Anim<float>,
      opacity: Anim<float>,
      toggleHandle: ElementHandle,
      render: bool -> Blob,
      onEvent: MetroSemanticZoomEvent -> unit
    ) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let zoomedOut = input.IsZoomedOut
    let transitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs)

    let view =
      Container(
        Key = viewKey,
        FlexDirection = FlexDirection.Column,
        FlexGrow = 1.0,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        MinHeight = Length.Px 0.0,
        Overflow = Overflow.Hidden
      )
        .Children([| render zoomedOut |])

    view.Animated <- AnimatedStyle(Scale = scale, Opacity = opacity)

    let root =
      Container(
        FlexDirection = FlexDirection.Column,
        FlexGrow = 1.0,
        Width = Length.Percent 100.0,
        Overflow = Overflow.Hidden,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.Group,
            Name =
              (input.AccessibilityName
               |> ValueOption.defaultValue "Semantic zoom")
          )
      )

    root.Add(view)

    if input.ShowToggleButton then
      let borderWidth = if theme.HighContrast then hcBorder else zeroBorder

      let borderColor =
        if theme.HighContrast then
          Edges<Color>(p.Foreground)
        else
          transparentBorder

      let iconName = if zoomedOut then "zoom_in" else "zoom_out"

      let label = if zoomedOut then "Zoom in" else "Zoom out"

      let focusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = p.Foreground,
          OutlineOffset = Length.Px 2.0
        )

      let toggle =
        Button(
          Key = toggleKey,
          Position = PositionType.Absolute,
          Top = Length.Px 0.0,
          End = Length.Px 0.0,
          Margin = cornerMargin,
          Width = Length.Px 40.0,
          Height = Length.Px 40.0,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          Padding = zeroPadding,
          BorderRadius = zeroRadius,
          BorderWidth = borderWidth,
          BorderColor = borderColor,
          BoxShadows = emptyShadows,
          BackgroundColor = p.Highlight,
          HoverStyle = Style(BackgroundColor = p.Hover),
          ActiveStyle = Style(BackgroundColor = theme.Accent.Base),
          FocusStyle = focusStyle,
          TransitionMs = transitionMs,
          TransitionEasing = Easing.EaseOut,
          Cursor = Cursor.Pointer,
          Focusable = true,
          TabStop = true,
          OnClick =
            Callback(
              (fun () ->
                onEvent(
                  if zoomedOut then
                    MetroSemanticZoomEvent.ZoomIn
                  else
                    MetroSemanticZoomEvent.ZoomOut
                ))
            ),
          Accessibility =
            Accessibility(Role = AccessibilityRole.Button, Name = label)
        )
          .Children(
            [| MetroIcons.Create(iconName, 20.0, p.Foreground) :> Blob |]
          )

      toggle.Handle <- toggleHandle
      root.Add(toggle)

    root

[<RequireQualifiedAccess>]
module MetroSemanticZoom =

  let defaults(isZoomedOut: bool) : MetroSemanticZoomInput = {
    IsZoomedOut = isZoomedOut
    ShowToggleButton = true
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  /// State of a semantic zoom cell. One mutable field per concern.
  type ZoomState = {
    mutable Input: MetroSemanticZoomInput
    mutable Theme: MetroTheme
    mutable LastZoomedOut: bool voption
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    ToggleHandle: ElementHandle
    // Slots for the two animation values. `create` fills them after the cell
    // exists.
    mutable Scale: Anim<float>
    mutable Opacity: Anim<float>
  }

  /// The values that the functions of a semantic zoom cell work on.
  type ZoomContext = {
    State: ZoomState
    /// Gives one zoom request to the host cell.
    Raise: MetroSemanticZoomEvent -> unit
    Render: bool -> Blob
  }

  let emptyInput: MetroSemanticZoomInput = {
    IsZoomedOut = false
    ShowToggleButton = true
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let initialState() : ZoomState = {
    Input = emptyInput
    Theme = Unchecked.defaultof<MetroTheme>
    LastZoomedOut = ValueNone
    LastReducedMotion = false
    ScopedReducedMotion = false
    ToggleHandle = ElementHandle()
    Scale = Unchecked.defaultof<Anim<float>>
    Opacity = Unchecked.defaultof<Anim<float>>
  }

  /// Restores the resting scale and opacity of the active view.
  let endZoom(state: ZoomState) : unit =
    state.Scale.Snap(1.0)
    state.Opacity.Snap(1.0)

  /// Handles one event of the tree. A request for the view that is already
  /// active raises nothing.
  let handle(ctx: ZoomContext, event: MetroSemanticZoomEvent) : unit =
    match event with
    | MetroSemanticZoomEvent.ZoomOut ->
      if not ctx.State.Input.IsZoomedOut then
        ctx.Raise(MetroSemanticZoomEvent.ZoomOut)
    | MetroSemanticZoomEvent.ZoomIn ->
      if ctx.State.Input.IsZoomedOut then
        ctx.Raise(MetroSemanticZoomEvent.ZoomIn)

  let view(ctx: ZoomContext) : Blob =
    ZoomInternals.buildView(
      ctx.State.Input,
      ctx.State.Scale,
      ctx.State.Opacity,
      ctx.State.ToggleHandle,
      ctx.Render,
      fun event -> handle(ctx, event)
    )

  /// Plays the zoom transition when the view changes, or snaps into place
  /// under reduced motion.
  let inputChanged
    (ctx: ZoomContext, input: MetroSemanticZoomInput, hostReduced: bool voption)
    : unit =
    let state = ctx.State
    state.Input <- input

    let viewChanged =
      state.LastZoomedOut
      |> ValueOption.map(fun previous -> previous <> input.IsZoomedOut)
      |> ValueOption.defaultValue false

    if viewChanged then
      let reducedMotion =
        state.ScopedReducedMotion
        || ValueOption.defaultValue state.LastReducedMotion hostReduced

      if reducedMotion then
        endZoom state
      else
        let spec =
          MetroMotion.resolveSpec(
            {
              state.Theme with
                  ReducedMotion = reducedMotion
            },
            input.Animation,
            MetroMotion.normal
          )

        state.Scale.Play(0.96, 1.0, spec)
        state.Opacity.Play(0.0, 1.0, spec)
    elif state.LastZoomedOut.IsNone then
      endZoom state

    state.LastZoomedOut <- ValueSome input.IsZoomedOut

  /// Resets the transition on unmount.
  /// Reads the theme, snaps into place under reduced motion, then builds the
  /// tree.
  let build
    (ctx: ZoomContext, input: MetroSemanticZoomInput, hostReduced: bool voption)
    : Blob =
    let state = ctx.State
    state.Input <- input
    let theme = Metro.read()
    state.Theme <- theme
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    if theme.ReducedMotion then
      endZoom state

    view ctx

  /// The reduced motion preference of the host window. <c>ValueNone</c> when
  /// the cell has no window.
  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  let create
    (onEvent: MetroSemanticZoomEvent -> unit, render: bool -> Blob)
    : MetroSemanticZoomCell =
    let state = initialState()

    // The slot of the cell: the raise delegate is made before the cell exists.
    let mutable self: MetroSemanticZoomCell voption = ValueNone
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroSemanticZoomEvent> voption =
      ValueNone

    // One delegate for the life of the cell. It gives each zoom request to
    // the host cell, so the owner rule rebuilds the host.
    let raise =
      (fun event ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke(event)
        | ValueNone ->
          self
          |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, event)))

    let context: ZoomContext = {
      State = state
      Raise = raise
      Render = render
    }

    let cell = {
      new MetroSemanticZoomCell() with
        override _.IsZoomedOut = state.Input.IsZoomedOut
        override _.ToggleHandle = state.ToggleHandle
        override _.View = view context

        override this.Handle(event) = handle(context, event)

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroSemanticZoomEvent>(onEventAction))

          let input = this.Props
          inputChanged(context, input, reducedMotionOf this.Host)

        override this.Build() : Blob =
          let input = this.Props
          build(context, input, reducedMotionOf this.Host)
    }

    // The cell exists now: Goo ties each animation to it.
    state.Scale <- cell.AnimateFloat(1.0)
    state.Opacity <- cell.AnimateFloat(1.0)
    self <- ValueSome cell
    cell

[<Sealed; AbstractClass>]
type MetroSemanticZoom =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: (MetroSemanticZoomEvent -> unit),
      [<InlineIfLambda>] render: (bool -> Blob),
      isZoomedOut: bool,
      [<Struct>] ?showToggleButton: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    Cell.Mount<MetroSemanticZoomInput, MetroSemanticZoomCell>(
      {
        MetroSemanticZoom.defaults(isZoomedOut) with
            ShowToggleButton = ValueOption.defaultValue true showToggleButton
            AccessibilityName = accessibilityName |> Option.toValueOption
            Animation =
              ValueOption.defaultValue MetroAnimation.Default animation
      },
      factory = (fun () -> MetroSemanticZoom.create(onEvent, render)),
      key = key
    )
