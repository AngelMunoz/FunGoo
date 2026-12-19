module FunGoo.Metro.Tests.DateTimePickerTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let digits =
  [| 0..9 |]
  |> Array.map(fun d -> MetroLoopingSelector.item($"d-{d}", string d))

/// Keeps the last semantic tree that the window publishes.
[<Sealed>]
type private SemanticTree() =
  let mutable root: AccessibilityNode = Unchecked.defaultof<_>

  member _.Root = root

  member this.Adapter: AccessibilityAdapter = {
    new AccessibilityAdapter with
      member _.Update(tree: AccessibilityTree) = root <- tree.Root
  }

/// Attaches the window to the headless host and collects its semantic tree.
let private attachWindow
  (host: #EmbeddedWindowHost, root: Cell)
  : Window * SemanticTree =
  let window = Window(Root = root)
  let sem = SemanticTree()
  AccessibilityHost.SetAdapter(window, sem.Adapter)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)
  (window, sem)

/// Returns the mounted cell, or fails.
let private mounted(cell: 'Cell voption, message: string) : 'Cell =
  match cell with
  | ValueSome c -> c
  | ValueNone -> failwith message

/// Depth-first search of a node by role and name.
let rec private findNode
  (role: AccessibilityRole, name: string)
  (node: AccessibilityNode)
  : AccessibilityNode voption =
  if node.Role = role && node.Name = name then
    ValueSome node
  else
    let mutable found = ValueNone

    for child in node.Children do
      if found.IsNone then
        found <- findNode (role, name) child

    found

/// Names in depth-first order of the nodes with the given role.
let rec private nodeNames (role: AccessibilityRole) (node: AccessibilityNode) =
  seq {
    if node.Role = role then
      node.Name

    for child in node.Children do
      yield! nodeNames role child
  }

/// Activates the semantic node with the role and the name. Returns the
/// result of the window.
let private activate
  (window: Window, sem: SemanticTree, role: AccessibilityRole, name: string)
  : bool =
  match findNode (role, name) sem.Root with
  | ValueSome node ->
    AccessibilityHost.PerformAction(
      window,
      node.Id,
      AccessibilityActionRequest(AccessibilityAction.Activate)
    )
  | ValueNone -> failwith $"Expected a node named '{name}'."

[<Fact>]
let ``MetroLoopingSelector wraps when Loop is true and clamps when Loop is false``
  ()
  =
  Assert.Equal(
    9,
    MetroLoopingSelector.resolveOffsetIndex {
      Current = 0
      Delta = -1
      Count = 10
      Loop = true
    }
  )

  Assert.Equal(
    0,
    MetroLoopingSelector.resolveOffsetIndex {
      Current = 9
      Delta = 1
      Count = 10
      Loop = true
    }
  )

  Assert.Equal(
    -1,
    MetroLoopingSelector.resolveOffsetIndex {
      Current = 0
      Delta = -1
      Count = 10
      Loop = false
    }
  )

  Assert.Equal(
    -1,
    MetroLoopingSelector.resolveOffsetIndex {
      Current = 9
      Delta = 1
      Count = 10
      Loop = false
    }
  )

  use host = createHost(320, 300)
  let mutable selected = "d-0"
  let mutable loopMode = true
  // The host keeps the cell and mounts it with the input of each build.
  let rollerCell: MetroLoopingSelectorCell =
    MetroLoopingSelector.create(fun id -> selected <- id)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroLoopingSelector.defaults(digits, selected) with
              Loop = loopMode
        },
        Func<_>(fun () -> rollerCell),
        "roller"
      ))

  let window, _ = attachWindow(host, root)

  let roller = rollerCell

  let buildsBefore = root.Builds
  roller.Step(-1)
  pumpFrames(host, 2)

  Assert.Equal("d-9", selected)
  Assert.Equal(9, roller.SelectedIndex)
  Assert.Equal(buildsBefore + 1, root.Builds)

  // Non-looping mode clamps at the upper end.
  loopMode <- false
  root.RebuildCell()
  pumpFrames(host, 2)

  let buildsAtEnd = root.Builds
  roller.Step(1)
  pumpFrames(host, 2)
  Assert.Equal("d-9", selected)
  Assert.Equal(buildsAtEnd, root.Builds)
  ignore window

