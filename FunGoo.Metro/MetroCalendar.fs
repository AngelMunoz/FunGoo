namespace FunGoo.Metro

open System
open System.Collections.Generic
open System.Globalization
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroCalendarProps = {
  Value: DateOnly voption
  Month: DateOnly voption
  Minimum: DateOnly voption
  Maximum: DateOnly voption
  Today: DateOnly voption
  FirstDayOfWeek: DayOfWeek voption
  Width: Length voption
  DayHeight: float
  Disabled: bool
  AccessibilityName: string voption
}

[<Struct; NoComparison>]
type MetroCalendarInput = {
  Value: Nullable<DateOnly>
  Month: Nullable<DateOnly>
  Minimum: Nullable<DateOnly>
  Maximum: Nullable<DateOnly>
  Today: Nullable<DateOnly>
  FirstDayOfWeek: Nullable<DayOfWeek>
  Width: Nullable<Length>
  DayHeight: Nullable<float>
  Disabled: bool
  AccessibilityName: string
}

[<Struct; NoComparison>]
type MetroCalendarEvent =
  | DateSelected of date: DateOnly
  | MonthChanged of firstOfMonth: DateOnly

/// Stateful Metro calendar cell. `MetroCalendar.create` makes the cell.
[<AbstractClass>]
type MetroCalendarCell() =
  inherit Cell<MetroCalendarProps>()

  abstract View: Blob

  // Gives an event of this cell to the host cell. The owner rule then
  // rebuilds the host cell.
  member this.Raise
    (callback: MetroCalendarEvent -> unit, value: MetroCalendarEvent)
    =
    callback(value)

  member this.RebuildCell() = this.Rebuild()

[<Struct; NoComparison>]
type MetroCalendarDatePickerProps = {
  Value: DateOnly voption
  Open: bool voption
  AllowEmpty: bool
  Minimum: DateOnly voption
  Maximum: DateOnly voption
  Today: DateOnly voption
  FirstDayOfWeek: DayOfWeek voption
  Placeholder: string voption
  Width: Length voption
  PopupWidth: float
  Disabled: bool
  ReadOnly: bool
  AccessibilityName: string voption
}

[<Struct; NoComparison>]
type MetroCalendarDatePickerInput = {
  Value: Nullable<DateOnly>
  Open: Nullable<bool>
  AllowEmpty: Nullable<bool>
  Minimum: Nullable<DateOnly>
  Maximum: Nullable<DateOnly>
  Today: Nullable<DateOnly>
  FirstDayOfWeek: Nullable<DayOfWeek>
  Placeholder: string
  Width: Nullable<Length>
  PopupWidth: Nullable<float>
  Disabled: bool
  ReadOnly: bool
  AccessibilityName: string
}

[<Struct; NoComparison>]
type MetroCalendarDatePickerEvent =
  | ValueChanged of date: DateOnly voption
  | OpenChanged of isOpen: bool
  | InvalidInput of rawText: string

/// Stateful Metro calendar date picker cell. `MetroCalendarDatePicker.create` makes the cell.
[<AbstractClass>]
type MetroCalendarDatePickerCell() =
  inherit Cell<MetroCalendarDatePickerProps>()

  abstract View: Blob

  // Gives an event of this cell to the host cell. The owner rule then
  // rebuilds the host cell.
  member this.Raise
    (
      callback: MetroCalendarDatePickerEvent -> unit,
      value: MetroCalendarDatePickerEvent
    ) =
    callback(value)

  member this.RebuildCell() = this.Rebuild()

module CalendarInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroBorder = Edges(Length.Px 0.0)
  let metroBorder = Edges(Length.Px 2.0)
  let controlHeightPx = 36.0

  [<Literal>]
  let defaultDayPx = 36.0

  [<Literal>]
  let defaultPopupPx = 300.0

  let toNullable(opt: 'T voption) : Nullable<'T> =
    opt |> ValueOption.map Nullable |> ValueOption.defaultValue(Nullable())

  let resolveDayHeight(value: float) : float =
    if Double.IsFinite value && value > 0.0 then
      value
    else
      defaultDayPx

  let resolvePopupWidth(value: float) : float =
    if Double.IsFinite value && value > 40.0 then
      value
    else
      defaultPopupPx

  let culture() : CultureInfo =
    let current = CultureInfo.CurrentCulture

    if current.DateTimeFormat.Calendar :? GregorianCalendar then
      current
    else
      CultureInfo.InvariantCulture

  let startOfMonth(date: DateOnly) : DateOnly =
    DateOnly(date.Year, date.Month, 1)

  let isAllowed(props: MetroCalendarProps, date: DateOnly) : bool =
    not props.Disabled
    && (props.Minimum
        |> ValueOption.map(fun min -> date >= min)
        |> ValueOption.defaultValue true)
    && (props.Maximum
        |> ValueOption.map(fun max -> date <= max)
        |> ValueOption.defaultValue true)

  let dateAllowed(props: MetroCalendarDatePickerProps, date: DateOnly) : bool =
    (props.Minimum
     |> ValueOption.map(fun min -> date >= min)
     |> ValueOption.defaultValue true)
    && (props.Maximum
        |> ValueOption.map(fun max -> date <= max)
        |> ValueOption.defaultValue true)

  let inMonth
    (props: MetroCalendarProps, month: DateOnly, preferredDay: int)
    : DateOnly voption =
    let count = DateTime.DaysInMonth(month.Year, month.Month)
    let day = min count (max 1 preferredDay)

    let tryDay(candidate: int) : DateOnly voption =
      if candidate >= 1 && candidate <= count then
        let date = DateOnly(month.Year, month.Month, candidate)
        if isAllowed(props, date) then ValueSome date else ValueNone
      else
        ValueNone

    let mutable result = tryDay day
    let mutable distance = 1

    while result.IsNone && distance <= count do
      result <-
        result |> ValueOption.orElseWith(fun () -> tryDay(day + distance))

      result <-
        result |> ValueOption.orElseWith(fun () -> tryDay(day - distance))

      distance <- distance + 1

    result

  let canMonth(props: MetroCalendarProps, month: DateOnly, delta: int) : bool =
    let number = (month.Year - 1) * 12 + (month.Month - 1) + delta

    if props.Disabled || number < 0 || number >= 9999 * 12 then
      false
    else
      let target = month.AddMonths(delta)

      (props.Minimum
       |> ValueOption.map(fun min -> target >= startOfMonth min)
       |> ValueOption.defaultValue true)
      && (props.Maximum
          |> ValueOption.map(fun max -> target <= startOfMonth max)
          |> ValueOption.defaultValue true)

  let coreDirection() : Nullable<Direction> =
    match Goo.Theme.Read() with
    | null -> Nullable()
    | coreTheme -> coreTheme.Direction

  let rightToLeft(direction: Nullable<Direction>) : bool =
    (direction |> ValueOption.ofNullable) = ValueSome Direction.RightToLeft

[<RequireQualifiedAccess>]
module MetroCalendar =

  let defaultDayHeightPx = CalendarInternals.defaultDayPx

  let defaults(value: DateOnly voption) : MetroCalendarProps = {
    Value = value
    Month = ValueNone
    Minimum = ValueNone
    Maximum = ValueNone
    Today = ValueNone
    FirstDayOfWeek = ValueNone
    Width = ValueNone
    DayHeight = defaultDayHeightPx
    Disabled = false
    AccessibilityName = ValueNone
  }

  let toData(props: MetroCalendarProps) : MetroCalendarInput = {
    Value = CalendarInternals.toNullable props.Value
    Month = CalendarInternals.toNullable props.Month
    Minimum = CalendarInternals.toNullable props.Minimum
    Maximum = CalendarInternals.toNullable props.Maximum
    Today = CalendarInternals.toNullable props.Today
    FirstDayOfWeek = CalendarInternals.toNullable props.FirstDayOfWeek
    Width = CalendarInternals.toNullable props.Width
    DayHeight = Nullable(CalendarInternals.resolveDayHeight props.DayHeight)
    Disabled = props.Disabled
    AccessibilityName = ValueOption.defaultValue null props.AccessibilityName
  }

  let createWithEscape
    (onEvent: MetroCalendarEvent -> unit, onEscape: (unit -> unit) voption)
    : MetroCalendarCell =
    let handles = Dictionary<int, ElementHandle>()
    let rootHandle = ElementHandle()
    let mutable active: DateOnly voption = ValueNone
    let mutable ownedMonth = DateOnly(2026, 1, 1)
    let mutable month = ownedMonth
    let mutable lastValue: DateOnly voption = ValueNone
    let mutable focusedDay: DateOnly voption = ValueNone
    let mutable pending: DateOnly voption = ValueNone
    let mutable firstWeekday = DayOfWeek.Sunday
    let mutable initialized = false
    let mutable self: MetroCalendarCell voption = ValueNone
    let mutable lastView: Blob = Unchecked.defaultof<Blob>

    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroCalendarEvent> voption = ValueNone

    let rebuildCell() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let raiseEvent(value: MetroCalendarEvent) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, value))

    let tryPendingFocus() : unit =
      match pending with
      | ValueSome target ->
        match handles.TryGetValue target.DayNumber with
        | true, handle when handle.IsMounted ->
          pending <- ValueNone
          handle.Focus() |> ignore
          handle.ScrollIntoView() |> ignore
        | _ -> ()
      | ValueNone -> ()

    let handleFor(date: DateOnly) : ElementHandle =
      match handles.TryGetValue date.DayNumber with
      | true, handle -> handle
      | false, _ ->
        let handle = ElementHandle()
        handle.add_MetricsChanged(fun _ -> tryPendingFocus())
        handles[date.DayNumber] <- handle
        handle

    let view(props: MetroCalendarProps) : Blob =
      let theme = Metro.read()
      let p = theme.Palette
      let a = theme.Accent
      let culture = CalendarInternals.culture()

      let firstDayRaw =
        props.FirstDayOfWeek
        |> ValueOption.defaultValue culture.DateTimeFormat.FirstDayOfWeek

      let firstDay = enum<DayOfWeek>(((int firstDayRaw % 7) + 7) % 7)

      let today =
        props.Today
        |> ValueOption.defaultValue(DateOnly.FromDateTime(DateTime.Today))

      if initialized && firstDay <> firstWeekday then
        pending <- focusedDay

      firstWeekday <- firstDay

      if
        not initialized
        || (props.Month.IsNone && props.Value.IsSome && props.Value <> lastValue)
      then
        ownedMonth <-
          CalendarInternals.startOfMonth(
            props.Value |> ValueOption.defaultValue today
          )

        initialized <- true

      lastValue <- props.Value

      month <-
        CalendarInternals.startOfMonth(
          props.Month |> ValueOption.defaultValue ownedMonth
        )

      month <-
        props.Minimum
        |> ValueOption.filter(fun min ->
          month < CalendarInternals.startOfMonth min)
        |> ValueOption.map(fun min -> CalendarInternals.startOfMonth min)
        |> ValueOption.defaultValue month

      month <-
        props.Maximum
        |> ValueOption.filter(fun max ->
          month > CalendarInternals.startOfMonth max)
        |> ValueOption.map(fun max -> CalendarInternals.startOfMonth max)
        |> ValueOption.defaultValue month

      if props.Month.IsNone then
        ownedMonth <- month

      let activeOk =
        active
        |> ValueOption.exists(fun date ->
          date.Year = month.Year
          && date.Month = month.Month
          && CalendarInternals.isAllowed(props, date))

      if not activeOk then
        let candidate =
          props.Value
          |> ValueOption.filter(fun value ->
            CalendarInternals.startOfMonth value = month)
          |> ValueOption.map(fun value -> value.Day)
          |> ValueOption.defaultValue today.Day

        active <- CalendarInternals.inMonth(props, month, candidate)

      let focusDate(date: DateOnly) : unit =
        active <- ValueSome date
        let handle = handleFor date
        let focusedNow: bool = handle.Focus()

        pending <- if focusedNow then ValueNone else ValueSome date

        if focusedNow then
          handle.ScrollIntoView() |> ignore

        rebuildCell()

      let showMonth(value: DateOnly) : unit =
        ownedMonth <- CalendarInternals.startOfMonth value
        raiseEvent(MetroCalendarEvent.MonthChanged ownedMonth)
        rebuildCell()

      let moveMonth(delta: int) : unit =
        if CalendarInternals.canMonth(props, month, delta) then
          let target = month.AddMonths(delta)

          let preferred =
            active
            |> ValueOption.map(fun date -> date.Day)
            |> ValueOption.defaultValue 1

          let date = CalendarInternals.inMonth(props, target, preferred)
          showMonth(target)
          date |> ValueOption.iter focusDate

      let select(date: DateOnly) : unit =
        if CalendarInternals.isAllowed(props, date) then
          if CalendarInternals.startOfMonth date <> month then
            showMonth(date)

          raiseEvent(MetroCalendarEvent.DateSelected date)

      let moveTo(id: string) : unit =
        match Int32.TryParse id with
        | true, dayNumber when
          dayNumber >= DateOnly.MinValue.DayNumber
          && dayNumber <= DateOnly.MaxValue.DayNumber
          ->
          let date = DateOnly.FromDayNumber(dayNumber)

          if CalendarInternals.startOfMonth date <> month then
            showMonth(date)

          focusDate(date)
        | _ -> ()

      let rootKeyDown(ev: KeyEvent) : bool =
        match ev.Key with
        | Key.Escape ->
          match onEscape with
          | ValueSome action ->
            ev.PreventDefault()
            ev.StopPropagation()

            if not ev.Repeat then
              action()

            true
          | ValueNone -> false
        | Key.PageUp ->
          ev.PreventDefault()
          ev.StopPropagation()
          moveMonth(if ev.Modifiers.HasShift then -12 else -1)
          true
        | Key.PageDown ->
          ev.PreventDefault()
          ev.StopPropagation()
          moveMonth(if ev.Modifiers.HasShift then 12 else 1)
          true
        | _ -> false

      let direction = CalendarInternals.coreDirection()
      let rtl = CalendarInternals.rightToLeft direction

      let scaledFont =
        MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

      let captionFont =
        MetroTypography.size MetroTextRole.Caption * theme.TextScaleFactor

      let titleSpec = MetroTypography.spec MetroTextRole.Subheader
      let titleFont = titleSpec.FontSize * theme.TextScaleFactor
      let dayHeight = CalendarInternals.resolveDayHeight props.DayHeight

      let width = props.Width |> ValueOption.defaultValue(Length.Px 280.0)

      let accName =
        props.AccessibilityName
        |> ValueOption.filter(fun name -> not(isNull name))
        |> ValueOption.defaultValue "Calendar"

      let focusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = a.Base,
          OutlineOffset = Length.Px(-2.0)
        )

      let title = month.ToString("MMMM yyyy", culture)

      let navButton(delta: int) : Blob =
        let enabled = CalendarInternals.canMonth(props, month, delta)
        let label = if delta < 0 then "Previous month" else "Next month"
        let glyph = if delta < 0 then "‹" else "›"

        let glyphColor = if enabled then p.Foreground else p.ForegroundDisabled

        let glyphText: Blob =
          Text(
            Content = glyph,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px titleFont,
            Color = glyphColor
          )

        Button(
          Key = (if delta < 0 then "previous" else "next"),
          Width = Length.Px CalendarInternals.controlHeightPx,
          Height = Length.Px CalendarInternals.controlHeightPx,
          FlexShrink = 0.0,
          Padding = Edges(Length.Px 0.0),
          BackgroundColor = Color.Transparent,
          BorderRadius = CalendarInternals.zeroRadius,
          BoxShadows = CalendarInternals.emptyShadows,
          BorderWidth = CalendarInternals.zeroBorder,
          Color = glyphColor,
          Cursor = (if enabled then Cursor.Pointer else Cursor.Default),
          Focusable = enabled,
          Disabled = not enabled,
          DisabledStyle =
            Style(
              BackgroundColor = Color.Transparent,
              Color = p.ForegroundDisabled
            ),
          HoverStyle = Style(BackgroundColor = p.Hover),
          ActiveStyle = Style(BackgroundColor = p.Active),
          FocusStyle = focusStyle,
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          OnClick = Callback(fun () -> moveMonth delta),
          OnFocus = Callback<FocusEvent>(fun ev -> ev.StopPropagation()),
          Accessibility =
            Accessibility(Role = AccessibilityRole.Button, Name = label)
        )
          .Children([| glyphText |])

      let heading: Blob =
        let titleText: Blob =
          Text(
            Key = "month",
            Content = title,
            FlexGrow = 1.0,
            MinWidth = Length.Px 0.0,
            TextAlign = TextAlign.Center,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px titleFont,
            FontWeight = float titleSpec.FontWeight,
            Color = p.Foreground,
            Accessibility =
              Accessibility(
                Role = AccessibilityRole.Heading,
                Name = title,
                Level = 2,
                Live = AccessibilityLive.Polite
              )
          )

        let headingChildren: Blob array = [|
          navButton(-1)
          titleText
          navButton(1)
        |]

        Container(
          Key = "heading",
          MinHeight = Length.Px(max CalendarInternals.controlHeightPx dayHeight),
          FlexShrink = 0.0,
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          Gap = Length.Px MetroSpacing.sm
        )
          .Children(headingChildren)

      let weekdayRow: Blob =
        let labels = ResizeArray<Blob>()

        for column in 0..6 do
          let day = enum<DayOfWeek>(((int firstDay + column) % 7))

          let label: Blob =
            Text(
              Key = $"weekday-{column}",
              Content = culture.DateTimeFormat.GetShortestDayName(day),
              FlexGrow = 1.0,
              FlexBasis = Length.Px 0.0,
              MinWidth = Length.Px 0.0,
              TextAlign = TextAlign.Center,
              FontFamily = theme.FontFamily,
              FontSize = Length.Px captionFont,
              FontWeight = 400.0,
              Color = p.ForegroundSecondary,
              Accessibility =
                Accessibility(
                  Role = AccessibilityRole.ColumnHeader,
                  Name = culture.DateTimeFormat.GetDayName(day)
                )
            )

          labels.Add(label)

        Container(
          Key = "weekdays",
          Height = Length.Px 24.0,
          FlexDirection = FlexDirection.Row,
          Accessibility = Accessibility(Role = AccessibilityRole.Row)
        )
          .Children(labels.ToArray())

      let offset = ((int month.DayOfWeek - int firstDay) % 7 + 7) % 7
      let firstNumber = month.DayNumber - offset

      let visibleDates: DateOnly array = [|
        for week in 0..5 do
          for column in 0..6 do
            let number = firstNumber + week * 7 + column

            if
              number >= DateOnly.MinValue.DayNumber
              && number <= DateOnly.MaxValue.DayNumber
            then
              DateOnly.FromDayNumber(number)
      |]

      let visibleNumbers =
        HashSet<int>(visibleDates |> Array.map(fun date -> date.DayNumber))

      let staleNumbers = [|
        for pair in handles do
          if not(visibleNumbers.Contains pair.Key) then
            pair.Key
      |]

      for number in staleNumbers do
        handles.Remove(number) |> ignore

      let isDisabledId(id: string) : bool =
        match Int32.TryParse id with
        | true, dayNumber when
          dayNumber >= DateOnly.MinValue.DayNumber
          && dayNumber <= DateOnly.MaxValue.DayNumber
          ->
          not(
            CalendarInternals.isAllowed(
              props,
              DateOnly.FromDayNumber(dayNumber)
            )
          )
        | _ -> true

      let sharedFocus: MetroRovingFocus = {
        Ids = visibleDates |> Array.map(fun date -> string date.DayNumber)
        ActiveId = active |> ValueOption.map(fun date -> string date.DayNumber)
        Orientation = AccessibilityOrientation.Unspecified
        Columns = 7
        Wrap = false
        RightToLeft = rtl
        IsDisabled = isDisabledId
        OnMove = moveTo
      }

      let anyEnabled =
        sharedFocus.Ids |> Array.exists(fun id -> not(isDisabledId id))

      let dayButton(date: DateOnly) : Blob =
        let isSelected = props.Value = ValueSome date
        let isToday = date = today
        let currentMonthDay = CalendarInternals.startOfMonth date = month
        let disabledDay = not(CalendarInternals.isAllowed(props, date))
        let id = string date.DayNumber

        let roving: MetroRovingFocus = {
          sharedFocus with
              ActiveId = ValueSome id
        }

        let marked = isSelected || isToday

        let background =
          if isSelected then
            (if theme.HighContrast then p.Highlight else a.Base)
          else
            Color.Transparent

        let labelColor =
          if disabledDay then
            p.ForegroundDisabled
          elif isSelected then
            (if theme.HighContrast then p.Foreground else a.OnAccent)
          elif not currentMonthDay then
            p.ForegroundSecondary
          else
            p.Foreground

        let label: Blob =
          Text(
            Content = date.Day.ToString(culture),
            FontFamily = theme.FontFamily,
            FontSize = Length.Px scaledFont,
            FontWeight = 400.0,
            Color = labelColor,
            TextAlign = TextAlign.Center
          )

        Button(
          Key = id,
          Handle = handleFor date,
          FlexGrow = 1.0,
          FlexBasis = Length.Px 0.0,
          MinWidth = Length.Px 0.0,
          Height = Length.Px dayHeight,
          Padding = Edges(Length.Px 0.0),
          BorderRadius = CalendarInternals.zeroRadius,
          BoxShadows = CalendarInternals.emptyShadows,
          BorderWidth =
            (if marked then
               CalendarInternals.metroBorder
             else
               CalendarInternals.zeroBorder),
          BorderColor =
            Edges<Color>(if theme.HighContrast then p.Foreground else a.Base),
          BackgroundColor = background,
          Color = labelColor,
          Cursor = (if disabledDay then Cursor.Default else Cursor.Pointer),
          Focusable = not disabledDay,
          TabStop = MetroRovingFocus.tabStop(sharedFocus, id),
          Disabled = disabledDay,
          DisabledStyle =
            Style(
              BackgroundColor = Color.Transparent,
              Color = p.ForegroundDisabled
            ),
          HoverStyle =
            Style(BackgroundColor = (if isSelected then a.Light else p.Hover)),
          ActiveStyle =
            Style(BackgroundColor = (if isSelected then a.Dark else p.Active)),
          FocusStyle = focusStyle,
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          OnClick = Callback(fun () -> select date),
          OnFocus =
            Callback<FocusEvent>(fun ev ->
              ev.StopPropagation()

              if active <> ValueSome date then
                active <- ValueSome date
                focusedDay <- ValueSome date
                rebuildCell()),
          OnBlur =
            Callback<FocusEvent>(fun _ ->
              if focusedDay = ValueSome date then
                focusedDay <- ValueNone),
          OnKeyDown =
            (fun ev ->
              if
                ev.Key = Key.Escape
                || ev.Key = Key.PageUp
                || ev.Key = Key.PageDown
              then
                rootKeyDown ev
              else
                MetroRovingFocus.handle(roving, ev)),
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.GridCell,
              Name = date.ToString("D", culture),
              Selected = Nullable isSelected,
              Description = (if isToday then "Today" else "")
            )
        )
          .Children([| label |])

      let grid: Blob =
        let rows = ResizeArray<Blob>()
        rows.Add(weekdayRow)

        for week in 0..5 do
          let cells = ResizeArray<Blob>()

          for column in 0..6 do
            let number = firstNumber + week * 7 + column

            if
              number < DateOnly.MinValue.DayNumber
              || number > DateOnly.MaxValue.DayNumber
            then
              let empty: Blob =
                Container(
                  Key = $"empty-{column}",
                  FlexGrow = 1.0,
                  FlexBasis = Length.Px 0.0,
                  Height = Length.Px dayHeight,
                  Accessibility = Accessibility(Hidden = true)
                )

              cells.Add(empty)
            else
              cells.Add(dayButton(DateOnly.FromDayNumber(number)))

          let row: Blob =
            Container(
              Key = $"week-{firstNumber + week * 7}",
              FlexDirection = FlexDirection.Row,
              Gap = Length.Px MetroSpacing.xs,
              Accessibility = Accessibility(Role = AccessibilityRole.Row)
            )
              .Children(cells.ToArray())

          rows.Add(row)

        Container(
          Key = "grid",
          Gap = Length.Px MetroSpacing.xs,
          Accessibility =
            Accessibility(Role = AccessibilityRole.Grid, Name = title)
        )
          .Children(rows.ToArray())

      Container(
        Key = "metro-calendar",
        Handle = rootHandle,
        Direction = direction,
        Focusable = not props.Disabled,
        TabStop = (active.IsNone && not props.Disabled && not anyEnabled),
        Disabled = props.Disabled,
        Width = width,
        MinWidth = Length.Px 0.0,
        Padding = Edges(Length.Px MetroSpacing.md),
        Gap = Length.Px MetroSpacing.sm,
        FlexDirection = FlexDirection.Column,
        BackgroundColor = p.BackgroundAlt,
        BorderRadius = CalendarInternals.zeroRadius,
        BoxShadows = CalendarInternals.emptyShadows,
        BorderWidth =
          (if theme.HighContrast then
             CalendarInternals.metroBorder
           else
             CalendarInternals.zeroBorder),
        BorderColor =
          Edges<Color>(
            if theme.HighContrast then p.Foreground else p.BorderStrong
          ),
        Color = p.Foreground,
        OnFocus =
          Callback<FocusEvent>(fun ev ->
            ev.StopPropagation()
            active |> ValueOption.iter focusDate),
        OnKeyDown = (fun ev -> rootKeyDown ev),
        Accessibility =
          Accessibility(Role = AccessibilityRole.Group, Name = accName)
      )
        .Children([| heading; grid |])

    {
      new MetroCalendarCell() with
        override _.View = lastView

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroCalendarEvent>(onEventAction))

        override this.Build() : Blob =
          self <- ValueSome this
          let built = view(this.Props)
          lastView <- built
          built
    }

  let create(onEvent: MetroCalendarEvent -> unit) : MetroCalendarCell =
    createWithEscape(onEvent, ValueNone)

