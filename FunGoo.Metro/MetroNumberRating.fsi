namespace FunGoo.Metro

open System
open Goo
open Goo.Widgets.Inputs

/// Data-only properties for a Metro number box.
[<Struct; NoComparison>]
type MetroNumberBoxProps = {
  /// Current value.
  Value: float
  /// Lower bound. <c>ValueNone</c> leaves the bound open.
  Minimum: float voption
  /// Upper bound. <c>ValueNone</c> leaves the bound open.
  Maximum: float voption
  /// Value change of each spin button press. <c>ValueNone</c> uses the widget
  /// default.
  Step: float voption
  /// Optional header text above the box.
  Label: string voption
  /// Rejects edits.
  Disabled: bool
  /// Prevents edits and keeps selection and copy.
  ReadOnly: bool
  /// Width of the box. <c>ValueNone</c> uses the widget default.
  Width: Length voption
}

/// Stateful Metro number box cell. <c>MetroNumberBox.create</c> makes the
/// cell with one cached change delegate, so every mount carries the same
/// callback instance and an unchanged input does not rebuild the box.
[<AbstractClass>]
type MetroNumberBoxCell =
  inherit Cell<MetroNumberBoxProps>

  /// Mounts the number box widget under stable <paramref name="key"/> with
  /// <paramref name="props"/> and the cached change delegate of this cell.
  abstract Mount: key: string * props: MetroNumberBoxProps -> Blob

/// Metro number box on <see cref="Goo.Widgets.Inputs.NumberInput"/>: a sharp
/// entry with spin buttons, under the Metro widget theme.
[<RequireQualifiedAccess>]
module MetroNumberBox =

  /// Creates <see cref="MetroNumberBoxProps"/> for <paramref name="value"/> with
  /// open bounds, the widget step default, and no label.
  val defaults: value: float -> MetroNumberBoxProps

  /// Maps <paramref name="props"/> to the widget input, with the spin buttons
  /// shown.
  val toInput:
    props: MetroNumberBoxProps * onChange: Action<float> -> NumberInputInput

  /// Creates a <see cref="MetroNumberBoxCell"/> that reports each value change to
  /// <paramref name="onChange"/>. The cell reads its input at each mount and
  /// at each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val create: onChange: (float -> unit) -> MetroNumberBoxCell

/// Data-only properties for a Metro rating control.
[<Struct; NoComparison>]
type MetroRatingProps = {
  /// Current rating value.
  Value: float
  /// Highest rating. A value below 1 uses the widget default.
  Maximum: int
  /// Smallest value change. A value that is not finite and positive uses the
  /// widget default.
  Step: float
  /// Optional accessible name of the rating control.
  AccessibilityName: string voption
  /// Prevents changes and keeps the value readable.
  ReadOnly: bool
  /// Rejects interaction.
  Disabled: bool
}

/// Stateful Metro rating cell. <c>MetroRating.create</c> makes the cell with
/// one cached change delegate, so every mount carries the same callback
/// instance and an unchanged input does not rebuild the control.
[<AbstractClass>]
type MetroRatingCell =
  inherit Cell<MetroRatingProps>

  /// Mounts the rating widget under stable <paramref name="key"/> with
  /// <paramref name="props"/> and the cached change delegate of this cell.
  abstract Mount: key: string * props: MetroRatingProps -> Blob

/// Metro rating control on <see cref="Goo.Widgets.Inputs.RatingControl"/>, with
/// the accent color of the active Metro theme.
[<RequireQualifiedAccess>]
module MetroRating =

  /// Creates <see cref="MetroRatingProps"/> for <paramref name="value"/> with a
  /// highest rating of 5 and a step of 1.
  val defaults: value: float -> MetroRatingProps

  /// Maps <paramref name="props"/> to the widget input.
  val toInput:
    props: MetroRatingProps * onChange: Action<float> -> RatingControlInput

  /// Creates a <see cref="MetroRatingCell"/> that reports each value change to
  /// <paramref name="onChange"/>. The cell reads its input at each mount and
  /// at each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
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
