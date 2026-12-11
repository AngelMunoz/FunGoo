namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroTeachingTipEvent =
  | Closed
  | ActionInvoked

[<Struct; NoComparison>]
type MetroTeachingTipProps = {
  Open: bool
  Anchor: ElementHandle voption
  Placement: MetroFlyoutPlacement
  Title: string
  Subtitle: string voption
  Body: string voption
  ActionText: string voption
  Closable: bool
  LightDismiss: bool
  MinWidth: float
  MaxWidth: float
  AccessibilityName: string voption
  Animation: MetroAnimation
}

module TipConverters =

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
type MetroTeachingTipCell() =
  inherit Cell<MetroTeachingTipProps>()

  abstract IsPresented: bool

  abstract View: Blob

  abstract Close: unit -> unit

  abstract InvokeAction: unit -> unit

  member internal this.Raise
    (callback: MetroTeachingTipEvent -> unit, ev: MetroTeachingTipEvent)
    : unit =
    callback(ev)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), TipConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), TipConverters.pointConverter)

  member this.RebuildCell() = this.Rebuild()

module TeachingTipInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroBorder = Edges(Length.Px 0.0)
  let transparentBorder = Edges<Color>(Color.Transparent)
  let zeroPoint = Point(X = 0.0, Y = 0.0)

  let slideOffset(placement: MetroFlyoutPlacement) : Point =
    match placement with
    | MetroFlyoutPlacement.Top
    | MetroFlyoutPlacement.TopStart
    | MetroFlyoutPlacement.TopEnd -> Point(X = 0.0, Y = 10.0)
    | MetroFlyoutPlacement.Left -> Point(X = 10.0, Y = 0.0)
    | MetroFlyoutPlacement.Right -> Point(X = -10.0, Y = 0.0)
    | MetroFlyoutPlacement.Bottom
    | MetroFlyoutPlacement.BottomStart
    | MetroFlyoutPlacement.BottomEnd -> Point(X = 0.0, Y = -10.0)

  [<Struct; NoComparison>]
  type SurfaceArgs = {
    Props: MetroTeachingTipProps
    ExtraBody: (unit -> Blob) voption
    Translate: Anim<Point> voption
    Opacity: Anim<float> voption
  }

