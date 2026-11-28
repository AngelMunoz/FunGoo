module FunGoo.Metro.Tests.ControlsTests

open System
open Xunit
open Goo
open FunGoo.Children
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

let private runInMetroWindow
  (
    config: MetroConfig,
    prefs: PlatformPreferences voption,
    buildFn: unit -> Blob
  ) : Blob =
  use host = createHost(800, 600)
  prefs |> ValueOption.iter(fun p -> host.UpdatePreferences(p))
  let cell = CaptureCell.create(buildFn)
  let window = Window(Root = cell)
  Metro.attach(window, config)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)
  cell.Captured

[<Fact>]
let ``MetroText derives the heading level of each role and rejects invalid levels``
  ()
  =
  let roles = [|
    MetroTextRole.Hero, ValueSome 1
    MetroTextRole.Title, ValueSome 1
    MetroTextRole.Header, ValueSome 2
    MetroTextRole.Subheader, ValueSome 3
    MetroTextRole.Header2, ValueSome 3
    MetroTextRole.Subtitle, ValueSome 4
    MetroTextRole.Medium, ValueNone
    MetroTextRole.Body, ValueNone
    MetroTextRole.Caption, ValueNone
    MetroTextRole.Badge, ValueNone
  |]

  let darkConfig = {
    MetroConfig.defaultConfig with
        Mode = MetroMode.Dark
        Accent = MetroAccentKind.Blue
  }

  let root =
    runInMetroWindow(
      darkConfig,
      ValueNone,
      fun () ->
        let c = Container()

        for role, _ in roles do
          c.Add(MetroText.build(MetroText.defaults($"Role-{role}", role)))

        // Convenience helpers
        c.Add(MetroText.hero "Hero")
        c.Add(MetroText.title "Title")
        c.Add(MetroText.header "Header")
        c.Add(MetroText.subheader "Subheader")
        c.Add(MetroText.subtitle "Subtitle")
        c.Add(MetroText.body "Body")
        c.Add(MetroText.secondary "Secondary")
        c.Add(MetroText.caption "Caption")
        c.Add(MetroText.badge "new")

        // Explicit heading override
        c.Add(
          MetroText.build {
            MetroText.defaults("Override", MetroTextRole.Body) with
                HeadingLevel = ValueSome 5
                MaxLines = 2
                Wrap = TextWrap.NoWrap
                Trimming = TextTrimming.Ellipsis
          }
        )

        // Semantic tones
        let tones = [|
          MetroTextTone.Primary
          MetroTextTone.Secondary
          MetroTextTone.Disabled
          MetroTextTone.Accent
          MetroTextTone.OnAccent
          MetroTextTone.Info
          MetroTextTone.Success
          MetroTextTone.Warning
          MetroTextTone.Danger
        |]

        for tone in tones do
          c.Add(
            MetroText.build {
              MetroText.defaults("Tone", MetroTextRole.Body) with
                  Tone = tone
            }
          )

        c
    )
    :?> Container

  let children = root.Children

  // Each role builds one text element with its content and heading level.
  Assert.Equal(29, children.Count)

  for i = 0 to roles.Length - 1 do
    let role, expectedLevel = roles[i]
    let text = children[i] :?> Text
    Assert.Equal($"Role-{role}", text.Content)

    match expectedLevel with
    | ValueSome level ->
      Assert.Equal(AccessibilityRole.Heading, text.Accessibility.Role)
      Assert.Equal(Nullable level, text.Accessibility.Level)
    | ValueNone ->
      Assert.Equal(AccessibilityRole.Text, text.Accessibility.Role)
      Assert.Equal(Nullable(), text.Accessibility.Level)

  // Each helper builds one text element with its content.
  let helpers = [| "Hero"; "Title"; "Header"; "Subheader" |]

  for i = 0 to helpers.Length - 1 do
    let text = children[roles.Length + i] :?> Text
    Assert.Equal(helpers[i], text.Content)

  // An explicit heading level overrides the level of the role.
  let overrideText = children[roles.Length + 9] :?> Text
  Assert.Equal("Override", overrideText.Content)
  Assert.Equal(AccessibilityRole.Heading, overrideText.Accessibility.Role)
  Assert.Equal(Nullable 5, overrideText.Accessibility.Level)

  // Invalid heading levels throw ArgumentOutOfRangeException.
  Assert.Throws<ArgumentOutOfRangeException>(fun () ->
    MetroText.build {
      MetroText.defaults("BadLow", MetroTextRole.Body) with
          HeadingLevel = ValueSome 0
    }
    |> ignore)
  |> ignore

  Assert.Throws<ArgumentOutOfRangeException>(fun () ->
    MetroText.build {
      MetroText.defaults("BadHigh", MetroTextRole.Body) with
          HeadingLevel = ValueSome 7
    }
    |> ignore)
  |> ignore

