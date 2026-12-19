namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroTextBoxProps = {
  Label: string voption
  Value: string
  Placeholder: string voption
  Error: string voption
  Password: bool
  RevealButton: bool
  Disabled: bool
  ReadOnly: bool
  Width: Length voption
}

[<AbstractClass>]
type MetroTextBoxCell() =
  inherit Cell<MetroTextBoxProps>()

[<Struct; NoComparison>]
type MetroTextBoxView = {
  Props: MetroTextBoxProps
  OnChange: string -> unit
  OnSubmit: (string -> unit) voption
  Revealed: bool
  ToggleReveal: (unit -> unit) voption
}

[<RequireQualifiedAccess>]
module MetroTextBox =

  let defaults(value: string) : MetroTextBoxProps = {
    Label = ValueNone
    Value = value
    Placeholder = ValueNone
    Error = ValueNone
    Password = false
    RevealButton = false
    Disabled = false
    ReadOnly = false
    Width = ValueNone
  }

  let emptyShadows: BoxShadow array = Array.empty

  // Icon path data from goo-widgets/assets/material-symbols/outlined
  // (visibility.svg, visibility_off.svg), the D21 source. The vendored
  // MetroIcons set has no visibility names, so the paths live here.
  let visibilityPath =
    "M480-320q75 0 127.5-52.5T660-500q0-75-52.5-127.5T480-680q-75 0-127.5 52.5T300-500q0 75 52.5 127.5T480-320Zm0-72q-45 0-76.5-31.5T372-500q0-45 31.5-76.5T480-608q45 0 76.5 31.5T588-500q0 45-31.5 76.5T480-392Zm0 192q-146 0-266-81.5T40-500q54-137 174-218.5T480-800q146 0 266 81.5T920-500q-54 137-174 218.5T480-200Zm0-300Zm0 220q113 0 207.5-59.5T832-500q-50-101-144.5-160.5T480-720q-113 0-207.5 59.5T128-500q50 101 144.5 160.5T480-280Z"

  let visibilityOffPath =
    "m644-428-58-58q9-47-27-88t-93-32l-58-58q17-8 34.5-12t37.5-4q75 0 127.5 52.5T660-500q0 20-4 37.5T644-428Zm128 126-58-56q38-29 67.5-63.5T832-500q-50-101-143.5-160.5T480-720q-29 0-57 4t-55 12l-62-62q41-17 84-25.5t90-8.5q151 0 269 83.5T920-500q-23 59-60.5 109.5T772-302Zm20 246L624-222q-35 11-70.5 16.5T480-200q-151 0-269-83.5T40-500q21-53 53-98.5t73-81.5L56-792l56-56 736 736-56 56ZM222-624q-29 26-53 57t-41 67q50 101 143.5 160.5T480-280q20 0 39-2.5t39-5.5l-36-38q-11 3-21 4.5t-21 1.5q-75 0-127.5-52.5T300-500q0-11 1.5-21t4.5-21l-84-82Zm319 93Zm-151 75Z"

  let eyeIcon(revealed: bool, color: Color) : Svg =
    let path = if revealed then visibilityOffPath else visibilityPath

    let fill = $"#{color.R:x2}{color.G:x2}{color.B:x2}"

    let svgText =
      $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 -960 960 960'><path d='{path}' fill='{fill}'/></svg>"

    Svg(
      Source = SvgSource.Parse(svgText),
      Width = Length.Px 16.0,
      Height = Length.Px 16.0,
      Fit = ContentFit.Contain,
      Accessibility = Accessibility(Hidden = true)
    )

  let view(args: MetroTextBoxView) : Blob =
    let props = args.Props
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent

    let scaledFont =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let captionFont =
      MetroTypography.size MetroTextRole.Caption * theme.TextScaleFactor

    let label = props.Label |> ValueOption.filter(fun text -> not(isNull text))

    let error = props.Error |> ValueOption.filter(fun text -> not(isNull text))

    let hasError =
      error
      |> ValueOption.map(fun e -> not(String.IsNullOrWhiteSpace e))
      |> ValueOption.defaultValue false

    let invalid = hasError || error.IsSome

    let value = if isNull props.Value then "" else props.Value

    let placeholderText = props.Placeholder |> ValueOption.defaultValue ""

    let placeholder = if isNull placeholderText then "" else placeholderText

    let accName =
      label
      |> ValueOption.orElseWith(fun () ->
        props.Placeholder |> ValueOption.filter(fun text -> not(isNull text)))
      |> ValueOption.defaultValue ""

    let borderColor =
      if invalid then p.Danger
      elif theme.HighContrast then p.Foreground
      else p.BorderStrong

    let disabledTextColor =
      if theme.HighContrast then
        p.Foreground
      else
        p.ForegroundDisabled

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = a.Base,
        OutlineOffset = Length.Px 2.0
      )

    let disabledStyle =
      Style(BackgroundColor = p.BackgroundAlt, Color = disabledTextColor)

    let invalidStyle =
      if invalid then
        Style(BorderColor = Edges<Color>(p.Danger))
      else
        null

    let entryHandle = ElementHandle()

    let labelHandle = label |> ValueOption.map(fun _ -> ElementHandle())

    let errorHandle = error |> ValueOption.map(fun _ -> ElementHandle())

    let handlesOf(handle: ElementHandle voption) : ElementHandle array =
      handle
      |> ValueOption.map(fun h -> [| h |])
      |> ValueOption.defaultValue Array.empty

    let labelledBy = handlesOf labelHandle
    let describedBy = handlesOf errorHandle

    let errorMessageBy = if invalid then describedBy else Array.empty

    let framed = props.RevealButton

    let effectivePassword = props.Password && not args.Revealed

    let entry =
      TextEntry(
        Key = "entry",
        Handle = entryHandle,
        Width = (if framed then Length.Auto else Length.Percent 100.0),
        Height = (if framed then Length.Percent 100.0 else Length.Px 36.0),
        FlexGrow = (if framed then 1.0 else 0.0),
        MinWidth = Length.Px 0.0,
        Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
        BackgroundColor = (if framed then Color.Transparent else p.Background),
        Color = p.Foreground,
        SelectionColor = a.Base.WithOpacity(0.35),
        PlaceholderColor = p.ForegroundSecondary,
        Cursor = Cursor.Text,
        BorderColor = Edges<Color>(borderColor),
        BorderWidth =
          (if framed then
             Edges(Length.Px 0.0)
           else
             Edges(Length.Px 2.0)),
        BorderRadius = Length.Px 0.0,
        BoxShadows = emptyShadows,
        FontFamily = theme.FontFamily,
        FontSize = Length.Px scaledFont,
        Value = value,
        Placeholder = placeholder,
        Password = effectivePassword,
        ReadOnly = props.ReadOnly,
        Disabled = props.Disabled,
        Focusable = not props.Disabled,
        OnChange = args.OnChange,
        OnSubmit =
          (args.OnSubmit
           |> ValueOption.map(fun submit -> Action<string>(submit))
           |> ValueOption.toObj),
        TransitionDuration =
          MetroTheme.effectiveDuration(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        FocusStyle =
          (if framed then
             Style(OutlineWidth = Length.Px 0.0)
           else
             focusStyle),
        DisabledStyle =
          (if framed then
             Style(
               BackgroundColor = Color.Transparent,
               Color = disabledTextColor
             )
           else
             disabledStyle),
        HoverStyle = invalidStyle,
        ActiveStyle = invalidStyle,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.TextInput,
            Name = accName,
            Invalid = Nullable invalid,
            ReadOnly = Nullable props.ReadOnly,
            Relationships =
              AccessibilityRelationships(
                LabelledBy = labelledBy,
                DescribedBy = describedBy,
                ErrorMessage = errorMessageBy
              )
          )
      )

    let revealButton: Blob voption =
      args.ToggleReveal
      |> ValueOption.map(fun toggle ->
        let iconColor =
          if props.Disabled then
            disabledTextColor
          else
            p.ForegroundSecondary

        Button(
          Width = Length.Px 36.0,
          Height = Length.Percent 100.0,
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          Padding = Edges(Length.Px 0.0),
          BackgroundColor = Color.Transparent,
          BorderRadius = Length.Px 0.0,
          BorderWidth = Edges(Length.Px 0.0),
          BoxShadows = emptyShadows,
          Cursor = (if props.Disabled then Cursor.Default else Cursor.Pointer),
          Focusable = not props.Disabled,
          TabStop = false,
          Disabled = props.Disabled,
          DisabledStyle = Style(BackgroundColor = Color.Transparent),
          TransitionDuration =
            MetroTheme.effectiveDuration(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          OnClick = toggle,
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.Button,
              Name =
                (if args.Revealed then "Hide password" else "Show password")
            )
        )
          .Children([| eyeIcon(args.Revealed, iconColor) :> Blob |]))

    let entryArea: Blob =
      if framed then
        let rowChildren = ResizeArray<Blob>()
        rowChildren.Add(entry)
        revealButton |> ValueOption.iter(fun button -> rowChildren.Add(button))

        let row =
          Container(
            FlexGrow = 1.0,
            MinWidth = Length.Px 0.0,
            MinHeight = Length.Px 0.0,
            FlexDirection = FlexDirection.Row,
            AlignItems = AlignItems.Center,
            BorderRadius = Length.Px 0.0,
            Overflow = Overflow.Hidden
          )
            .Children(rowChildren)

        Container(
          Width = Length.Percent 100.0,
          Height = Length.Px 36.0,
          FlexDirection = FlexDirection.Column,
          BackgroundColor = p.Background,
          BorderColor = Edges<Color>(borderColor),
          BorderWidth = Edges(Length.Px 2.0),
          BorderRadius = Length.Px 0.0,
          BoxShadows = emptyShadows,
          FocusStyle = focusStyle,
          FocusTarget = entryHandle,
          DisabledStyle = disabledStyle,
          HoverStyle = invalidStyle,
          ActiveStyle = invalidStyle
        )
          .Children([| row :> Blob |])
      else
        entry

    let parts = ResizeArray<Blob>()

    label
    |> ValueOption.iter(fun text ->
      parts.Add(
        Text(
          Key = "label",
          Handle = ValueOption.defaultValue null labelHandle,
          Content = text,
          Color = p.ForegroundSecondary,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px scaledFont
        )
      ))

    parts.Add(entryArea)

    error
    |> ValueOption.iter(fun text ->
      parts.Add(
        Text(
          Key = "issue",
          Handle = ValueOption.defaultValue null errorHandle,
          Content = text,
          Color = p.Danger,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px captionFont,
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.Alert,
              Live = AccessibilityLive.Polite,
              Name = text
            )
        )
      ))

    let column =
      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px MetroSpacing.sm,
        Width = Length.Percent 100.0,
        MinWidth = Length.Px 0.0
      )
        .Children(parts)

    let outerWidth = props.Width |> ValueOption.defaultValue(Length.Px 280.0)

    Container(Width = outerWidth, MinWidth = Length.Px 0.0, HitTestSelf = false)
      .Children([| column :> Blob |])

  let create
    (
      props: MetroTextBoxProps,
      onChange: string -> unit,
      onSubmit: (string -> unit) voption
    ) : Blob =
    let onChangeCallback = onChange

    let onSubmitCallback = onSubmit

    if props.Password && props.RevealButton then
      let mutable revealed = false

      let cell: MetroTextBoxCell = {
        new MetroTextBoxCell() with
          override this.Build() : Blob =
            view(
              {
                Props = this.Props
                OnChange = onChangeCallback
                OnSubmit = onSubmitCallback
                Revealed = revealed
                ToggleReveal = ValueSome((fun () -> revealed <- not revealed))
              }
            )
      }

      Cell.Mount<MetroTextBoxProps, MetroTextBoxCell>(
        props,
        factory = (fun () -> cell)
      )
    else
      view(
        {
          Props = props
          OnChange = onChangeCallback
          OnSubmit = onSubmitCallback
          Revealed = false
          ToggleReveal = ValueNone
        }
      )

  let inline input
    ([<InlineIfLambda>] onChange: string -> unit, value: string)
    : Blob =
    create(defaults value, onChange, ValueNone)

  let inline passwordInput
    ([<InlineIfLambda>] onChange: string -> unit, value: string)
    : Blob =
    create({ defaults value with Password = true }, onChange, ValueNone)