[<RequireQualifiedAccess>]
module MetroTeachingTip =

  let defaults(title: string, isOpen: bool) : MetroTeachingTipProps = {
    Open = isOpen
    Anchor = ValueNone
    Placement = MetroFlyoutPlacement.Bottom
    Title = title
    Subtitle = ValueNone
    Body = ValueNone
    ActionText = ValueNone
    Closable = true
    LightDismiss = true
    MinWidth = 220.0
    MaxWidth = 320.0
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let anchored
    (anchor: ElementHandle, title: string, isOpen: bool)
    : MetroTeachingTipProps = {
    defaults(title, isOpen) with
        Anchor = ValueSome anchor
  }

  let buildSurfaceCore
    (
      args: TeachingTipInternals.SurfaceArgs,
      onEvent: MetroTeachingTipEvent -> unit
    ) : Container =
    let theme = Metro.read()
    let p = theme.Palette
    let props = args.Props
    let outlineColor = if theme.HighContrast then p.Foreground else p.Border
    let titleText = if isNull props.Title then "" else props.Title

    let minWidth =
      if Double.IsFinite props.MinWidth && props.MinWidth > 0.0 then
        props.MinWidth
      else
        220.0

    let maxWidth =
      if Double.IsFinite props.MaxWidth && props.MaxWidth > 0.0 then
        props.MaxWidth
      else
        320.0

    let a11yName =
      props.AccessibilityName
      |> ValueOption.filter(fun name -> not(String.IsNullOrWhiteSpace name))
      |> ValueOption.defaultWith(fun () ->
        if String.IsNullOrWhiteSpace titleText then
          "Teaching tip"
        else
          titleText)

    let titleCol =
      Container(
        Key = "metro-teaching-tip-title",
        FlexDirection = FlexDirection.Column,
        FlexGrow = 1.0,
        MinWidth = Length.Px 0.0,
        Gap = Length.Px 4.0
      )

    if not(String.IsNullOrWhiteSpace titleText) then
      titleCol.Add(
        Text(
          Content = titleText,
          Color = p.Foreground,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px(16.0 * theme.TextScaleFactor),
          FontWeight = 600.0,
          LineHeight = 1.3
        )
      )

    props.Subtitle
    |> ValueOption.iter(fun sub ->
      if not(String.IsNullOrWhiteSpace sub) then
        titleCol.Add(
          Text(
            Content = sub,
            Color = p.ForegroundSecondary,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px(13.0 * theme.TextScaleFactor),
            FontWeight = 400.0,
            LineHeight = 1.35
          )
        ))

    let headerRow =
      Container(
        Width = Length.Percent 100.0,
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Start,
        JustifyContent = JustifyContent.SpaceBetween,
        Gap = Length.Px 8.0
      )
        .Children([| titleCol :> Blob |])

    let closeAction = (fun () -> onEvent MetroTeachingTipEvent.Closed)

    if props.Closable then
      let closeBtn =
        Button(
          Key = "metro-teaching-tip-close",
          Width = Length.Px 28.0,
          Height = Length.Px 28.0,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          FlexShrink = 0.0,
          Padding = Edges(Length.Px 0.0),
          BorderRadius = TeachingTipInternals.zeroRadius,
          BorderWidth = TeachingTipInternals.zeroBorder,
          BorderColor = TeachingTipInternals.transparentBorder,
          BoxShadows = TeachingTipInternals.emptyShadows,
          BackgroundColor = Color.Transparent,
          HoverStyle = Style(BackgroundColor = p.Hover),
          ActiveStyle = Style(BackgroundColor = p.Active),
          FocusStyle =
            Style(
              OutlineWidth = Length.Px 2.0,
              OutlineColor = p.Foreground,
              OutlineOffset = Length.Px 1.0
            ),
          Cursor = Cursor.Pointer,
          Focusable = true,
          TabStop = true,
          OnClick = Callback(closeAction),
          Accessibility =
            Accessibility(Role = AccessibilityRole.Button, Name = "Close")
        )
          .Children(
            [| MetroIcons.Create("close", 16.0, p.Foreground) :> Blob |]
          )

      closeBtn.OnKeyDown <-
        fun e ->
          if e.Key = Key.Enter || e.Key = Key.Space then
            closeAction()
            true
          else
            false

      headerRow.Add(closeBtn)

    let panel =
      Container(
        Key = "metro-teaching-tip-panel",
        MinWidth = Length.Px(max 160.0 minWidth),
        MaxWidth = Length.Px(max minWidth maxWidth),
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px 8.0,
        Padding = Edges(Length.Px 12.0, Length.Px 16.0),
        BorderRadius = TeachingTipInternals.zeroRadius,
        BorderWidth =
          Edges(Length.Px 3.0, Length.Px 1.0, Length.Px 1.0, Length.Px 1.0),
        BorderColor =
          Edges<Color>(
            theme.Accent.Base,
            outlineColor,
            outlineColor,
            outlineColor
          ),
        BoxShadows = TeachingTipInternals.emptyShadows,
        BackgroundColor = p.BackgroundAlt,
        HitTestSelf = true,
        Focusable = true,
        TabStop = false,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Dialog, Name = a11yName)
      )
        .Children([| headerRow :> Blob |])

    if props.LightDismiss then
      panel.OnKeyDown <-
        fun e ->
          if e.Key = Key.Escape && e.Modifiers = KeyModifiers.None then
            closeAction()
            true
          else
            false

    match args.Translate, args.Opacity with
    | ValueSome translate, ValueSome opacity ->
      panel.Animated <- AnimatedStyle(Translate = translate, Opacity = opacity)
    | ValueSome translate, ValueNone ->
      panel.Animated <- AnimatedStyle(Translate = translate)
    | ValueNone, ValueSome opacity ->
      panel.Animated <- AnimatedStyle(Opacity = opacity)
    | ValueNone, ValueNone -> ()

    props.Body
    |> ValueOption.iter(fun bodyText ->
      if not(String.IsNullOrWhiteSpace bodyText) then
        panel.Add(
          Text(
            Content = bodyText,
            Color = p.Foreground,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px(13.0 * theme.TextScaleFactor),
            FontWeight = 400.0,
            LineHeight = 1.4
          )
        ))

    args.ExtraBody
    |> ValueOption.iter(fun buildExtra ->
      let extra = buildExtra()

      if not(isNull extra) then
        panel.Add(extra))

    props.ActionText
    |> ValueOption.iter(fun actionLabel ->
      if not(String.IsNullOrWhiteSpace actionLabel) then
        panel.Add(
          Container(
            FlexDirection = FlexDirection.Row,
            Padding = Edges(Length.Px 4.0, Length.Px 0.0)
          )
            .Children(
              [|
                MetroButton.accent(
                  actionLabel,
                  fun () -> onEvent MetroTeachingTipEvent.ActionInvoked
                )
                :> Blob
              |]
            )
        ))

    panel

  let createSurface
    (props: MetroTeachingTipProps, onEvent: MetroTeachingTipEvent -> unit)
    : Container =
    buildSurfaceCore(
      {
        Props = props
        ExtraBody = ValueNone
        Translate = ValueNone
        Opacity = ValueNone
      },
      onEvent
    )

  let wrapInPortal
    (
      props: MetroTeachingTipProps,
      panel: Container,
      dismissOpt: (unit -> unit) voption
    ) : Blob =
    // A null anchor presents the window-centered tip, as a missing anchor does.
    let anchorOpt =
      props.Anchor |> ValueOption.filter(fun anchor -> not(isNull anchor))

    let portal: Portal =
      match anchorOpt with
      | ValueSome anchor ->
        Portal(
          Key = "metro-teaching-tip-portal",
          Anchor = anchor,
          Placement = MetroFlyout.toPortalPlacement props.Placement,
          ZIndex = 32,
          Padding = Edges(Length.Px 8.0),
          FocusScope = FocusScopeOptions(Modal = false, RestoreFocus = true)
        )
      | ValueNone ->
        Portal(
          Key = "metro-teaching-tip-portal",
          ZIndex = 32,
          Width = Length.Percent 100.0,
          FlexDirection = FlexDirection.Column,
          JustifyContent = JustifyContent.Start,
          AlignItems = AlignItems.Center,
          Padding = Edges(Length.Px 24.0),
          FocusScope = FocusScopeOptions(Modal = false, RestoreFocus = true)
        )

    dismissOpt
    |> ValueOption.iter(fun d ->
      if props.LightDismiss then
        portal.OnDismiss <- Callback<PopupDismissReason>((fun _ -> d())))

    portal.Add(panel)
    portal

  let create
    (props: MetroTeachingTipProps, onEvent: MetroTeachingTipEvent -> unit)
    : Blob =
    if not props.Open then
      Container(
        Display = Display.None,
        Accessibility =
          Accessibility(Role = AccessibilityRole.None, Hidden = true)
      )
    else
      let panel =
        buildSurfaceCore(
          {
            Props = props
            ExtraBody = ValueNone
            Translate = ValueNone
            Opacity = ValueNone
          },
          onEvent
        )

      let dismiss = (fun () -> onEvent MetroTeachingTipEvent.Closed)
      wrapInPortal(props, panel, ValueSome dismiss)

  type TipState = {
    mutable Props: MetroTeachingTipProps
    mutable Theme: MetroTheme
    mutable Presented: bool
    mutable Dismissed: bool
    mutable LastOpen: bool
    mutable LastReducedMotion: bool
    mutable Translate: Anim<Point>
    mutable Opacity: Anim<float>
  }

  let snapOpen(state: TipState) : unit =
    state.Presented <- true
    state.Translate.Snap(TeachingTipInternals.zeroPoint)
    state.Opacity.Snap(1.0)

  let snapClosed(state: TipState) : unit =
    state.Presented <- false
    state.Translate.Snap(TeachingTipInternals.zeroPoint)
    state.Opacity.Snap(0.0)

  let createInternal
    (onEvent: MetroTeachingTipEvent -> unit, extraBody: (unit -> Blob) voption)
    : MetroTeachingTipCell =
    let state: TipState = {
      Props = defaults("", false)
      Theme = Unchecked.defaultof<MetroTheme>
      Presented = false
      Dismissed = false
      LastOpen = false
      LastReducedMotion = false
      Translate = Unchecked.defaultof<Anim<Point>>
      Opacity = Unchecked.defaultof<Anim<float>>
    }

    let mutable self: MetroTeachingTipCell voption = ValueNone
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroTeachingTipEvent> voption =
      ValueNone

    let raiseEvent(ev: MetroTeachingTipEvent) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(ev)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, ev))

    let emit(ev: MetroTeachingTipEvent) =
      match ev with
      | MetroTeachingTipEvent.Closed when state.Dismissed -> ()
      | MetroTeachingTipEvent.Closed ->
        state.Dismissed <- true
        raiseEvent ev
      | _ -> raiseEvent ev

    let dismissAction = (fun () -> emit MetroTeachingTipEvent.Closed)

    let renderCurrent() : Blob =
      if not state.Presented && not state.Props.Open then
        Container(
          Display = Display.None,
          Accessibility =
            Accessibility(Role = AccessibilityRole.None, Hidden = true)
        )
      else
        let panel =
          buildSurfaceCore(
            {
              Props = state.Props
              ExtraBody = extraBody
              Translate = ValueSome state.Translate
              Opacity = ValueSome state.Opacity
            },
            emit
          )

        wrapInPortal(state.Props, panel, ValueSome dismissAction)

    let applyTransition(nextOpen: bool, reducedMotion: bool) : unit =
      if nextOpen <> state.LastOpen then
        state.LastOpen <- nextOpen

        let openSpec =
          MetroMotion.resolveSpec(
            {
              state.Theme with
                  ReducedMotion = reducedMotion
            },
            state.Props.Animation,
            MetroMotion.normal
          )

        let closeSpec =
          MetroMotion.resolveSpec(
            {
              state.Theme with
                  ReducedMotion = reducedMotion
            },
            state.Props.Animation,
            MetroMotion.fast
          )

        if nextOpen then
          let wasClosing = state.Presented
          state.Presented <- true
          state.Dismissed <- false

          if reducedMotion then
            snapOpen state
          elif wasClosing then
            state.Translate.To(TeachingTipInternals.zeroPoint, openSpec)

            state.Opacity.To(1.0, openSpec)
          else
            let fromPt = TeachingTipInternals.slideOffset state.Props.Placement

            state.Translate.Play(
              fromPt,
              TeachingTipInternals.zeroPoint,
              openSpec
            )

            state.Opacity.Play(0.0, 1.0, openSpec)
        else if reducedMotion then
          snapClosed state
        else
          let toPt = TeachingTipInternals.slideOffset state.Props.Placement

          state.Translate.To(toPt, closeSpec)
          state.Opacity.To(0.0, closeSpec)

    let cell = {
      new MetroTeachingTipCell() with
        override _.IsPresented = state.Presented || state.Props.Open
        override _.View = renderCurrent()
        override _.Close() = emit MetroTeachingTipEvent.Closed

        override _.InvokeAction() =
          emit MetroTeachingTipEvent.ActionInvoked

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroTeachingTipEvent>(onEventAction))

          let props = this.Props
          state.Props <- props
          applyTransition(props.Open, state.LastReducedMotion)

        override this.Build() : Blob =
          let props = this.Props
          state.Props <- props
          let theme = Metro.read()
          state.Theme <- theme
          state.LastReducedMotion <- theme.ReducedMotion

          if props.Open && not state.Presented && not state.LastOpen then
            state.LastOpen <- true
            state.Dismissed <- false
            snapOpen state
          elif
            theme.ReducedMotion
            && (state.Translate.IsRunning || state.Opacity.IsRunning)
          then
            if props.Open then snapOpen state else snapClosed state

          renderCurrent()
    }

    state.Translate <- cell.AnimatePoint(TeachingTipInternals.zeroPoint)
    state.Opacity <- cell.AnimateFloat(0.0)

    state.Opacity.add_Completed(
      (fun _ ->
        if not state.Props.Open && state.Presented then
          state.Presented <- false
          self |> ValueOption.iter(fun c -> c.RebuildCell()))
    )

    self <- ValueSome cell
    cell

  let createCell
    (onEvent: MetroTeachingTipEvent -> unit)
    : MetroTeachingTipCell =
    createInternal(onEvent, ValueNone)

  let createCellWithContent
    (onEvent: MetroTeachingTipEvent -> unit, renderContent: unit -> Blob)
    : MetroTeachingTipCell =
    createInternal(onEvent, ValueSome renderContent)