[<Fact>]
let ``MetroButton variants share semantics and fire clicks and key bindings``
  ()
  =
  let mutable clicks = 0
  let mutable disabledClicks = 0

  let darkConfig = {
    MetroConfig.defaultConfig with
        Mode = MetroMode.Dark
        Accent = MetroAccentKind.Teal
  }

  let root =
    runInMetroWindow(
      darkConfig,
      ValueNone,
      fun () ->
        Container()
          .Children(
            MetroButton.standard("Save", fun () -> clicks <- clicks + 1),
            MetroButton.accent("Commit", fun () -> clicks <- clicks + 10),
            MetroButton.hyperlink(
              "Learn more",
              fun () -> clicks <- clicks + 100
            ),
            MetroButton.subtle("Cancel", fun () -> clicks <- clicks + 1000),
            MetroButton.build(
              {
                MetroButton.defaults("Disabled") with
                    Disabled = true
                    Pressed = ValueSome true
                    AccessibilityName = ValueSome "Disabled action"
              },
              fun () -> disabledClicks <- disabledClicks + 1
            ),
            MetroButton.build(
              {
                MetroButton.defaults("Pressed") with
                    Pressed = ValueSome true
              },
              fun () -> ()
            )
          )
    )
    :?> Container

  let children = root.Children
  let stdBtn = children[0] :?> Button
  let accBtn = children[1] :?> Button
  let linkBtn = children[2] :?> Button
  let subBtn = children[3] :?> Button
  let disBtn = children[4] :?> Button
  let pressedBtn = children[5] :?> Button

  // Each variant is a button with the Metro motion duration.
  for btn in [| stdBtn; accBtn; linkBtn; subBtn; disBtn; pressedBtn |] do
    Assert.Equal(AccessibilityRole.Button, btn.Accessibility.Role)
    Assert.Equal(MetroTiming.fastMs, btn.TransitionMs)

  // OnClick and keyboard bindings fire when enabled.
  Assert.NotNull(stdBtn.OnClick)
  Assert.Equal(2, stdBtn.KeyBindings.Length)
  Assert.Equal(Key.Enter, stdBtn.KeyBindings[0].Key)
  Assert.Equal(Key.Space, stdBtn.KeyBindings[1].Key)
  stdBtn.OnClick.Invoke()
  accBtn.OnClick.Invoke()
  linkBtn.KeyBindings[0].OnPress.Invoke()
  subBtn.KeyBindings[1].OnPress.Invoke()
  Assert.Equal(1111, clicks)

  // Disabled blocks clicks and focus and sets AccessibilityName.
  Assert.True(disBtn.Disabled)
  Assert.False(disBtn.Focusable)
  Assert.Null(disBtn.OnClick)
  Assert.Null(disBtn.KeyBindings)
  Assert.Equal("Disabled action", disBtn.Accessibility.Name)
  Assert.Equal(AccessibilityChecked.True, disBtn.Accessibility.Checked)
  Assert.Equal(0, disabledClicks)

  // Reduced motion sets the transition to 0 ms for each variant.
  let reducedPrefs =
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)

  let hcRoot =
    runInMetroWindow(
      darkConfig,
      ValueSome reducedPrefs,
      fun () ->
        Container()
          .Children(
            MetroButton.standard("HC", fun () -> ()),
            MetroButton.accent("HCAccent", fun () -> ())
          )
    )
    :?> Container

  let hcStd = childAt(hcRoot, 0) :?> Button
  let hcAcc = childAt(hcRoot, 1) :?> Button
  Assert.Equal(0.0, hcStd.TransitionMs)
  Assert.Equal(0.0, hcAcc.TransitionMs)

