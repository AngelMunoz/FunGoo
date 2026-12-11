module MetroGallery.StaggerDemo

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

/// The demo cell. It owns the paint animations of the rows.
[<AbstractClass>]
type StaggerCell() =
  inherit Cell()

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, ignore, DemoConverters.pointConverter)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, ignore, DemoConverters.floatConverter)

module Content =

  let labels = [|
    "01  Typography-first hierarchy"
    "02  Content over chrome"
    "03  Sub-linear entrance stagger"
    "04  Direct paint-bound motion"
    "05  Zero-radius sharp geometry"
  |]

/// State of the demo. One mutable field per concern.
type DemoState = {
  // Slots for the animation values, one pair for each label. `create` fills
  // them after the cell exists.
  mutable Translates: Anim<Point> array
  mutable Opacities: Anim<float> array
}

/// Plays the entrance of each row again. The delay of a row grows with its
/// index. Under reduced motion, each row snaps to its rest.
let replay(state: DemoState, theme: MetroTheme) : unit =
  for i = 0 to Content.labels.Length - 1 do
    if theme.ReducedMotion then
      state.Translates[i].Snap(Point(X = 0.0, Y = 0.0))
      state.Opacities[i].Snap(1.0)
    else
      let spec = MetroMotion.staggered(i, MetroMotion.normal)

      state.Translates[i]
        .Play(Point(X = 40.0, Y = 0.0), Point(X = 0.0, Y = 0.0), spec)

      state.Opacities[i].Play(0.0, 1.0, spec)

/// One row of the stagger: the label and its delay.
let row(state: DemoState, index: int) : Blob =
  let delayMs = MetroMotion.staggerDelayMs index
  let theme = Metro.read()

  Container(
    Key = $"stagger-{index}",
    FlexDirection = FlexDirection.Row,
    AlignItems = AlignItems.Center,
    JustifyContent = JustifyContent.SpaceBetween,
    Padding = Edges(Length.Px 10.0, Length.Px 14.0),
    BackgroundColor = theme.Palette.BackgroundAlt,
    BorderWidth =
      Edges(Length.Px 0.0, Length.Px 0.0, Length.Px 0.0, Length.Px 4.0),
    BorderColor = Edges<Color>(theme.Accent.Base),
    Animated =
      AnimatedStyle(
        Translate = state.Translates[index],
        Opacity = state.Opacities[index]
      )
  )
    .Children(
      MetroText.body Content.labels[index],
      MetroText.caption $"+{int delayMs} ms"
    )

let view(state: DemoState) : Blob =
  let theme = Metro.read()

  let list =
    Container(FlexDirection = FlexDirection.Column, Gap = Length.Px 8.0)

  for i = 0 to Content.labels.Length - 1 do
    list.Add(row(state, i))

  Container(FlexDirection = FlexDirection.Column, Gap = Length.Px 12.0)
    .Children(
      MetroText.header "staggered entrance",
      Container(FlexDirection = FlexDirection.Row)
        .Children(
          MetroTilt.mount(
            "stagger-replay",
            MetroButton.standard(
              "Replay Stagger",
              fun () -> replay(state, theme)
            )
          )
        ),
      list
    )

/// Creates the demo. The demo owns one pair of animation values for each row.
/// The owner rule rebuilds the demo after each button click.
let create() : Cell =
  let state: DemoState = {
    Translates = Array.empty
    Opacities = Array.empty
  }

  let cell = {
    new StaggerCell() with
      override _.Build() : Blob = view state
  }

  // The cell exists now: Goo ties each animation to it.
  state.Translates <-
    Array.init Content.labels.Length (fun _ ->
      cell.AnimatePoint(Point(X = 0.0, Y = 0.0)))

  state.Opacities <-
    Array.init Content.labels.Length (fun _ -> cell.AnimateFloat(1.0))

  cell