[<Fact>]
let ``MetroDatePickerRoller clamps month-end days and propagates changes via owner rule``
  ()
  =
  Assert.Equal(
    DateOnly(2026, 2, 28),
    MetroDatePickerRoller.clampDate(2026, 2, 31)
  )

  Assert.Equal(
    DateOnly(2024, 2, 29),
    MetroDatePickerRoller.clampDate(2024, 2, 31)
  )

  use host = createHost(480, 320)
  let mutable currentDate = DateOnly(2026, 1, 31)
  // The host keeps the cell and mounts it with the input of each build.
  let rollerCell: MetroDatePickerRollerCell =
    MetroDatePickerRoller.create(fun d -> currentDate <- d)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        MetroDatePickerRoller.defaults currentDate,
        Func<_>(fun () -> rollerCell),
        "date-roller"
      ))

  attachWindow(host, root) |> ignore

  let dateRoller = rollerCell

  let monthRoller =
    match dateRoller.MonthRoller with
    | ValueSome m -> m
    | ValueNone -> failwith "Expected month roller to mount."

  // Stepping month from January 31 (+1) -> February 28 in non-leap year 2026,
  // rebuilding the outer host cell once with zero manual Rebuild().
  let buildsBefore = root.Builds
  monthRoller.Step(1)
  pumpFrames(host, 2)

  Assert.Equal(DateOnly(2026, 2, 28), currentDate)
  Assert.Equal(buildsBefore + 1, root.Builds)

[<Fact>]
let ``MetroTimePickerRoller supports 12-hour and 24-hour formatting and stepping``
  ()
  =
  Assert.Equal(
    "14:05",
    MetroTimePickerRoller.formatTime(
      TimeOnly(14, 5),
      MetroClockFormat.TwentyFourHour
    )
  )

  Assert.Equal(
    "12:00 AM",
    MetroTimePickerRoller.formatTime(
      TimeOnly(0, 0),
      MetroClockFormat.TwelveHour
    )
  )

  Assert.Equal(
    "2:30 PM",
    MetroTimePickerRoller.formatTime(
      TimeOnly(14, 30),
      MetroClockFormat.TwelveHour
    )
  )

  use host = createHost(480, 320)
  let mutable currentTime = TimeOnly(9, 30)
  // The host keeps the cell and mounts it with the input of each build.
  let rollerCell: MetroTimePickerRollerCell =
    MetroTimePickerRoller.create(fun t -> currentTime <- t)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTimePickerRoller.defaults currentTime with
              Format = MetroClockFormat.TwelveHour
              MinuteIncrement = 15
        },
        Func<_>(fun () -> rollerCell),
        "time-roller"
      ))

  attachWindow(host, root) |> ignore

  let timeRoller = rollerCell

  let periodRoller =
    match timeRoller.PeriodRoller with
    | ValueSome p -> p
    | ValueNone -> failwith "Expected AM/PM period roller in 12-hour mode."

  periodRoller.Step(1)
  pumpFrames(host, 2)
  Assert.Equal(TimeOnly(21, 30), currentTime)

[<Fact>]
let ``MetroDatePicker and MetroTimePicker stage drafts and commit or cancel cleanly``
  ()
  =
  use host = createHost(600, 480)
  let mutable dateVal: DateOnly voption = ValueSome(DateOnly(2026, 5, 10))
  let mutable dateOpen = false
  let mutable timeVal: TimeOnly voption = ValueSome(TimeOnly(8, 15))
  let mutable timeOpen = false

  // The host keeps the cell and mounts it with the input of each build.
  let dateCell: MetroDatePickerCell =
    MetroDatePicker.create(function
      | MetroDatePickerEvent.DateCommitted d -> dateVal <- ValueSome d
      | MetroDatePickerEvent.OpenChanged o -> dateOpen <- o)


  // The host keeps the cell and mounts it with the input of each build.
  let timeCell: MetroTimePickerCell =
    MetroTimePicker.create(function
      | MetroTimePickerEvent.TimeCommitted t -> timeVal <- ValueSome t
      | MetroTimePickerEvent.OpenChanged o -> timeOpen <- o)


  let root =
    CaptureCell.create(fun () ->
      Container()
      |> fun c ->
        c.Add(
          Cell.Mount(
            {
              MetroDatePicker.defaults dateVal with
                  Open = dateOpen
            },
            Func<_>(fun () -> dateCell),
            "dp"
          )
        )

        c.Add(
          Cell.Mount(
            {
              MetroTimePicker.defaults timeVal with
                  Open = timeOpen
            },
            Func<_>(fun () -> timeCell),
            "tp"
          )
        )

        c :> Blob)

  attachWindow(host, root) |> ignore

  let dp = dateCell

  let tp = timeCell

  dp.Handle(MetroDatePickerEvent.OpenChanged true)
  pumpFrames(host, 2)
  Assert.True(dp.IsOpen)
  Assert.Equal(DateOnly(2026, 5, 10), dp.DraftDate)

  dp.Handle(MetroDatePickerEvent.DateCommitted(DateOnly(2026, 12, 25)))
  pumpFrames(host, 2)
  Assert.False(dp.IsOpen)
  Assert.Equal(ValueSome(DateOnly(2026, 12, 25)), dateVal)

  tp.Handle(MetroTimePickerEvent.OpenChanged true)
  pumpFrames(host, 2)
  Assert.True(tp.IsOpen)

  tp.Handle(MetroTimePickerEvent.TimeCommitted(TimeOnly(16, 45)))
  pumpFrames(host, 2)
  Assert.False(tp.IsOpen)
  Assert.Equal(ValueSome(TimeOnly(16, 45)), timeVal)

