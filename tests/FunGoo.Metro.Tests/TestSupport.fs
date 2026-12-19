module FunGoo.Metro.Tests.TestSupport

open System
open Goo
open Goo.Embedding
open FunGoo.Metro.Tests.TestHost

/// State of a capture cell. One mutable field per concern.
type CaptureState = {
  /// The tree of the last build. Null before the first build.
  mutable Captured: Blob
  /// The number of builds.
  mutable Builds: int
  /// The action that the next build runs first, when there is one.
  mutable DuringBuild: (unit -> unit) voption
}

/// The request of <c>CaptureCell.DuringBuild</c>.
type DuringBuildRequest = {
  Host: EmbeddedWindowHost
  Action: unit -> unit
}

module private CaptureConverters =

  let floatConverter =
    MotionConverter<float>(
      1,
      Action<float, float[]>(fun value arr -> arr[0] <- value),
      Func<float[], float>(fun arr -> arr[0])
    )

  let pointConverter =
    MotionConverter<Point>(
      2,
      Action<Point, float[]>(fun p arr ->
        arr[0] <- p.X
        arr[1] <- p.Y),
      Func<float[], Point>(fun arr -> Point(X = arr[0], Y = arr[1]))
    )

/// Root cell for headless tests. <c>Build</c> runs a function inside the
/// real window build pass and keeps the returned tree in <c>Captured</c>.
/// The type holds the members that the tests read.
/// <c>CaptureCell.create</c> makes the cell.
[<AbstractClass>]
type CaptureCell() =
  inherit Cell()

  /// The tree of the last build. Null before the first build.
  abstract Captured: Blob

  /// The number of builds.
  abstract Builds: int

  /// Paint-bound translation owned by this cell, for view builders that take
  /// an <c>Anim</c>. Goo requires a paint animation to belong to the window of
  /// the element, so the owner cell must be mounted in the same window.
  abstract Track: Anim<Point>

  /// Paint-bound scalar animation at rest value 1.0, for a scale slot.
  abstract Scale: Anim<float>

  /// Paint-bound scalar animation at rest value 1.0, for an opacity slot.
  abstract Alpha: Anim<float>

  /// Runs one rebuild of this cell.
  member this.RebuildCell() = this.Rebuild()

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(
      initial,
      Action<Point>(ignore),
      CaptureConverters.pointConverter
    )

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(
      initial,
      Action<float>(ignore),
      CaptureConverters.floatConverter
    )

  /// Runs <c>action</c> inside the next Build of this cell, where Metro theme
  /// reads and cell view builders are valid, then renders one frame.
  abstract DuringBuild:
    host: EmbeddedWindowHost * action: (unit -> unit) -> unit

[<RequireQualifiedAccess>]
module CaptureCell =

  /// A new state for one cell. Each cell has its own record.
  let initial() : CaptureState = {
    Captured = Unchecked.defaultof<Blob>
    Builds = 0
    DuringBuild = ValueNone
  }

  /// Builds the tree. The action of a pending <c>DuringBuild</c> runs first.
  let buildTree(state: CaptureState, buildFn: unit -> Blob) : Blob =
    state.Builds <- state.Builds + 1

    state.DuringBuild
    |> ValueOption.iter(fun action ->
      state.DuringBuild <- ValueNone
      action())

    let tree = buildFn()
    state.Captured <- tree
    tree

  /// Requests one build that runs the action of the request first.
  let requestDuringBuild
    (cell: CaptureCell, state: CaptureState, request: DuringBuildRequest)
    : unit =
    state.DuringBuild <- ValueSome request.Action
    cell.RebuildCell()
    request.Host.RenderFrame(TimeSpan.FromSeconds 0.016)

  let create(buildFn: unit -> Blob) : CaptureCell =
    let state = initial()

    // Slots for the three animation values. The cell exists after the object
    // expression, and Goo ties each animation to the cell.
    let mutable track = Unchecked.defaultof<Anim<Point>>
    let mutable scale = Unchecked.defaultof<Anim<float>>
    let mutable alpha = Unchecked.defaultof<Anim<float>>

    let cell = {
      new CaptureCell() with
        override _.Captured = state.Captured
        override _.Builds = state.Builds
        override _.Track = track
        override _.Scale = scale
        override _.Alpha = alpha

        override this.DuringBuild(host, action) =
          requestDuringBuild(this, state, { Host = host; Action = action })

        override _.Build() : Blob = buildTree(state, buildFn)
    }

    track <- cell.AnimatePoint(Point(X = 0.0, Y = 0.0))
    scale <- cell.AnimateFloat(1.0)
    alpha <- cell.AnimateFloat(1.0)
    cell