[<Sealed; AbstractClass>]
type MetroTextBox =

  static member inline build
    (
      [<InlineIfLambda>] onChange: string -> unit,
      value: string,
      ?label: string,
      ?placeholder: string,
      ?error: string,
      [<Struct>] ?password: bool,
      [<Struct>] ?revealButton: bool,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?width: Length,
      ?onSubmit: string -> unit,
      [<Struct>] ?readOnly: bool
    ) : Blob =
    MetroTextBox.create(
      {
        MetroTextBox.defaults value with
            Label = label |> Option.toValueOption
            Placeholder = placeholder |> Option.toValueOption
            Error = error |> Option.toValueOption
            Password = ValueOption.defaultValue false password
            RevealButton = ValueOption.defaultValue false revealButton
            Disabled = ValueOption.defaultValue false disabled
            ReadOnly = ValueOption.defaultValue false readOnly
            Width = width
      },
      onChange,
      onSubmit |> Option.toValueOption
    )

[<Struct; NoComparison>]
type MetroToggleSwitchProps = {
  Header: string voption
  Checked: bool
  Disabled: bool
  OnLabel: string
  OffLabel: string
  AccessibilityName: string voption
}

[<RequireQualifiedAccess>]
module MetroToggleSwitch =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroBorder = Edges(Length.Px 0.0)
  let metroBorder = Edges(Length.Px 2.0)

  let defaults(isChecked: bool) : MetroToggleSwitchProps = {
    Header = ValueNone
    Checked = isChecked
    Disabled = false
    OnLabel = "On"
    OffLabel = "Off"
    AccessibilityName = ValueNone
  }

  let create(props: MetroToggleSwitchProps, onChange: bool -> unit) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent

    let scaledFont =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let onLabel = if isNull props.OnLabel then "On" else props.OnLabel
    let offLabel = if isNull props.OffLabel then "Off" else props.OffLabel
    let stateLabel = if props.Checked then onLabel else offLabel

    let trackBg = if props.Checked then a.Base else Color.Transparent

    let trackBorder =
      if theme.HighContrast then p.Foreground
      elif props.Checked then a.Base
      else p.BorderStrong

    let thumbBg = if props.Checked then a.OnAccent else p.Foreground

    let thumb =
      Container(
        Width = Length.Px 12.0,
        Height = Length.Px 20.0,
        BorderRadius = zeroRadius,
        BoxShadows = emptyShadows,
        BackgroundColor = thumbBg
      )

    let track =
      Container(
        Width = Length.Px 44.0,
        Height = Length.Px 20.0,
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        JustifyContent =
          (if props.Checked then
             JustifyContent.End
           else
             JustifyContent.Start),
        BorderRadius = zeroRadius,
        BoxShadows = emptyShadows,
        BorderWidth = metroBorder,
        BorderColor = Edges<Color>(trackBorder),
        BackgroundColor = trackBg,
        TransitionDuration =
          MetroTheme.effectiveDuration(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut
      )
        .Children([| thumb :> Blob |])

    let labelText =
      Text(
        Content = stateLabel,
        FontFamily = theme.FontFamily,
        FontSize = Length.Px scaledFont,
        Color = p.Foreground,
        TextWrap = TextWrap.NoWrap
      )

    let accName =
      props.AccessibilityName
      |> ValueOption.orElse props.Header
      |> ValueOption.defaultValue stateLabel

    let switchBtn =
      Button(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Gap = Length.Px MetroSpacing.md,
        MinHeight = Length.Px 32.0,
        Padding = Edges(Length.Px 4.0, Length.Px 0.0),
        BackgroundColor = Color.Transparent,
        BorderRadius = zeroRadius,
        BorderWidth = zeroBorder,
        BoxShadows = emptyShadows,
        Cursor = (if props.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not props.Disabled,
        TabStop = not props.Disabled,
        Disabled = props.Disabled,
        DisabledStyle =
          Style(Opacity = (if theme.HighContrast then 1.0 else 0.4)),
        FocusStyle =
          Style(
            OutlineWidth = Length.Px 2.0,
            OutlineColor = p.Foreground,
            OutlineOffset = Length.Px 2.0
          ),
        TransitionDuration =
          MetroTheme.effectiveDuration(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.Switch,
            Name = accName,
            Checked =
              (if props.Checked then
                 AccessibilityChecked.True
               else
                 AccessibilityChecked.False)
          )
      )

    if not props.Disabled then
      let nextValue = not props.Checked

      switchBtn.OnClick <- (fun () -> onChange nextValue)

      switchBtn.OnKeyDown <-
        fun keyEvent ->
          if
            (keyEvent.Key = Key.Enter || keyEvent.Key = Key.Space)
            && keyEvent.Modifiers = KeyModifiers.None
          then
            onChange nextValue
            true
          else
            false

    let interactiveRow = switchBtn.Children(track, labelText)

    props.Header
    |> ValueOption.map(fun header ->
      let headerText =
        Text(
          Content = (if isNull header then "" else header),
          FontFamily = theme.FontFamily,
          FontSize = Length.Px scaledFont,
          Color = p.Foreground
        )

      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px MetroSpacing.xs
      )
        .Children(headerText, interactiveRow)
      :> Blob)
    |> ValueOption.defaultValue(interactiveRow)

[<Sealed; AbstractClass>]
type MetroToggleSwitch =

  static member inline build
    (
      [<InlineIfLambda>] onChange: bool -> unit,
      isChecked: bool,
      ?header: string,
      [<Struct>] ?disabled: bool,
      ?onLabel: string,
      ?offLabel: string,
      ?accessibilityName: string
    ) : Blob =
    MetroToggleSwitch.create(
      {
        MetroToggleSwitch.defaults isChecked with
            Header = header |> Option.toValueOption
            Disabled = ValueOption.defaultValue false disabled
            OnLabel = Option.defaultValue "On" onLabel
            OffLabel = Option.defaultValue "Off" offLabel
            AccessibilityName = accessibilityName |> Option.toValueOption
      },
      onChange
    )

[<Struct; NoComparison>]
type MetroCheckBoxProps = {
  Label: string
  Checked: bool
  Disabled: bool
}

[<RequireQualifiedAccess>]
module MetroCheckBox =

  let defaults(label: string) : MetroCheckBoxProps = {
    Label = label
    Checked = false
    Disabled = false
  }

  let create(props: MetroCheckBoxProps, onChange: bool -> unit) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent

    let label = if isNull props.Label then "" else props.Label

    let scaledFont =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let disabledTextColor =
      if theme.HighContrast then
        p.Foreground
      else
        p.ForegroundDisabled

    let borderColor =
      if props.Disabled then
        disabledTextColor
      elif props.Checked then
        (if theme.HighContrast then p.Foreground else a.Base)
      else
        (if theme.HighContrast then p.Foreground else p.BorderStrong)

    let markBox =
      let mark =
        Container(
          Width = Length.Px 20.0,
          Height = Length.Px 20.0,
          BorderWidth = Edges(Length.Px 2.0),
          BorderColor = Edges<Color>(borderColor),
          BorderRadius = Length.Px 0.0,
          BackgroundColor =
            (if props.Disabled then p.BackgroundAlt
             elif props.Checked then a.Base
             else Color.Transparent),
          BoxShadows = Array.empty,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          HitTestSelf = false
        )

      if props.Checked then
        let markColor = if props.Disabled then disabledTextColor else a.OnAccent

        mark.Children(MetroIcons.Create("check", 14.0, markColor))
      else
        mark

    let labelText =
      Text(
        Content = label,
        FontFamily = theme.FontFamily,
        FontSize = Length.Px scaledFont,
        Color = (if props.Disabled then disabledTextColor else p.Foreground),
        TextWrap = TextWrap.NoWrap
      )

    Button(
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.Center,
      JustifyContent = JustifyContent.Start,
      Gap = Length.Px MetroSpacing.md,
      MinHeight = Length.Px 32.0,
      Padding = Edges(Length.Px 4.0, Length.Px 0.0),
      BackgroundColor = Color.Transparent,
      BorderRadius = Length.Px 0.0,
      BorderWidth = Edges(Length.Px 0.0),
      BoxShadows = Array.empty,
      Cursor = (if props.Disabled then Cursor.Default else Cursor.Pointer),
      Focusable = not props.Disabled,
      TabStop = not props.Disabled,
      Disabled = props.Disabled,
      DisabledStyle = Style(BackgroundColor = Color.Transparent),
      FocusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = p.Foreground,
          OutlineOffset = Length.Px 2.0
        ),
      TransitionDuration =
        MetroTheme.effectiveDuration(theme, MetroTiming.fastMs),
      TransitionEasing = Easing.EaseOut,
      OnClick =
        (fun () ->
          if not props.Disabled then
            onChange(not props.Checked)),
      Accessibility =
        Accessibility(
          Role = AccessibilityRole.Checkbox,
          Name = label,
          Checked =
            (if props.Checked then
               AccessibilityChecked.True
             else
               AccessibilityChecked.False)
        )
    )
      .Children(markBox, labelText)

