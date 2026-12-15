namespace FunGoo.Metro

open System
open System.Globalization
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroNumberBoxProps = {
  Value: float
  Minimum: float voption
  Maximum: float voption
  Step: float voption
  Label: string voption
  Disabled: bool
  ReadOnly: bool
  Width: Length voption
}

[<Struct; NoComparison>]
type MetroNumberBoxInput = {
  Value: float
  Minimum: Nullable<float>
  Maximum: Nullable<float>
  Step: Nullable<float>
  Label: string
  ShowSpinButtons: Nullable<bool>
  Disabled: bool
  ReadOnly: bool
  Width: Nullable<Length>
  OnChange: Callback<float>
}

module NumberRatingInternals =

  let toNullable(value: float voption) : Nullable<float> =
    match value with
    | ValueSome v -> Nullable v
    | ValueNone -> Nullable()

  // Adds in decimal so a fractional step such as 0.1 lands on 0.3, not on
  // 0.30000000000000004. Values past the decimal range add as floats.
  let addStep(start: float, delta: float) : float =
    if abs start < 1e27 && abs delta < 1e27 then
      float(decimal start + decimal delta)
    else
      start + delta

[<AbstractClass>]
type MetroNumberBoxCell() =
  inherit Cell<MetroNumberBoxProps>()

  member this.RebuildCell() = this.Rebuild()

