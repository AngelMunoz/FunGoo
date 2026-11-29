namespace FunGoo.Metro

open Goo

/// Data-only properties of a standalone <see cref="MetroAppBarButton"/>.
[<Struct; NoComparison>]
type MetroAppBarButtonProps = {
  /// Visible command label.
  Label: string
  /// Material icon name rendered inside the 2 px circular ring.
  IconName: string
  /// When <c>true</c>, hides the text label below the icon circle.
  Compact: bool
  /// When <c>true</c>, renders as a horizontal overflow menu row.
  MenuItem: bool
  /// When <c>true</c>, disables activation.
  Disabled: bool
  /// Optional accessible name override.
  AccessibilityName: string voption
}

/// Data-only properties of a standalone <see cref="MetroAppBarToggleButton"/>.
[<Struct; NoComparison>]
type MetroAppBarToggleProps = {
  /// Visible command label.
  Label: string
  /// Material icon name rendered inside the 2 px circular ring.
  IconName: string
  /// Controlled checked state. Fills the icon circle with the Metro accent
  /// color when <c>true</c>.
  Checked: bool
  /// When <c>true</c>, hides the text label below the icon circle.
  Compact: bool
  /// When <c>true</c>, renders as a horizontal overflow menu row.
  MenuItem: bool
  /// When <c>true</c>, disables activation.
  Disabled: bool
  /// Optional accessible name override.
  AccessibilityName: string voption
}

/// Composable Metro app-bar command button with a 40 px circular 2 px ring and
/// optional compact or overflow-menu presentation.
[<RequireQualifiedAccess>]
module MetroAppBarButton =

  /// Returns expanded app-bar button properties with a visible label.
  val defaults: label: string * iconName: string -> MetroAppBarButtonProps

  /// Returns compact app-bar button properties (icon ring only).
  val compact: label: string * iconName: string -> MetroAppBarButtonProps

  /// Builds the app-bar button from <paramref name="props"/>. The button
  /// calls <paramref name="onClick"/> when the user activates it.
  val create: props: MetroAppBarButtonProps * onClick: (unit -> unit) -> Button

/// Static form of the Metro app-bar command button. `build` takes the data of a
/// common call as direct arguments and calls `MetroAppBarButton.create` in the
/// module.
[<Sealed; AbstractClass>]
type MetroAppBarButton =
  /// Builds the app-bar button for <paramref name="label"/> and
  /// <paramref name="iconName"/>. The button calls <paramref name="onClick"/> when the
  /// user activates it. An optional argument that the host does not supply keeps
  /// the value of <c>MetroAppBarButton.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onClick: (unit -> unit) *
    label: string *
    iconName: string *
    [<Struct>] ?compact: bool *
    [<Struct>] ?menuItem: bool *
    [<Struct>] ?disabled: bool *
    ?accessibilityName: string ->
      Button

[<RequireQualifiedAccess>]
module MetroAppBarToggleButton =

  /// Returns toggle button properties with controlled <paramref name="isChecked"/>.
  val defaults:
    label: string * iconName: string * isChecked: bool -> MetroAppBarToggleProps

  /// Builds the toggle button from <paramref name="props"/>. The button calls
  /// <paramref name="onChange"/> with the state that follows the activation.
  val create: props: MetroAppBarToggleProps * onChange: (bool -> unit) -> Button

/// Static form of the Metro app-bar toggle button. `build` takes the data of a
/// common call as direct arguments and calls `MetroAppBarToggleButton.create`
/// in the module.
[<Sealed; AbstractClass>]
type MetroAppBarToggleButton =
  /// Builds the toggle button for <paramref name="label"/> and <paramref name="iconName"/>
  /// with the controlled state <paramref name="isChecked"/>. The button calls
  /// <paramref name="onChange"/> with the state that follows the activation. An
  /// optional argument that the host does not supply keeps the value of
  /// <c>MetroAppBarToggleButton.defaults</c>.
  static member inline build:
    [<InlineIfLambda>] onChange: (bool -> unit) *
    label: string *
    iconName: string *
    isChecked: bool *
    [<Struct>] ?compact: bool *
    [<Struct>] ?menuItem: bool *
    [<Struct>] ?disabled: bool *
    ?accessibilityName: string ->
      Button

[<RequireQualifiedAccess>]
module MetroAppBarSeparator =

  /// Builds an app-bar separator. When <paramref name="visible"/> is
  /// <c>false</c>, preserves layout width while hiding the rule.
  val create: visible: bool -> Container

  /// Builds a visible app-bar separator.
  val standard: unit -> Container