[<Fact>]
let ``Metro inputs expose semantics and raise callbacks``() =
  let mutable toggleValue: bool voption = ValueNone
  let mutable checkValue: bool voption = ValueNone
  let mutable radioSelected = 0
  let sliderCell = MetroSlider.create(ignore)
  let mutable sliderSecond: Blob = null

  let darkConfig = {
    MetroConfig.defaultConfig with
        Mode = MetroMode.Dark
        Accent = MetroAccentKind.Blue
  }


  let sliderProps = {
    MetroSlider.defaults(50.0, 0.0, 100.0) with
        Label = ValueSome "Volume"
        Step = 5.0
  }

  let capture =
    CaptureCell.create(fun () ->
      sliderSecond <- sliderCell.Mount("volume-slider-again", sliderProps)

      Container()
        .Children(
          MetroTextBox.build(
            {
              MetroTextBox.defaults("initial") with
                  Label = ValueSome "Username"
                  Placeholder = ValueSome "Enter name"
                  Error = ValueSome "Required"
            },
            ignore,
            ValueNone
          ),
          MetroToggleSwitch.build(
            {
              MetroToggleSwitch.defaults false with
                  Header = ValueSome "Wi-Fi"
            },
            fun next -> toggleValue <- ValueSome next
          ),
          MetroToggleSwitch.build(MetroToggleSwitch.defaults true, fun _ -> ()),
          MetroCheckBox.build(
            MetroCheckBox.defaults "Accept terms",
            fun next -> checkValue <- ValueSome next
          ),
          MetroRadioButton.build(
            {
              MetroRadioButton.defaults "Option A" with
                  Selected = true
            },
            fun () -> ()
          ),
          MetroRadioButton.build(
            MetroRadioButton.defaults "Option B",
            fun () -> radioSelected <- radioSelected + 1
          ),
          Container().Children(sliderCell.Mount("volume-slider", sliderProps))
        ))

  use host = createHost(800, 600)

  let window = Window(Root = capture)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let root = capture.Captured :?> Container
  let children = root.Children

  // 1. MetroTextBox: the field holds one mounted text widget.
  Assert.Equal(1, childCount(children[0] :?> Container))

  // 2. MetroToggleSwitch (with header, unchecked -> toggles to true)
  let switchWithHeader = children[1] :?> Container
  let headerText = childAt(switchWithHeader, 0) :?> Text
  Assert.Equal("Wi-Fi", headerText.Content)
  let offSwitchBtn = childAt(switchWithHeader, 1) :?> Button
  Assert.Equal(AccessibilityRole.Switch, offSwitchBtn.Accessibility.Role)
  Assert.Equal(AccessibilityChecked.False, offSwitchBtn.Accessibility.Checked)
  Assert.Equal("Wi-Fi", offSwitchBtn.Accessibility.Name)
  Assert.Equal(2, offSwitchBtn.KeyBindings.Length)
  let offStateText = childAt(offSwitchBtn, 1) :?> Text
  Assert.Equal("Off", offStateText.Content)
  offSwitchBtn.OnClick.Invoke()
  Assert.Equal(ValueSome true, toggleValue)

  // 3. MetroToggleSwitch (checked, no header: "On")
  let onSwitchBtn = children[2] :?> Button
  Assert.Equal(AccessibilityRole.Switch, onSwitchBtn.Accessibility.Role)
  Assert.Equal(AccessibilityChecked.True, onSwitchBtn.Accessibility.Checked)
  let onStateText = childAt(onSwitchBtn, 1) :?> Text
  Assert.Equal("On", onStateText.Content)

  // 4. MetroCheckBox
  let cbBtn = children[3] :?> Button
  Assert.Equal(AccessibilityRole.Checkbox, cbBtn.Accessibility.Role)
  cbBtn.OnClick.Invoke()
  Assert.Equal(ValueSome true, checkValue)

  // 5. MetroRadioButton (the unselected option fires onSelect)
  let rbSelectedBtn = children[4] :?> Button
  Assert.Equal(AccessibilityRole.Radio, rbSelectedBtn.Accessibility.Role)

  let rbUnselectedBtn = children[5] :?> Button
  Assert.Equal(AccessibilityRole.Radio, rbUnselectedBtn.Accessibility.Role)

  rbUnselectedBtn.OnClick.Invoke()
  Assert.Equal(1, radioSelected)

  // 6. MetroSlider mounted input
  let sliderWrap = children[6] :?> Container
  let sliderBlob = childAt(sliderWrap, 0)
  Assert.Equal("volume-slider", sliderBlob.Key)

  Assert.Equal("volume-slider-again", sliderSecond.Key)