[<Fact>]
let ``a date past MaxYear shows and commits the last valid year``() =
  // The roller Value is the last valid date of the year range.
  let rollerScenario() =
    use host = createHost(480, 320)
    let mutable currentDate = DateOnly(2100, 1, 1)
    // The host keeps the cell and mounts it with the input of each build.
    let rollerCell: MetroDatePickerRollerCell =
      MetroDatePickerRoller.create(fun d -> currentDate <- d)

    let rollerInput = {
      MetroDatePickerRoller.defaults(DateOnly(2100, 1, 1)) with
          MinYear = 1950
          MaxYear = 2050
    }

    let root =
      CaptureCell.create(fun () ->
        Cell.Mount(rollerInput, Func<_>(fun () -> rollerCell), "date-roller"))

    attachWindow(host, root) |> ignore

    let dateRoller = rollerCell

    Assert.Equal(DateOnly(2050, 1, 1), dateRoller.Value)

  // The compact field shows the valid date on the trigger. Accept commits
  // the valid draft.
  let fieldScenario
    (
      initialValue: DateOnly voption,
      fallback: DateOnly,
      triggerAfterAccept: bool
    ) =
    use host = createHost(600, 480)
    let mutable dateVal = initialValue
    let mutable dateOpen = false
    let mutable committed: DateOnly voption = ValueNone
    let mutable tree: Blob = null

    let raiseToHost =
      Action<MetroDatePickerEvent>(fun ev ->
        match ev with
        | MetroDatePickerEvent.DateCommitted d ->
          committed <- ValueSome d
          dateVal <- ValueSome d
        | MetroDatePickerEvent.OpenChanged o -> dateOpen <- o)

    // The host keeps the cell and mounts it with the input of each build.
    let dateCell: MetroDatePickerCell =
      MetroDatePicker.create raiseToHost.Invoke

    let root =
      CaptureCell.create(fun () ->
        Cell.Mount(
          {
            MetroDatePicker.defaults dateVal with
                Open = dateOpen
                FallbackDate = fallback
                MinYear = 1950
                MaxYear = 2050
          },
          Func<_>(fun () -> dateCell),
          "dp"
        ))

    let window, sem = attachWindow(host, root)

    let dp = dateCell

    dp.Handle(MetroDatePickerEvent.OpenChanged true)
    pumpFrames(host, 2)
    Assert.True(dp.IsOpen)
    Assert.Equal(DateOnly(2050, 1, 1), dp.DraftDate)

    root.DuringBuild(host, fun () -> tree <- dp.View)

    if not triggerAfterAccept then
      let trigger = requireBlobByKey(tree, "date-picker-trigger")
      Assert.Contains("2050", (childAt(trigger, 0) :?> Text).Content)

    // The sheet is inside the portal. The host reaches Accept through the
    // semantic tree.
    Assert.True(activate(window, sem, AccessibilityRole.Button, "Accept"))
    pumpFrames(host, 2)

    Assert.Equal(ValueSome(DateOnly(2050, 1, 1)), committed)
    Assert.False(dp.IsOpen)
    Assert.False(dateOpen)

    if triggerAfterAccept then
      root.DuringBuild(host, fun () -> tree <- dp.View)

      let trigger = requireBlobByKey(tree, "date-picker-trigger")

      Assert.Contains("2050", (childAt(trigger, 0) :?> Text).Content)

  rollerScenario()
  fieldScenario(ValueSome(DateOnly(2100, 1, 1)), DateOnly(2026, 1, 1), false)
  fieldScenario(ValueNone, DateOnly(2100, 1, 1), true)

