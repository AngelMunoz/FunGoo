namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroDialogCommand = {
  Id: string
  Label: string
  IsPrimary: bool
}

[<Struct; NoComparison>]
type MetroMessageDialogResult =
  | CommandInvoked of id: string
  | Dismissed

[<Struct; NoComparison>]
type MetroMessageDialogProps = {
  Open: bool
  Title: string voption
  Message: string
  Commands: MetroDialogCommand array
  Dismissible: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

[<Struct; NoComparison>]
type DialogRenderArgs = {
  Props: MetroMessageDialogProps
  Scale: Anim<float> voption
  Backdrop: Anim<float> voption
}

module MsgDialogConverters =

  let floatConverter =
    MotionConverter<float>(
      1,
      (fun value arr -> arr[0] <- value),
      fun arr -> arr[0]
    )

[<AbstractClass>]
type MetroMessageDialogCell() =
  inherit Cell<MetroMessageDialogProps>()

  abstract IsVisible: bool

  abstract View: Blob

  abstract Handle: result: MetroMessageDialogResult -> unit

  // Gives one dialog result to the host cell.
  member this.Raise
    (
      callback: MetroMessageDialogResult -> unit,
      result: MetroMessageDialogResult
    ) =
    callback(result)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), MsgDialogConverters.floatConverter)

  member this.RebuildCell() = this.Rebuild()

module MessageDialogInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0

  let defaultCommands = [|
    {
      Id = "ok"
      Label = "OK"
      IsPrimary = true
    }
  |]

  let resolveCommands
    (commands: MetroDialogCommand array)
    : MetroDialogCommand array =
    if isNull commands || commands.Length = 0 then
      defaultCommands
    elif commands.Length <= 3 then
      commands
    else
      Array.sub commands 0 3

  let buildContent
    (args: DialogRenderArgs, onResult: MetroMessageDialogResult -> unit)
    : struct (Blob * Blob) =
    let props = args.Props
    let theme = Metro.read()
    let p = theme.Palette
    let commands = resolveCommands props.Commands
    let msg = if isNull props.Message then "" else props.Message

    let accName =
      props.AccessibilityName
      |> ValueOption.orElse props.Title
      |> ValueOption.defaultValue "Message dialog"

    let footer =
      Container(
        FlexDirection = FlexDirection.Row,
        JustifyContent = JustifyContent.End,
        AlignItems = AlignItems.Center,
        Gap = Length.Px 12.0,
        Width = Length.Percent 100.0
      )

    for i = 0 to commands.Length - 1 do
      let cmd = commands[i]
      let cmdId = cmd.Id

      let btnProps = {
        MetroButton.defaults cmd.Label with
            Variant =
              if cmd.IsPrimary then
                MetroButtonVariant.Accent
              else
                MetroButtonVariant.Standard
            MinWidth = ValueSome 96.0
      }

      let btn =
        MetroButton.create(
          btnProps,
          (fun () -> onResult(MetroMessageDialogResult.CommandInvoked cmdId))
        )

      btn.Key <- $"msg-dialog-cmd-{cmdId}"
      footer.Add(btn)

    let inner =
      Container(
        FlexDirection = FlexDirection.Column,
        Width = Length.Percent 100.0,
        MaxWidth = Length.Px 560.0,
        Gap = Length.Px 16.0
      )

    props.Title
    |> ValueOption.iter(fun title ->
      if not(String.IsNullOrWhiteSpace title) then
        inner.Add(MetroText.subheader title))

    inner.Add(MetroText.body msg)
    inner.Add(footer)

    let band =
      Container(
        Key = "msg-dialog-band",
        Width = Length.Percent 100.0,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.Center,
        Padding = Edges(Length.Px 24.0, Length.Px 32.0),
        BorderRadius = zeroRadius,
        BorderWidth =
          Edges(Length.Px 2.0, Length.Px 0.0, Length.Px 2.0, Length.Px 0.0),
        BorderColor =
          Edges<Color>(
            (if theme.HighContrast then
               p.Foreground
             else
               theme.Accent.Base),
            Color.Transparent,
            (if theme.HighContrast then
               p.Foreground
             else
               theme.Accent.Base),
            Color.Transparent
          ),
        BoxShadows = emptyShadows,
        BackgroundColor = p.Background,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.Dialog,
            Name = accName,
            Modal = Nullable true
          )
      )
        .Children([| inner :> Blob |])

    args.Scale
    |> ValueOption.iter(fun s -> band.Animated <- AnimatedStyle(Scale = s))

    let primaryCmd =
      commands
      |> Array.tryFind(fun c -> c.IsPrimary)
      |> Option.defaultValue commands[0]

    let enterAction =
      (fun () ->
        onResult(MetroMessageDialogResult.CommandInvoked primaryCmd.Id))

    band.OnKeyDown <-
      fun e ->
        if e.Key = Key.Enter && e.Modifiers = KeyModifiers.None then
          enterAction()
          true
        else
          false

    let scrim =
      if theme.IsDark then
        Color.Black.WithAlpha(0.65)
      else
        Color.Black.WithAlpha(0.45)

    let backdrop =
      Container(
        Key = "msg-dialog-backdrop",
        Position = PositionType.Absolute,
        Inset = Length.Px 0.0,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        BackgroundColor = scrim
      )

    if props.Dismissible then
      backdrop.OnPointerDown <-
        Callback<PointerEvent>(
          (fun _ -> onResult MetroMessageDialogResult.Dismissed)
        )

    args.Backdrop
    |> ValueOption.iter(fun b ->
      backdrop.Animated <- AnimatedStyle(Opacity = b))

    struct (backdrop, band)

  let buildPortal
    (args: DialogRenderArgs, onResult: MetroMessageDialogResult -> unit)
    : Blob =
    let props = args.Props
    let struct (backdrop, band) = buildContent(args, onResult)

    let portal =
      Portal(
        Key = "msg-dialog-portal",
        FocusScope = FocusScopeOptions(Modal = true, RestoreFocus = true),
        Scrim = Nullable Color.Transparent,
        ZIndex = 50,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        FlexDirection = FlexDirection.Column,
        JustifyContent = JustifyContent.Center,
        AlignItems = AlignItems.Stretch
      )

    if props.Dismissible then
      portal.OnDismiss <-
        Callback<PopupDismissReason>(
          (fun _ -> onResult MetroMessageDialogResult.Dismissed)
        )

    portal.Add(backdrop)
    portal.Add(band)
    portal