[<Sealed; AbstractClass>]
type MetroCheckBox =

  static member inline build
    (
      [<InlineIfLambda>] onChange: bool -> unit,
      label: string,
      [<Struct>] ?isChecked: bool,
      [<Struct>] ?disabled: bool
    ) : Blob =
    MetroCheckBox.create(
      {
        MetroCheckBox.defaults label with
            Checked = ValueOption.defaultValue false isChecked
            Disabled = ValueOption.defaultValue false disabled
      },
      onChange
    )

[<Struct; NoComparison>]
type MetroRadioButtonProps = {
  Label: string
  Selected: bool
  Disabled: bool
}

[<RequireQualifiedAccess>]
module MetroRadioButton =

  let defaults(label: string) : MetroRadioButtonProps = {
    Label = label
    Selected = false
    Disabled = false
  }

  let create(props: MetroRadioButtonProps, onSelect: unit -> unit) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent

    let label = if isNull props.Label then "" else props.Label

    let scaledFont =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let disabledTextColor =
      if theme.HighContrast then
        p.Foreground
      else
        p.ForegroundDisabled

    let borderColor =
      if props.Disabled then
        disabledTextColor
      elif props.Selected then
        (if theme.HighContrast then p.Foreground else a.Base)
      else
        (if theme.HighContrast then p.Foreground else p.BorderStrong)

    let indicator =
      let ring =
        Container(
          Width = Length.Px 18.0,
          Height = Length.Px 18.0,
          BorderWidth = Edges(Length.Px 2.0),
          BorderColor = Edges<Color>(borderColor),
          BorderRadius = Length.Px 9.0,
          BackgroundColor = Color.Transparent,
          BoxShadows = Array.empty,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center
        )

      if props.Selected then
        ring.Children(
          [|
            Container(
              Width = Length.Px 10.0,
              Height = Length.Px 10.0,
              BorderRadius = Length.Px 5.0,
              BackgroundColor =
                (if props.Disabled then disabledTextColor else a.Base)
            )
            :> Blob
          |]
        )
      else
        ring

    let labelText =
      Text(
        Content = label,
        FontFamily = theme.FontFamily,
        FontSize = Length.Px scaledFont,
        Color = (if props.Disabled then disabledTextColor else p.Foreground),
        TextWrap = TextWrap.NoWrap
      )

    Button(
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.Center,
      JustifyContent = JustifyContent.Start,
      Gap = Length.Px MetroSpacing.md,
      MinHeight = Length.Px 32.0,
      Padding = Edges(Length.Px 4.0, Length.Px 0.0),
      BackgroundColor = Color.Transparent,
      BorderRadius = Length.Px 0.0,
      BorderWidth = Edges(Length.Px 0.0),
      BoxShadows = Array.empty,
      Cursor = (if props.Disabled then Cursor.Default else Cursor.Pointer),
      Focusable = not props.Disabled,
      TabStop = not props.Disabled,
      Disabled = props.Disabled,
      DisabledStyle = Style(BackgroundColor = Color.Transparent),
      FocusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = p.Foreground,
          OutlineOffset = Length.Px 2.0
        ),
      TransitionDuration =
        MetroTheme.effectiveDuration(theme, MetroTiming.fastMs),
      TransitionEasing = Easing.EaseOut,
      OnClick =
        (fun () ->
          if not props.Disabled && not props.Selected then
            onSelect()),
      Accessibility =
        Accessibility(
          Role = AccessibilityRole.Radio,
          Name = label,
          Checked =
            (if props.Selected then
               AccessibilityChecked.True
             else
               AccessibilityChecked.False)
        )
    )
      .Children(indicator, labelText)

