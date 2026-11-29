namespace FunGoo.Metro

open Goo

/// Visual emphasis variant for a <see cref="MetroButton"/>.
[<Struct>]
type MetroButtonVariant =
  /// Sharp 2 px bordered outline button inverting fill on press.
  | Standard
  /// Filled theme-accent primary action button.
  | Accent
  /// Borderless accent-colored inline hyperlink button.
  | Hyperlink
  /// Borderless neutral foreground button with subtle hover and active fills.
  | Subtle

/// Data-only properties for constructing a sharp, flat Metro button.
[<Struct; NoComparison>]
type MetroButtonProps = {
  /// Visible button label.
  Content: string
  /// Visual variant controlling border, fill, and hover/active treatment.
  Variant: MetroButtonVariant
  /// When <c>true</c>, blocks pointer/keyboard activation and dims visuals.
  Disabled: bool
  /// Optional toggle pressed state reflected in visuals and accessibility.
  Pressed: bool voption
  /// Optional accessible name overriding <see cref="Content"/>.
  AccessibilityName: string voption
  /// Optional minimum width in logical pixels.
  MinWidth: float voption
}

/// Sharp, flat Metro button helpers with zero corner radii, zero shadows,
/// press scale feedback, and keyboard accessibility.
[<RequireQualifiedAccess>]
module MetroButton =

  /// Creates default <see cref="MetroButtonProps"/> for
  /// <paramref name="content"/> using the standard variant.
  val defaults: content: string -> MetroButtonProps

  /// Builds a standard 2 px bordered Metro button.
  val inline standard:
    content: string * [<InlineIfLambda>] onClick: (unit -> unit) -> Button

  /// Builds an accent-filled primary Metro button.
  val inline accent:
    content: string * [<InlineIfLambda>] onClick: (unit -> unit) -> Button

  /// Builds a borderless accent hyperlink Metro button.
  val inline hyperlink:
    content: string * [<InlineIfLambda>] onClick: (unit -> unit) -> Button

  /// Builds a borderless subtle Metro button.
  val inline subtle:
    content: string * [<InlineIfLambda>] onClick: (unit -> unit) -> Button

  /// Builds a Metro button from <paramref name="props"/>. The button calls
  /// <paramref name="onClick"/> when the user activates it.
  val create: props: MetroButtonProps * onClick: (unit -> unit) -> Button

/// Static form of the sharp, flat Metro button. `build` takes the data of a
/// common call as direct arguments and calls `MetroButton.create` in the module.
[<Sealed; AbstractClass>]
type MetroButton =
  /// Builds a Metro button from <paramref name="content"/> and
  /// <paramref name="onClick"/>. Each optional argument sets one property of
  /// the button. An argument that the host does not supply keeps the value of
  /// <c>MetroButton.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onClick: (unit -> unit) *
    content: string *
    [<Struct>] ?variant: MetroButtonVariant *
    [<Struct>] ?disabled: bool *
    [<Struct>] ?pressed: bool *
    ?accessibilityName: string *
    [<Struct>] ?minWidth: float ->
      Button
