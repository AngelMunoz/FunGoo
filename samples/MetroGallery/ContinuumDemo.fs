module MetroGallery.ContinuumDemo

open Goo
open FunGoo.Children
open FunGoo.Metro

module DemoConverters =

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

/// The demo cell. It owns the paint animations of the flight.
[<AbstractClass>]
type ContinuumCell() =
  inherit Cell()

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, ignore, DemoConverters.pointConverter)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, ignore, DemoConverters.floatConverter)

/// State of the demo. One mutable field per concern.
type DemoState = {
  mutable Status: string
  // Slots for the two animation values. `create` fills them after the cell
  // exists.
  mutable Translate: Anim<Point>
  mutable Opacity: Anim<float>
}

let playEnter(state: DemoState, theme: MetroTheme) : unit =
  Continuum.playEnter {
    Theme = theme
    Translate = state.Translate
    Opacity = state.Opacity
    Delta = Continuum.defaultEnterDelta
  }

  state.Status <- "Entered (130 px, -70 px -> 0, 0)"

let playExit(state: DemoState, theme: MetroTheme) : unit =
  Continuum.playExit {
    Theme = theme
    Translate = state.Translate
    Opacity = state.Opacity
    Delta = Continuum.defaultExitDelta
  }

  state.Status <- "Exited (0, 0 -> 225 px, 73 px)"

let reset(state: DemoState) : unit =
  state.Translate.Snap(Point(X = 0.0, Y = 0.0))
  state.Opacity.Snap(1.0)
  state.Status <- "Reset"

/// The target of the flight. The two animation values move and fade it.
let flightTarget(state: DemoState, theme: MetroTheme) : Blob =
  Container(
    Width = Length.Px 260.0,
    Padding = Edges(Length.Px 16.0),
    BackgroundColor = theme.Accent.Base,
    Color = theme.Accent.OnAccent,
    BorderRadius = Length.Px 0.0,
    BoxShadows = Array.empty,
    Animated =
      AnimatedStyle(Translate = state.Translate, Opacity = state.Opacity)
  )
    .Children(
      MetroText.build(
        "Shared Element",
        MetroTextRole.Subtitle,
        tone = MetroTextTone.OnAccent
      ),
      MetroText.build(
        "Continuum exponential ease-out",
        MetroTextRole.Caption,
        tone = MetroTextTone.OnAccent
      )
    )

let view(state: DemoState) : Blob =
  let theme = Metro.read()

  Container(FlexDirection = FlexDirection.Column, Gap = Length.Px 12.0)
    .Children(
      MetroText.header "continuum flight",
      MetroText.secondary state.Status,
      Container(FlexDirection = FlexDirection.Row, Gap = Length.Px 8.0)
        .Children(
          MetroTilt.mount(
            "continuum-enter",
            MetroButton.accent("Play Enter", fun () -> playEnter(state, theme))
          ),
          MetroTilt.mount(
            "continuum-exit",
            MetroButton.standard("Play Exit", fun () -> playExit(state, theme))
          ),
          MetroTilt.mount(
            "continuum-reset",
            MetroButton.subtle("Reset", fun () -> reset state)
          )
        ),
      Container(
        Height = Length.Px 104.0,
        AlignItems = AlignItems.Center,
        Overflow = Overflow.Hidden
      )
        .Children(flightTarget(state, theme))
    )

/// Creates the demo. The demo owns its two animation values and its status
/// text. The owner rule rebuilds the demo after each button click.
let create() : Cell =
  let state: DemoState = {
    Status = "Ready"
    Translate = Unchecked.defaultof<Anim<Point>>
    Opacity = Unchecked.defaultof<Anim<float>>
  }

  let cell = {
    new ContinuumCell() with
      override _.Build() : Blob = view state
  }

  // The cell exists now: Goo ties each animation to it.
  state.Translate <- cell.AnimatePoint(Point(X = 0.0, Y = 0.0))
  state.Opacity <- cell.AnimateFloat(1.0)
  cell