[<RequireQualifiedAccess>]
module MetroNumberBox =

  let defaults(value: float) : MetroNumberBoxProps = {
    Value = value
    Minimum = ValueNone
    Maximum = ValueNone
    Step = ValueNone
    Label = ValueNone
    Disabled = false
    ReadOnly = false
    Width = ValueNone
  }

  let toInput
    (props: MetroNumberBoxProps, onChange: float -> unit)
    : MetroNumberBoxInput = {
    Value = props.Value
    Minimum = NumberRatingInternals.toNullable props.Minimum
    Maximum = NumberRatingInternals.toNullable props.Maximum
    Step = NumberRatingInternals.toNullable props.Step
    Label = ValueOption.defaultValue null props.Label
    ShowSpinButtons = Nullable true
    Disabled = props.Disabled
    ReadOnly = props.ReadOnly
    Width =
      (match props.Width with
       | ValueSome width -> Nullable width
       | ValueNone -> Nullable())
    OnChange = Callback<float>(onChange)
  }

  let create(onChange: float -> unit) : MetroNumberBoxCell =
    let mutable current: MetroNumberBoxProps = defaults 0.0
    let mutable locale = CultureInfo.CurrentCulture
    let mutable source = Double.NaN
    let mutable value = 0.0
    let mutable draft = ""
    let mutable invalid = false
    let mutable editing = false
    let mutable self: MetroNumberBoxCell voption = ValueNone
    let onChangeAction = onChange

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<float> voption = ValueNone

    let raiseChange(value: float) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone -> onChangeAction value

    let rebuildCell() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let clampValue(props: MetroNumberBoxProps, number: float) : float =
      Math.Clamp(
        number,
        props.Minimum |> ValueOption.defaultValue Double.MinValue,
        props.Maximum |> ValueOption.defaultValue Double.MaxValue
      )

    let resolvedStep(props: MetroNumberBoxProps) : float =
      props.Step |> ValueOption.defaultValue 1.0

    let formatValue(number: float) : string = number.ToString(locale)

    let parsedDraft() : float voption =
      match
        Double.TryParse(
          draft,
          NumberStyles.Float ||| NumberStyles.AllowThousands,
          locale
        )
      with
      | true, result -> ValueSome result
      | _ -> ValueNone

    let setValue(next: float) : unit =
      let clamped = clampValue(current, next)
      let changed = clamped <> value
      value <- clamped
      draft <- formatValue value
      invalid <- false
      editing <- false

      if changed then
        raiseChange value

      rebuildCell()

    let commit() : unit =
      if not current.Disabled && not current.ReadOnly then
        match parsedDraft() with
        | ValueSome parsed when Double.IsFinite parsed -> setValue parsed
        | _ ->
          invalid <- true
          rebuildCell()

    let stepBy(direction: float, page: bool) : unit =
      if not current.Disabled && not current.ReadOnly then
        let step = resolvedStep current
        let amount = if page then step * 10.0 else step

        let start =
          parsedDraft()
          |> ValueOption.filter(fun n -> Double.IsFinite n)
          |> ValueOption.defaultValue value

        setValue(NumberRatingInternals.addStep(start, direction * amount))

    let entryChanged(text: string) : unit =
      draft <- text
      invalid <- false
      editing <- true
      rebuildCell()

    let entryKey(ev: KeyEvent) : bool =
      if
        current.Disabled
        || current.ReadOnly
        || ev.Modifiers.HasCtrl
        || ev.Modifiers.HasAlt
        || ev.Modifiers.HasSuper
      then
        false
      else
        let stepped =
          match ev.Key with
          | Key.Up ->
            stepBy(1.0, false)
            true
          | Key.Down ->
            stepBy(-1.0, false)
            true
          | Key.PageUp ->
            stepBy(1.0, true)
            true
          | Key.PageDown ->
            stepBy(-1.0, true)
            true
          | _ -> false

        if stepped then
          ev.PreventDefault()
          ev.StopPropagation()

        stepped

    let accessibilityAction(request: AccessibilityActionRequest) : bool =
      if current.Disabled || current.ReadOnly then
        false
      else
        match request.Action with
        | AccessibilityAction.Increment ->
          stepBy(1.0, false)
          true
        | AccessibilityAction.Decrement ->
          stepBy(-1.0, false)
          true
        | AccessibilityAction.SetValue ->
          draft <- request.Value
          editing <- true
          commit()
          not invalid
        | _ -> false

    let entryOnChange = Callback<string>(entryChanged)
    let entryOnSubmit = Callback<string>(fun _ -> commit())

    let entryOnBlur =
      Callback<FocusEvent>(fun _ ->
        if current.Disabled || current.ReadOnly then
          rebuildCell()
        else
          commit())

    let increaseByStep = Callback(fun () -> stepBy(1.0, false))
    let decreaseByStep = Callback(fun () -> stepBy(-1.0, false))

    let view(props: MetroNumberBoxProps) : Blob =
      let theme = Metro.read()
      let p = theme.Palette
      let a = theme.Accent

      let step = resolvedStep props
      let pageStep = step * 10.0

      let badBound(bound: float voption) : bool =
        bound
        |> ValueOption.map(fun b -> not(Double.IsFinite b))
        |> ValueOption.defaultValue false

      let badRange =
        match props.Minimum, props.Maximum with
        | ValueSome lo, ValueSome hi -> lo > hi
        | _ -> false

      if
        not(Double.IsFinite props.Value)
        || badBound props.Minimum
        || badBound props.Maximum
        || badRange
        || not(Double.IsFinite step)
        || step <= 0.0
        || not(Double.IsFinite pageStep)
        || pageStep <= 0.0
      then
        raise(ArgumentOutOfRangeException("MetroNumberBox range and steps"))

      value <- clampValue(props, props.Value)

      if source <> props.Value || not editing then
        source <- props.Value
        draft <- formatValue value
        invalid <- false

      let editable = not props.Disabled && not props.ReadOnly

      let scaledFont =
        MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

      let label =
        props.Label |> ValueOption.filter(fun text -> not(isNull text))

      let accName = label |> ValueOption.defaultValue "Number"

      let labelHandle = label |> ValueOption.map(fun _ -> ElementHandle())

      let labelledBy =
        labelHandle
        |> ValueOption.map(fun h -> [| h |])
        |> ValueOption.defaultValue Array.empty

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

      let coreDirection =
        match Goo.Theme.Read() with
        | null -> Nullable()
        | coreTheme -> coreTheme.Direction

      let entryHandle = ElementHandle()

      let entryAccessibility =
        Accessibility(
          Role = AccessibilityRole.SpinButton,
          Name = accName,
          Value = draft,
          Invalid = Nullable invalid,
          ReadOnly = Nullable props.ReadOnly,
          Relationships =
            AccessibilityRelationships(
              LabelledBy = labelledBy,
              DescribedBy = Array.empty,
              ErrorMessage = Array.empty
            ),
          Range =
            AccessibilityValue(
              Minimum = NumberRatingInternals.toNullable props.Minimum,
              Maximum = NumberRatingInternals.toNullable props.Maximum,
              Now = Nullable value,
              Text = draft
            ),
          Actions = [|
            AccessibilityAction.Increment
            AccessibilityAction.Decrement
            AccessibilityAction.SetValue
          |],
          OnAction = (fun request -> accessibilityAction request)
        )

      let entry =
        TextEntry(
          Key = "entry",
          Handle = entryHandle,
          Width = Length.Auto,
          MinWidth = Length.Px 0.0,
          FlexGrow = 1.0,
          Height = Length.Percent 100.0,
          Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
          BackgroundColor = Color.Transparent,
          BorderWidth = Edges(Length.Px 0.0),
          BorderRadius = Length.Px 0.0,
          BoxShadows = Array.empty,
          Color = (if props.Disabled then disabledTextColor else p.Foreground),
          FontFamily = theme.FontFamily,
          FontSize = Length.Px scaledFont,
          Cursor = Cursor.Text,
          Value = draft,
          ReadOnly = props.ReadOnly,
          Disabled = props.Disabled,
          Focusable = not props.Disabled,
          OnChange = entryOnChange,
          OnSubmit = entryOnSubmit,
          OnBlur = entryOnBlur,
          OnKeyDown = (fun ev -> entryKey ev),
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          FocusStyle = Style(OutlineWidth = Length.Px 0.0),
          DisabledStyle =
            Style(
              BackgroundColor = Color.Transparent,
              Color = disabledTextColor
            ),
          Accessibility = entryAccessibility
        )

      let spinButton(name: string, iconName: string, onClick: Callback) : Blob =
        let iconColor =
          if props.Disabled || props.ReadOnly then
            disabledTextColor
          else
            p.ForegroundSecondary

        let icon: Blob = MetroIcons.Create(iconName, 14.0, iconColor)

        Button(
          Width = Length.Px 26.0,
          Height = Length.Percent 50.0,
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          Padding = Edges(Length.Px 0.0),
          BackgroundColor = Color.Transparent,
          BorderRadius = Length.Px 0.0,
          BorderWidth = Edges(Length.Px 0.0),
          BoxShadows = Array.empty,
          Cursor = (if editable then Cursor.Pointer else Cursor.Default),
          Focusable = editable,
          TabStop = true,
          Disabled = (props.Disabled || props.ReadOnly),
          DisabledStyle = Style(BackgroundColor = Color.Transparent),
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          OnClick = onClick,
          Accessibility =
            Accessibility(Role = AccessibilityRole.Button, Name = name)
        )
          .Children([| icon |])

      let spinColumn: Blob =
        Container(
          Height = Length.Percent 100.0,
          FlexDirection = FlexDirection.Column
        )
          .Children(
            [|
              spinButton("Increase", "expand_less", increaseByStep)
              spinButton("Decrease", "expand_more", decreaseByStep)
            |]
          )

      let frame: Blob =
        Container(
          Direction = coreDirection,
          Width = Length.Percent 100.0,
          MinWidth = Length.Px 0.0,
          Height = Length.Px 36.0,
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          BackgroundColor =
            (if props.Disabled then p.BackgroundAlt else p.Background),
          BorderColor = Edges<Color>(borderColor),
          BorderWidth = Edges(Length.Px 2.0),
          BorderRadius = Length.Px 0.0,
          BoxShadows = Array.empty,
          FocusStyle = focusStyle,
          FocusTarget = entryHandle,
          DisabledStyle = disabledStyle,
          HoverStyle = invalidStyle,
          ActiveStyle = invalidStyle
        )
          .Children([| entry :> Blob; spinColumn |])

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

      parts.Add(frame)

      let column: Blob =
        Container(
          FlexDirection = FlexDirection.Column,
          Gap = Length.Px MetroSpacing.sm,
          Width = Length.Percent 100.0,
          MinWidth = Length.Px 0.0
        )
          .Children(parts)

      let outerWidth = props.Width |> ValueOption.defaultValue(Length.Px 160.0)

      Container(
        Width = outerWidth,
        MinWidth = Length.Px 0.0,
        HitTestSelf = false
      )
        .Children([| column |])

    {
      new MetroNumberBoxCell() with
        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<float>(onChangeAction))

        override this.Build() : Blob =
          self <- ValueSome this
          current <- this.Props
          locale <- CultureInfo.CurrentCulture
          view(this.Props)
    }