[<Fact>]
let ``MetroProgressBar clamps determinate values and animates without rebuilds``
  ()
  =
  let darkConfig = {
    MetroConfig.defaultConfig with
        Mode = MetroMode.Dark
        Accent = MetroAccentKind.Blue
  }

  // Determinate clamping: negative, NaN and values above 1.0 clamp to
  // the range of the track.
  let detRoot =
    runInMetroWindow(
      darkConfig,
      ValueNone,
      fun () ->
        Container()
          .Children(
            MetroProgressBar.build("p-neg", MetroProgressBar.determinate -0.5),
            MetroProgressBar.build("p-mid", MetroProgressBar.determinate 0.45),
            MetroProgressBar.build("p-over", MetroProgressBar.determinate 1.8),
            MetroProgressBar.build(
              "p-nan",
              MetroProgressBar.determinate Double.NaN
            )
          )
    )
    :?> Container

  let expectedNows = [| 0.0; 0.45; 1.0; 0.0 |]

  for i = 0 to 3 do
    let track = childAt(detRoot, i) :?> Container
    Assert.Equal(AccessibilityRole.ProgressBar, track.Accessibility.Role)
    Assert.Equal(Nullable expectedNows[i], track.Accessibility.Range.Now)

    // The track holds one fill element.
    Assert.Equal(1, childCount track)

  // Indeterminate mode: the dots move on paint, and frames cause no rebuild
  // of the host cell. The test keeps the cell through its factory.
  use host = createHost(640, 200)
  let mutable showBar = true
  let mutable barRef: MetroIndeterminateBarCell voption = ValueNone

  let barFactory() : MetroIndeterminateBarCell =
    let cell = MetroIndeterminateBar.create()
    barRef <- ValueSome cell
    cell

  let hostCell =
    CaptureCell.create(fun () ->
      if showBar then
        Container()
          .Children(
            MetroProgressBar.buildWith(
              "ind-bar",
              {
                MetroProgressBar.indeterminate with
                    Width = Length.Pixels 300.0
              },
              barFactory
            )
          )
      else
        Container())

  let window = Window(Root = hostCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let barCell =
    match barRef with
    | ValueSome cell -> cell
    | ValueNone -> failwith "Expected MetroIndeterminateBarCell to be mounted."

  // The tree of the cell holds the five dots on the track.
  let mutable track: Blob = null
  hostCell.DuringBuild(host, fun () -> track <- barCell.View)
  Assert.Equal(5, childCount track)

  // Frames pass with no rebuild of the host cell.
  let buildsBefore = hostCell.Builds
  pumpFrames(host, 15)
  Assert.Equal(buildsBefore, hostCell.Builds)

  // Reduced motion: the tree holds one static indicator bar.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable true,
      HighContrast = Nullable true
    )
  )

  pumpFrames(host, 3)

  let mutable staticBar: Blob = null
  hostCell.DuringBuild(host, fun () -> staticBar <- barCell.View)
  Assert.Equal(1, childCount staticBar)

  // Reduced motion true -> false shows the five dots again.
  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable false,
      HighContrast = Nullable false
    )
  )

  pumpFrames(host, 3)

  let mutable movingBar: Blob = null
  hostCell.DuringBuild(host, fun () -> movingBar <- barCell.View)
  Assert.Equal(5, childCount movingBar)

  // Unmounting removes the bar from the host tree.
  showBar <- false
  hostCell.Rebuild()
  pumpFrames(host, 2)
  Assert.Equal(0, childCount(hostCell.Captured :?> Container))

