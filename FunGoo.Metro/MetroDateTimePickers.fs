namespace FunGoo.Metro

open System
open System.Globalization
open Goo
open FunGoo.Children

[<Struct>]
type MetroClockFormat =
  | TwelveHour
  | TwentyFourHour

[<Struct; NoComparison>]
type MetroDatePickerRollerInput = {
  Value: DateOnly
  MinYear: int
  MaxYear: int
  Label: string voption
  Disabled: bool
  AccessibilityName: string voption
}

[<AbstractClass>]
type MetroDatePickerRollerCell() =
  inherit Cell<MetroDatePickerRollerInput>()

  abstract Value: DateOnly

  abstract MonthRoller: MetroLoopingSelectorCell voption

  abstract DayRoller: MetroLoopingSelectorCell voption

  abstract YearRoller: MetroLoopingSelectorCell voption

  // Gives one date change to the host cell.
  member this.Raise(callback: DateOnly -> unit, value: DateOnly) =
    callback value

[<Struct; NoComparison>]
type MetroTimePickerRollerInput = {
  Value: TimeOnly
  Format: MetroClockFormat
  MinuteIncrement: int
  Label: string voption
  Disabled: bool
  AccessibilityName: string voption
}

[<AbstractClass>]
type MetroTimePickerRollerCell() =
  inherit Cell<MetroTimePickerRollerInput>()

  abstract Value: TimeOnly

  abstract HourRoller: MetroLoopingSelectorCell voption

  abstract MinuteRoller: MetroLoopingSelectorCell voption

  abstract PeriodRoller: MetroLoopingSelectorCell voption

  // Gives one time change to the host cell.
  member this.Raise(callback: TimeOnly -> unit, value: TimeOnly) =
    callback value

[<Struct; NoComparison>]
type MetroDatePickerInput = {
  Value: DateOnly voption
  Open: bool
  FallbackDate: DateOnly
  MinYear: int
  MaxYear: int
  Label: string voption
  Placeholder: string voption
  Disabled: bool
  Width: Length voption
  AccessibilityName: string voption
}

[<Struct; NoComparison>]
type MetroDatePickerEvent =
  | DateCommitted of date: DateOnly
  | OpenChanged of isOpen: bool

[<AbstractClass>]
type MetroDatePickerCell() =
  inherit Cell<MetroDatePickerInput>()

  abstract IsOpen: bool

  abstract DraftDate: DateOnly

  abstract View: Blob

  abstract Handle: event: MetroDatePickerEvent -> unit

  // Gives one event to the host cell.
  member this.Raise
    (callback: MetroDatePickerEvent -> unit, value: MetroDatePickerEvent)
    =
    callback(value)

[<Struct; NoComparison>]
type MetroTimePickerInput = {
  Value: TimeOnly voption
  Open: bool
  FallbackTime: TimeOnly
  Format: MetroClockFormat
  MinuteIncrement: int
  Label: string voption
  Placeholder: string voption
  Disabled: bool
  Width: Length voption
  AccessibilityName: string voption
}

[<Struct; NoComparison>]
type MetroTimePickerEvent =
  | TimeCommitted of time: TimeOnly
  | OpenChanged of isOpen: bool

[<AbstractClass>]
type MetroTimePickerCell() =
  inherit Cell<MetroTimePickerInput>()

  abstract IsOpen: bool

  abstract DraftTime: TimeOnly

  abstract View: Blob

  abstract Handle: event: MetroTimePickerEvent -> unit

  // Gives one event to the host cell.
  member this.Raise
    (callback: MetroTimePickerEvent -> unit, value: MetroTimePickerEvent)
    =
    callback(value)

// Arguments of the modal sheet of the date and time pickers.
[<Struct; NoComparison>]
type PickerModalArgs = {
  PortalKey: string
  Title: string
  Roller: Blob
}

module DateTimeInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let metroBorder = Edges(Length.Px 2.0)

  let monthNames = [|
    "january"
    "february"
    "march"
    "april"
    "may"
    "june"
    "july"
    "august"
    "september"
    "october"
    "november"
    "december"
  |]

  let dayOfWeekNames = [|
    "sunday"
    "monday"
    "tuesday"
    "wednesday"
    "thursday"
    "friday"
    "saturday"
  |]

  let monthItems: MetroLoopingItem array =
    Array.init 12 (fun i ->
      let m = i + 1

      MetroLoopingSelector.itemWithCaption(
        string m,
        m.ToString("00", CultureInfo.InvariantCulture),
        monthNames[i]
      ))

  let hours24Items: MetroLoopingItem array =
    Array.init 24 (fun h ->
      MetroLoopingSelector.item(
        string h,
        h.ToString("00", CultureInfo.InvariantCulture)
      ))

  let hours12Items: MetroLoopingItem array =
    Array.init 12 (fun i ->
      let display = if i = 0 then 12 else i

      MetroLoopingSelector.item(
        string i,
        display.ToString("00", CultureInfo.InvariantCulture)
      ))

  let periodItems: MetroLoopingItem array = [|
    MetroLoopingSelector.itemWithCaption("am", "AM", "morning")
    MetroLoopingSelector.itemWithCaption("pm", "PM", "evening")
  |]

  let resolveYearBounds(minYear: int, maxYear: int) : struct (int * int) =
    let lo = Math.Clamp(minYear, 1, 9999)
    let hi = Math.Clamp(maxYear, lo, 9999)
    struct (lo, hi)

  let clampDate(year: int, month: int, day: int) : DateOnly =
    let y = Math.Clamp(year, 1, 9999)
    let m = Math.Clamp(month, 1, 12)
    let maxDay = DateTime.DaysInMonth(y, m)
    let d = Math.Clamp(day, 1, maxDay)
    DateOnly(y, m, d)

  let validDate(minYear: int, maxYear: int, date: DateOnly) : DateOnly =
    let struct (lo, hi) = resolveYearBounds(minYear, maxYear)
    clampDate(Math.Clamp(date.Year, lo, hi), date.Month, date.Day)

  let buildDaysFor(year: int, month: int) : MetroLoopingItem array =
    let y = Math.Clamp(year, 1, 9999)
    let m = Math.Clamp(month, 1, 12)
    let count = DateTime.DaysInMonth(y, m)

    Array.init count (fun idx ->
      let d = idx + 1
      let dow = int(DateOnly(y, m, d).DayOfWeek)

      MetroLoopingSelector.itemWithCaption(
        string d,
        d.ToString("00", CultureInfo.InvariantCulture),
        dayOfWeekNames[dow]
      ))

  let buildYearsFor(minYear: int, maxYear: int) : MetroLoopingItem array =
    let struct (lo, hi) = resolveYearBounds(minYear, maxYear)

    Array.init (hi - lo + 1) (fun idx ->
      let y = lo + idx
      let text = y.ToString("0000", CultureInfo.InvariantCulture)
      MetroLoopingSelector.item(text, text))

  let resolveIncrement(step: int) : int = Math.Clamp(step, 1, 30)

  let buildMinutesFor(step: int) : MetroLoopingItem array =
    let inc = resolveIncrement step
    let count = (59 / inc) + 1

    Array.init count (fun idx ->
      let m = idx * inc

      MetroLoopingSelector.item(
        string m,
        m.ToString("00", CultureInfo.InvariantCulture)
      ))

  let snapMinute(minute: int, step: int) : int =
    let inc = resolveIncrement step
    let snapped = (minute / inc) * inc
    Math.Clamp(snapped, 0, 59)

  let formatIso(date: DateOnly) : string =
    date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)

  let formatTime(value: TimeOnly, format: MetroClockFormat) : string =
    match format with
    | MetroClockFormat.TwentyFourHour -> $"{value.Hour:D2}:{value.Minute:D2}"
    | MetroClockFormat.TwelveHour ->
      let h12 =
        let rem = value.Hour % 12
        if rem = 0 then 12 else rem

      let period = if value.Hour >= 12 then "PM" else "AM"
      $"{h12}:{value.Minute:D2} {period}"

  [<Struct; NoComparison>]
  type TriggerArgs = {
    Key: string
    DisplayText: string
    IsPlaceholder: bool
    IconName: string
    IsOpen: bool
    Disabled: bool
    AccessibilityName: string
  }

  let buildTriggerButton(args: TriggerArgs, onToggle: unit -> unit) : Button =
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent

    let borderColor =
      if theme.HighContrast then p.Foreground
      elif args.IsOpen then a.Base
      else p.BorderStrong

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px 2.0
      )

    let btn =
      Button(
        Key = args.Key,
        Width = Length.Percent 100.0,
        MinHeight = Length.Px 38.0,
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.SpaceBetween,
        Gap = Length.Px 8.0,
        Padding = Edges(Length.Px 6.0, Length.Px 12.0),
        BorderRadius = zeroRadius,
        BorderWidth = metroBorder,
        BorderColor = Edges<Color>(borderColor),
        BoxShadows = emptyShadows,
        BackgroundColor = p.BackgroundAlt,
        HoverStyle = Style(BackgroundColor = p.Hover),
        ActiveStyle = Style(BackgroundColor = p.Active),
        FocusStyle = focusStyle,
        DisabledStyle =
          Style(Opacity = (if theme.HighContrast then 1.0 else 0.4)),
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if args.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not args.Disabled,
        TabStop = not args.Disabled,
        Disabled = args.Disabled,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.Button,
            Name = args.AccessibilityName,
            Expanded = Nullable args.IsOpen
          )
      )

    if not args.Disabled then
      let toggle = onToggle
      btn.OnClick <- Callback(toggle)

      btn.OnKeyDown <-
        fun e ->
          if e.Key = Key.Enter || e.Key = Key.Space then
            toggle()
            true
          else
            false

    btn.Children(
      Text(
        Content = args.DisplayText,
        Color =
          (if args.IsPlaceholder then
             p.ForegroundSecondary
           else
             p.Foreground),
        FontFamily = theme.FontFamily,
        FontSize =
          Length.Px(
            MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor
          ),
        FontWeight = 400.0,
        TextWrap = TextWrap.NoWrap,
        TextTrimming = TextTrimming.Ellipsis
      ),
      MetroIcons.Create(args.IconName, 18.0, p.ForegroundSecondary)
    )

  let buildSheet
    (args: PickerModalArgs, onAccept: unit -> unit, onCancel: unit -> unit)
    : struct (Blob * Blob) =
    let theme = Metro.read()
    let p = theme.Palette
    let acceptAction = onAccept
    let portalKey = args.PortalKey
    let sheetTitle = MetroText.subheader args.Title
    sheetTitle.Key <- $"{portalKey}-title"

    let acceptButton = MetroButton.accent("Accept", onAccept)
    acceptButton.Key <- $"{portalKey}-accept"

    let cancelButton = MetroButton.standard("Cancel", onCancel)
    cancelButton.Key <- $"{portalKey}-cancel"

    let commandRow =
      Container(
        Key = $"{portalKey}-commands",
        FlexDirection = FlexDirection.Row,
        JustifyContent = JustifyContent.End,
        Gap = Length.Px 12.0,
        Width = Length.Percent 100.0
      )
        .Children(acceptButton, cancelButton)

    let sheet =
      Container(
        Key = $"{portalKey}-sheet",
        FlexDirection = FlexDirection.Column,
        AlignItems = AlignItems.Center,
        Gap = Length.Px 20.0,
        Padding = Edges(Length.Px 24.0),
        BorderRadius = zeroRadius,
        BackgroundColor = p.Background,
        HitTestSelf = true,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Dialog, Name = args.Title)
      )
        .Children(sheetTitle, args.Roller, commandRow)

    sheet.OnKeyDown <-
      fun e ->
        if e.Key = Key.Enter && e.Modifiers = KeyModifiers.None then
          acceptAction()
          true
        else
          false

    let backdrop =
      Container(
        Key = $"{portalKey}-backdrop",
        Position = PositionType.Absolute,
        Inset = Length.Px 0.0,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        BackgroundColor = Color.Black.WithAlpha(0.7)
      )

    // Press dispatch walks the pressed node and its parents. The sheet is a
    // sibling of the backdrop, so a press inside the sheet never reaches this
    // cancel handler; a press on the dimmed area lands on the backdrop itself.
    backdrop.OnPointerDown <- Callback<PointerEvent>((fun _ -> onCancel()))

    struct (backdrop, sheet)

  let buildPickerModal
    (args: PickerModalArgs, onAccept: unit -> unit, onCancel: unit -> unit)
    : Portal =
    let struct (backdrop, sheet) = buildSheet(args, onAccept, onCancel)

    let portal =
      Portal(
        Key = args.PortalKey,
        FocusScope = FocusScopeOptions(Modal = true, RestoreFocus = true),
        OnDismiss = Callback<PopupDismissReason>((fun _ -> onCancel())),
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        FlexDirection = FlexDirection.Column,
        JustifyContent = JustifyContent.End,
        AlignItems = AlignItems.Center,
        ZIndex = 50
      )

    portal.Add(backdrop)
    portal.Add(sheet)
    portal