[<RequireQualifiedAccess>]
module MetroMessageDialog =

  let primaryCommand(id: string, label: string) : MetroDialogCommand = {
    Id = id
    Label = label
    IsPrimary = true
  }

  let command(id: string, label: string) : MetroDialogCommand = {
    Id = id
    Label = label
    IsPrimary = false
  }

  let defaults
    (title: string voption, message: string, isOpen: bool)
    : MetroMessageDialogProps = {
    Open = isOpen
    Title = title
    Message = message
    Commands = MessageDialogInternals.defaultCommands
    Dismissible = true
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let create
    (props: MetroMessageDialogProps, onResult: MetroMessageDialogResult -> unit)
    : Blob =
    if not props.Open then
      Container(Key = "msg-dialog-closed", Display = Display.None)
    else
      MessageDialogInternals.buildPortal(
        {
          Props = props
          Scale = ValueNone
          Backdrop = ValueNone
        },
        onResult
      )

  type DialogState = {
    mutable Props: MetroMessageDialogProps
    mutable Theme: MetroTheme
    mutable LastOpen: bool voption
    mutable Closing: bool
    mutable Requested: bool
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable Scale: Anim<float>
    mutable Backdrop: Anim<float>
  }

  type DialogContext = {
    State: DialogState
    Raise: MetroMessageDialogResult -> unit
  }

  let initialState() : DialogState = {
    Props = defaults(ValueNone, "", false)
    Theme = Unchecked.defaultof<MetroTheme>
    LastOpen = ValueNone
    Closing = false
    Requested = false
    LastReducedMotion = false
    ScopedReducedMotion = false
    Scale = Unchecked.defaultof<Anim<float>>
    Backdrop = Unchecked.defaultof<Anim<float>>
  }

  let snapOpen(state: DialogState) : unit =
    state.Closing <- false
    state.Scale.Snap(1.0)
    state.Backdrop.Snap(1.0)

  let snapClosed(state: DialogState) : unit =
    state.Closing <- false
    state.Scale.Snap(0.95)
    state.Backdrop.Snap(0.0)

  let isVisible(state: DialogState) : bool = state.Props.Open || state.Closing

  let view(ctx: DialogContext) : Blob =
    let state = ctx.State

    if not(isVisible state) then
      Container(Key = "msg-dialog-closed", Display = Display.None)
    else
      MessageDialogInternals.buildPortal(
        {
          Props = state.Props
          Scale = ValueSome state.Scale
          Backdrop = ValueSome state.Backdrop
        },
        fun result -> ctx.Raise(result)
      )

  let inputChanged
    (
      ctx: DialogContext,
      input: MetroMessageDialogProps,
      hostReduced: bool voption
    ) : unit =
    let state = ctx.State
    state.Props <- input
    state.Requested <- false

    let reduced =
      state.ScopedReducedMotion
      || ValueOption.defaultValue state.LastReducedMotion hostReduced

    let spec =
      MetroMotion.resolveSpec(
        {
          state.Theme with
              ReducedMotion = reduced
        },
        input.Animation,
        MetroContentDialog.transitionSpec
      )

    let changed =
      state.LastOpen
      |> ValueOption.map(fun prev -> prev <> input.Open)
      |> ValueOption.defaultValue false

    if changed then
      if input.Open then
        let wasClosing = state.Closing
        state.Closing <- false

        if reduced then
          snapOpen state
        elif wasClosing then
          // A reopen during the close animation continues from the current
          // value; Play would snap to the start of the fade.
          state.Scale.To(1.0, spec)
          state.Backdrop.To(1.0, spec)
        else
          state.Scale.Play(0.95, 1.0, spec)
          state.Backdrop.Play(0.0, 1.0, spec)
      elif reduced then
        snapClosed state
      else
        state.Closing <- true
        state.Scale.To(0.95, spec)
        state.Backdrop.To(0.0, spec)
    elif state.LastOpen.IsNone then
      if input.Open then snapOpen state else snapClosed state

    state.LastOpen <- ValueSome input.Open

  let buildCell
    (
      ctx: DialogContext,
      input: MetroMessageDialogProps,
      hostReduced: bool voption
    ) : Blob =
    let state = ctx.State
    state.Props <- input
    let theme = Metro.read()
    state.Theme <- theme
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    if theme.ReducedMotion then
      if input.Open then snapOpen state else snapClosed state
    elif state.LastOpen.IsNone then
      inputChanged(ctx, input, hostReduced)

    view ctx

  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  let createCell
    (onResult: MetroMessageDialogResult -> unit)
    : MetroMessageDialogCell =
    let state = initialState()
    let mutable self: MetroMessageDialogCell voption = ValueNone
    let onResultAction = onResult

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroMessageDialogResult> voption =
      ValueNone

    let raiseResult(result: MetroMessageDialogResult) =
      if not state.Closing && not state.Requested then
        state.Requested <- true

        match hostCallback with
        | ValueSome callback -> callback.Invoke(result)
        | ValueNone ->
          self
          |> ValueOption.iter(fun cell -> cell.Raise(onResultAction, result))

    let raise = raiseResult

    let context: DialogContext = { State = state; Raise = raise }

    let cell = {
      new MetroMessageDialogCell() with
        override _.IsVisible = isVisible state

        override _.View = view context
        override _.Handle(result) = raiseResult result

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroMessageDialogResult>(onResultAction))

          let input = this.Props
          inputChanged(context, input, reducedMotionOf this.Host)

        override this.Build() : Blob =
          let input = this.Props
          buildCell(context, input, reducedMotionOf this.Host)
    }

    state.Scale <- cell.AnimateFloat(0.95)
    state.Backdrop <- cell.AnimateFloat(0.0)

    state.Backdrop.add_Completed(
      (fun _ ->
        if not state.Props.Open && state.Closing then
          state.Closing <- false
          cell.RebuildCell())
    )

    self <- ValueSome cell
    cell