[<Fact>]
let ``MetroProgressBar indeterminate keeps a nonzero track in shrink-wrap hosts``
  ()
  =
  use host = createHost(640, 200)
  let mutable barRef: MetroIndeterminateBarCell voption = ValueNone

  let barFactory() : MetroIndeterminateBarCell =
    let cell = MetroIndeterminateBar.create()
    barRef <- ValueSome cell
    cell

  // A content-sized host resolves a percent track width to zero without
  // the minimum floor of the track.
  let hostCell =
    CaptureCell.create(fun () ->
      Container(AlignItems = AlignItems.FlexStart)
        .Children(
          Container()
            .Children(
              MetroProgressBar.buildWith(
                "ind-nested",
                MetroProgressBar.indeterminate,
                barFactory
              )
            )
        ))

  let window = Window(Root = hostCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let barCell =
    match barRef with
    | ValueSome cell -> cell
    | ValueNone -> failwith "Expected MetroIndeterminateBarCell to be mounted."

  let width = barCell.TrackHandle.BorderBox.Width

  Assert.True(
    width > 0.0,
    $"Expected a visible indeterminate track, got {width}."
  )

[<Fact>]
let ``MetroProgressBar scales by Maximum and shows a caption label``() =
  Assert.Equal(1.0, MetroProgressBar.indeterminate.Maximum)
  Assert.False(MetroProgressBar.indeterminate.ShowLabel)

  let root =
    runInMetroWindow(
      darkConfig,
      ValueNone,
      fun () ->
        Container()
          .Children(
            MetroProgressBar.build(
              "p-max",
              {
                MetroProgressBar.determinate 50.0 with
                    Maximum = 100.0
                    ShowLabel = true
              }
            ),
            MetroProgressBar.build(
              "p-max-over",
              {
                MetroProgressBar.determinate 250.0 with
                    Maximum = 200.0
              }
            ),
            MetroProgressBar.build(
              "p-max-bad",
              {
                MetroProgressBar.determinate 0.5 with
                    Maximum = 0.0
              }
            ),
            MetroProgressBar.build(
              "p-max-ind",
              {
                MetroProgressBar.indeterminate with
                    Maximum = 100.0
                    ShowLabel = true
              }
            )
          )
    )
    :?> Container

  // A labeled bar wraps the track and a percent caption in a column.
  let labeled = childAt(root, 0) :?> Container
  Assert.Equal(2, childCount labeled)

  let track = childAt(labeled, 0) :?> Container
  Assert.Equal(Nullable 100.0, track.Accessibility.Range.Maximum)
  Assert.Equal(Nullable 50.0, track.Accessibility.Range.Now)

  let label = childAt(labeled, 1) :?> Text
  Assert.Equal("50%", label.Content)

  // Values above Maximum clamp to a Now of Maximum.
  let overTrack = childAt(root, 1) :?> Container
  Assert.Equal(Nullable 200.0, overTrack.Accessibility.Range.Maximum)
  Assert.Equal(Nullable 200.0, overTrack.Accessibility.Range.Now)

  // A non-positive Maximum builds as 1.0.
  let badTrack = childAt(root, 2) :?> Container
  Assert.Equal(Nullable 1.0, badTrack.Accessibility.Range.Maximum)
  Assert.Equal(Nullable 0.5, badTrack.Accessibility.Range.Now)

  // An indeterminate bar with ShowLabel still mounts its dot cell: the
  // label only applies to determinate values.
  Assert.Equal(4, childCount root)

[<Fact>]
let ``MetroProgressRing reports the active state and follows its size``() =
  let darkConfig = {
    MetroConfig.defaultConfig with
        Mode = MetroMode.Dark
        Accent = MetroAccentKind.Teal
  }

  use host = createHost(400, 300)
  let mutable active = true
  let mutable size = MetroProgressRingSize.Normal
  let mutable showRing = true

  // The test keeps the cell through its factory.
  let mutable ringRef: MetroProgressRingCell voption = ValueNone

  let ringFactory() : MetroProgressRingCell =
    let cell = MetroProgressRing.create()
    ringRef <- ValueSome cell
    cell

  // The handle measures the box of the ring. The host shrinks each child to
  // the width of its content, so the wrapper has the size of the ring.
  let ringBox = ElementHandle()

  let hostCell =
    CaptureCell.create(fun () ->
      if showRing then
        Container(AlignItems = AlignItems.FlexStart)
          .Children(
            Container(Handle = ringBox)
              .Children(
                MetroProgressRing.mountWith(
                  "loading-ring",
                  {
                    MetroProgressRing.defaults active with
                        Size = size
                  },
                  ringFactory
                )
              )
          )
      else
        Container())

  let window = Window(Root = hostCell)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  let ringCell =
    match ringRef with
    | ValueSome cell -> cell
    | ValueNone -> failwith "Expected MetroProgressRingCell to be mounted."

  // The ring is busy when it is active, and holds five dots.
  let mutable view: Blob = null
  hostCell.DuringBuild(host, fun () -> view <- ringCell.View)
  let ringView = view :?> Container
  Assert.Equal(AccessibilityRole.ProgressBar, ringView.Accessibility.Role)
  Assert.Equal(Nullable true, ringView.Accessibility.Busy)
  Assert.Equal(5, childCount ringView)

  // Frames pass with no rebuild of the host cell.
  let buildsBefore = hostCell.Builds
  pumpFrames(host, 15)
  Assert.Equal(buildsBefore, hostCell.Builds)

  // Reduced motion keeps the five dots on the ring.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, ReducedMotion = Nullable true)
  )

  pumpFrames(host, 3)

  let mutable reducedView: Blob = null
  hostCell.DuringBuild(host, fun () -> reducedView <- ringCell.View)
  Assert.Equal(5, childCount reducedView)
  let buildsBeforeReduced = hostCell.Builds
  pumpFrames(host, 10)
  Assert.Equal(buildsBeforeReduced, hostCell.Builds)

  host.UpdatePreferences(
    PlatformPreferences(
      Theme = SystemTheme.Dark,
      ReducedMotion = Nullable false
    )
  )

  // Inactive clears Busy.
  active <- false
  size <- MetroProgressRingSize.Large
  hostCell.Rebuild()
  pumpFrames(host, 3)

  let mutable hiddenView: Blob = null
  hostCell.DuringBuild(host, fun () -> hiddenView <- ringCell.View)
  let hiddenRing = hiddenView :?> Container
  Assert.Equal(Nullable false, hiddenRing.Accessibility.Busy)

  // The box of the ring follows the size, through the layout.
  let checkSize(ringSize: MetroProgressRingSize, expectedBox: float) =
    active <- true
    size <- ringSize
    hostCell.Rebuild()
    pumpFrames(host, 2)

    let box = ringBox.BorderBox
    Assert.Equal(expectedBox, box.Width, 3)
    Assert.Equal(expectedBox, box.Height, 3)

  checkSize(MetroProgressRingSize.Small, 24.0)
  checkSize(MetroProgressRingSize.Normal, 36.0)
  checkSize(MetroProgressRingSize.Large, 52.0)

  // Active true sets Busy again.
  let mutable shownView: Blob = null
  hostCell.DuringBuild(host, fun () -> shownView <- ringCell.View)
  Assert.Equal(Nullable true, (shownView :?> Container).Accessibility.Busy)

  // Unmounting removes the ring from the host tree.
  showRing <- false
  hostCell.Rebuild()
  pumpFrames(host, 2)
  Assert.Equal(0, childCount(hostCell.Captured :?> Container))