[<Fact>]
let ``a minute off the step shows and commits the snapped minute``() =
  // The roller Value is the snapped minute; the hour step stays on the step.
  let rollerScenario() =
    use host = createHost(480, 320)
    let mutable currentTime = TimeOnly(10, 7)
    // The host keeps the cell and mounts it with the input of each build.
    let rollerCell: MetroTimePickerRollerCell =
      MetroTimePickerRoller.create(fun t -> currentTime <- t)

    let rollerInput = {
      MetroTimePickerRoller.defaults(TimeOnly(10, 7)) with
          MinuteIncrement = 15
    }

    let root =
      CaptureCell.create(fun () ->
        Cell.Mount(rollerInput, Func<_>(fun () -> rollerCell), "time-roller"))

    attachWindow(host, root) |> ignore

    let timeRoller = rollerCell

    Assert.Equal(TimeOnly(10, 0), timeRoller.Value)

    let hourRoller =
      match timeRoller.HourRoller with
      | ValueSome h -> h
      | ValueNone -> failwith "Expected hour roller to mount."

    hourRoller.Step(1)
    pumpFrames(host, 2)
    Assert.Equal(TimeOnly(11, 0), currentTime)

  // The compact field commits the snapped draft.
  let fieldScenario() =
    use host = createHost(600, 480)
    let mutable timeVal: TimeOnly voption = ValueSome(TimeOnly(10, 7))
    let mutable timeOpen = false
    let mutable committed: TimeOnly voption = ValueNone
    let mutable tree: Blob = null

    let raiseToHost =
      Action<MetroTimePickerEvent>(fun ev ->
        match ev with
        | MetroTimePickerEvent.TimeCommitted t ->
          committed <- ValueSome t
          timeVal <- ValueSome t
        | MetroTimePickerEvent.OpenChanged o -> timeOpen <- o)

    // The host keeps the cell and mounts it with the input of each build.
    let timeCell: MetroTimePickerCell =
      MetroTimePicker.create raiseToHost.Invoke

    let root =
      CaptureCell.create(fun () ->
        Cell.Mount(
          {
            MetroTimePicker.defaults timeVal with
                Open = timeOpen
                MinuteIncrement = 15
          },
          Func<_>(fun () -> timeCell),
          "tp"
        ))

    let window, sem = attachWindow(host, root)

    let tp = timeCell

    // The trigger shows the snapped minute of the committed value.
    root.DuringBuild(host, fun () -> tree <- tp.View)

    let trigger = requireBlobByKey(tree, "time-picker-trigger")

    Assert.Contains("10:00", (childAt(trigger, 0) :?> Text).Content)

    tp.Handle(MetroTimePickerEvent.OpenChanged true)
    pumpFrames(host, 2)
    Assert.True(tp.IsOpen)
    Assert.Equal(TimeOnly(10, 0), tp.DraftTime)

    // The sheet is inside the portal. The host reaches Accept through the
    // semantic tree.
    Assert.True(activate(window, sem, AccessibilityRole.Button, "Accept"))
    pumpFrames(host, 2)

    Assert.Equal(ValueSome(TimeOnly(10, 0)), committed)
    Assert.False(tp.IsOpen)
    Assert.False(timeOpen)

  rollerScenario()
  fieldScenario()