[<Sealed; AbstractClass>]
type MetroTeachingTip =

  static member inline build
    (
      [<InlineIfLambda>] onEvent: MetroTeachingTipEvent -> unit,
      title: string,
      isOpen: bool,
      ?anchor: ElementHandle,
      [<Struct>] ?placement: MetroFlyoutPlacement,
      ?subtitle: string,
      ?body: string,
      ?actionText: string,
      [<Struct>] ?closable: bool,
      [<Struct>] ?lightDismiss: bool,
      ?accessibilityName: string,
      [<Struct>] ?minWidth: float,
      [<Struct>] ?maxWidth: float,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    let d = MetroTeachingTip.defaults(title, isOpen)

    MetroTeachingTip.create(
      {
        d with
            Anchor = Option.toValueOption anchor |> ValueOption.orElse d.Anchor
            Placement = ValueOption.defaultValue d.Placement placement
            Subtitle =
              Option.toValueOption subtitle |> ValueOption.orElse d.Subtitle
            Body = Option.toValueOption body |> ValueOption.orElse d.Body
            ActionText =
              Option.toValueOption actionText |> ValueOption.orElse d.ActionText
            Closable = ValueOption.defaultValue d.Closable closable
            LightDismiss = ValueOption.defaultValue d.LightDismiss lightDismiss
            AccessibilityName =
              Option.toValueOption accessibilityName
              |> ValueOption.orElse d.AccessibilityName
            MinWidth = ValueOption.defaultValue d.MinWidth minWidth
            MaxWidth = ValueOption.defaultValue d.MaxWidth maxWidth
            Animation = ValueOption.defaultValue d.Animation animation
      },
      onEvent
    )

  static member inline buildSurface
    (
      [<InlineIfLambda>] onEvent: MetroTeachingTipEvent -> unit,
      title: string,
      isOpen: bool,
      ?anchor: ElementHandle,
      [<Struct>] ?placement: MetroFlyoutPlacement,
      ?subtitle: string,
      ?body: string,
      ?actionText: string,
      [<Struct>] ?closable: bool,
      [<Struct>] ?lightDismiss: bool,
      ?accessibilityName: string,
      [<Struct>] ?minWidth: float,
      [<Struct>] ?maxWidth: float,
      [<Struct>] ?animation: MetroAnimation
    ) : Container =
    let d = MetroTeachingTip.defaults(title, isOpen)

    MetroTeachingTip.createSurface(
      {
        d with
            Anchor = Option.toValueOption anchor |> ValueOption.orElse d.Anchor
            Placement = ValueOption.defaultValue d.Placement placement
            Subtitle =
              Option.toValueOption subtitle |> ValueOption.orElse d.Subtitle
            Body = Option.toValueOption body |> ValueOption.orElse d.Body
            ActionText =
              Option.toValueOption actionText |> ValueOption.orElse d.ActionText
            Closable = ValueOption.defaultValue d.Closable closable
            LightDismiss = ValueOption.defaultValue d.LightDismiss lightDismiss
            AccessibilityName =
              Option.toValueOption accessibilityName
              |> ValueOption.orElse d.AccessibilityName
            MinWidth = ValueOption.defaultValue d.MinWidth minWidth
            MaxWidth = ValueOption.defaultValue d.MaxWidth maxWidth
            Animation = ValueOption.defaultValue d.Animation animation
      },
      onEvent
    )