[<Sealed; AbstractClass>]
type MetroCalendar =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: MetroCalendarEvent -> unit,
      [<Struct>] ?value: DateOnly,
      [<Struct>] ?month: DateOnly,
      [<Struct>] ?width: Length,
      [<Struct>] ?dayHeight: float,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string,
      [<Struct>] ?minimum: DateOnly,
      [<Struct>] ?maximum: DateOnly,
      [<Struct>] ?today: DateOnly,
      [<Struct>] ?firstDayOfWeek: DayOfWeek
    ) : Blob =
    Cell.Mount<MetroCalendarProps, MetroCalendarCell>(
      {
        MetroCalendar.defaults(value) with
            Month = month
            Width = width
            DayHeight =
              ValueOption.defaultValue
                MetroCalendar.defaultDayHeightPx
                dayHeight
            Disabled = ValueOption.defaultValue false disabled
            AccessibilityName = accessibilityName |> Option.toValueOption
            Minimum = minimum
            Maximum = maximum
            Today = today
            FirstDayOfWeek = firstDayOfWeek
      },
      factory = (fun () -> MetroCalendar.create onEvent),
      key = key
    )

[<RequireQualifiedAccess>]
module MetroCalendarDatePicker =

  let defaultPopupWidthPx = CalendarInternals.defaultPopupPx

  let defaults(value: DateOnly voption) : MetroCalendarDatePickerProps = {
    Value = value
    Open = ValueNone
    AllowEmpty = true
    Minimum = ValueNone
    Maximum = ValueNone
    Today = ValueNone
    FirstDayOfWeek = ValueNone
    Placeholder = ValueNone
    Width = ValueNone
    PopupWidth = defaultPopupWidthPx
    Disabled = false
    ReadOnly = false
    AccessibilityName = ValueNone
  }

  let toData
    (props: MetroCalendarDatePickerProps)
    : MetroCalendarDatePickerInput = {
    Value = CalendarInternals.toNullable props.Value
    Open = CalendarInternals.toNullable props.Open
    AllowEmpty = Nullable props.AllowEmpty
    Minimum = CalendarInternals.toNullable props.Minimum
    Maximum = CalendarInternals.toNullable props.Maximum
    Today = CalendarInternals.toNullable props.Today
    FirstDayOfWeek = CalendarInternals.toNullable props.FirstDayOfWeek
    Placeholder = ValueOption.defaultValue null props.Placeholder
    Width = CalendarInternals.toNullable props.Width
    PopupWidth = Nullable(CalendarInternals.resolvePopupWidth props.PopupWidth)
    Disabled = props.Disabled
    ReadOnly = props.ReadOnly
    AccessibilityName = ValueOption.defaultValue null props.AccessibilityName
  }

  let create
    (onEvent: MetroCalendarDatePickerEvent -> unit)
    : MetroCalendarDatePickerCell =
    let entryHandle = ElementHandle()
    let fieldHandle = ElementHandle()
    let calendarHandle = ElementHandle()
    let issueHandle = ElementHandle()
    let mutable draft = ""
    let mutable dirty = false
    let mutable invalid = false
    let mutable ownedOpen = false
    let mutable focused = false
    let mutable initialized = false
    let mutable lastValue: DateOnly voption = ValueNone
    let mutable fieldWidth = 0.0
    let mutable openRequested = false
    let mutable self: MetroCalendarDatePickerCell voption = ValueNone
    let mutable lastView: Blob = Unchecked.defaultof<Blob>

    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroCalendarDatePickerEvent> voption =
      ValueNone

    let rebuildCell() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let raiseEvent(value: MetroCalendarDatePickerEvent) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, value))

    fieldHandle.add_MetricsChanged(fun metrics ->
      if metrics.IsMounted && fieldWidth <> metrics.BorderBox.Width then
        fieldWidth <- metrics.BorderBox.Width

        if openRequested then
          rebuildCell())

    let view(props: MetroCalendarDatePickerProps) : Blob =
      let theme = Metro.read()
      let p = theme.Palette
      let a = theme.Accent
      let culture = CalendarInternals.culture()
      let direction = CalendarInternals.coreDirection()
      let rtl = CalendarInternals.rightToLeft direction

      let scaledFont =
        MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

      let captionFont =
        MetroTypography.size MetroTextRole.Caption * theme.TextScaleFactor

      let accName =
        props.AccessibilityName
        |> ValueOption.filter(fun name -> not(isNull name))
        |> ValueOption.defaultValue "Date"

      let placeholderText =
        props.Placeholder
        |> ValueOption.filter(fun text -> not(isNull text))
        |> ValueOption.defaultValue "Choose a date"

      let width = props.Width |> ValueOption.defaultValue(Length.Px 280.0)

      let popupWidth = CalendarInternals.resolvePopupWidth props.PopupWidth

      let requestedOpen = props.Open |> ValueOption.defaultValue ownedOpen

      let canOpen = not props.Disabled && not props.ReadOnly
      let isOpen = canOpen && requestedOpen
      openRequested <- requestedOpen

      let display(value: DateOnly voption) : string =
        value
        |> ValueOption.map(fun date -> date.ToString("d", culture))
        |> ValueOption.defaultValue ""

      let valueInvalid =
        props.Value
        |> ValueOption.exists(fun date ->
          not(CalendarInternals.dateAllowed(props, date)))

      if not initialized || props.Value <> lastValue then
        draft <- display props.Value
        dirty <- false
        invalid <- valueInvalid
        initialized <- true
      elif not dirty then
        draft <- display props.Value
        invalid <- valueInvalid

      lastValue <- props.Value

      let setOpen(value: bool) : unit =
        if canOpen then
          ownedOpen <- value
          raiseEvent(MetroCalendarDatePickerEvent.OpenChanged value)
          rebuildCell()

      let escape() : unit =
        draft <- display props.Value
        dirty <- false
        invalid <- false
        setOpen(false)

      let applyValue(value: DateOnly voption) : unit =
        draft <- display value
        dirty <- false
        invalid <- false

        if value <> props.Value then
          raiseEvent(MetroCalendarDatePickerEvent.ValueChanged value)

        rebuildCell()

      let reject() : unit =
        invalid <- true
        raiseEvent(MetroCalendarDatePickerEvent.InvalidInput draft)
        rebuildCell()

      let submit() : unit =
        if canOpen && dirty then
          if String.IsNullOrWhiteSpace draft then
            if props.AllowEmpty then applyValue(ValueNone) else reject()
          else
            let mutable parsed = Unchecked.defaultof<DateOnly>

            let ok =
              DateOnly.TryParse(draft, culture, DateTimeStyles.None, &parsed)

            if ok && CalendarInternals.dateAllowed(props, parsed) then
              applyValue(ValueSome parsed)
            else
              reject()

      let selected(date: DateOnly) : unit =
        if canOpen && CalendarInternals.dateAllowed(props, date) then
          applyValue(ValueSome date)
          setOpen(false)

      let edited(text: string) : unit =
        draft <- if isNull text then "" else text
        dirty <- true
        invalid <- false
        rebuildCell()

      let blur() : unit =
        focused <- false
        rebuildCell()

        if not requestedOpen then
          submit()

      let inputKey(ev: KeyEvent) : bool =
        if not canOpen then
          false
        else
          match ev.Key with
          | Key.Escape ->
            ev.PreventDefault()
            ev.StopPropagation()

            if not ev.Repeat then
              escape()

            true
          | Key.F4 ->
            ev.PreventDefault()
            ev.StopPropagation()
            setOpen(true)
            true
          | Key.Down when ev.Modifiers.HasAlt ->
            ev.PreventDefault()
            ev.StopPropagation()
            setOpen(true)
            true
          | _ -> false

      let focusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = a.Base,
          OutlineOffset = Length.Px 2.0
        )

      let borderColor =
        if invalid then
          p.Danger
        elif focused && not props.Disabled then
          (if theme.HighContrast then p.Foreground else a.Base)
        elif theme.HighContrast then
          p.Foreground
        else
          p.BorderStrong

      let controlsHandle: ElementHandle array = [| calendarHandle |]

      let issueHandles: ElementHandle array =
        if invalid then [| issueHandle |] else Array.empty

      let entry: Blob =
        TextEntry(
          Key = "entry",
          Handle = entryHandle,
          FlexGrow = 1.0,
          FlexBasis = Length.Px 0.0,
          MinWidth = Length.Px 0.0,
          Height = Length.Percent 100.0,
          Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
          BackgroundColor = Color.Transparent,
          Color = p.Foreground,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px scaledFont,
          SelectionColor = a.Base.WithAlpha(0.35),
          PlaceholderColor = p.ForegroundSecondary,
          Cursor = Cursor.Text,
          Value = draft,
          Placeholder = placeholderText,
          Disabled = props.Disabled,
          ReadOnly = props.ReadOnly,
          Focusable = not props.Disabled,
          OnChange = Callback<string>(edited),
          OnSubmit = Callback<string>(fun _ -> submit()),
          OnFocus =
            Callback<FocusEvent>(fun _ ->
              focused <- true
              rebuildCell()),
          OnBlur = Callback<FocusEvent>(fun _ -> blur()),
          OnKeyDown = (fun ev -> inputKey ev),
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          FocusStyle = Style(OutlineWidth = Length.Px 0.0),
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.TextInput,
              Name = accName,
              Invalid = Nullable invalid,
              Required = Nullable(not props.AllowEmpty),
              ReadOnly = Nullable props.ReadOnly,
              Relationships =
                AccessibilityRelationships(
                  Controls = controlsHandle,
                  ErrorMessage = issueHandles
                )
            )
        )

      let openButton: Blob =
        let iconColor =
          if props.Disabled || props.ReadOnly then
            p.ForegroundDisabled
          else
            a.Base

        let icon: Blob = MetroIcons.Create("calendar_today", 18.0, iconColor)

        Button(
          Key = "open",
          Width = Length.Px CalendarInternals.controlHeightPx,
          Height = Length.Percent 100.0,
          FlexShrink = 0.0,
          Padding = Edges(Length.Px 0.0),
          BackgroundColor = Color.Transparent,
          BorderRadius = CalendarInternals.zeroRadius,
          BoxShadows = CalendarInternals.emptyShadows,
          BorderWidth = CalendarInternals.zeroBorder,
          Cursor =
            (if props.Disabled || props.ReadOnly then
               Cursor.Default
             else
               Cursor.Pointer),
          Focusable = canOpen,
          TabStop = canOpen,
          Disabled = (props.Disabled || props.ReadOnly),
          DisabledStyle = Style(BackgroundColor = Color.Transparent),
          HoverStyle = Style(BackgroundColor = p.Hover),
          ActiveStyle = Style(BackgroundColor = p.Active),
          FocusStyle = focusStyle,
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          OnClick = Callback(fun () -> setOpen(not isOpen)),
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.Button,
              Name = accName + " calendar",
              HasPopup = Nullable true,
              Expanded = Nullable isOpen,
              Relationships =
                AccessibilityRelationships(Controls = controlsHandle)
            )
        )
          .Children([| icon |])

      let field: Blob =
        let fieldChildren: Blob array = [| entry; openButton |]

        Container(
          Key = "field",
          Handle = fieldHandle,
          Direction = direction,
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          Height = Length.Px CalendarInternals.controlHeightPx,
          BackgroundColor = p.Background,
          BorderColor = Edges<Color>(borderColor),
          BorderWidth = CalendarInternals.metroBorder,
          BorderRadius = CalendarInternals.zeroRadius,
          BoxShadows = CalendarInternals.emptyShadows
        )
          .Children(fieldChildren)

      let popupPortal() : Blob =
        let calProps: MetroCalendarProps = {
          MetroCalendar.defaults(props.Value) with
              Month = ValueNone
              Minimum = props.Minimum
              Maximum = props.Maximum
              Today = props.Today
              FirstDayOfWeek = props.FirstDayOfWeek
              Width = ValueSome(Length.Percent 100.0)
              DayHeight = MetroCalendar.defaultDayHeightPx
              Disabled = props.Disabled
              AccessibilityName = ValueSome(accName + " calendar")
        }

        let calendarEvent(event: MetroCalendarEvent) : unit =
          match event with
          | MetroCalendarEvent.DateSelected date -> selected(date)
          | MetroCalendarEvent.MonthChanged _ -> ()

        let mountedCalendar: Blob =
          Cell.Mount<MetroCalendarProps, MetroCalendarCell>(
            calProps,
            factory =
              (fun () ->
                MetroCalendar.createWithEscape(calendarEvent, ValueSome escape)),
            key = "calendar"
          )

        let panelChildren: Blob array = [| mountedCalendar |]

        let panel: Blob =
          Container(
            Key = "date-picker-popup-panel",
            Width = Length.Px(max popupWidth fieldWidth),
            MinWidth = Length.Px 0.0,
            Padding = Edges(Length.Px 0.0),
            BackgroundColor = p.BackgroundAlt,
            BorderRadius = CalendarInternals.zeroRadius,
            BoxShadows = CalendarInternals.emptyShadows,
            BorderWidth = CalendarInternals.metroBorder,
            BorderColor =
              Edges<Color>(
                if theme.HighContrast then p.Foreground else p.BorderStrong
              ),
            Accessibility =
              Accessibility(
                Role = AccessibilityRole.Group,
                Name = accName + " popup"
              )
          )
            .Children(panelChildren)

        let portal =
          Portal(
            Key = "date-picker-popup",
            Anchor = fieldHandle,
            Placement =
              (if rtl then
                 PortalPlacement.BottomEnd
               else
                 PortalPlacement.BottomStart),
            ZIndex = 20,
            FocusScope = FocusScopeOptions(Modal = true, RestoreFocus = true),
            OnDismiss =
              Callback<PopupDismissReason>(fun reason ->
                if reason = PopupDismissReason.Escape then
                  escape()
                else
                  setOpen(false))
          )

        portal.Add(panel)
        portal

      let children = ResizeArray<Blob>()
      children.Add(field)

      if invalid then
        let issue: Blob =
          Text(
            Key = "issue",
            Handle = issueHandle,
            Content = "Enter a valid date.",
            FontFamily = theme.FontFamily,
            FontSize = Length.Px captionFont,
            Color = p.Danger,
            Accessibility =
              Accessibility(
                Role = AccessibilityRole.Alert,
                Name = "Enter a valid date.",
                Live = AccessibilityLive.Polite
              )
          )

        children.Add(issue)

      if isOpen then
        children.Add(popupPortal())

      Container(
        Width = width,
        MinWidth = Length.Px 0.0,
        Gap = Length.Px MetroSpacing.sm,
        Overflow = Overflow.Visible
      )
        .Children(children.ToArray())

    {
      new MetroCalendarDatePickerCell() with
        override _.View = lastView

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroCalendarDatePickerEvent>(onEventAction))

        override this.Build() : Blob =
          self <- ValueSome this
          let built = view(this.Props)
          lastView <- built
          built
    }