[<Fact>]
let ``cancel closes the date and time fields without a commit``() =
  use host = createHost(600, 480)
  let mutable dateVal: DateOnly voption = ValueSome(DateOnly(2026, 5, 10))
  let mutable dateOpen = false
  let mutable timeVal: TimeOnly voption = ValueSome(TimeOnly(8, 15))
  let mutable timeOpen = false
  let mutable dateCommits = 0
  let mutable timeCommits = 0

  let raiseDate =
    Action<MetroDatePickerEvent>(fun ev ->
      match ev with
      | MetroDatePickerEvent.DateCommitted d ->
        dateCommits <- dateCommits + 1
        dateVal <- ValueSome d
      | MetroDatePickerEvent.OpenChanged o -> dateOpen <- o)

  let raiseTime =
    Action<MetroTimePickerEvent>(fun ev ->
      match ev with
      | MetroTimePickerEvent.TimeCommitted t ->
        timeCommits <- timeCommits + 1
        timeVal <- ValueSome t
      | MetroTimePickerEvent.OpenChanged o -> timeOpen <- o)

  // The host keeps the cell and mounts it with the input of each build.
  let dateCell: MetroDatePickerCell = MetroDatePicker.create raiseDate.Invoke

  // The host keeps the cell and mounts it with the input of each build.
  let timeCell: MetroTimePickerCell = MetroTimePicker.create raiseTime.Invoke

  let root =
    CaptureCell.create(fun () ->
      Container()
      |> fun c ->
        c.Add(
          Cell.Mount(
            {
              MetroDatePicker.defaults dateVal with
                  Open = dateOpen
            },
            Func<_>(fun () -> dateCell),
            "dp"
          )
        )

        c.Add(
          Cell.Mount(
            {
              MetroTimePicker.defaults timeVal with
                  Open = timeOpen
            },
            Func<_>(fun () -> timeCell),
            "tp"
          )
        )

        c :> Blob)

  let window, sem = attachWindow(host, root)

  let dp = dateCell

  let tp = timeCell

  dp.Handle(MetroDatePickerEvent.OpenChanged true)
  tp.Handle(MetroTimePickerEvent.OpenChanged true)
  pumpFrames(host, 2)
  Assert.True(dp.IsOpen)
  Assert.True(tp.IsOpen)

  // The sheets are inside the portals. The host reaches each Cancel button
  // through the semantic tree. One Cancel press closes one field.
  Assert.True(activate(window, sem, AccessibilityRole.Button, "Cancel"))
  pumpFrames(host, 2)
  Assert.True(dp.IsOpen <> tp.IsOpen)
  Assert.Equal(0, dateCommits)
  Assert.Equal(0, timeCommits)

  Assert.True(activate(window, sem, AccessibilityRole.Button, "Cancel"))
  pumpFrames(host, 2)
  Assert.False(dp.IsOpen)
  Assert.False(tp.IsOpen)
  Assert.False(dateOpen)
  Assert.False(timeOpen)
  Assert.Equal(0, dateCommits)
  Assert.Equal(0, timeCommits)

[<Fact>]
let ``the open sheet publishes a dialog with Accept and Cancel``() =
  // One field per host: a second open sheet covers the first one.
  let scenario(title: string, mountField: unit -> Blob) =
    use host = createHost(600, 480)

    let root = CaptureCell.create(mountField)
    let _, sem = attachWindow(host, root)

    let dialog =
      match findNode (AccessibilityRole.Dialog, title) sem.Root with
      | ValueSome node -> node
      | ValueNone -> failwith $"Expected a dialog named '{title}'."

    Assert.True(dialog.Bounds.Width > 0.0)
    Assert.True(dialog.Bounds.Height > 0.0)

    // The dialog lies inside the window.
    Assert.True(dialog.Bounds.X >= 0.0)
    Assert.True(dialog.Bounds.Y >= 0.0)

    Assert.True(dialog.Bounds.X + dialog.Bounds.Width <= 600.0)

    Assert.True(dialog.Bounds.Y + dialog.Bounds.Height <= 480.0)

    let buttons = nodeNames AccessibilityRole.Button dialog |> Seq.toList

    Assert.Equal<string list>([ "Accept"; "Cancel" ], buttons)

    // The tree has one dialog only.
    let dialogs = nodeNames AccessibilityRole.Dialog sem.Root |> Seq.toList

    Assert.Equal<string list>([ title ], dialogs)

  // The host keeps each cell and mounts it with the input of each build.
  let dateCell = MetroDatePicker.create ignore
  let timeCell = MetroTimePicker.create ignore

  scenario(
    "CHOOSE DATE",
    fun () ->
      Cell.Mount(
        {
          MetroDatePicker.defaults(ValueSome(DateOnly(2026, 5, 10))) with
              Open = true
        },
        Func<_>(fun () -> dateCell),
        "dp"
      )
  )

  scenario(
    "CHOOSE TIME",
    fun () ->
      Cell.Mount(
        {
          MetroTimePicker.defaults(ValueSome(TimeOnly(8, 15))) with
              Open = true
        },
        Func<_>(fun () -> timeCell),
        "tp"
      )
  )