/// A cell with a window timer, for a check of the owner rule of a timer
/// action. The type holds the members that the tests read.
/// `TimerProbeCell.create` makes the cell.
[<AbstractClass>]
type TimerProbeCell() =
  inherit Cell()

  /// The number of builds.
  abstract Builds: int

  /// The number of runs of the timer action.
  abstract Actions: int

  /// Starts the timer of the probe. The action only counts its runs: it has
  /// no `Rebuild()` call.
  abstract Start: intervalMs: float -> unit

[<RequireQualifiedAccess>]
module TimerProbeCell =

  /// State of the probe. One mutable field per concern.
  type private ProbeState = {
    mutable Builds: int
    mutable Actions: int
  }

  /// Creates the probe. Each build makes an empty Container.
  let create() : TimerProbeCell =
    let state: ProbeState = { Builds = 0; Actions = 0 }

    {
      new TimerProbeCell() with
        override _.Builds = state.Builds
        override _.Actions = state.Actions

        override this.Start(intervalMs) =
          // `Every` is a protected member of the cell, and F# does not permit
          // a call to it from a lambda of an object expression (FS0491).
          this.Every(
            TimeSpan.FromMilliseconds intervalMs,
            Action(fun () -> state.Actions <- state.Actions + 1)
          )
          |> ignore

        override _.Build() : Blob =
          state.Builds <- state.Builds + 1
          Container()
    }

/// Number of children of a Container or a Button. Other Blob types return 0.
let childCount(blob: Blob) : int =
  match blob with
  | :? Container as container -> container.Children.Count
  | :? Button as button -> button.Children.Count
  | _ -> 0

/// Child at <c>index</c> of a Container or a Button.
let childAt(blob: Blob, index: int) : Blob =
  match blob with
  | :? Container as container -> container.Children[index]
  | :? Button as button -> button.Children[index]
  | other ->
    failwith
      $"Blob of type {other.GetType().Name} has no child at index {index}."

/// Depth-first search of the Container and Button children for a keyed element.
let rec findBlobByKey(root: Blob, key: string) : Blob voption =
  if not(isNull root) && root.Key = key then
    ValueSome root
  else
    let count = childCount root
    let mutable found = ValueNone
    let mutable index = 0

    while index < count && found.IsNone do
      found <- findBlobByKey(childAt(root, index), key)
      index <- index + 1

    found

/// Returns the keyed element, or fails with a message.
let requireBlobByKey(root: Blob, key: string) : Blob =
  match findBlobByKey(root, key) with
  | ValueSome blob -> blob
  | ValueNone -> failwith $"Expected an element with key '{key}'."

/// Sets one property of a boxed event struct through reflection. Goo 0.33
/// keeps the event property setters non-public.
let private setEventProperty(target: obj, name: string, value: obj) : unit =
  target
    .GetType()
    .GetProperty(name)
    .GetSetMethod(true)
    .Invoke(target, [| value |])
  |> ignore

/// A key event for <c>key</c> with no modifier.
let keyEvent(key: Key) : KeyEvent =
  let boxed = box(KeyEvent())
  setEventProperty(boxed, "Key", box key)
  setEventProperty(boxed, "Modifiers", box KeyModifiers.None)
  unbox<KeyEvent> boxed

