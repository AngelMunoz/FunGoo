namespace FunGoo.Metro

open Goo

/// Data-only properties for a sharp, 2 px bordered Metro text input field.
[<Struct; NoComparison>]
type MetroTextBoxProps = {
  /// Optional visible label rendered above the text entry.
  Label: string voption
  /// Controlled text value displayed by the input.
  Value: string
  /// Optional placeholder text shown when <see cref="Value"/> is empty.
  Placeholder: string voption
  /// Optional validation error message; non-empty marks the field invalid.
  Error: string voption
  /// Masks entered characters when <c>true</c>.
  Password: bool
  /// Shows a password reveal toggle when <see cref="Password"/> is <c>true</c>.
  RevealButton: bool
  /// Disables pointer and keyboard interaction when <c>true</c>.
  Disabled: bool
  /// Prevents edits while preserving selection and copy when <c>true</c>.
  ReadOnly: bool
  /// Optional explicit width for the text box container.
  Width: Length voption
}

/// Stateful Metro text box cell. <c>MetroTextBox.create</c> mounts it only
/// for a password field with a reveal button, where it holds the revealed
/// state. All other text boxes are plain trees from
/// <c>MetroTextBox.create</c>.
[<AbstractClass>]
type internal MetroTextBoxCell =
  inherit Cell<MetroTextBoxProps>

/// Helpers for the Metro text box on core Goo <see cref="Goo.TextEntry"/>.
[<RequireQualifiedAccess>]
module MetroTextBox =

  /// Creates default <see cref="MetroTextBoxProps"/> for
  /// <paramref name="value"/>.
  val defaults: value: string -> MetroTextBoxProps

  /// Builds a Metro text box from <paramref name="props"/>. The box reports
  /// each text change to <paramref name="onChange"/>. The box reports each
  /// submit to <paramref name="onSubmit"/>, when it is <c>ValueSome</c>.
  val create:
    props: MetroTextBoxProps *
    onChange: (string -> unit) *
    onSubmit: (string -> unit) voption ->
      Blob

  /// Builds a text box for <paramref name="value"/> with default properties.
  val inline input:
    [<InlineIfLambda>] onChange: (string -> unit) * value: string -> Blob

  /// Builds a text box for <paramref name="value"/> that masks each entered
  /// character.
  val inline passwordInput:
    [<InlineIfLambda>] onChange: (string -> unit) * value: string -> Blob

/// Data-only properties for a sharp rectangular Metro toggle switch.
[<Struct; NoComparison>]
type MetroToggleSwitchProps = {
  /// Optional header text displayed above the switch.
  Header: string voption
  /// Current checked state of the switch.
  Checked: bool
  /// Disables toggling and dims visuals when <c>true</c>.
  Disabled: bool
  /// State text displayed beside the track when <see cref="Checked"/> is
  /// <c>true</c> (defaults to <c>"On"</c>).
  OnLabel: string
  /// State text displayed beside the track when <see cref="Checked"/> is
  /// <c>false</c> (defaults to <c>"Off"</c>).
  OffLabel: string
  /// Optional accessible name overriding <see cref="Header"/> and state text.
  AccessibilityName: string voption
}

/// Helpers for the native sharp rectangular Metro toggle switch.
[<RequireQualifiedAccess>]
module MetroToggleSwitch =

  /// Creates default <see cref="MetroToggleSwitchProps"/> for
  /// <paramref name="isChecked"/> with <c>"On"</c> and <c>"Off"</c> labels.
  val defaults: isChecked: bool -> MetroToggleSwitchProps

  /// Builds a toggle switch from <paramref name="props"/>. The switch reports
  /// each change to <paramref name="onChange"/>.
  val create: props: MetroToggleSwitchProps * onChange: (bool -> unit) -> Blob

/// Data-only properties for a sharp, 2 px bordered Metro checkbox.
[<Struct; NoComparison>]
type MetroCheckBoxProps = {
  /// Visible label text rendered beside the checkbox.
  Label: string
  /// Current checked state.
  Checked: bool
  /// Disables toggling when <c>true</c>.
  Disabled: bool
}

/// Helpers for the Metro checkbox on core Goo <see cref="Goo.Button"/>.
[<RequireQualifiedAccess>]
module MetroCheckBox =

  /// Creates default <see cref="MetroCheckBoxProps"/> for
  /// <paramref name="label"/>: unchecked and enabled.
  val defaults: label: string -> MetroCheckBoxProps

  /// Builds a checkbox from <paramref name="props"/>. The checkbox reports
  /// each change to <paramref name="onChange"/>.
  val create: props: MetroCheckBoxProps * onChange: (bool -> unit) -> Blob

/// Data-only properties for a Metro radio button.
[<Struct; NoComparison>]
type MetroRadioButtonProps = {
  /// Visible label text rendered beside the radio indicator.
  Label: string
  /// Whether this radio option is currently selected.
  Selected: bool
  /// Disables selection when <c>true</c>.
  Disabled: bool
}

/// Helpers for the Metro radio button on core Goo <see cref="Goo.Button"/>.
[<RequireQualifiedAccess>]
module MetroRadioButton =

  /// Creates default <see cref="MetroRadioButtonProps"/> for
  /// <paramref name="label"/>: unselected and enabled.
  val defaults: label: string -> MetroRadioButtonProps

  /// Builds a radio button from <paramref name="props"/>. The button reports
  /// each selection to <paramref name="onSelect"/>.
  val create: props: MetroRadioButtonProps * onSelect: (unit -> unit) -> Blob