[<Fact>]
let ``Escape dismisses the open date sheet without a commit``() =
  use host = createHost(600, 480)
  let mutable dateVal: DateOnly voption = ValueSome(DateOnly(2026, 5, 10))
  let mutable dateOpen = false
  let mutable dateCommits = 0
  let mutable tree: Blob = null

  let raiseDate =
    Action<MetroDatePickerEvent>(fun ev ->
      match ev with
      | MetroDatePickerEvent.DateCommitted d ->
        dateCommits <- dateCommits + 1
        dateVal <- ValueSome d
      | MetroDatePickerEvent.OpenChanged o -> dateOpen <- o)

  // The host keeps the cell and mounts it with the input of each build.
  let dateCell: MetroDatePickerCell = MetroDatePicker.create raiseDate.Invoke

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroDatePicker.defaults dateVal with
              Open = dateOpen
        },
        Func<_>(fun () -> dateCell),
        "dp"
      ))

  attachWindow(host, root) |> ignore

  let dp = dateCell

  // The closed field shows no portal.
  root.DuringBuild(host, fun () -> tree <- dp.View)
  Assert.True(findBlobByKey(tree, "date-picker-portal").IsNone)

  dp.Handle(MetroDatePickerEvent.OpenChanged true)
  pumpFrames(host, 2)
  Assert.True(dp.IsOpen)

  root.DuringBuild(host, fun () -> tree <- dp.View)
  let portal = requireBlobByKey(tree, "date-picker-portal") :?> Portal
  portal.OnDismiss.Invoke(PopupDismissReason.Escape)
  pumpFrames(host, 2)

  Assert.False(dp.IsOpen)
  Assert.False(dateOpen)
  Assert.Equal(0, dateCommits)

  // The host receives the closed state. The portal is gone from the view.
  root.DuringBuild(host, fun () -> tree <- dp.View)
  Assert.True(findBlobByKey(tree, "date-picker-portal").IsNone)

[<Fact>]
let ``Accept in the sheet commits the date and closes the field``() =
  use host = createHost(600, 480)
  let mutable dateVal: DateOnly voption = ValueSome(DateOnly(2026, 5, 10))
  let mutable dateOpen = false
  let mutable dateCommits = 0
  let mutable falseOpens = 0

  let raiseDate =
    Action<MetroDatePickerEvent>(fun ev ->
      match ev with
      | MetroDatePickerEvent.DateCommitted d ->
        dateCommits <- dateCommits + 1
        dateVal <- ValueSome d
      | MetroDatePickerEvent.OpenChanged o ->
        dateOpen <- o

        if not o then
          falseOpens <- falseOpens + 1)

  // The host keeps the cell and mounts it with the input of each build.
  let dateCell: MetroDatePickerCell = MetroDatePicker.create raiseDate.Invoke

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroDatePicker.defaults dateVal with
              Open = dateOpen
        },
        Func<_>(fun () -> dateCell),
        "dp"
      ))

  let window, sem = attachWindow(host, root)

  let dp = dateCell

  dp.Handle(MetroDatePickerEvent.OpenChanged true)
  pumpFrames(host, 2)
  Assert.True(dp.IsOpen)

  // The sheet is inside the portal. The host reaches Accept through the
  // semantic tree.
  Assert.True(activate(window, sem, AccessibilityRole.Button, "Accept"))
  pumpFrames(host, 2)

  Assert.Equal(1, dateCommits)
  Assert.Equal(1, falseOpens)
  Assert.Equal(ValueSome(DateOnly(2026, 5, 10)), dateVal)
  Assert.False(dp.IsOpen)

