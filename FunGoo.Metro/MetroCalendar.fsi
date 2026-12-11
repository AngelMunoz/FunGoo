namespace FunGoo.Metro

open System
open Goo

/// Data-only properties for mounting a Metro month-grid calendar.
[<Struct; NoComparison>]
type MetroCalendarProps = {
  /// Currently selected date (or <c>ValueNone</c> when unselected).
  Value: DateOnly voption
  /// Controlled visible month (or <c>ValueNone</c> to let the calendar manage
  /// month navigation internally).
  Month: DateOnly voption
  /// Optional earliest selectable date (inclusive).
  Minimum: DateOnly voption
  /// Optional latest selectable date (inclusive).
  Maximum: DateOnly voption
  /// Optional explicit "today" highlight override for deterministic rendering
  /// and tests.
  Today: DateOnly voption
  /// Optional first day of the week column override.
  FirstDayOfWeek: DayOfWeek voption
  /// Optional explicit calendar width (defaults to <c>280 px</c>).
  Width: Length voption
  /// Day cell height in logical pixels (defaults to <c>36.0</c>).
  DayHeight: float
  /// Disables date selection and month navigation when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding <c>"Calendar"</c>.
  AccessibilityName: string voption
}

/// Mapped calendar input. <c>ValueNone</c> fields of
/// <see cref="MetroCalendarProps"/> map to <c>Nullable</c> with no value,
/// except <c>DayHeight</c>, which always carries the resolved day height.
[<Struct; NoComparison>]
type MetroCalendarInput = {
  /// Currently selected date, when set.
  Value: Nullable<DateOnly>
  /// Controlled visible month, when set.
  Month: Nullable<DateOnly>
  /// Earliest selectable date, when set.
  Minimum: Nullable<DateOnly>
  /// Latest selectable date, when set.
  Maximum: Nullable<DateOnly>
  /// Today override, when set.
  Today: Nullable<DateOnly>
  /// First day of the week column, when set.
  FirstDayOfWeek: Nullable<DayOfWeek>
  /// Explicit calendar width, when set.
  Width: Nullable<Length>
  /// Resolved day cell height in logical pixels.
  DayHeight: Nullable<float>
  /// Disables date selection and month navigation.
  Disabled: bool
  /// Accessible name. Null when the props give none.
  AccessibilityName: string
}

/// User interaction emitted by a calendar.
[<Struct; NoComparison>]
type MetroCalendarEvent =
  /// The user selected <c>date</c>.
  | DateSelected of date: DateOnly
  /// The visible month navigated to <c>firstOfMonth</c>.
  | MonthChanged of firstOfMonth: DateOnly

/// Stateful Metro calendar cell. <c>MetroCalendar.create</c> makes the cell.
/// The type
/// holds the surface that hosts use.
[<AbstractClass>]
type MetroCalendarCell =
  inherit Cell<MetroCalendarProps>

  /// The tree of the current input: the month grid of core
  /// <see cref="Goo.Button"/> day cells. Read it only inside a build,
  /// where
  /// the Metro theme is readable.
  abstract View: Blob

  /// Gives one event to the host cell. The
  /// owner rule then rebuilds the host cell, so a host does not call
  /// <c>Rebuild</c> on itself in the event callback.
  member Raise:
    callback: (MetroCalendarEvent -> unit) * value: MetroCalendarEvent -> unit

  /// Runs one rebuild of this cell.
  member RebuildCell: unit -> unit

/// Pure mappers and the cell constructor for Metro calendars.
[<RequireQualifiedAccess>]
module MetroCalendar =

  /// Default day cell height (<c>36.0</c> logical pixels).
  val defaultDayHeightPx: float

  /// Creates default <see cref="MetroCalendarProps"/> for
  /// <paramref name="value"/>.
  val defaults: value: DateOnly voption -> MetroCalendarProps

  /// Purely maps <paramref name="props"/> to <see cref="MetroCalendarInput"/>
  /// data fields.
  val toData: props: MetroCalendarProps -> MetroCalendarInput

  /// Creates a <see cref="MetroCalendarCell"/> that raises its events to
  /// <paramref name="onEvent"/>. The cell gives each event to the host cell,
  /// so the owner rule rebuilds the host
  /// cell. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(props, fun () -> cell)</c>.
  val create: onEvent: (MetroCalendarEvent -> unit) -> MetroCalendarCell