[<RequireQualifiedAccess>]
module MetroDatePickerRoller =

  let defaults(value: DateOnly) : MetroDatePickerRollerInput = {
    Value = value
    MinYear = 1950
    MaxYear = 2050
    Label = ValueNone
    Disabled = false
    AccessibilityName = ValueNone
  }

  let clampDate(year: int, month: int, day: int) : DateOnly =
    DateTimeInternals.clampDate(year, month, day)

  type DateRollerState = {
    mutable Input: MetroDatePickerRollerInput
    mutable CachedDays: (int * int * MetroLoopingItem array) voption
    mutable CachedYears: (int * int * MetroLoopingItem array) voption
    mutable MonthRef: MetroLoopingSelectorCell voption
    mutable DayRef: MetroLoopingSelectorCell voption
    mutable YearRef: MetroLoopingSelectorCell voption
  }

  type DateRollerFactories = {
    Month: unit -> MetroLoopingSelectorCell
    Day: unit -> MetroLoopingSelectorCell
    Year: unit -> MetroLoopingSelectorCell
  }

  let daysFor
    (state: DateRollerState, year: int, month: int)
    : MetroLoopingItem array =
    match state.CachedDays with
    | ValueSome(cy, cm, items) when cy = year && cm = month -> items
    | _ ->
      let items = DateTimeInternals.buildDaysFor(year, month)
      state.CachedDays <- ValueSome(year, month, items)
      items

  let yearsFor
    (state: DateRollerState, minYear: int, maxYear: int)
    : MetroLoopingItem array =
    match state.CachedYears with
    | ValueSome(lo, hi, items) when lo = minYear && hi = maxYear -> items
    | _ ->
      let items = DateTimeInternals.buildYearsFor(minYear, maxYear)
      state.CachedYears <- ValueSome(minYear, maxYear, items)
      items

  let emitChanged
    (state: DateRollerState, raise: DateOnly -> unit, next: DateOnly)
    : unit =
    let struct (lo, hi) =
      DateTimeInternals.resolveYearBounds(
        state.Input.MinYear,
        state.Input.MaxYear
      )

    let clamped = clampDate(Math.Clamp(next.Year, lo, hi), next.Month, next.Day)

    if clamped <> state.Input.Value then
      raise(clamped)

  let build
    (
      state: DateRollerState,
      factories: DateRollerFactories,
      input: MetroDatePickerRollerInput
    ) : Blob =
    state.Input <- input
    let theme = Metro.read()
    let p = theme.Palette

    let struct (lo, hi) =
      DateTimeInternals.resolveYearBounds(input.MinYear, input.MaxYear)

    let cur =
      DateTimeInternals.validDate(input.MinYear, input.MaxYear, input.Value)

    let monthInput = {
      MetroLoopingSelector.defaults(
        DateTimeInternals.monthItems,
        string cur.Month
      ) with
          ItemWidth = 96.0
          Disabled = input.Disabled
          AccessibilityName = ValueSome "Month"
    }

    let dayInput = {
      MetroLoopingSelector.defaults(
        daysFor(state, cur.Year, cur.Month),
        string cur.Day
      ) with
          ItemWidth = 84.0
          Disabled = input.Disabled
          AccessibilityName = ValueSome "Day"
    }

    let yearStr = cur.Year.ToString("0000", CultureInfo.InvariantCulture)

    let yearInput = {
      MetroLoopingSelector.defaults(yearsFor(state, lo, hi), yearStr) with
          Loop = false
          ItemWidth = 88.0
          Disabled = input.Disabled
          AccessibilityName = ValueSome "Year"
    }

    let columns =
      Container(
        Key = "date-roller-columns",
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Gap = Length.Px 8.0,
        FlexShrink = 0.0
      )
        .Children(
          Cell.Mount<MetroLoopingSelectorInput, MetroLoopingSelectorCell>(
            monthInput,
            factories.Month,
            "date-roller-month"
          ),
          Cell.Mount<MetroLoopingSelectorInput, MetroLoopingSelectorCell>(
            dayInput,
            factories.Day,
            "date-roller-day"
          ),
          Cell.Mount<MetroLoopingSelectorInput, MetroLoopingSelectorCell>(
            yearInput,
            factories.Year,
            "date-roller-year"
          )
        )

    let accName =
      input.AccessibilityName
      |> ValueOption.orElse input.Label
      |> ValueOption.defaultValue "Date picker roller"

    let root =
      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px 8.0,
        FlexShrink = 0.0,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Group, Name = accName)
      )

    input.Label
    |> ValueOption.iter(fun lbl ->
      if not(String.IsNullOrWhiteSpace lbl) then
        root.Add(
          Text(
            Key = "date-roller-label",
            Content = lbl,
            Color = p.ForegroundSecondary,
            FontFamily = theme.FontFamily,
            FontSize =
              Length.Px(
                MetroTypography.size MetroTextRole.Caption
                * theme.TextScaleFactor
              ),
            FontWeight = 600.0
          )
        ))

    root.Add(columns)
    root

  let create(onChange: DateOnly -> unit) : MetroDatePickerRollerCell =
    let state: DateRollerState = {
      Input = defaults(DateOnly(2026, 1, 1))
      CachedDays = ValueNone
      CachedYears = ValueNone
      MonthRef = ValueNone
      DayRef = ValueNone
      YearRef = ValueNone
    }

    let mutable self: MetroDatePickerRollerCell voption = ValueNone
    let onChangeAction = onChange

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<DateOnly> voption = ValueNone

    let raise =
      (fun date ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke(date)
        | ValueNone ->
          self
          |> ValueOption.iter(fun cell -> cell.Raise(onChangeAction, date)))

    let factories: DateRollerFactories = {
      Month =
        fun () ->
          let c =
            MetroLoopingSelector.create(fun id ->
              let mutable m = 1

              if Int32.TryParse(id, &m) then
                let cur = state.Input.Value
                emitChanged(state, raise, clampDate(cur.Year, m, cur.Day)))

          state.MonthRef <- ValueSome c
          c
      Day =
        fun () ->
          let c =
            MetroLoopingSelector.create(fun id ->
              let mutable d = 1

              if Int32.TryParse(id, &d) then
                let cur = state.Input.Value
                emitChanged(state, raise, clampDate(cur.Year, cur.Month, d)))

          state.DayRef <- ValueSome c
          c
      Year =
        fun () ->
          let c =
            MetroLoopingSelector.create(fun id ->
              let mutable y = 2026

              if Int32.TryParse(id, &y) then
                let cur = state.Input.Value
                emitChanged(state, raise, clampDate(y, cur.Month, cur.Day)))

          state.YearRef <- ValueSome c
          c
    }

    let cell = {
      new MetroDatePickerRollerCell() with
        override _.Value =
          DateTimeInternals.validDate(
            state.Input.MinYear,
            state.Input.MaxYear,
            state.Input.Value
          )

        override _.MonthRoller = state.MonthRef
        override _.DayRoller = state.DayRef
        override _.YearRoller = state.YearRef

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<DateOnly>(onChangeAction))

          let input = this.Props
          state.Input <- input

        override this.Build() : Blob =
          let input = this.Props
          build(state, factories, input)
    }

    self <- ValueSome cell
    cell