/// Data-only properties for a sharp rectangular Metro slider.
[<Struct; NoComparison>]
type MetroSliderProps = {
  /// Optional label rendered above the slider.
  Label: string voption
  /// Controlled numeric value.
  Value: float
  /// Minimum slider value.
  Min: float
  /// Maximum slider value.
  Max: float
  /// Step increment; values <c>&lt;= 0.0</c> leave dragging continuous.
  Step: float
  /// Disables dragging and keyboard adjustments when <c>true</c>.
  Disabled: bool
}

/// Stateful Metro slider cell. <c>MetroSlider.create</c> makes the cell with
/// one cached change handler, so every mount carries the same handler.
/// <c>Build</c> reads the current props at each mount.
[<AbstractClass>]
type MetroSliderCell =
  inherit Cell<MetroSliderProps>

/// Metro slider cell constructors on core Goo elements.
[<RequireQualifiedAccess>]
module MetroSlider =

  /// Creates default <see cref="MetroSliderProps"/> for
  /// <paramref name="value"/> in <c>[minValue, maxValue]</c>.
  val defaults:
    value: float * minValue: float * maxValue: float -> MetroSliderProps

  /// Creates a <see cref="MetroSliderCell"/> that reports each value change to
  /// <paramref name="onChange"/>. The cell reads its input at each mount and
  /// at each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(props, Func&lt;MetroSliderCell&gt;(fun () -&gt; cell), key)</c>.
  val create: onChange: (float -> unit) -> MetroSliderCell

/// Static form of the Metro text box. `build` takes the data of a common
/// call as direct arguments and calls `MetroTextBox.create` in the module.
[<Sealed; AbstractClass>]
type MetroTextBox =
  /// Builds a Metro text box for <paramref name="value"/>. The box reports
  /// each text change to <paramref name="onChange"/>. Each optional argument
  /// sets one property of the box. An argument that the host does not supply
  /// keeps the value of <c>MetroTextBox.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onChange: (string -> unit) *
    value: string *
    ?label: string *
    ?placeholder: string *
    ?error: string *
    [<Struct>] ?password: bool *
    [<Struct>] ?revealButton: bool *
    [<Struct>] ?disabled: bool *
    [<Struct>] ?width: Length *
    ?onSubmit: (string -> unit) *
    [<Struct>] ?readOnly: bool ->
      Blob

/// Static form of the component. The short form takes the data of a common
/// call as direct arguments and calls `MetroToggleSwitch.create` in the module.
[<Sealed; AbstractClass>]
type MetroToggleSwitch =
  /// Builds a toggle switch for <paramref name="isChecked"/>. The switch
  /// reports each change to <paramref name="onChange"/>. Each optional
  /// argument sets one property of the switch. An argument that the host does
  /// not supply keeps the value of <c>MetroToggleSwitch.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onChange: (bool -> unit) *
    isChecked: bool *
    ?header: string *
    [<Struct>] ?disabled: bool *
    ?onLabel: string *
    ?offLabel: string *
    ?accessibilityName: string ->
      Blob

/// Static form of the Metro checkbox on core Goo <c>Button</c>.
/// `build` takes the data of a common call as direct arguments and calls
/// `MetroCheckBox.create` in the module.
[<Sealed; AbstractClass>]
type MetroCheckBox =
  /// Builds a checkbox for <paramref name="label"/>. The checkbox reports
  /// each change to <paramref name="onChange"/>. An optional argument that the
  /// host does not supply keeps the value of <c>MetroCheckBox.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onChange: (bool -> unit) *
    label: string *
    [<Struct>] ?isChecked: bool *
    [<Struct>] ?disabled: bool ->
      Blob

/// Static form of the Metro radio button on core Goo <c>Button</c>.
/// `build` takes the data of a common call as direct arguments and calls
/// `MetroRadioButton.create` in the module.
[<Sealed; AbstractClass>]
type MetroRadioButton =
  /// Builds a radio button for <paramref name="label"/>. The button reports
  /// each selection to <paramref name="onSelect"/>. An optional argument that
  /// the host does not supply keeps the value of
  /// <c>MetroRadioButton.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onSelect: (unit -> unit) *
    label: string *
    [<Struct>] ?selected: bool *
    [<Struct>] ?disabled: bool ->
      Blob

/// Static form of the component. The short form takes the data of a common
/// call as direct arguments and calls the module function of the same name.
[<Sealed; AbstractClass>]
type MetroSlider =
  /// Mounts a slider under <paramref name="key"/>. The slider shows
  /// <paramref name="value"/> in <c>[minValue, maxValue]</c> and reports each
  /// change to <paramref name="onChange"/>. Each optional parameter sets one
  /// property of the slider. An omitted parameter keeps the value of
  /// <c>MetroSlider.defaults</c>.
  static member inline mount:
    [<InlineIfLambda>] onChange: (float -> unit) *
    key: string *
    value: float *
    minValue: float *
    maxValue: float *
    ?label: string *
    [<Struct>] ?step: float *
    [<Struct>] ?disabled: bool ->
      Blob