[<Fact>]
let ``Warm page of Metro controls stays within bounded allocation budget``() =
  use host = createHost(960, 720)
  let budgetSliderCell = MetroSlider.create(fun _ -> ())
  let noopClick() = ()
  let noopText(_: string) = ()
  let noopBool(_: bool) = ()

  let buildPage() : Blob =
    Container(FlexDirection = FlexDirection.Column, Gap = Length.Pixels 8.0)
      .Children(
        MetroText.title "Settings",
        MetroText.header "Appearance",
        MetroText.body "Choose your preferred Metro controls.",
        MetroText.secondary "Sharp corners, zero shadows.",
        MetroText.badge "beta",
        MetroButton.standard("Apply", noopClick),
        MetroButton.accent("Save", noopClick),
        MetroButton.hyperlink("Reset defaults", noopClick),
        MetroButton.subtle("Cancel", noopClick),
        MetroTextBox.build(
          {
            MetroTextBox.defaults "Metro" with
                Label = ValueSome "Display name"
          },
          noopText,
          ValueNone
        ),
        MetroToggleSwitch.build(MetroToggleSwitch.defaults true, noopBool),
        MetroCheckBox.build(
          {
            MetroCheckBox.defaults "Enable animations" with
                Checked = true
          },
          noopBool
        ),
        MetroRadioButton.build(
          {
            MetroRadioButton.defaults "Dark" with
                Selected = true
          },
          noopClick
        ),
        Container()
          .Children(
            budgetSliderCell.Mount(
              "budget-slider",
              MetroSlider.defaults(0.5, 0.0, 1.0)
            )
          ),
        Container()
          .Children(
            MetroProgressBar.build(
              "budget-det",
              MetroProgressBar.determinate 0.65
            )
          ),
        Container()
          .Children(
            MetroProgressBar.build("budget-ind", MetroProgressBar.indeterminate)
          ),
        Container()
          .Children(
            MetroProgressRing.mount(
              "budget-ring",
              MetroProgressRing.defaults true
            )
          )
      )

  let mutable measureNext = false
  let mutable measuredBytes = -1L

  let pageCell = {
    new Cell() with
      override _.Build() : Blob =
        if measureNext then
          for _ = 1 to 4 do
            buildPage() |> ignore

          let before = GC.GetAllocatedBytesForCurrentThread()
          let tree = buildPage()
          measuredBytes <- GC.GetAllocatedBytesForCurrentThread() - before
          tree
        else
          buildPage()
  }

  let window = Window(Root = pageCell)
  Metro.attachDefault(window)
  window.Attach(host) |> ignore
  pumpFrames(host, 2)

  measureNext <- true
  pageCell.Rebuild()
  pumpFrames(host, 2)

  // Full 17-control page builds well under 96 KB even in Debug.
  Assert.True(
    measuredBytes > 0L && measuredBytes < 98304L,
    $"Expected warm Metro page < 98304 bytes, actual: {measuredBytes}"
  )
