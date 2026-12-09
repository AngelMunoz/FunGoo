namespace FunGoo.Metro

open System
open Goo

/// Hour display mode for <see cref="MetroTimePickerRollerCell"/> and
/// <see cref="MetroTimePickerCell"/>.
[<Struct>]
type MetroClockFormat =
  /// 12-hour clock with an AM / PM roller column.
  | TwelveHour
  /// 24-hour clock (<c>00..23</c>) with two roller columns.
  | TwentyFourHour

/// Data-only input snapshot for <see cref="MetroDatePickerRollerCell"/>.
[<Struct; NoComparison>]
type MetroDatePickerRollerInput = {
  /// Selected calendar date.
  Value: DateOnly
  /// Earliest selectable year in the year column (defaults to <c>1950</c>).
  MinYear: int
  /// Latest selectable year in the year column (defaults to <c>2050</c>).
  MaxYear: int
  /// Optional field label rendered above the three columns.
  Label: string voption
  /// Disables all columns when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding <see cref="Label"/>.
  AccessibilityName: string voption
}

/// Stateful three-column Metro date roller cell (Month, Day, Year) built on
/// <see cref="MetroLoopingSelectorCell"/>. Clamps days automatically when
/// switching between months of different lengths.
/// <c>MetroDatePickerRoller.create</c> makes the cell.
[<AbstractClass>]
type MetroDatePickerRollerCell =
  inherit Cell<MetroDatePickerRollerInput>

  /// Latest date value of the roller.
  abstract Value: DateOnly

  /// Mounted month roller cell, or <c>ValueNone</c> before it mounts.
  abstract MonthRoller: MetroLoopingSelectorCell voption

  /// Mounted day roller cell, or <c>ValueNone</c> before it mounts.
  abstract DayRoller: MetroLoopingSelectorCell voption

  /// Mounted year roller cell, or <c>ValueNone</c> before it mounts.
  abstract YearRoller: MetroLoopingSelectorCell voption

  /// Gives one date change to the host cell through
  /// <c>InvokeInputCallback</c>,
  /// so the owner rule rebuilds the host cell.
  member Raise: callback: (DateOnly -> unit) * value: DateOnly -> unit

/// Pure date clamping and cell constructors for
/// <see cref="MetroDatePickerRollerCell"/>.
[<RequireQualifiedAccess>]
module MetroDatePickerRoller =

  /// Creates default <see cref="MetroDatePickerRollerInput"/> for
  /// <paramref name="value"/> spanning years <c>1950..2050</c>.
  val defaults: value: DateOnly -> MetroDatePickerRollerInput

  /// Clamps <paramref name="year"/> to <c>1..9999</c>, <paramref
  /// name="month"/>
  /// to <c>1..12</c>, and <paramref name="day"/> to the last day of
  /// <paramref name="month"/>.
  val clampDate: year: int * month: int * day: int -> DateOnly

  /// Creates a <see cref="MetroDatePickerRollerCell"/> delivering date changes
  /// to <paramref name="onChange"/> through <c>InvokeInputCallback</c>.
  val create: onChange: (DateOnly -> unit) -> MetroDatePickerRollerCell

/// Data-only input snapshot for <see cref="MetroTimePickerRollerCell"/>.
[<Struct; NoComparison>]
type MetroTimePickerRollerInput = {
  /// Selected time of day.
  Value: TimeOnly
  /// 12-hour or 24-hour presentation (<see
  /// cref="MetroClockFormat.TwentyFourHour"/>
  /// by default).
  Format: MetroClockFormat
  /// Step between selectable minutes (<c>1..30</c>; defaults to <c>1</c>).
  MinuteIncrement: int
  /// Optional field label rendered above the columns.
  Label: string voption
  /// Disables all columns when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding <see cref="Label"/>.
  AccessibilityName: string voption
}