[<Sealed; AbstractClass>]
type MetroDatePickerRoller =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onChange: (DateOnly -> unit),
      value: DateOnly,
      [<Struct>] ?minYear: int,
      [<Struct>] ?maxYear: int,
      ?label: string,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string
    ) : Blob =
    Cell.Mount<MetroDatePickerRollerInput, MetroDatePickerRollerCell>(
      {
        MetroDatePickerRoller.defaults(value) with
            MinYear = ValueOption.defaultValue 1950 minYear
            MaxYear = ValueOption.defaultValue 2050 maxYear
            Label = label |> Option.toValueOption
            Disabled = ValueOption.defaultValue false disabled
            AccessibilityName = accessibilityName |> Option.toValueOption
      },
      factory = (fun () -> MetroDatePickerRoller.create onChange),
      key = key
    )

[<RequireQualifiedAccess>]
module MetroTimePickerRoller =

  let defaults(value: TimeOnly) : MetroTimePickerRollerInput = {
    Value = value
    Format = MetroClockFormat.TwentyFourHour
    MinuteIncrement = 1
    Label = ValueNone
    Disabled = false
    AccessibilityName = ValueNone
  }

  let formatTime(value: TimeOnly, format: MetroClockFormat) : string =
    DateTimeInternals.formatTime(value, format)

  type TimeRollerState = {
    mutable Input: MetroTimePickerRollerInput
    mutable CachedMinutes: (int * MetroLoopingItem array) voption
    mutable HourRef: MetroLoopingSelectorCell voption
    mutable MinuteRef: MetroLoopingSelectorCell voption
    mutable PeriodRef: MetroLoopingSelectorCell voption
  }

  type TimeRollerFactories = {
    Hour: unit -> MetroLoopingSelectorCell
    Minute: unit -> MetroLoopingSelectorCell
    Period: unit -> MetroLoopingSelectorCell
  }

  let minutesFor(state: TimeRollerState, step: int) : MetroLoopingItem array =
    let inc = DateTimeInternals.resolveIncrement step

    match state.CachedMinutes with
    | ValueSome(cs, items) when cs = inc -> items
    | _ ->
      let items = DateTimeInternals.buildMinutesFor inc
      state.CachedMinutes <- ValueSome(inc, items)
      items

  let emitChanged
    (state: TimeRollerState, raise: TimeOnly -> unit, next: TimeOnly)
    : unit =
    if next <> state.Input.Value then
      raise(next)

  let build
    (
      state: TimeRollerState,
      factories: TimeRollerFactories,
      input: MetroTimePickerRollerInput
    ) : Blob =
    state.Input <- input
    let theme = Metro.read()
    let p = theme.Palette
    let cur = input.Value

    let snappedMin =
      DateTimeInternals.snapMinute(cur.Minute, input.MinuteIncrement)

    let hourItems, hourId =
      match input.Format with
      | MetroClockFormat.TwentyFourHour ->
        DateTimeInternals.hours24Items, string cur.Hour
      | MetroClockFormat.TwelveHour ->
        DateTimeInternals.hours12Items, string(cur.Hour % 12)

    let hourInput = {
      MetroLoopingSelector.defaults(hourItems, hourId) with
          ItemWidth = 80.0
          Disabled = input.Disabled
          AccessibilityName = ValueSome "Hour"
    }

    let minuteInput = {
      MetroLoopingSelector.defaults(
        minutesFor(state, input.MinuteIncrement),
        string snappedMin
      ) with
          ItemWidth = 80.0
          Disabled = input.Disabled
          AccessibilityName = ValueSome "Minute"
    }

    let columns =
      Container(
        Key = "time-roller-columns",
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Gap = Length.Px 8.0,
        FlexShrink = 0.0
      )
        .Children(
          Cell.Mount<MetroLoopingSelectorInput, MetroLoopingSelectorCell>(
            hourInput,
            factories.Hour,
            "time-roller-hour"
          ),
          Cell.Mount<MetroLoopingSelectorInput, MetroLoopingSelectorCell>(
            minuteInput,
            factories.Minute,
            "time-roller-minute"
          )
        )

    if input.Format = MetroClockFormat.TwelveHour then
      let periodId = if cur.Hour >= 12 then "pm" else "am"

      let periodInput = {
        MetroLoopingSelector.defaults(DateTimeInternals.periodItems, periodId) with
            Loop = false
            ItemWidth = 80.0
            Disabled = input.Disabled
            AccessibilityName = ValueSome "AM or PM"
      }

      columns.Add(
        Cell.Mount<MetroLoopingSelectorInput, MetroLoopingSelectorCell>(
          periodInput,
          factories.Period,
          "time-roller-period"
        )
      )
    else
      state.PeriodRef <- ValueNone

    let accName =
      input.AccessibilityName
      |> ValueOption.orElse input.Label
      |> ValueOption.defaultValue "Time picker roller"

    let root =
      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px 8.0,
        FlexShrink = 0.0,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Group, Name = accName)
      )

    input.Label
    |> ValueOption.iter(fun lbl ->
      if not(String.IsNullOrWhiteSpace lbl) then
        root.Add(
          Text(
            Key = "time-roller-label",
            Content = lbl,
            Color = p.ForegroundSecondary,
            FontFamily = theme.FontFamily,
            FontSize =
              Length.Px(
                MetroTypography.size MetroTextRole.Caption
                * theme.TextScaleFactor
              ),
            FontWeight = 600.0
          )
        ))

    root.Add(columns)
    root

  let create(onChange: TimeOnly -> unit) : MetroTimePickerRollerCell =
    let state: TimeRollerState = {
      Input = defaults(TimeOnly(9, 0))
      CachedMinutes = ValueNone
      HourRef = ValueNone
      MinuteRef = ValueNone
      PeriodRef = ValueNone
    }

    let mutable self: MetroTimePickerRollerCell voption = ValueNone
    let onChangeAction = onChange

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<TimeOnly> voption = ValueNone

    let raise =
      (fun time ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke(time)
        | ValueNone ->
          self
          |> ValueOption.iter(fun cell -> cell.Raise(onChangeAction, time)))

    let factories: TimeRollerFactories = {
      Hour =
        fun () ->
          let c =
            MetroLoopingSelector.create(fun id ->
              let mutable h = 0

              if Int32.TryParse(id, &h) then
                let cur = state.Input.Value

                let nextHour =
                  match state.Input.Format with
                  | MetroClockFormat.TwentyFourHour -> Math.Clamp(h, 0, 23)
                  | MetroClockFormat.TwelveHour ->
                    let base12 = Math.Clamp(h, 0, 11)
                    if cur.Hour >= 12 then base12 + 12 else base12

                emitChanged(
                  state,
                  raise,
                  TimeOnly(
                    nextHour,
                    DateTimeInternals.snapMinute(
                      cur.Minute,
                      state.Input.MinuteIncrement
                    )
                  )
                ))

          state.HourRef <- ValueSome c
          c
      Minute =
        fun () ->
          let c =
            MetroLoopingSelector.create(fun id ->
              let mutable m = 0

              if Int32.TryParse(id, &m) then
                let cur = state.Input.Value

                emitChanged(
                  state,
                  raise,
                  TimeOnly(cur.Hour, Math.Clamp(m, 0, 59))
                ))

          state.MinuteRef <- ValueSome c
          c
      Period =
        fun () ->
          let c =
            MetroLoopingSelector.create(fun id ->
              let cur = state.Input.Value
              let base12 = cur.Hour % 12
              let nextHour = if id = "pm" then base12 + 12 else base12

              emitChanged(
                state,
                raise,
                TimeOnly(
                  nextHour,
                  DateTimeInternals.snapMinute(
                    cur.Minute,
                    state.Input.MinuteIncrement
                  )
                )
              ))

          state.PeriodRef <- ValueSome c
          c
    }

    let cell = {
      new MetroTimePickerRollerCell() with
        override _.Value =
          let cur = state.Input.Value

          TimeOnly(
            cur.Hour,
            DateTimeInternals.snapMinute(
              cur.Minute,
              state.Input.MinuteIncrement
            )
          )

        override _.HourRoller = state.HourRef
        override _.MinuteRoller = state.MinuteRef
        override _.PeriodRoller = state.PeriodRef

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<TimeOnly>(onChangeAction))

          let input = this.Props
          state.Input <- input

        override this.Build() : Blob =
          let input = this.Props
          build(state, factories, input)
    }

    self <- ValueSome cell
    cell