/// Static builder for a calendar. <c>mount</c> makes the
/// <see cref="MetroCalendarProps"/> record from its parameters. Then
/// <c>mount</c>
/// calls <c>Cell.Mount</c> with <c>MetroCalendar.create</c>.
[<Sealed; AbstractClass>]
type MetroCalendar =
  /// Mounts a calendar under <paramref name="key"/>. The calendar raises
  /// its events to <paramref name="onEvent"/>.
  /// The host owns the selected date and the visible month, so update the
  /// data after each event and rebuild the owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroCalendar.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroCalendarEvent -> unit) *
    [<Struct>] ?value: (DateOnly) *
    [<Struct>] ?month: (DateOnly) *
    [<Struct>] ?width: (Length) *
    [<Struct>] ?dayHeight: (float) *
    [<Struct>] ?disabled: (bool) *
    ?accessibilityName: (string) *
    [<Struct>] ?minimum: (DateOnly) *
    [<Struct>] ?maximum: (DateOnly) *
    [<Struct>] ?today: (DateOnly) *
    [<Struct>] ?firstDayOfWeek: (DayOfWeek) ->
      Blob

/// Data-only properties for mounting an editable Metro calendar date picker
/// with an anchored dropdown calendar popup.
[<Struct; NoComparison>]
type MetroCalendarDatePickerProps = {
  /// Currently selected date (or <c>ValueNone</c> when empty).
  Value: DateOnly voption
  /// Controlled popup open state (or <c>ValueNone</c> to let the picker own
  /// opening and closing).
  Open: bool voption
  /// Permits clearing the text input to <c>ValueNone</c> when <c>true</c>.
  AllowEmpty: bool
  /// Optional earliest selectable date (inclusive).
  Minimum: DateOnly voption
  /// Optional latest selectable date (inclusive).
  Maximum: DateOnly voption
  /// Optional explicit "today" highlight override for the popup calendar.
  Today: DateOnly voption
  /// Optional first day of the week column override.
  FirstDayOfWeek: DayOfWeek voption
  /// Optional placeholder text shown when <see cref="Value"/> is
  /// <c>ValueNone</c>.
  Placeholder: string voption
  /// Optional explicit field width (defaults to <c>280 px</c>; fixed pixel
  /// widths must exceed <c>40 px</c>).
  Width: Length voption
  /// Popup calendar width in logical pixels (defaults to <c>300.0</c>).
  PopupWidth: float
  /// Disables text entry and popup opening when <c>true</c>.
  Disabled: bool
  /// Blocks edits and popup opening while keeping focus and copy when
  /// <c>true</c>.
  ReadOnly: bool
  /// Optional accessible name overriding <c>"Date"</c>.
  AccessibilityName: string voption
}

/// Mapped date picker input. <c>ValueNone</c> fields of
/// <see cref="MetroCalendarDatePickerProps"/> map to <c>Nullable</c> with no
/// value, except <c>PopupWidth</c>, which always carries the resolved width.
[<Struct; NoComparison>]
type MetroCalendarDatePickerInput = {
  /// Currently selected date, when set.
  Value: Nullable<DateOnly>
  /// Controlled popup open state, when set.
  Open: Nullable<bool>
  /// Permits clearing the text input to an empty value.
  AllowEmpty: Nullable<bool>
  /// Earliest selectable date, when set.
  Minimum: Nullable<DateOnly>
  /// Latest selectable date, when set.
  Maximum: Nullable<DateOnly>
  /// Today override, when set.
  Today: Nullable<DateOnly>
  /// First day of the week column, when set.
  FirstDayOfWeek: Nullable<DayOfWeek>
  /// Placeholder text. Null when the props give none.
  Placeholder: string
  /// Explicit field width, when set.
  Width: Nullable<Length>
  /// Resolved popup calendar width in logical pixels.
  PopupWidth: Nullable<float>
  /// Disables text entry and popup opening.
  Disabled: bool
  /// Blocks edits and popup opening.
  ReadOnly: bool
  /// Accessible name. Null when the props give none.
  AccessibilityName: string
}