[<Sealed; AbstractClass>]
type MetroMessageDialog =
  static member inline build
    (
      [<InlineIfLambda>] onResult: MetroMessageDialogResult -> unit,
      message: string,
      isOpen: bool,
      ?commands: MetroDialogCommand array,
      [<Struct>] ?dismissible: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation,
      ?title: string
    ) : Blob =
    let baseProps = MetroMessageDialog.defaults(ValueNone, message, isOpen)

    let props = {
      baseProps with
          Title = title |> Option.toValueOption
          Commands = Option.defaultValue baseProps.Commands commands
          Dismissible = ValueOption.defaultValue true dismissible
          AccessibilityName = accessibilityName |> Option.toValueOption
          Animation = ValueOption.defaultValue MetroAnimation.Default animation
    }

    MetroMessageDialog.create(props, onResult)

  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onResult: MetroMessageDialogResult -> unit,
      message: string,
      isOpen: bool,
      ?commands: MetroDialogCommand array,
      [<Struct>] ?dismissible: bool,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation,
      ?title: string
    ) : Blob =
    let baseProps = MetroMessageDialog.defaults(ValueNone, message, isOpen)

    let props = {
      baseProps with
          Title = title |> Option.toValueOption
          Commands = Option.defaultValue baseProps.Commands commands
          Dismissible = ValueOption.defaultValue true dismissible
          AccessibilityName = accessibilityName |> Option.toValueOption
          Animation = ValueOption.defaultValue MetroAnimation.Default animation
    }

    Cell.Mount<MetroMessageDialogProps, MetroMessageDialogCell>(
      props,
      factory = (fun () -> MetroMessageDialog.createCell(onResult)),
      key = key
    )
