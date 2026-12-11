namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroHubSection = {
  Id: string
  Header: string
  Width: float
}

[<Struct; NoComparison>]
type MetroHubInput = {
  Title: string
  Sections: MetroHubSection array
  ParallaxFactor: float
  SectionGap: float
  AccessibilityName: string voption
}

module HubInternals =

  let zeroPoint = Point(X = 0.0, Y = 0.0)

  let resolveParallax(factor: float) : float =
    if Double.IsFinite factor && factor >= 0.0 then
      factor
    else
      0.35

  let resolveGap(gap: float) : float =
    if Double.IsFinite gap && gap >= 0.0 then gap else 32.0

  let resolveSectionWidth(width: float) : float =
    if Double.IsFinite width && width > 0.0 then
      width
    else
      320.0

module HubConverters =

  let pointConverter =
    MotionConverter<Point>(
      2,
      (fun p arr ->
        arr[0] <- p.X
        arr[1] <- p.Y),
      fun arr -> Point(X = arr[0], Y = arr[1])
    )

[<AbstractClass>]
type MetroHubCell() =
  inherit Cell<MetroHubInput>()

  abstract ScrollHandle: ElementHandle

  member this.RebuildCell() = this.Rebuild()

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), HubConverters.pointConverter)

[<RequireQualifiedAccess>]
module MetroHub =

  let defaults(title: string, sections: MetroHubSection array) : MetroHubInput = {
    Title = title
    Sections = sections
    ParallaxFactor = 0.35
    SectionGap = 32.0
    AccessibilityName = ValueNone
  }

  /// State of a Hub cell. One mutable field per concern.
  type HubState = {
    mutable ScrollHandle: ElementHandle
    mutable AttachedHost: Window voption
    mutable Subscribed: bool
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable ActiveParallax: float
    // A slot for the animation value. `create` fills it after the cell exists.
    mutable HeaderTranslate: Anim<Point>
  }

  /// The values that the functions of a Hub cell work on.
  type HubContext = {
    State: HubState
    RenderSection: string -> Blob
    /// One delegate for the life of the cell. The handle subscribes to it.
    OnMetricsChanged: ElementMetrics -> unit
    OnWheel: WheelEvent -> unit
  }

  let initialState() : HubState = {
    ScrollHandle = ElementHandle()
    AttachedHost = ValueNone
    Subscribed = false
    LastReducedMotion = false
    ScopedReducedMotion = false
    ActiveParallax = 0.35
    HeaderTranslate = Unchecked.defaultof<Anim<Point>>
  }

  /// <c>true</c> when a scope or the host window asks for reduced motion.
  let isReducedMotion(state: HubState) : bool =
    state.ScopedReducedMotion
    || (state.AttachedHost
        |> ValueOption.map(fun w -> Metro.readWindow(w).ReducedMotion)
        |> ValueOption.defaultValue state.LastReducedMotion)

  /// Pans the section strip sideways on a plain vertical wheel when the
  /// viewport overflows only horizontally. When sections overflow vertically,
  /// the default wheel scroll moves vertically (and Shift+wheel pans
  /// horizontally).
  let wheelPan(state: HubState, e: WheelEvent) : unit =
    let range = state.ScrollHandle.ScrollRange

    if
      range.Y <= 0.0
      && range.X > 0.0
      && not(e.Modifiers.HasFlag KeyModifiers.Shift)
      && abs e.Delta.Y > abs e.Delta.X
    then
      let curX = state.ScrollHandle.ScrollOffset.X
      let nextX = Math.Clamp(curX - e.Delta.Y * 48.0, 0.0, range.X)

      if nextX <> curX then
        state.ScrollHandle.JumpTo(x = Nullable nextX) |> ignore
        e.PreventDefault()

  /// Moves the header against the scroll offset. The animation is
  /// paint-bound, thus the scroll causes no cell rebuild.
  let updateParallax(state: HubState, scrollX: float) : unit =
    if isReducedMotion state then
      state.HeaderTranslate.Snap(HubInternals.zeroPoint)
    else
      let x =
        if Double.IsFinite scrollX then
          -scrollX * state.ActiveParallax
        else
          0.0

      state.HeaderTranslate.Snap(Point(X = x, Y = 0.0))

  let buildTree
    (ctx: HubContext, input: MetroHubInput, theme: MetroTheme)
    : Blob =
    let titleText = if isNull input.Title then "" else input.Title

    let sections =
      if isNull input.Sections then
        Array.empty
      else
        input.Sections

    let sectionGap = HubInternals.resolveGap input.SectionGap

    let accName = input.AccessibilityName |> ValueOption.defaultValue titleText

    let headerLayer =
      Container(
        FlexDirection = FlexDirection.Row,
        FlexShrink = 0.0,
        Width = Length.Percent 100.0,
        Overflow = Overflow.Hidden,
        Padding =
          Edges(Length.Px 0.0, Length.Px 0.0, Length.Px 12.0, Length.Px 0.0)
      )
        .Children(
          [|
            let headerInner =
              Container(FlexShrink = 0.0)
                .Children(
                  MetroText.create {
                    MetroText.defaults(titleText, MetroTextRole.Hero) with
                        Wrap = TextWrap.NoWrap
                  }
                )

            headerInner.Animated <-
              AnimatedStyle(Translate = ctx.State.HeaderTranslate)

            headerInner :> Blob
          |]
        )

    let viewport =
      Container(
        FlexDirection = FlexDirection.Row,
        FlexWrap = FlexWrap.NoWrap,
        AlignItems = AlignItems.Start,
        FlexGrow = 1.0,
        MinHeight = Length.Px 0.0,
        Width = Length.Percent 100.0,
        Gap = Length.Px sectionGap,
        OverflowX = Overflow.Scroll,
        OverflowY = Overflow.Scroll,
        OnWheel = ctx.OnWheel,
        Padding =
          Edges(Length.Px 0.0, Length.Px 0.0, Length.Px 8.0, Length.Px 0.0),
        PaddingEnd = Length.Px 48.0
      )

    viewport.Handle <- ctx.State.ScrollHandle

    for i = 0 to sections.Length - 1 do
      let section = sections[i]
      let secWidth = HubInternals.resolveSectionWidth section.Width
      let secHeader = if isNull section.Header then "" else section.Header

      let sectionNode =
        Container(
          Key = $"hub-section-{section.Id}",
          FlexDirection = FlexDirection.Column,
          FlexShrink = 0.0,
          Width = Length.Px secWidth,
          Gap = Length.Px 12.0
        )
          .Children(MetroText.header secHeader, ctx.RenderSection section.Id)

      viewport.Add(sectionNode)

    Container(
      FlexDirection = FlexDirection.Column,
      FlexGrow = 1.0,
      MinHeight = Length.Px 0.0,
      Width = Length.Percent 100.0,
      Overflow = Overflow.Hidden,
      Accessibility =
        Accessibility(Role = AccessibilityRole.Group, Name = accName)
    )
      .Children(headerLayer, viewport)

  /// Reads the theme and the parallax factor, then builds the tree.
  let build
    (ctx: HubContext, input: MetroHubInput, hostReduced: bool voption)
    : Blob =
    let state = ctx.State
    let theme = Metro.read()
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion
    state.ActiveParallax <- HubInternals.resolveParallax input.ParallaxFactor

    if theme.ReducedMotion then
      state.HeaderTranslate.Snap(HubInternals.zeroPoint)

    buildTree(ctx, input, theme)

  /// The reduced motion preference of the host window. <c>ValueNone</c> when
  /// the cell has no window.
  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  /// The window of a cell as a value option.
  let hostOf(host: Window) : Window voption =
    if isNull host then ValueNone else ValueSome host

  let create(renderSection: string -> Blob) : MetroHubCell =
    let state = initialState()

    let onMetricsChanged =
      fun (metrics: ElementMetrics) ->
        updateParallax(state, metrics.ScrollOffset.X)


    let context: HubContext = {
      State = state
      RenderSection = renderSection
      OnMetricsChanged = onMetricsChanged
      OnWheel = (fun e -> wheelPan(state, e))
    }

    let cell = {
      new MetroHubCell() with
        override _.ScrollHandle = state.ScrollHandle

        override this.Build() : Blob =
          state.AttachedHost <- hostOf this.Host

          if not state.Subscribed then
            state.ScrollHandle.add_MetricsChanged context.OnMetricsChanged
            state.Subscribed <- true

          let input = this.Props
          build(context, input, reducedMotionOf this.Host)
    }

    // The cell exists now: Goo ties the animation to it.
    state.HeaderTranslate <- cell.AnimatePoint(HubInternals.zeroPoint)
    cell



[<Sealed; AbstractClass>]
type MetroHub =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] renderSection: string -> Blob,
      title: string,
      sections: MetroHubSection array,
      [<Struct>] ?parallaxFactor: float,
      [<Struct>] ?sectionGap: float,
      ?accessibilityName: string
    ) : Blob =
    let props = {
      MetroHub.defaults(title, sections) with
          ParallaxFactor = ValueOption.defaultValue 0.35 parallaxFactor
          SectionGap = ValueOption.defaultValue 32.0 sectionGap
          AccessibilityName = accessibilityName |> ValueOption.ofOption
    }

    Cell.Mount<MetroHubInput, MetroHubCell>(
      props,
      factory = (fun () -> MetroHub.create(renderSection)),
      key = key
    )