/// A primary pointer event at (<c>x</c>, <c>y</c>).
let pointerEvent(x: float, y: float) : PointerEvent =
  let boxed = box(PointerEvent())
  setEventProperty(boxed, "IsPrimary", box true)
  setEventProperty(boxed, "Position", box(Point(X = x, Y = y)))
  unbox<PointerEvent> boxed

/// A wheel event with delta (<c>dx</c>, <c>dy</c>).
let wheelEvent(dx: float, dy: float) : WheelEvent =
  let boxed = box(WheelEvent())
  setEventProperty(boxed, "Delta", box(Point(X = dx, Y = dy)))
  unbox<WheelEvent> boxed

/// A pointer event with button <c>button</c> at window (<c>x</c>, <c>y</c>).
let pointerEventWithButton
  (button: PointerButton, x: float, y: float)
  : PointerEvent =
  let boxed = box(PointerEvent())
  setEventProperty(boxed, "Button", box button)
  setEventProperty(boxed, "WindowPosition", box(Point(X = x, Y = y)))
  unbox<PointerEvent> boxed

/// Presses <c>key</c> with no modifier on <c>element</c> through its
/// <c>OnKeyDown</c> handler. Fails when the element has no handler.
let pressKey(element: Element, key: Key) : bool =
  if isNull element.OnKeyDown then
    failwith $"Element has no OnKeyDown handler for key '{key}'."

  element.OnKeyDown.Invoke(keyEvent(key))

/// Compares two lists with F# structural equality. xunit <c>Assert.Equal</c>
/// has ambiguous overloads for lists.
let assertListEqual(expected: 'T list, actual: 'T list) : unit =
  if expected <> actual then
    failwith $"Expected {expected}, got {actual}."

/// Dark Metro configuration for test windows.
let darkConfig: FunGoo.Metro.MetroConfig = {
  FunGoo.Metro.MetroConfig.defaultConfig with
      Mode = FunGoo.Metro.MetroMode.Dark
      Accent = FunGoo.Metro.MetroAccentKind.Blue
}

/// A control mounted in a headless Metro window. A behavior test drives the
/// control through its public callbacks and reads its public tree.
type BehaviorHost = {
  /// The headless host. Renders the frames.
  Host: EmbeddedWindowHost
  /// The root cell that holds the control.
  Root: CaptureCell
  /// The window of the host.
  Window: Window
}

/// Tools of a behavior test. A behavior test uses the public API only: it
/// sends events through the public callbacks, then reads the public tree, the
/// geometry of a public handle, and the events of the control. It reads no
/// animation value, no style entry, and no retained node.
[<RequireQualifiedAccess>]
module Behavior =

  /// Mounts <c>build</c> as the root cell of a dark Metro window of
  /// <c>width</c> by <c>height</c> pixels, then renders two frames.
  let mount(width: int, height: int, build: unit -> Blob) : BehaviorHost =
    let host = createHost(width, height)
    let root = CaptureCell.create build
    let window = Window(Root = root)
    FunGoo.Metro.Metro.attach(window, darkConfig)
    window.Attach(host) |> ignore
    pumpFrames(host, 2)

    {
      Host = host
      Root = root
      Window = window
    }

  /// Runs <c>action</c> inside the next build, where a cell <c>View</c> and
  /// the Metro theme are valid, and returns its result.
  let inBuild(host: BehaviorHost, action: unit -> 'a) : 'a =
    let mutable result = ValueNone

    host.Root.DuringBuild(host.Host, fun () -> result <- ValueSome(action()))

    match result with
    | ValueSome value -> value
    | ValueNone -> failwith "The build did not run the action."

  /// Runs <c>action</c>, then renders two frames, so a callback that
  /// requests a rebuild of the host cell completes.
  let act(host: BehaviorHost, action: unit -> unit) : unit =
    action()
    pumpFrames(host.Host, 2)

  /// Rebuilds the root cell, then renders one frame.
  let rebuild(host: BehaviorHost) : unit =
    host.Root.RebuildCell()
    pumpFrames(host.Host, 1)
