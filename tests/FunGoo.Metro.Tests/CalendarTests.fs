module FunGoo.Metro.Tests.CalendarTests

open System
open Xunit
open Goo
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

[<Fact>]
let ``MetroCalendar toData maps bounds and the cell raises its events``() =
  let props = {
    MetroCalendar.defaults(ValueSome(DateOnly(2026, 11, 24))) with
        Month = ValueSome(DateOnly(2026, 11, 1))
        Minimum = ValueSome(DateOnly(2026, 1, 1))
        Maximum = ValueSome(DateOnly(2026, 12, 31))
        Today = ValueSome(DateOnly(2026, 11, 24))
        FirstDayOfWeek = ValueSome DayOfWeek.Monday
        DayHeight = 40.0
  }

  let data = MetroCalendar.toData props
  Assert.Equal(Nullable(DateOnly(2026, 11, 24)), data.Value)
  Assert.Equal(Nullable(DateOnly(2026, 11, 1)), data.Month)
  Assert.Equal(Nullable DayOfWeek.Monday, data.FirstDayOfWeek)
  Assert.Equal(Nullable 40.0, data.DayHeight)

  let mutable selected: DateOnly voption = ValueNone
  let mutable visibleMonth: DateOnly voption = ValueNone

  let onEvent(event: MetroCalendarEvent) =
    match event with
    | MetroCalendarEvent.DateSelected d -> selected <- ValueSome d
    | MetroCalendarEvent.MonthChanged m -> visibleMonth <- ValueSome m

  let cell = MetroCalendar.create onEvent
  let calendarEvent = onEvent

  // The cell gives each event to the host cell through the host callback.
  cell.Raise(
    calendarEvent,
    MetroCalendarEvent.DateSelected(DateOnly(2026, 11, 28))
  )

  cell.Raise(
    calendarEvent,
    MetroCalendarEvent.MonthChanged(DateOnly(2026, 12, 1))
  )

  Assert.Equal(ValueSome(DateOnly(2026, 11, 28)), selected)
  Assert.Equal(ValueSome(DateOnly(2026, 12, 1)), visibleMonth)

[<Fact>]
let ``MetroCalendarDatePicker raises its events and both controls mount``() =
  let mutable picked: DateOnly voption = ValueSome(DateOnly(2026, 11, 24))
  let mutable isOpen = false
  let mutable invalidRaw = ""

  let calCell = MetroCalendar.create ignore

  let onEvent(event: MetroCalendarDatePickerEvent) =
    match event with
    | MetroCalendarDatePickerEvent.ValueChanged d -> picked <- d
    | MetroCalendarDatePickerEvent.OpenChanged o -> isOpen <- o
    | MetroCalendarDatePickerEvent.InvalidInput raw -> invalidRaw <- raw

  let dpCell = MetroCalendarDatePicker.create onEvent
  let dpEvent = onEvent

  let props = {
    MetroCalendarDatePicker.defaults picked with
        Open = ValueSome isOpen
        Placeholder = ValueSome "YYYY-MM-DD"
        Today = ValueSome(DateOnly(2026, 11, 24))
  }

  // The cell gives each event to the host cell through the host callback.
  dpCell.Raise(dpEvent, MetroCalendarDatePickerEvent.ValueChanged ValueNone)
  Assert.True(picked.IsNone)

  dpCell.Raise(
    dpEvent,
    MetroCalendarDatePickerEvent.ValueChanged(ValueSome(DateOnly(2027, 1, 15)))
  )

  Assert.Equal(ValueSome(DateOnly(2027, 1, 15)), picked)

  dpCell.Raise(dpEvent, MetroCalendarDatePickerEvent.OpenChanged true)
  Assert.True(isOpen)

  dpCell.Raise(dpEvent, MetroCalendarDatePickerEvent.InvalidInput "not-a-date")
  Assert.Equal("not-a-date", invalidRaw)

  // Both controls mount in a headless window under the Metro theme.
  use host = createHost(800, 500)

  let root =
    CaptureCell.create(fun () ->
      Container(FlexDirection = FlexDirection.Row, Gap = Length.Px 16.0)
        .Children(
          Cell.Mount(
            MetroCalendar.defaults(ValueSome(DateOnly(2026, 11, 24))),
            Func<_>(fun () -> calCell),
            "cal"
          ),
          Cell.Mount(props, Func<_>(fun () -> dpCell), "cal-dp")
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)
  Assert.True(root.Builds >= 1)

[<Fact>]
let ``MetroCalendarCell month change rebuilds its host``() =
  use host = createHost(800, 500)
  let mutable visibleMonth: DateOnly voption = ValueNone

  // The host keeps the cell. Its handler writes state only, with no
  // Rebuild call.
  let calCell =
    MetroCalendar.create(fun event ->
      match event with
      | MetroCalendarEvent.MonthChanged m -> visibleMonth <- ValueSome m
      | _ -> ())

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroCalendar.defaults(ValueSome(DateOnly(2026, 11, 24))),
        Func<_>(fun () -> calCell),
        "cal"
      ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- calCell.View)

  let next =
    match findBlobByKey(tree, "next") with
    | ValueSome blob -> blob :?> Button
    | ValueNone -> failwith "Expected the next-month button."

  let buildsBefore = root.Builds
  next.OnClick.Invoke()
  pumpFrames(host, 2)

  Assert.Equal(ValueSome(DateOnly(2026, 12, 1)), visibleMonth)
  Assert.Equal(buildsBefore + 1, root.Builds)

[<Fact>]
let ``MetroCalendarDatePickerCell open change rebuilds its host``() =
  use host = createHost(800, 500)
  let mutable isOpen = false

  // The host keeps the cell. Its handler writes state only, with no
  // Rebuild call.
  let dpCell =
    MetroCalendarDatePicker.create(fun event ->
      match event with
      | MetroCalendarDatePickerEvent.OpenChanged o -> isOpen <- o
      | _ -> ())

  let props =
    MetroCalendarDatePicker.defaults(ValueSome(DateOnly(2026, 11, 24)))

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(props, Func<_>(fun () -> dpCell), "cal-dp"))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let mutable tree: Blob = null
  root.DuringBuild(host, fun () -> tree <- dpCell.View)

  let openButton =
    match findBlobByKey(tree, "open") with
    | ValueSome blob -> blob :?> Button
    | ValueNone -> failwith "Expected the open button."

  let buildsBefore = root.Builds
  openButton.OnClick.Invoke()
  pumpFrames(host, 2)

  Assert.True(isOpen)
  Assert.Equal(buildsBefore + 1, root.Builds)

[<Fact>]
let ``the calendar date picker mounts an open popup``() =
  let dpCell = MetroCalendarDatePicker.create ignore

  let props = {
    MetroCalendarDatePicker.defaults(ValueSome(DateOnly(2026, 11, 24))) with
        Open = ValueSome true
        Today = ValueSome(DateOnly(2026, 11, 24))
  }

  // The open popup builds the nested calendar. Mount open and pump frames:
  // a build exception fails the test.
  use host = createHost(800, 500)

  let root =
    CaptureCell.create(fun () ->
      Container()
        .Children(
          [|
            Cell.Mount(props, Func<_>(fun () -> dpCell), "cal-dp-open") :> Blob
          |]
        ))

  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 4)

  Assert.True(root.Builds >= 1)