/// User interaction emitted by a calendar date picker.
[<Struct; NoComparison>]
type MetroCalendarDatePickerEvent =
  /// The committed date changed (<c>ValueNone</c> when cleared).
  | ValueChanged of date: DateOnly voption
  /// The dropdown calendar popup requested opening or closing.
  | OpenChanged of isOpen: bool
  /// An unparseable text draft was submitted.
  | InvalidInput of rawText: string

/// Stateful Metro calendar date picker cell.
/// <c>MetroCalendarDatePicker.create</c> makes the cell. The type
/// holds the surface that hosts use.
[<AbstractClass>]
type MetroCalendarDatePickerCell =
  inherit Cell<MetroCalendarDatePickerProps>

  /// The tree of the current input: the text field and, when open, the
  /// popup with the nested metro calendar. Read it only inside a build,
  /// where
  /// the Metro theme is readable.
  abstract View: Blob

  /// Gives one event to the host cell. The
  /// owner rule then rebuilds the host cell, so a host does not call
  /// <c>Rebuild</c> on itself in the event callback.
  member Raise:
    callback: (MetroCalendarDatePickerEvent -> unit) *
    value: MetroCalendarDatePickerEvent ->
      unit

  /// Runs one rebuild of this cell.
  member RebuildCell: unit -> unit

/// Pure mappers and the cell constructor for Metro calendar date pickers.
[<RequireQualifiedAccess>]
module MetroCalendarDatePicker =

  /// Default popup calendar width (<c>300.0</c> logical pixels).
  val defaultPopupWidthPx: float

  /// Creates default <see cref="MetroCalendarDatePickerProps"/> for
  /// <paramref name="value"/>.
  val defaults: value: DateOnly voption -> MetroCalendarDatePickerProps

  /// Purely maps <paramref name="props"/> to
  /// <see cref="MetroCalendarDatePickerInput"/> data fields.
  val toData:
    props: MetroCalendarDatePickerProps -> MetroCalendarDatePickerInput

  /// Creates a <see cref="MetroCalendarDatePickerCell"/> that raises its
  /// events to <paramref name="onEvent"/>. The cell gives each event to the
  /// host cell,
  /// so the owner rule rebuilds the host
  /// cell. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(props, fun () -> cell)</c>.
  val create:
    onEvent: (MetroCalendarDatePickerEvent -> unit) ->
      MetroCalendarDatePickerCell

/// Static builder for a calendar date picker. <c>mount</c> makes the
/// <see cref="MetroCalendarDatePickerProps"/> record from its parameters.
/// Then <c>mount</c> calls <c>Cell.Mount</c> with
/// <c>MetroCalendarDatePicker.create</c>.
[<Sealed; AbstractClass>]
type MetroCalendarDatePicker =
  /// Mounts a calendar date picker under <paramref name="key"/>. The picker
  /// raises its events to <paramref name="onEvent"/>.
  /// The host owns the value and the open state, so update the data after
  /// each event and rebuild the owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroCalendarDatePicker.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroCalendarDatePickerEvent -> unit) *
    [<Struct>] ?value: (DateOnly) *
    [<Struct>] ?isOpen: (bool) *
    [<Struct>] ?allowEmpty: (bool) *
    ?placeholder: (string) *
    [<Struct>] ?width: (Length) *
    [<Struct>] ?disabled: (bool) *
    [<Struct>] ?readOnly: (bool) *
    ?accessibilityName: (string) *
    [<Struct>] ?minimum: (DateOnly) *
    [<Struct>] ?maximum: (DateOnly) *
    [<Struct>] ?today: (DateOnly) *
    [<Struct>] ?firstDayOfWeek: (DayOfWeek) *
    [<Struct>] ?popupWidth: (float) ->
      Blob