/// Stateful Metro time roller cell (Hour, Minute, and optional AM / PM) built
/// on <see cref="MetroLoopingSelectorCell"/>.
/// <c>MetroTimePickerRoller.create</c> makes the cell.
[<AbstractClass>]
type MetroTimePickerRollerCell =
  inherit Cell<MetroTimePickerRollerInput>

  /// Latest time value of the roller.
  abstract Value: TimeOnly

  /// Mounted hour roller cell, or <c>ValueNone</c> before it mounts.
  abstract HourRoller: MetroLoopingSelectorCell voption

  /// Mounted minute roller cell, or <c>ValueNone</c> before it mounts.
  abstract MinuteRoller: MetroLoopingSelectorCell voption

  /// Mounted AM / PM period roller cell in 12-hour mode, or <c>ValueNone</c>
  /// in 24-hour mode and before it mounts.
  abstract PeriodRoller: MetroLoopingSelectorCell voption

  /// Gives one time change to the host cell through
  /// <c>InvokeInputCallback</c>,
  /// so the owner rule rebuilds the host cell.
  member Raise: callback: (TimeOnly -> unit) * value: TimeOnly -> unit

/// Pure time formatting and cell constructors for
/// <see cref="MetroTimePickerRollerCell"/>.
[<RequireQualifiedAccess>]
module MetroTimePickerRoller =

  /// Creates default <see cref="MetroTimePickerRollerInput"/> for
  /// <paramref name="value"/> in 24-hour format with 1-minute steps.
  val defaults: value: TimeOnly -> MetroTimePickerRollerInput

  /// Formats <paramref name="value"/> according to <paramref name="format"/>
  /// (for example <c>"14:30"</c> or <c>"2:30 PM"</c>).
  val formatTime: value: TimeOnly * format: MetroClockFormat -> string

  /// Creates a <see cref="MetroTimePickerRollerCell"/> delivering time changes
  /// to <paramref name="onChange"/> through <c>InvokeInputCallback</c>.
  val create: onChange: (TimeOnly -> unit) -> MetroTimePickerRollerCell

/// Data-only input snapshot for <see cref="MetroDatePickerCell"/>.
[<Struct; NoComparison>]
type MetroDatePickerInput = {
  /// Currently committed date (or <c>ValueNone</c> when empty).
  Value: DateOnly voption
  /// Opens the modal roller picker sheet when <c>true</c>.
  Open: bool
  /// Fallback date seeded into the roller when <see cref="Value"/> is
  /// <c>ValueNone</c> (defaults to <c>2026-01-01</c>).
  FallbackDate: DateOnly
  /// Earliest selectable year in the popup roller (defaults to <c>1950</c>).
  MinYear: int
  /// Latest selectable year in the popup roller (defaults to <c>2050</c>).
  MaxYear: int
  /// Optional field label rendered above the trigger button.
  Label: string voption
  /// Optional placeholder text shown when <see cref="Value"/> is
  /// <c>ValueNone</c>.
  Placeholder: string voption
  /// Disables opening the picker when <c>true</c>.
  Disabled: bool
  /// Optional explicit control width.
  Width: Length voption
  /// Optional accessible name overriding <see cref="Label"/>.
  AccessibilityName: string voption
}

/// User interaction emitted by <see cref="MetroDatePickerCell"/>.
[<Struct; NoComparison>]
type MetroDatePickerEvent =
  /// The user accepted <c>date</c> in the popup roller.
  | DateCommitted of date: DateOnly
  /// The popup roller opened or closed.
  | OpenChanged of isOpen: bool

/// Stateful compact Metro date picker button that opens a modal
/// <see cref="MetroDatePickerRollerCell"/> sheet with Accept and Cancel
/// commands. <c>MetroDatePicker.create</c> makes the cell.
[<AbstractClass>]
type MetroDatePickerCell =
  inherit Cell<MetroDatePickerInput>

  /// <c>true</c> while the modal roller sheet is open.
  abstract IsOpen: bool

  /// Current staged draft date inside the popup roller before confirmation.
  abstract DraftDate: DateOnly

  /// The tree of the current state. Call inside a build where the Metro theme
  /// is readable.
  abstract View: Blob

  /// Drives one event through the same path as the Accept button and the
  /// trigger. <c>DateCommitted d</c> commits the date
  /// <c>d</c> of the event clamped to <c>MinYear</c>..<c>MaxYear</c>.
  abstract Handle: event: MetroDatePickerEvent -> unit

  /// Gives one event to the host cell through <c>InvokeInputCallback</c>, so
  /// the owner rule rebuilds the host cell.
  member Raise:
    callback: (MetroDatePickerEvent -> unit) * value: MetroDatePickerEvent ->
      unit