[<Sealed; AbstractClass>]
type MetroCalendarDatePicker =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: MetroCalendarDatePickerEvent -> unit,
      [<Struct>] ?value: DateOnly,
      [<Struct>] ?isOpen: bool,
      [<Struct>] ?allowEmpty: bool,
      ?placeholder: string,
      [<Struct>] ?width: Length,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?readOnly: bool,
      ?accessibilityName: string,
      [<Struct>] ?minimum: DateOnly,
      [<Struct>] ?maximum: DateOnly,
      [<Struct>] ?today: DateOnly,
      [<Struct>] ?firstDayOfWeek: DayOfWeek,
      [<Struct>] ?popupWidth: float
    ) : Blob =
    Cell.Mount<MetroCalendarDatePickerProps, MetroCalendarDatePickerCell>(
      {
        MetroCalendarDatePicker.defaults(value) with
            Open = isOpen
            AllowEmpty = ValueOption.defaultValue true allowEmpty
            Placeholder = placeholder |> Option.toValueOption
            Width = width
            Disabled = ValueOption.defaultValue false disabled
            ReadOnly = ValueOption.defaultValue false readOnly
            AccessibilityName = accessibilityName |> Option.toValueOption
            Minimum = minimum
            Maximum = maximum
            Today = today
            FirstDayOfWeek = firstDayOfWeek
            PopupWidth =
              ValueOption.defaultValue
                MetroCalendarDatePicker.defaultPopupWidthPx
                popupWidth
      },
      factory = (fun () -> MetroCalendarDatePicker.create onEvent),
      key = key
    )