[<Sealed; AbstractClass>]
type MetroNumberBox =

  static member inline mount
    (
      [<InlineIfLambda>] onChange: float -> unit,
      key: string,
      value: float,
      [<Struct>] ?minimum: float,
      [<Struct>] ?maximum: float,
      [<Struct>] ?step: float,
      ?label: string,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?readOnly: bool,
      [<Struct>] ?width: Length
    ) : Blob =
    let props = {
      MetroNumberBox.defaults value with
          Minimum = minimum
          Maximum = maximum
          Step = step
          Label = label |> Option.toValueOption
          Disabled = ValueOption.defaultValue false disabled
          ReadOnly = ValueOption.defaultValue false readOnly
          Width = width
    }

    Cell.Mount<MetroNumberBoxProps, MetroNumberBoxCell>(
      props,
      factory = (fun () -> MetroNumberBox.create(onChange)),
      key = key
    )

[<Struct; NoComparison>]
type MetroRatingProps = {
  Value: float
  Maximum: int
  Step: float
  AccessibilityName: string voption
  ReadOnly: bool
  Disabled: bool
}

[<Struct; NoComparison>]
type MetroRatingInput = {
  Value: float
  OnChange: Callback<float>
  Maximum: Nullable<int>
  Step: Nullable<float>
  ReadOnly: bool
  Disabled: bool
  AccessibilityName: string
}