[<Fact>]
let ``Handle commits a valid date and a snapped time``() =
  use host = createHost(600, 480)
  let mutable dateVal: DateOnly voption = ValueNone
  let mutable dateOpen = false
  let mutable timeVal: TimeOnly voption = ValueNone
  let mutable timeOpen = false

  // The host keeps the cell and mounts it with the input of each build.
  let dateCell: MetroDatePickerCell =
    MetroDatePicker.create(function
      | MetroDatePickerEvent.DateCommitted d -> dateVal <- ValueSome d
      | MetroDatePickerEvent.OpenChanged o -> dateOpen <- o)


  // The host keeps the cell and mounts it with the input of each build.
  let timeCell: MetroTimePickerCell =
    MetroTimePicker.create(function
      | MetroTimePickerEvent.TimeCommitted t -> timeVal <- ValueSome t
      | MetroTimePickerEvent.OpenChanged o -> timeOpen <- o)


  let root =
    CaptureCell.create(fun () ->
      Container()
      |> fun c ->
        c.Add(
          Cell.Mount(
            {
              MetroDatePicker.defaults dateVal with
                  MaxYear = 2050
            },
            Func<_>(fun () -> dateCell),
            "dp"
          )
        )

        c.Add(
          Cell.Mount(
            {
              MetroTimePicker.defaults timeVal with
                  MinuteIncrement = 15
            },
            Func<_>(fun () -> timeCell),
            "tp"
          )
        )

        c :> Blob)

  attachWindow(host, root) |> ignore

  let dp = dateCell

  let tp = timeCell

  dp.Handle(MetroDatePickerEvent.DateCommitted(DateOnly(2100, 1, 1)))
  pumpFrames(host, 2)
  Assert.Equal(ValueSome(DateOnly(2050, 1, 1)), dateVal)

  tp.Handle(MetroTimePickerEvent.TimeCommitted(TimeOnly(10, 7)))
  pumpFrames(host, 2)
  Assert.Equal(ValueSome(TimeOnly(10, 0)), timeVal)

[<Fact>]
let ``PeriodRoller is empty in the 24-hour format``() =
  use host = createHost(480, 320)
  let mutable currentTime = TimeOnly(9, 30)
  let mutable clockFormat = MetroClockFormat.TwelveHour
  // The host keeps the cell and mounts it with the input of each build.
  let rollerCell: MetroTimePickerRollerCell =
    MetroTimePickerRoller.create(fun t -> currentTime <- t)

  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTimePickerRoller.defaults currentTime with
              Format = clockFormat
        },
        Func<_>(fun () -> rollerCell),
        "time-roller"
      ))

  attachWindow(host, root) |> ignore

  let timeRoller = rollerCell

  Assert.True(timeRoller.PeriodRoller.IsSome)

  clockFormat <- MetroClockFormat.TwentyFourHour
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.True(timeRoller.PeriodRoller.IsNone)

[<Fact>]
let ``an open date draft follows a change of year bounds``() =
  use host = createHost(600, 480)
  let mutable dateVal: DateOnly voption = ValueSome(DateOnly(2026, 5, 10))
  let mutable dateOpen = false
  let mutable maxYear = 2030

  // The host keeps the cell and mounts it with the input of each build.
  let dateCell: MetroDatePickerCell =
    MetroDatePicker.create(function
      | MetroDatePickerEvent.DateCommitted d -> dateVal <- ValueSome d
      | MetroDatePickerEvent.OpenChanged o -> dateOpen <- o)


  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroDatePicker.defaults dateVal with
              Open = dateOpen
              MaxYear = maxYear
        },
        Func<_>(fun () -> dateCell),
        "dp"
      ))

  attachWindow(host, root) |> ignore

  let dp = dateCell

  dp.Handle(MetroDatePickerEvent.OpenChanged true)
  pumpFrames(host, 2)
  Assert.True(dp.IsOpen)
  Assert.Equal(DateOnly(2026, 5, 10), dp.DraftDate)

  maxYear <- 2020
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.True(dp.IsOpen)
  Assert.Equal(DateOnly(2020, 5, 10), dp.DraftDate)

  dp.Handle(MetroDatePickerEvent.DateCommitted dp.DraftDate)
  pumpFrames(host, 2)
  Assert.Equal(ValueSome(DateOnly(2020, 5, 10)), dateVal)

[<Fact>]
let ``an open time draft follows a change of minute step``() =
  use host = createHost(600, 480)
  let mutable timeVal: TimeOnly voption = ValueSome(TimeOnly(10, 7))
  let mutable timeOpen = false
  let mutable step = 1

  // The host keeps the cell and mounts it with the input of each build.
  let timeCell: MetroTimePickerCell =
    MetroTimePicker.create(function
      | MetroTimePickerEvent.TimeCommitted t -> timeVal <- ValueSome t
      | MetroTimePickerEvent.OpenChanged o -> timeOpen <- o)


  let root =
    CaptureCell.create(fun () ->
      Cell.Mount(
        {
          MetroTimePicker.defaults timeVal with
              Open = timeOpen
              MinuteIncrement = step
        },
        Func<_>(fun () -> timeCell),
        "tp"
      ))

  attachWindow(host, root) |> ignore

  let tp = timeCell

  tp.Handle(MetroTimePickerEvent.OpenChanged true)
  pumpFrames(host, 2)
  Assert.True(tp.IsOpen)
  Assert.Equal(TimeOnly(10, 7), tp.DraftTime)

  step <- 15
  root.RebuildCell()
  pumpFrames(host, 2)

  Assert.True(tp.IsOpen)
  Assert.Equal(TimeOnly(10, 0), tp.DraftTime)

  tp.Handle(MetroTimePickerEvent.TimeCommitted tp.DraftTime)
  pumpFrames(host, 2)
  Assert.Equal(ValueSome(TimeOnly(10, 0)), timeVal)