[<Sealed; AbstractClass>]
type MetroTimePickerRoller =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onChange: (TimeOnly -> unit),
      value: TimeOnly,
      [<Struct>] ?format: MetroClockFormat,
      [<Struct>] ?minuteIncrement: int,
      ?label: string,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string
    ) : Blob =
    Cell.Mount<MetroTimePickerRollerInput, MetroTimePickerRollerCell>(
      {
        MetroTimePickerRoller.defaults(value) with
            Format =
              ValueOption.defaultValue MetroClockFormat.TwentyFourHour format
            MinuteIncrement = ValueOption.defaultValue 1 minuteIncrement
            Label = label |> Option.toValueOption
            Disabled = ValueOption.defaultValue false disabled
            AccessibilityName = accessibilityName |> Option.toValueOption
      },
      factory = (fun () -> MetroTimePickerRoller.create onChange),
      key = key
    )

[<RequireQualifiedAccess>]
module MetroDatePicker =

  let defaults(value: DateOnly voption) : MetroDatePickerInput = {
    Value = value
    Open = false
    FallbackDate = DateOnly(2026, 1, 1)
    MinYear = 1950
    MaxYear = 2050
    Label = ValueNone
    Placeholder = ValueNone
    Disabled = false
    Width = ValueNone
    AccessibilityName = ValueNone
  }

  let formatIso(date: DateOnly) : string = DateTimeInternals.formatIso date

  type DateFieldState = {
    mutable Input: MetroDatePickerInput
    mutable Draft: DateOnly
    mutable WasOpen: bool
  }

  let seedDraft(input: MetroDatePickerInput) : DateOnly =
    let raw = input.Value |> ValueOption.defaultValue input.FallbackDate
    DateTimeInternals.validDate(input.MinYear, input.MaxYear, raw)

  let syncDraft(state: DateFieldState, input: MetroDatePickerInput) : unit =
    let nowOpen = input.Open && not input.Disabled

    if nowOpen && not state.WasOpen then
      state.Draft <- seedDraft input
    elif not nowOpen then
      state.Draft <- seedDraft input
    else
      state.Draft <-
        DateTimeInternals.validDate(input.MinYear, input.MaxYear, state.Draft)

    state.WasOpen <- nowOpen
    state.Input <- input

  let buildView
    (
      state: DateFieldState,
      rollerFactory: unit -> MetroDatePickerRollerCell,
      raise: MetroDatePickerEvent -> unit
    ) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let input = state.Input
    let isOpen = input.Open && not input.Disabled

    let displayText =
      input.Value
      |> ValueOption.map(fun d ->
        formatIso(DateTimeInternals.validDate(input.MinYear, input.MaxYear, d)))
      |> ValueOption.orElse input.Placeholder
      |> ValueOption.defaultValue "Select date..."

    let accName =
      input.AccessibilityName
      |> ValueOption.orElse input.Label
      |> ValueOption.defaultValue "Date picker"

    let trigger =
      DateTimeInternals.buildTriggerButton(
        {
          Key = "date-picker-trigger"
          DisplayText = displayText
          IsPlaceholder = input.Value.IsNone
          IconName = "calendar_today"
          IsOpen = isOpen
          Disabled = input.Disabled
          AccessibilityName = accName
        },
        fun () -> raise(MetroDatePickerEvent.OpenChanged(not isOpen))
      )

    let root =
      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px 6.0,
        Width = (input.Width |> ValueOption.defaultValue(Length.Percent 100.0))
      )

    input.Label
    |> ValueOption.iter(fun lbl ->
      if not(String.IsNullOrWhiteSpace lbl) then
        root.Add(
          Text(
            Key = "date-picker-label",
            Content = lbl,
            Color = p.ForegroundSecondary,
            FontFamily = theme.FontFamily,
            FontSize =
              Length.Px(
                MetroTypography.size MetroTextRole.Caption
                * theme.TextScaleFactor
              ),
            FontWeight = 600.0
          )
        ))

    root.Add(trigger)

    if isOpen then
      let rollerInput = {
        MetroDatePickerRoller.defaults state.Draft with
            MinYear = input.MinYear
            MaxYear = input.MaxYear
      }

      let roller =
        Cell.Mount<MetroDatePickerRollerInput, MetroDatePickerRollerCell>(
          rollerInput,
          rollerFactory,
          "date-picker-popup-roller"
        )

      let portal =
        DateTimeInternals.buildPickerModal(
          {
            PortalKey = "date-picker-portal"
            Title = "CHOOSE DATE"
            Roller = roller
          },
          (fun () ->
            raise(
              MetroDatePickerEvent.DateCommitted(
                DateTimeInternals.validDate(
                  input.MinYear,
                  input.MaxYear,
                  state.Draft
                )
              )
            )

            raise(MetroDatePickerEvent.OpenChanged false)),
          fun () -> raise(MetroDatePickerEvent.OpenChanged false)
        )

      root.Add(portal)

    root

  let create(onEvent: MetroDatePickerEvent -> unit) : MetroDatePickerCell =
    let state: DateFieldState = {
      Input = defaults ValueNone
      Draft = DateOnly(2026, 1, 1)
      WasOpen = false
    }

    let mutable self: MetroDatePickerCell voption = ValueNone
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroDatePickerEvent> voption = ValueNone

    let raise =
      (fun ev ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke(ev)
        | ValueNone ->
          self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, ev)))

    // MetroDatePickerRollerCell delivers draft changes through its Raise
    // member, so the owner rule rebuilds this cell automatically.
    let rollerFactory =
      fun () -> MetroDatePickerRoller.create(fun next -> state.Draft <- next)

    let cell = {
      new MetroDatePickerCell() with
        override _.IsOpen = state.Input.Open && not state.Input.Disabled
        override _.DraftDate = state.Draft
        override _.View = buildView(state, rollerFactory, raise)

        override _.Handle(event) =
          match event with
          | MetroDatePickerEvent.DateCommitted date ->
            let valid =
              DateTimeInternals.validDate(
                state.Input.MinYear,
                state.Input.MaxYear,
                date
              )

            state.Draft <- valid
            raise(MetroDatePickerEvent.DateCommitted valid)
            raise(MetroDatePickerEvent.OpenChanged false)
          | other -> raise(other)

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroDatePickerEvent>(onEventAction))

          let input = this.Props
          syncDraft(state, input)

        override this.Build() : Blob =
          let input = this.Props

          syncDraft(state, input)
          buildView(state, rollerFactory, raise)
    }

    self <- ValueSome cell
    cell