/// Formatting helpers and cell constructors for <see
/// cref="MetroDatePickerCell"/>.
[<RequireQualifiedAccess>]
module MetroDatePicker =

  /// Creates default <see cref="MetroDatePickerInput"/> for
  /// <paramref name="value"/>.
  val defaults: value: DateOnly voption -> MetroDatePickerInput

  /// Formats <paramref name="date"/> in ISO <c>yyyy-MM-dd</c> form.
  val formatIso: date: DateOnly -> string

  /// Creates a <see cref="MetroDatePickerCell"/> delivering events to
  /// <paramref name="onEvent"/> through <c>InvokeInputCallback</c>.
  val create: onEvent: (MetroDatePickerEvent -> unit) -> MetroDatePickerCell

/// Data-only input snapshot for <see cref="MetroTimePickerCell"/>.
[<Struct; NoComparison>]
type MetroTimePickerInput = {
  /// Currently committed time (or <c>ValueNone</c> when empty).
  Value: TimeOnly voption
  /// Opens the modal roller picker sheet when <c>true</c>.
  Open: bool
  /// Fallback time seeded into the roller when <see cref="Value"/> is
  /// <c>ValueNone</c> (defaults to <c>09:00</c>).
  FallbackTime: TimeOnly
  /// 12-hour or 24-hour clock format.
  Format: MetroClockFormat
  /// Step between selectable minutes (<c>1..30</c>; defaults to <c>1</c>).
  MinuteIncrement: int
  /// Optional field label rendered above the trigger button.
  Label: string voption
  /// Optional placeholder text shown when <see cref="Value"/> is
  /// <c>ValueNone</c>.
  Placeholder: string voption
  /// Disables opening the picker when <c>true</c>.
  Disabled: bool
  /// Optional explicit control width.
  Width: Length voption
  /// Optional accessible name overriding <see cref="Label"/>.
  AccessibilityName: string voption
}

/// User interaction emitted by <see cref="MetroTimePickerCell"/>.
[<Struct; NoComparison>]
type MetroTimePickerEvent =
  /// The user accepted <c>time</c> in the popup roller.
  | TimeCommitted of time: TimeOnly
  /// The popup roller opened or closed.
  | OpenChanged of isOpen: bool

/// Stateful compact Metro time picker button that opens a modal
/// <see cref="MetroTimePickerRollerCell"/> sheet with Accept and Cancel
/// commands. <c>MetroTimePicker.create</c> makes the cell.
[<AbstractClass>]
type MetroTimePickerCell =
  inherit Cell<MetroTimePickerInput>

  /// <c>true</c> while the modal roller sheet is open.
  abstract IsOpen: bool

  /// Current staged draft time inside the popup roller before confirmation.
  abstract DraftTime: TimeOnly

  /// The tree of the current state. Call inside a build where the Metro theme
  /// is readable.
  abstract View: Blob

  /// Drives one event through the same path as the Accept button and the
  /// trigger. <c>TimeCommitted t</c> commits the time
  /// <c>t</c> of the event with the minute snapped to <c>MinuteIncrement</c>.
  abstract Handle: event: MetroTimePickerEvent -> unit

  /// Gives one event to the host cell through <c>InvokeInputCallback</c>, so
  /// the owner rule rebuilds the host cell.
  member Raise:
    callback: (MetroTimePickerEvent -> unit) * value: MetroTimePickerEvent ->
      unit