[<Sealed; AbstractClass>]
type MetroRadioButton =

  static member inline build
    (
      [<InlineIfLambda>] onSelect: unit -> unit,
      label: string,
      [<Struct>] ?selected: bool,
      [<Struct>] ?disabled: bool
    ) : Blob =
    MetroRadioButton.create(
      {
        MetroRadioButton.defaults label with
            Selected = ValueOption.defaultValue false selected
            Disabled = ValueOption.defaultValue false disabled
      },
      onSelect
    )

[<Struct; NoComparison>]
type MetroSliderProps = {
  Label: string voption
  Value: float
  Min: float
  Max: float
  Step: float
  Disabled: bool
}

[<AbstractClass>]
type MetroSliderCell() =
  inherit Cell<MetroSliderProps>()

[<RequireQualifiedAccess>]
module MetroSlider =

  let defaults
    (value: float, minValue: float, maxValue: float)
    : MetroSliderProps = {
    Label = ValueNone
    Value = value
    Min = minValue
    Max = maxValue
    Step = 0.0
    Disabled = false
  }

  let trackThickness = 4.0
  let thumbSize = 16.0
  let trackHeight = 32.0
  let emptyShadows: BoxShadow array = Array.empty

  let effectiveStep(props: MetroSliderProps) : float =
    let range = props.Max - props.Min

    if props.Step > 0.0 && Double.IsFinite(props.Step) then
      props.Step
    elif Double.IsFinite(range) && range > 0.0 then
      range / 100.0
    else
      1.0

  let quantize(props: MetroSliderProps, step: float, value: float) : float =
    if
      not(Double.IsFinite(props.Min))
      || not(Double.IsFinite(props.Max))
      || props.Max <= props.Min
      || not(Double.IsFinite(value))
    then
      props.Min
    else
      let clamped = Math.Clamp(value, props.Min, props.Max)

      if clamped = props.Min || clamped = props.Max then
        clamped
      elif step <= 0.0 || not(Double.IsFinite(step)) then
        clamped
      else
        Math.Clamp(
          props.Min + Math.Round((clamped - props.Min) / step) * step,
          props.Min,
          props.Max
        )

  let create(onChange: float -> unit) : MetroSliderCell =
    let mutable current = 0.0

    let view(props: MetroSliderProps) : Blob =
      let theme = Metro.read()
      let p = theme.Palette
      let a = theme.Accent
      let step = effectiveStep props
      let quantized = quantize(props, step, props.Value)
      current <- quantized

      let preview(raw: float) : unit =
        let next = quantize(props, step, raw)

        if next <> current then
          current <- next
          onChange next

      let coreDirection =
        match Goo.Theme.Read() with
        | null -> Nullable()
        | coreTheme -> coreTheme.Direction

      let rightToLeft =
        (coreDirection |> ValueOption.ofNullable) =
          ValueSome Direction.RightToLeft

      let handle = ElementHandle()

      let valueFromPointer(e: PointerDragEvent) : float =
        let box = handle.BorderBox

        if box.Width <= 0.0 then
          current
        else
          let fraction =
            Math.Clamp((e.WindowPosition.X - box.X) / box.Width, 0.0, 1.0)

          let directed = if rightToLeft then 1.0 - fraction else fraction
          props.Min + directed * (props.Max - props.Min)

      let onDrag(e: PointerDragEvent) : unit =
        if not props.Disabled then
          e.PreventDefault()

          match e.Phase with
          | GesturePhase.Started
          | GesturePhase.Changed -> preview(valueFromPointer e)
          | GesturePhase.Completed -> ()
          | _ -> ()

      let onKeyDown(ev: KeyEvent) : bool =
        if props.Disabled then
          false
        else
          match ev.Key with
          | Key.Home when not ev.Repeat ->
            preview props.Min
            true
          | Key.Home -> true
          | Key.End when not ev.Repeat ->
            preview props.Max
            true
          | Key.End -> true
          | Key.Up ->
            preview(current + step)
            true
          | Key.Down ->
            preview(current - step)
            true
          | Key.Right ->
            preview(current + (if rightToLeft then -step else step))
            true
          | Key.Left ->
            preview(current + (if rightToLeft then step else -step))
            true
          | _ -> false

      let onAccessibilityAction(request: AccessibilityActionRequest) : bool =
        if props.Disabled then
          false
        else
          match request.Action with
          | AccessibilityAction.SetValue ->
            let parsed =
              Double.TryParse(
                request.Value,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture
              )

            match parsed with
            | true, value when Double.IsFinite(value) ->
              preview value
              true
            | _ -> false
          | AccessibilityAction.Increment ->
            preview(current + step)
            true
          | AccessibilityAction.Decrement ->
            preview(current - step)
            true
          | _ -> false

      let range = props.Max - props.Min

      let fraction =
        if Double.IsFinite(range) && range > 0.0 then
          (current - props.Min) / range
        else
          0.0

      let percent = Math.Clamp(fraction, 0.0, 1.0) * 100.0

      let accentColor = if props.Disabled then p.ForegroundDisabled else a.Base

      let trackColor = if theme.HighContrast then p.Foreground else p.Border

      let label =
        props.Label |> ValueOption.filter(fun text -> not(isNull text))

      let accName = label |> ValueOption.defaultValue "Slider"

      let formatted =
        current.ToString("G", System.Globalization.CultureInfo.InvariantCulture)

      let accessibility =
        let rangeValue =
          AccessibilityValue(
            Minimum = Nullable props.Min,
            Maximum = Nullable props.Max,
            Now = Nullable current,
            Text = formatted
          )

        if props.Disabled then
          Accessibility(
            Role = AccessibilityRole.Slider,
            Name = accName,
            Orientation = AccessibilityOrientation.Horizontal,
            ReadOnly = Nullable true,
            Range = rangeValue
          )
        else
          Accessibility(
            Role = AccessibilityRole.Slider,
            Name = accName,
            Orientation = AccessibilityOrientation.Horizontal,
            ReadOnly = Nullable false,
            Actions = [|
              AccessibilityAction.SetValue
              AccessibilityAction.Increment
              AccessibilityAction.Decrement
            |],
            OnAction = (fun request -> onAccessibilityAction request),
            Range = rangeValue
          )

      let track =
        Container(
          Position = PositionType.Absolute,
          Start = Length.Px 0.0,
          Top = Length.Percent 50.0,
          Width = Length.Percent 100.0,
          Height = Length.Px trackThickness,
          Margin = Edges.Only(top = Length.Px(-trackThickness / 2.0)),
          BorderRadius = Length.Px 0.0,
          BoxShadows = emptyShadows,
          BackgroundColor = trackColor,
          HitTestSelf = false
        )

      let fill =
        Container(
          Position = PositionType.Absolute,
          Start = Length.Px 0.0,
          Top = Length.Percent 50.0,
          Width = Length.Percent percent,
          Height = Length.Px trackThickness,
          Margin = Edges.Only(top = Length.Px(-trackThickness / 2.0)),
          BorderRadius = Length.Px 0.0,
          BoxShadows = emptyShadows,
          BackgroundColor = accentColor,
          HitTestSelf = false
        )

      let thumb =
        Container(
          Position = PositionType.Absolute,
          Start = Length.Percent percent,
          Top = Length.Percent 50.0,
          Width = Length.Px thumbSize,
          Height = Length.Px thumbSize,
          Margin = Edges.Only(top = Length.Px(-thumbSize / 2.0)),
          MarginStart = Length.Px(-thumbSize / 2.0),
          BorderRadius = Length.Px 0.0,
          BorderWidth = Edges(Length.Px 0.0),
          BoxShadows = emptyShadows,
          BackgroundColor = accentColor,
          HitTestSelf = false
        )

      let trackRoot =
        Container(
          Handle = handle,
          Direction = coreDirection,
          Width = Length.Percent 100.0,
          Height = Length.Px trackHeight,
          Position = PositionType.Relative,
          FlexShrink = 0.0,
          Cursor = Cursor.ResizeHorizontal,
          BackgroundColor = Color.Transparent,
          BorderRadius = Length.Px 0.0,
          BoxShadows = emptyShadows,
          Disabled = props.Disabled,
          Focusable = not props.Disabled,
          TabStop = not props.Disabled,
          HitTestSelf = not props.Disabled,
          TransitionDuration =
            MetroTheme.effectiveDuration(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          FocusStyle =
            Style(
              OutlineWidth = Length.Px 2.0,
              OutlineColor = p.Foreground,
              OutlineOffset = Length.Px 2.0
            ),
          DisabledStyle = Style(BackgroundColor = Color.Transparent),
          Accessibility = accessibility,
          OnPointerDrag = (fun e -> onDrag e),
          OnKeyDown = (fun ev -> onKeyDown ev)
        )
          .Children(track, fill, thumb)

      label
      |> ValueOption.map(fun text ->
        let scaledFont =
          MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

        let headerText =
          Text(
            Content = text,
            Color = p.Foreground,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px scaledFont,
            FlexGrow = 1.0
          )

        let header =
          Container(
            FlexDirection = FlexDirection.Row,
            AlignItems = AlignItems.Center
          )
            .Children([| headerText :> Blob |])

        Container(
          FlexDirection = FlexDirection.Column,
          Gap = Length.Px MetroSpacing.sm,
          Width = Length.Percent 100.0
        )
          .Children(header, trackRoot)
        :> Blob)
      |> ValueOption.defaultValue(trackRoot)

    {
      new MetroSliderCell() with
        override cell.Build() : Blob = view(cell.Props)
    }

[<Sealed; AbstractClass>]
type MetroSlider =

  static member inline mount
    (
      [<InlineIfLambda>] onChange: float -> unit,
      key: string,
      value: float,
      minValue: float,
      maxValue: float,
      ?label: string,
      [<Struct>] ?step: float,
      [<Struct>] ?disabled: bool
    ) : Blob =
    let props = {
      MetroSlider.defaults(value, minValue, maxValue) with
          Label = label |> Option.toValueOption
          Step = ValueOption.defaultValue 0.0 step
          Disabled = ValueOption.defaultValue false disabled
    }

    Cell.Mount<MetroSliderProps, MetroSliderCell>(
      props,
      factory = (fun () -> MetroSlider.create(onChange)),
      key = key
    )