[<AbstractClass>]
type MetroRatingCell() =
  inherit Cell<MetroRatingProps>()

  member this.RebuildCell() = this.Rebuild()

[<RequireQualifiedAccess>]
module MetroRating =

  let defaults(value: float) : MetroRatingProps = {
    Value = value
    Maximum = 5
    Step = 1.0
    AccessibilityName = ValueNone
    ReadOnly = false
    Disabled = false
  }

  let toInput
    (props: MetroRatingProps, onChange: float -> unit)
    : MetroRatingInput = {
    Value = props.Value
    OnChange = Callback<float>(onChange)
    Maximum =
      (if props.Maximum > 0 then
         Nullable props.Maximum
       else
         Nullable())
    Step =
      (if Double.IsFinite props.Step && props.Step > 0.0 then
         Nullable props.Step
       else
         Nullable())
    ReadOnly = props.ReadOnly
    Disabled = props.Disabled
    AccessibilityName = ValueOption.defaultValue null props.AccessibilityName
  }

  let controlHeightPx = 32.0
  let starSizePx = 24.0

  // Star outline from the goo-widgets star rating path, scaled to a
  // 100 by 100 view box.
  let starPathData =
    "M50 8.3L61.7 35.9L91.7 38.5L69 58.2L75.7 87.5L50 72L24.3 87.5L31 58.2L8.3 38.5L38.3 35.9Z"

  let create(onChange: float -> unit) : MetroRatingCell =
    let mutable preview: float voption = ValueNone
    let mutable pointerId = -1L
    let mutable lastValue = 0.0
    let mutable self: MetroRatingCell voption = ValueNone
    let handle = ElementHandle()
    let onChangeAction = onChange

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<float> voption = ValueNone

    let raiseChange(value: float) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone -> onChangeAction value

    let rebuildCell() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let view(props: MetroRatingProps) : Blob =
      let theme = Metro.read()
      let p = theme.Palette
      let a = theme.Accent

      let maximum = if props.Maximum > 0 then props.Maximum else 5

      let step =
        if Double.IsFinite(props.Step) && props.Step > 0.0 then
          props.Step
        else
          1.0

      if not(Double.IsFinite(props.Value)) || (step <> 1.0 && step <> 0.5) then
        raise(ArgumentOutOfRangeException("MetroRating value or step"))

      let value = Math.Clamp(props.Value, 0.0, float maximum)
      lastValue <- value

      let editable = not props.Disabled && not props.ReadOnly

      if not editable then
        preview <- ValueNone

      let commit(next: float) : unit =
        if editable then
          let selected = Math.Clamp(next, 0.0, float maximum)

          if selected <> lastValue then
            lastValue <- selected
            raiseChange selected

      let setPreview(next: float voption) : unit =
        if preview <> next then
          preview <- next

      let setPreviewAndRebuild(next: float voption) : unit =
        if preview <> next then
          preview <- next
          rebuildCell()

      let coreDirection =
        match Goo.Theme.Read() with
        | null -> Nullable()
        | coreTheme -> coreTheme.Direction

      let rightToLeft =
        (coreDirection |> ValueOption.ofNullable) =
          ValueSome Direction.RightToLeft

      let pointerX(e: PointerEvent) : float =
        if e.WindowPosition.X <> 0.0 || e.Position.X = 0.0 then
          e.WindowPosition.X
        else
          e.Position.X

      let pointerValue(e: PointerEvent) : float =
        let box = handle.BorderBox

        if box.Width <= 0.0 then
          value
        else
          let fraction = Math.Clamp((pointerX e - box.X) / box.Width, 0.0, 1.0)

          let directed = if rightToLeft then 1.0 - fraction else fraction

          Math.Clamp(
            Math.Ceiling(directed * float maximum / step) * step,
            0.0,
            float maximum
          )

      let isPrimaryPress(e: PointerEvent) : bool =
        e.Button = PointerButton.Primary
        || (e.Button = PointerButton.None && e.IsPrimary)

      let onPointerMove(e: PointerEvent) : unit =
        if editable then
          setPreviewAndRebuild(ValueSome(pointerValue e))

      let onPointerDown(e: PointerEvent) : unit =
        if editable && isPrimaryPress e && pointerId = -1L then
          pointerId <- e.PointerId
          e.Capture()
          setPreview(ValueSome(pointerValue e))

      let onPointerUp(e: PointerEvent) : unit =
        if e.PointerId = pointerId && isPrimaryPress e then
          pointerId <- -1L
          e.ReleaseCapture()
          setPreview(ValueNone)
          commit(pointerValue e)

      let onPointerCancel(e: PointerEvent) : unit =
        if e.PointerId = pointerId then
          pointerId <- -1L
          e.ReleaseCapture()

        setPreview(ValueNone)

      let onPointerLeave(_e: PointerEvent) : unit =
        setPreviewAndRebuild(ValueNone)

      let onKeyDown(ev: KeyEvent) : bool =
        if
          not editable
          || ev.Modifiers.HasCtrl
          || ev.Modifiers.HasAlt
          || ev.Modifiers.HasSuper
        then
          false
        else
          let next: float voption =
            match ev.Key with
            | Key.Home -> ValueSome 0.0
            | Key.End -> ValueSome(float maximum)
            | Key.Up -> ValueSome(lastValue + step)
            | Key.Down -> ValueSome(lastValue - step)
            | Key.Right ->
              ValueSome(lastValue + (if rightToLeft then -step else step))
            | Key.Left ->
              ValueSome(lastValue + (if rightToLeft then step else -step))
            | _ -> ValueNone

          match next with
          | ValueSome requested ->
            let hadPreview = preview.IsSome
            setPreview(ValueNone)
            commit requested

            if hadPreview then
              rebuildCell()

            true
          | ValueNone -> false

      let onAccessibilityAction(request: AccessibilityActionRequest) : bool =
        if not editable then
          false
        else
          match request.Action with
          | AccessibilityAction.Increment ->
            commit(lastValue + step)
            true
          | AccessibilityAction.Decrement ->
            commit(lastValue - step)
            true
          | AccessibilityAction.SetValue ->
            let parsed =
              Double.TryParse(
                request.Value,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture
              )

            match parsed with
            | true, parsedValue when Double.IsFinite(parsedValue) ->
              commit parsedValue
              true
            | _ -> false
          | _ -> false

      let accName =
        props.AccessibilityName
        |> ValueOption.filter(fun text -> not(isNull text))
        |> ValueOption.defaultValue "Rating"

      let rangeText =
        value.ToString("G", System.Globalization.CultureInfo.InvariantCulture)
        + " of "
        + string maximum

      let rangeValue =
        AccessibilityValue(
          Minimum = Nullable 0.0,
          Maximum = Nullable(float maximum),
          Now = Nullable value,
          Text = rangeText
        )

      let accessibility =
        if editable then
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
        else
          Accessibility(
            Role = AccessibilityRole.Slider,
            Name = accName,
            Orientation = AccessibilityOrientation.Horizontal,
            ReadOnly = Nullable props.ReadOnly,
            Range = rangeValue
          )

      let emptyColor =
        if props.Disabled then p.Border else p.ForegroundSecondary

      let filledColor = if props.Disabled then p.ForegroundDisabled else a.Base

      let displayed = preview |> ValueOption.defaultValue value

      let star(color: Color) : Blob =
        let fill = $"#{color.R:x2}{color.G:x2}{color.B:x2}"

        let svgText =
          $"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><path d='{starPathData}' fill='{fill}'/></svg>"

        Svg(
          Source = SvgSource.Parse(svgText),
          Width = Length.Px starSizePx,
          Height = Length.Px starSizePx,
          Fit = ContentFit.Contain,
          Accessibility = Accessibility(Hidden = true)
        )

      let glyph(index: int) : Blob =
        let fraction = Math.Clamp(displayed - float index, 0.0, 1.0)

        let emptyStar =
          Container(
            Position = PositionType.Relative,
            Width = Length.Px starSizePx,
            Height = Length.Px starSizePx,
            HitTestSelf = false
          )
            .Children([| star emptyColor |])

        let parts: Blob array =
          if fraction > 0.0 then
            let overlayInner =
              Container(
                Width = Length.Px starSizePx,
                Height = Length.Px starSizePx,
                FlexShrink = 0.0,
                AlignItems = AlignItems.Center,
                JustifyContent = JustifyContent.Center,
                HitTestSelf = false
              )
                .Children([| star filledColor |])

            let overlay =
              Container(
                Position = PositionType.Absolute,
                Start = Length.Px 0.0,
                Top = Length.Px 0.0,
                Bottom = Length.Px 0.0,
                Width = Length.Percent(fraction * 100.0),
                Overflow = Overflow.Hidden,
                HitTestSelf = false
              )
                .Children([| overlayInner :> Blob |])

            [| emptyStar; overlay |]
          else
            [| emptyStar |]

        Button(
          Position = PositionType.Relative,
          Width = Length.Px starSizePx,
          Height = Length.Px starSizePx,
          MinWidth = Length.Px 0.0,
          MinHeight = Length.Px 0.0,
          Padding = Edges(Length.Px 0.0),
          BorderWidth = Edges(Length.Px 0.0),
          BorderRadius = Length.Px 0.0,
          BoxShadows = Array.empty,
          BackgroundColor = Color.Transparent,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          Focusable = false,
          TabStop = false,
          Disabled = props.Disabled,
          DisabledStyle = Style(BackgroundColor = Color.Transparent),
          Accessibility = Accessibility(Hidden = true),
          OnClick =
            Callback(fun () ->
              if editable then
                commit(float(index + 1))),
          OnKeyDown = (fun ev -> onKeyDown ev),
          OnPointerDown = Callback<PointerEvent>((fun e -> onPointerDown e)),
          OnPointerMove = (fun e -> onPointerMove e),
          OnPointerUp = Callback<PointerEvent>((fun e -> onPointerUp e)),
          OnPointerCancel = Callback<PointerEvent>((fun e -> onPointerCancel e)),
          OnPointerLeave = (fun e -> onPointerLeave e)
        )
          .Children(parts)

      let cell(index: int) : Blob =
        Container(
          FlexGrow = 1.0,
          FlexBasis = Length.Px 0.0,
          MinWidth = Length.Px 0.0,
          Height = Length.Percent 100.0,
          AlignItems = AlignItems.Center,
          JustifyContent = JustifyContent.Center,
          Accessibility = Accessibility(Hidden = true)
        )
          .Children([| glyph index |])

      Container(
        Handle = handle,
        Direction = coreDirection,
        Width = Length.Px(float maximum * controlHeightPx),
        MinWidth = Length.Px 0.0,
        Height = Length.Px controlHeightPx,
        FlexDirection = FlexDirection.Row,
        Disabled = props.Disabled,
        Focusable = not props.Disabled,
        TabStop = not props.Disabled,
        Cursor = (if editable then Cursor.Pointer else Cursor.Default),
        FocusStyle =
          Style(
            OutlineWidth = Length.Px 2.0,
            OutlineColor = p.Foreground,
            OutlineOffset = Length.Px 2.0
          ),
        Accessibility = accessibility,
        OnKeyDown = (fun ev -> onKeyDown ev),
        OnPointerDown = Callback<PointerEvent>((fun e -> onPointerDown e)),
        OnPointerMove = (fun e -> onPointerMove e),
        OnPointerUp = Callback<PointerEvent>((fun e -> onPointerUp e)),
        OnPointerCancel = Callback<PointerEvent>((fun e -> onPointerCancel e)),
        OnPointerLeave = (fun e -> onPointerLeave e)
      )
        .Children([| for index in 0 .. maximum - 1 -> cell index |])

    {
      new MetroRatingCell() with
        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<float>(onChangeAction))

        override this.Build() : Blob =
          self <- ValueSome this
          view(this.Props)
    }



[<Sealed; AbstractClass>]
type MetroRating =

  static member inline mount
    (
      [<InlineIfLambda>] onChange: float -> unit,
      key: string,
      value: float,
      [<Struct>] ?maximum: int,
      [<Struct>] ?step: float,
      ?accessibilityName: string,
      [<Struct>] ?readOnly: bool,
      [<Struct>] ?disabled: bool
    ) : Blob =
    let props = {
      MetroRating.defaults value with
          Maximum = ValueOption.defaultValue 5 maximum
          Step = ValueOption.defaultValue 1.0 step
          AccessibilityName = accessibilityName |> Option.toValueOption
          ReadOnly = ValueOption.defaultValue false readOnly
          Disabled = ValueOption.defaultValue false disabled
    }

    Cell.Mount<MetroRatingProps, MetroRatingCell>(
      props,
      factory = (fun () -> MetroRating.create(onChange)),
      key = key
    )