[<Sealed; AbstractClass>]
type MetroDatePicker =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: (MetroDatePickerEvent -> unit),
      [<Struct>] ?value: DateOnly,
      [<Struct>] ?isOpen: bool,
      [<Struct>] ?fallbackDate: DateOnly,
      ?label: string,
      ?placeholder: string,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?width: Length,
      ?accessibilityName: string,
      [<Struct>] ?minYear: int,
      [<Struct>] ?maxYear: int
    ) : Blob =
    Cell.Mount<MetroDatePickerInput, MetroDatePickerCell>(
      {
        MetroDatePicker.defaults(value) with
            Open = ValueOption.defaultValue false isOpen
            FallbackDate =
              ValueOption.defaultValue (DateOnly(2026, 1, 1)) fallbackDate
            Label = label |> Option.toValueOption
            Placeholder = placeholder |> Option.toValueOption
            Disabled = ValueOption.defaultValue false disabled
            Width = width
            AccessibilityName = accessibilityName |> Option.toValueOption
            MinYear = ValueOption.defaultValue 1950 minYear
            MaxYear = ValueOption.defaultValue 2050 maxYear
      },
      factory = (fun () -> MetroDatePicker.create onEvent),
      key = key
    )

[<RequireQualifiedAccess>]
module MetroTimePicker =

  let defaults(value: TimeOnly voption) : MetroTimePickerInput = {
    Value = value
    Open = false
    FallbackTime = TimeOnly(9, 0)
    Format = MetroClockFormat.TwentyFourHour
    MinuteIncrement = 1
    Label = ValueNone
    Placeholder = ValueNone
    Disabled = false
    Width = ValueNone
    AccessibilityName = ValueNone
  }

  type TimeFieldState = {
    mutable Input: MetroTimePickerInput
    mutable Draft: TimeOnly
    mutable WasOpen: bool
  }

  let seedDraft(input: MetroTimePickerInput) : TimeOnly =
    let raw = input.Value |> ValueOption.defaultValue input.FallbackTime

    TimeOnly(
      raw.Hour,
      DateTimeInternals.snapMinute(raw.Minute, input.MinuteIncrement)
    )

  let syncDraft(state: TimeFieldState, input: MetroTimePickerInput) : unit =
    let nowOpen = input.Open && not input.Disabled

    if nowOpen && not state.WasOpen then
      state.Draft <- seedDraft input
    elif not nowOpen then
      state.Draft <- seedDraft input
    else
      state.Draft <-
        TimeOnly(
          state.Draft.Hour,
          DateTimeInternals.snapMinute(
            state.Draft.Minute,
            input.MinuteIncrement
          )
        )

    state.WasOpen <- nowOpen
    state.Input <- input

  let buildView
    (
      state: TimeFieldState,
      rollerFactory: unit -> MetroTimePickerRollerCell,
      raise: MetroTimePickerEvent -> unit
    ) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let input = state.Input
    let isOpen = input.Open && not input.Disabled

    let displayText =
      input.Value
      |> ValueOption.map(fun t ->
        DateTimeInternals.formatTime(
          TimeOnly(
            t.Hour,
            DateTimeInternals.snapMinute(t.Minute, input.MinuteIncrement)
          ),
          input.Format
        ))
      |> ValueOption.orElse input.Placeholder
      |> ValueOption.defaultValue "Select time..."

    let accName =
      input.AccessibilityName
      |> ValueOption.orElse input.Label
      |> ValueOption.defaultValue "Time picker"

    let trigger =
      DateTimeInternals.buildTriggerButton(
        {
          Key = "time-picker-trigger"
          DisplayText = displayText
          IsPlaceholder = input.Value.IsNone
          IconName = "schedule"
          IsOpen = isOpen
          Disabled = input.Disabled
          AccessibilityName = accName
        },
        fun () -> raise(MetroTimePickerEvent.OpenChanged(not isOpen))
      )

    let root =
      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px 6.0,
        Width = (input.Width |> ValueOption.defaultValue(Length.Percent 100.0))
      )

    input.Label
    |> ValueOption.iter(fun lbl ->
      if not(String.IsNullOrWhiteSpace lbl) then
        root.Add(
          Text(
            Key = "time-picker-label",
            Content = lbl,
            Color = p.ForegroundSecondary,
            FontFamily = theme.FontFamily,
            FontSize =
              Length.Px(
                MetroTypography.size MetroTextRole.Caption
                * theme.TextScaleFactor
              ),
            FontWeight = 600.0
          )
        ))

    root.Add(trigger)

    if isOpen then
      let rollerInput = {
        MetroTimePickerRoller.defaults state.Draft with
            Format = input.Format
            MinuteIncrement = input.MinuteIncrement
      }

      let roller =
        Cell.Mount<MetroTimePickerRollerInput, MetroTimePickerRollerCell>(
          rollerInput,
          rollerFactory,
          "time-picker-popup-roller"
        )

      let portal =
        DateTimeInternals.buildPickerModal(
          {
            PortalKey = "time-picker-portal"
            Title = "CHOOSE TIME"
            Roller = roller
          },
          (fun () ->
            let snapped =
              TimeOnly(
                state.Draft.Hour,
                DateTimeInternals.snapMinute(
                  state.Draft.Minute,
                  input.MinuteIncrement
                )
              )

            raise(MetroTimePickerEvent.TimeCommitted snapped)
            raise(MetroTimePickerEvent.OpenChanged false)),
          fun () -> raise(MetroTimePickerEvent.OpenChanged false)
        )

      root.Add(portal)

    root

  let create(onEvent: MetroTimePickerEvent -> unit) : MetroTimePickerCell =
    let state: TimeFieldState = {
      Input = defaults ValueNone
      Draft = TimeOnly(9, 0)
      WasOpen = false
    }

    let mutable self: MetroTimePickerCell voption = ValueNone
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroTimePickerEvent> voption = ValueNone

    let raise =
      (fun ev ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke(ev)
        | ValueNone ->
          self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, ev)))

    let rollerFactory =
      fun () -> MetroTimePickerRoller.create(fun next -> state.Draft <- next)

    let cell = {
      new MetroTimePickerCell() with
        override _.IsOpen = state.Input.Open && not state.Input.Disabled
        override _.DraftTime = state.Draft
        override _.View = buildView(state, rollerFactory, raise)

        override _.Handle(event) =
          match event with
          | MetroTimePickerEvent.TimeCommitted time ->
            let snapped =
              TimeOnly(
                time.Hour,
                DateTimeInternals.snapMinute(
                  time.Minute,
                  state.Input.MinuteIncrement
                )
              )


            state.Draft <- snapped
            raise(MetroTimePickerEvent.TimeCommitted snapped)
            raise(MetroTimePickerEvent.OpenChanged false)
          | other -> raise(other)

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroTimePickerEvent>(onEventAction))

          let input = this.Props
          syncDraft(state, input)

        override this.Build() : Blob =
          let input = this.Props

          syncDraft(state, input)
          buildView(state, rollerFactory, raise)
    }

    self <- ValueSome cell
    cell