/// Static builder for a time picker. <c>mount</c> makes the
/// <see cref="MetroTimePickerInput"/> record from its parameters. Then
/// <c>mount</c>
/// calls <c>Cell.Mount</c> with <c>MetroTimePicker.create</c>.
[<Sealed; AbstractClass>]
type MetroTimePicker =
  /// Mounts a time picker under <paramref name="key"/>.
  /// The picker gives each event to <paramref name="onEvent"/>. The host owns
  /// the value and the open state, so update the data after each event and
  /// rebuild the owner cell. A parameter <paramref name="value"/> that is not
  /// set shows an empty picker.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroTimePicker.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroTimePickerEvent -> unit) *
    [<Struct>] ?value: (TimeOnly) *
    [<Struct>] ?isOpen: (bool) *
    [<Struct>] ?fallbackTime: (TimeOnly) *
    ?label: (string) *
    ?placeholder: (string) *
    [<Struct>] ?disabled: (bool) *
    [<Struct>] ?width: (Length) *
    ?accessibilityName: (string) *
    [<Struct>] ?format: (MetroClockFormat) *
    [<Struct>] ?minuteIncrement: (int) ->
      Blob

/// Cell constructors for <see cref="MetroTimePickerCell"/>.
[<RequireQualifiedAccess>]
module MetroTimePicker =

  /// Creates default <see cref="MetroTimePickerInput"/> for
  /// <paramref name="value"/> in 24-hour format.
  val defaults: value: TimeOnly voption -> MetroTimePickerInput

  /// Creates a <see cref="MetroTimePickerCell"/> delivering events to
  /// <paramref name="onEvent"/> through <c>InvokeInputCallback</c>.
  val create: onEvent: (MetroTimePickerEvent -> unit) -> MetroTimePickerCell

/// Static builder for a date roller. <c>mount</c> makes the
/// <see cref="MetroDatePickerRollerInput"/> record from its parameters. Then
/// <c>mount</c> calls
/// <c>Cell.Mount</c> with <c>MetroDatePickerRoller.create</c>.
[<Sealed; AbstractClass>]
type MetroDatePickerRoller =
  /// Mounts a date roller under <paramref name="key"/>.
  /// The roller gives each date change to <paramref name="onChange"/>. The
  /// host owns the value, so update the data after each change and rebuild the
  /// owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroDatePickerRoller.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onChange: (DateOnly -> unit) *
    value: (DateOnly) *
    [<Struct>] ?minYear: (int) *
    [<Struct>] ?maxYear: (int) *
    ?label: (string) *
    [<Struct>] ?disabled: (bool) *
    ?accessibilityName: (string) ->
      Blob

/// Static builder for a time roller. <c>mount</c> makes the
/// <see cref="MetroTimePickerRollerInput"/> record from its parameters. Then
/// <c>mount</c> calls
/// <c>Cell.Mount</c> with <c>MetroTimePickerRoller.create</c>.
[<Sealed; AbstractClass>]
type MetroTimePickerRoller =
  /// Mounts a time roller under <paramref name="key"/>.
  /// The roller gives each time change to <paramref name="onChange"/>. The
  /// host owns the value, so update the data after each change and rebuild the
  /// owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroTimePickerRoller.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onChange: (TimeOnly -> unit) *
    value: (TimeOnly) *
    [<Struct>] ?format: (MetroClockFormat) *
    [<Struct>] ?minuteIncrement: (int) *
    ?label: (string) *
    [<Struct>] ?disabled: (bool) *
    ?accessibilityName: (string) ->
      Blob

/// Static builder for a date picker. <c>mount</c> makes the
/// <see cref="MetroDatePickerInput"/> record from its parameters. Then
/// <c>mount</c> calls
/// <c>Cell.Mount</c> with <c>MetroDatePicker.create</c>.
[<Sealed; AbstractClass>]
type MetroDatePicker =
  /// Mounts a date picker under <paramref name="key"/>.
  /// The picker gives each event to <paramref name="onEvent"/>. The host owns
  /// the value and the open state, so update the data after each event and
  /// rebuild the owner cell. A parameter <paramref name="value"/> that is not
  /// set shows an empty picker.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroDatePicker.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroDatePickerEvent -> unit) *
    [<Struct>] ?value: (DateOnly) *
    [<Struct>] ?isOpen: (bool) *
    [<Struct>] ?fallbackDate: (DateOnly) *
    ?label: (string) *
    ?placeholder: (string) *
    [<Struct>] ?disabled: (bool) *
    [<Struct>] ?width: (Length) *
    ?accessibilityName: (string) *
    [<Struct>] ?minYear: (int) *
    [<Struct>] ?maxYear: (int) ->
      Blob
