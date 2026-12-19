namespace FunGoo.Metro

open System
open Goo

/// Data-only properties for a Metro number box.
[<Struct; NoComparison>]
type MetroNumberBoxProps = {
  /// Current value.
  Value: float
  /// Lower bound. <c>ValueNone</c> leaves the bound open.
  Minimum: float voption
  /// Upper bound. <c>ValueNone</c> leaves the bound open.
  Maximum: float voption
  /// Value change of each spin button press. <c>ValueNone</c> uses a step
  /// of one. Page keys step by ten times the step.
  Step: float voption
  /// Optional header text above the box.
  Label: string voption
  /// Rejects edits.
  Disabled: bool
  /// Prevents edits and keeps selection and copy.
  ReadOnly: bool
  /// Width of the box. <c>ValueNone</c> uses 160 pixels.
  Width: Length voption
}

/// Mapped number box input for the change handler. <c>Minimum</c>,
/// <c>Maximum</c>, and <c>Step</c> carry no value when the props leave the
/// bound or the step open.
[<Struct; NoComparison>]
type MetroNumberBoxInput = {
  /// Current value.
  Value: float
  /// Lower bound, when the props give one.
  Minimum: Nullable<float>
  /// Upper bound, when the props give one.
  Maximum: Nullable<float>
  /// Value change of each spin button press, when the props give one.
  Step: Nullable<float>
  /// Optional header text above the box. Null when the props give none.
  Label: string
  /// Shows the spin buttons. The mapped input always shows them.
  ShowSpinButtons: Nullable<bool>
  /// Rejects edits.
  Disabled: bool
  /// Prevents edits and keeps selection and copy.
  ReadOnly: bool
  /// Width of the box, when the props give one.
  Width: Nullable<Length>
  /// Receives each committed value change.
  OnChange: float -> unit
}

/// Stateful Metro number box cell. <c>MetroNumberBox.create</c> makes the
/// cell with cached handlers, so every mount carries the same callback
/// instances. <c>Build</c> reads the current props at each mount.
[<AbstractClass>]
type MetroNumberBoxCell =
  inherit Cell<MetroNumberBoxProps>

  /// Runs one rebuild of this cell.
  member RebuildCell: unit -> unit

  /// Reports a value change to the mounting host through its callback scope.
  member Raise: callback: (float -> unit) * value: float -> unit

/// Metro number box on core Goo elements: a sharp entry with spin buttons,
/// in the Metro theme.
[<RequireQualifiedAccess>]
module MetroNumberBox =

  /// Creates <see cref="MetroNumberBoxProps"/> for <paramref name="value"/> with
  /// open bounds, a step of one, and no label.
  val defaults: value: float -> MetroNumberBoxProps

  /// Maps <paramref name="props"/> to the number box input, with the spin
  /// buttons shown.
  val toInput:
    props: MetroNumberBoxProps * onChange: (float -> unit) ->
      MetroNumberBoxInput

  /// Creates a <see cref="MetroNumberBoxCell"/> that reports each value change to
  /// <paramref name="onChange"/>. The cell reads its input at each build.
  val create: onChange: (float -> unit) -> MetroNumberBoxCell

/// Data-only properties for a Metro rating control.
[<Struct; NoComparison>]
type MetroRatingProps = {
  /// Current rating value.
  Value: float
  /// Highest rating. A value below 1 uses the default of 5.
  Maximum: int
  /// Smallest value change. A value that is not finite and positive uses
  /// the default of 1. The value is 1 or 0.5.
  Step: float
  /// Optional accessible name of the rating control.
  AccessibilityName: string voption
  /// Prevents changes and keeps the value readable.
  ReadOnly: bool
  /// Rejects interaction.
  Disabled: bool
}

/// Mapped rating input for the change handler. <c>Maximum</c> and
/// <c>Step</c> carry no value when the props leave the default in force.
[<Struct; NoComparison>]
type MetroRatingInput = {
  /// Current rating value.
  Value: float
  /// Receives each committed rating value.
  OnChange: float -> unit
  /// Highest rating, when the props give one.
  Maximum: Nullable<int>
  /// Smallest value change, when the props give one.
  Step: Nullable<float>
  /// Prevents changes and keeps the value readable.
  ReadOnly: bool
  /// Rejects interaction.
  Disabled: bool
  /// Accessible name. Null when the props give none.
  AccessibilityName: string
}

/// Stateful Metro rating cell. <c>MetroRating.create</c> makes the cell with
/// one cached change handler, so every mount carries the same handler.
/// <c>Build</c> reads the current props at each mount.
[<AbstractClass>]
type MetroRatingCell =
  inherit Cell<MetroRatingProps>

  /// Runs one rebuild of this cell.
  member RebuildCell: unit -> unit

  /// Reports a value change to the mounting host through its callback scope.
  member Raise: callback: (float -> unit) * value: float -> unit

/// Metro rating control on core Goo elements, with the accent color of
/// the active Metro theme.
[<RequireQualifiedAccess>]
module MetroRating =

  /// Creates <see cref="MetroRatingProps"/> for <paramref name="value"/> with a
  /// highest rating of 5 and a step of 1.
  val defaults: value: float -> MetroRatingProps

  /// Maps <paramref name="props"/> to the rating input.
  val toInput:
    props: MetroRatingProps * onChange: (float -> unit) -> MetroRatingInput

  /// Creates a <see cref="MetroRatingCell"/> that reports each value change to
  /// <paramref name="onChange"/>. The cell reads its input at each build.
  val create: onChange: (float -> unit) -> MetroRatingCell

/// common call as direct arguments and calls `MetroNumberBox.create` in the module.
[<Sealed; AbstractClass>]
type MetroNumberBox =
  /// Mounts a number box for <paramref name="value"/> under
  /// <paramref name="key"/>. The box reports each change to
  /// <paramref name="onChange"/>. Each optional parameter sets one property of
  /// the box. An omitted parameter keeps the value of
  /// <c>MetroNumberBox.defaults</c>. The box keeps the
  /// <paramref name="onChange"/> of the first host build.
  static member inline mount:
    [<InlineIfLambda>] onChange: (float -> unit) *
    key: string *
    value: float *
    [<Struct>] ?minimum: float *
    [<Struct>] ?maximum: float *
    [<Struct>] ?step: float *
    ?label: string *
    [<Struct>] ?disabled: bool *
    [<Struct>] ?readOnly: bool *
    [<Struct>] ?width: Length ->
      Blob

/// Static form of the Metro rating control. `mount` takes the data of a
/// common call as direct arguments and calls `MetroRating.create` in the module.
[<Sealed; AbstractClass>]
type MetroRating =
  /// Mounts a rating control for <paramref name="value"/> under
  /// <paramref name="key"/>. The control reports each change to
  /// <paramref name="onChange"/>. Each optional parameter sets one property of
  /// the control. An omitted parameter keeps the value of
  /// <c>MetroRating.defaults</c>. The control keeps the
  /// <paramref name="onChange"/> of the first host build.
  static member inline mount:
    [<InlineIfLambda>] onChange: (float -> unit) *
    key: string *
    value: float *
    [<Struct>] ?maximum: int *
    [<Struct>] ?step: float *
    ?accessibilityName: string *
    [<Struct>] ?readOnly: bool *
    [<Struct>] ?disabled: bool ->
      Blob