[<Sealed; AbstractClass>]
type MetroTimePicker =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: (MetroTimePickerEvent -> unit),
      [<Struct>] ?value: TimeOnly,
      [<Struct>] ?isOpen: bool,
      [<Struct>] ?fallbackTime: TimeOnly,
      ?label: string,
      ?placeholder: string,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?width: Length,
      ?accessibilityName: string,
      [<Struct>] ?format: MetroClockFormat,
      [<Struct>] ?minuteIncrement: int
    ) : Blob =
    Cell.Mount<MetroTimePickerInput, MetroTimePickerCell>(
      {
        MetroTimePicker.defaults(value) with
            Open = ValueOption.defaultValue false isOpen
            FallbackTime =
              ValueOption.defaultValue (TimeOnly(9, 0)) fallbackTime
            Label = label |> Option.toValueOption
            Placeholder = placeholder |> Option.toValueOption
            Disabled = ValueOption.defaultValue false disabled
            Width = width
            AccessibilityName = accessibilityName |> Option.toValueOption
            Format =
              ValueOption.defaultValue MetroClockFormat.TwentyFourHour format
            MinuteIncrement = ValueOption.defaultValue 1 minuteIncrement
      },
      factory = (fun () -> MetroTimePicker.create onEvent),
      key = key
    )