[<Fact>]
let ``the stripped roller shows a selection band with centered text weights``
  ()
  =
  Assert.Equal(44.0, MetroLoopingSelector.defaultHeightPx)

  use host = createHost(480, 320)
  let mutable selected = "d-5"
  let mutable view: Blob = null
  let mutable hourCount = 0
  let mutable minuteCount = 0
  let mutable monthCount = 0
  let mutable dayCount = 0
  let mutable yearCount = 0

  // The host keeps each cell and mounts it with the input of each build.
  let rollerCell = MetroLoopingSelector.create(fun id -> selected <- id)

  let timeCell = MetroTimePickerRoller.create ignore

  let dateCell = MetroDatePickerRoller.create ignore

  let root =
    CaptureCell.create(fun () ->
      Container()
      |> fun c ->
        c.Add(
          Cell.Mount(
            MetroLoopingSelector.defaults(digits, selected),
            Func<_>(fun () -> rollerCell),
            "roller"
          )
        )

        c.Add(
          Cell.Mount(
            {
              MetroTimePickerRoller.defaults(TimeOnly(9, 30)) with
                  MinuteIncrement = 15
            },
            Func<_>(fun () -> timeCell),
            "time-roller"
          )
        )

        c.Add(
          Cell.Mount(
            MetroDatePickerRoller.defaults(DateOnly(2026, 5, 10)),
            Func<_>(fun () -> dateCell),
            "date-roller"
          )
        )

        c :> Blob)

  attachWindow(host, root) |> ignore

  let roller = rollerCell

  let timeRoller = timeCell

  let dateRoller = dateCell

  let rollerCells = [|
    (timeRoller.HourRoller, "hour")
    (timeRoller.MinuteRoller, "minute")
    (dateRoller.MonthRoller, "month")
    (dateRoller.DayRoller, "day")
    (dateRoller.YearRoller, "year")
  |]

  let mutable counts = [||]

  root.DuringBuild(
    host,
    fun () ->
      view <- roller.View

      counts <-
        rollerCells
        |> Array.map(fun (cell, name) ->
          let c =
            match cell with
            | ValueSome c -> c
            | ValueNone -> failwith $"Expected {name} roller to mount."

          childCount(requireBlobByKey(c.View, "looping-slot-center")))
  )

  // Repeated unit captions are gone; month and weekday names stay as text.
  Assert.Equal<int array>([| 1; 1; 2; 2; 1 |], counts)

  let band = requireBlobByKey(view, "looping-selection-band") :?> Container
  Assert.False(band.HitTestSelf)

  let readTextStyle(text: Text) : Style =
    if text.StyleRanges.Count > 0 then
      text.StyleRanges[0].Style
    else
      Style(FontWeight = text.FontWeight, Color = text.Color)

  let centerProps =
    readTextStyle(
      childAt(requireBlobByKey(view, "looping-slot-center"), 0) :?> Text
    )

  Assert.True(centerProps.FontWeight.HasValue)
  Assert.Equal(600.0, centerProps.FontWeight.Value, 3)
  Assert.True(centerProps.Color.HasValue)
  Assert.Equal(MetroPalette.dark.Foreground, centerProps.Color.Value)

  let neighborProps =
    readTextStyle(
      childAt(requireBlobByKey(view, "looping-slot-next-1"), 0) :?> Text
    )

  Assert.True(neighborProps.FontWeight.HasValue)
  Assert.Equal(300.0, neighborProps.FontWeight.Value, 3)
  Assert.True(neighborProps.Color.HasValue)
  Assert.Equal(MetroPalette.dark.ForegroundSecondary, neighborProps.Color.Value)
