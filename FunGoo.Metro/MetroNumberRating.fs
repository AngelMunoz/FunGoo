namespace FunGoo.Metro

open System
open Goo
open Goo.Widgets.Inputs

[<Struct; NoComparison>]
type MetroNumberBoxProps = {
  Value: float
  Minimum: float voption
  Maximum: float voption
  Step: float voption
  Label: string voption
  Disabled: bool
  ReadOnly: bool
  Width: Length voption
}

module NumberRatingInternals =

  let toNullable(value: float voption) : Nullable<float> =
    match value with
    | ValueSome v -> Nullable v
    | ValueNone -> Nullable()

[<AbstractClass>]
type MetroNumberBoxCell() =
  inherit Cell<MetroNumberBoxProps>()

[<RequireQualifiedAccess>]
module MetroNumberBox =

  let numberSubKey = "number"

  let defaults(value: float) : MetroNumberBoxProps = {
    Value = value
    Minimum = ValueNone
    Maximum = ValueNone
    Step = ValueNone
    Label = ValueNone
    Disabled = false
    ReadOnly = false
    Width = ValueNone
  }

  let toInput
    (props: MetroNumberBoxProps, onChange: float -> unit)
    : NumberInputInput =
    NumberInputInput(
      Value = props.Value,
      Minimum = NumberRatingInternals.toNullable props.Minimum,
      Maximum = NumberRatingInternals.toNullable props.Maximum,
      Step = NumberRatingInternals.toNullable props.Step,
      Label = ValueOption.defaultValue null props.Label,
      ShowSpinButtons = Nullable true,
      Disabled = props.Disabled,
      ReadOnly = props.ReadOnly,
      Width =
        (match props.Width with
         | ValueSome width -> Nullable width
         | ValueNone -> Nullable()),
      OnChange = onChange
    )

  let create(onChange: float -> unit) : MetroNumberBoxCell =
    let handler = onChange

    let mountWidget(key: string, props: MetroNumberBoxProps) : Blob =
      Cell.Mount<NumberInputInput, NumberInput>(toInput(props, handler), key)

    {
      new MetroNumberBoxCell() with
        override this.Build() : Blob =
          let props = this.Props
          mountWidget(numberSubKey, props)
    }




[<Sealed; AbstractClass>]
type MetroNumberBox =

  static member inline mount
    (
      [<InlineIfLambda>] onChange: float -> unit,
      key: string,
      value: float,
      [<Struct>] ?minimum: float,
      [<Struct>] ?maximum: float,
      [<Struct>] ?step: float,
      ?label: string,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?readOnly: bool,
      [<Struct>] ?width: Length
    ) : Blob =
    let props = {
      MetroNumberBox.defaults value with
          Minimum = minimum
          Maximum = maximum
          Step = step
          Label = label |> Option.toValueOption
          Disabled = ValueOption.defaultValue false disabled
          ReadOnly = ValueOption.defaultValue false readOnly
          Width = width
    }

    Cell.Mount<MetroNumberBoxProps, MetroNumberBoxCell>(
      props,
      factory = (fun () -> MetroNumberBox.create(onChange)),
      key = key
    )

[<Struct; NoComparison>]
type MetroRatingProps = {
  Value: float
  Maximum: int
  Step: float
  AccessibilityName: string voption
  ReadOnly: bool
  Disabled: bool
}

[<AbstractClass>]
type MetroRatingCell() =
  inherit Cell<MetroRatingProps>()

[<RequireQualifiedAccess>]
module MetroRating =

  let ratingSubKey = "rating"

  let defaults(value: float) : MetroRatingProps = {
    Value = value
    Maximum = 5
    Step = 1.0
    AccessibilityName = ValueNone
    ReadOnly = false
    Disabled = false
  }

  let toInput
    (props: MetroRatingProps, onChange: float -> unit)
    : RatingControlInput =
    RatingControlInput(
      Value = props.Value,
      OnChange = onChange,
      Maximum =
        (if props.Maximum > 0 then
           Nullable props.Maximum
         else
           Nullable()),
      Step =
        (if Double.IsFinite props.Step && props.Step > 0.0 then
           Nullable props.Step
         else
           Nullable()),
      ReadOnly = props.ReadOnly,
      Disabled = props.Disabled,
      AccessibilityName = ValueOption.defaultValue null props.AccessibilityName
    )

  let create(onChange: float -> unit) : MetroRatingCell =
    let handler = onChange

    let mountWidget(key: string, props: MetroRatingProps) : Blob =
      Cell.Mount<RatingControlInput, RatingControl>(
        toInput(props, handler),
        key
      )

    {
      new MetroRatingCell() with
        override this.Build() : Blob =
          let props = this.Props
          mountWidget(ratingSubKey, props)
    }



[<Sealed; AbstractClass>]
type MetroRating =

  static member inline mount
    (
      [<InlineIfLambda>] onChange: float -> unit,
      key: string,
      value: float,
      [<Struct>] ?maximum: int,
      [<Struct>] ?step: float,
      ?accessibilityName: string,
      [<Struct>] ?readOnly: bool,
      [<Struct>] ?disabled: bool
    ) : Blob =
    let props = {
      MetroRating.defaults value with
          Maximum = ValueOption.defaultValue 5 maximum
          Step = ValueOption.defaultValue 1.0 step
          AccessibilityName = accessibilityName |> Option.toValueOption
          ReadOnly = ValueOption.defaultValue false readOnly
          Disabled = ValueOption.defaultValue false disabled
    }

    Cell.Mount<MetroRatingProps, MetroRatingCell>(
      props,
      factory = (fun () -> MetroRating.create(onChange)),
      key = key
    )
