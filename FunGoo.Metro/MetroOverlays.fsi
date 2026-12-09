namespace FunGoo.Metro

open System
open Goo

/// Descriptor for a command button inside a <see cref="MetroAppBar"/>.
[<Struct; NoComparison>]
type MetroAppBarCommand = {
  /// Stable unique command identifier passed to the command handler.
  Id: string
  /// Visible caption label rendered under or beside the icon.
  Label: string
  /// Material symbol icon name rendered inside the circular button glyph.
  IconName: string
  /// Disables pointer and keyboard activation when <c>true</c>.
  Disabled: bool
}

/// Data-only properties for constructing a bottom-aligned Metro application
/// bar.
[<Struct; NoComparison>]
type MetroAppBarProps = {
  /// Primary icon commands displayed horizontally in the bar.
  Primary: MetroAppBarCommand array
  /// Secondary overflow commands revealed when <see cref="Expanded"/> is
  /// <c>true</c>.
  Secondary: MetroAppBarCommand array
  /// Shows the expandable secondary command drawer when <c>true</c>.
  Expanded: bool
  /// Optional accessible name for the toolbar landmark.
  AccessibilityName: string voption
}

/// Bottom-aligned Metro application bar with circular 40 px Material icon
/// commands, caption labels, and an expandable secondary command list.
[<RequireQualifiedAccess>]
module MetroAppBar =

  /// Creates default <see cref="MetroAppBarProps"/> for
  /// <paramref name="primary"/> with no secondary commands and collapsed state.
  val defaults: primary: MetroAppBarCommand array -> MetroAppBarProps

  /// Builds the application bar from <paramref name="props"/>. The bar calls
  /// <paramref name="onCommand"/> with the identifier of an activated command.
  /// The bar calls <paramref name="onToggleExpanded"/> when the user activates
  /// the ellipsis toggle.
  val create:
    props: MetroAppBarProps *
    onCommand: (string -> unit) *
    onToggleExpanded: (unit -> unit) ->
      Container

/// Static form of the Metro application bar. `build` takes the data of a
/// common call as direct arguments and calls `MetroAppBar.create` in the
/// module. An optional argument that the host does not supply keeps the value
/// of <c>MetroAppBar.defaults</c>.
[<Sealed; AbstractClass>]
type MetroAppBar =
  /// Builds the application bar for <paramref name="primary"/>. The bar calls
  /// <paramref name="onCommand"/> with the identifier of an activated command.
  /// The bar calls <paramref name="onToggleExpanded"/> when the user activates
  /// the ellipsis toggle.
  static member inline build:
    [<InlineIfLambda>] onCommand: (string -> unit) *
    [<InlineIfLambda>] onToggleExpanded: (unit -> unit) *
    primary: MetroAppBarCommand array *
    ?secondary: MetroAppBarCommand array *
    [<Struct>] ?expanded: bool *
    ?accessibilityName: string ->
      Container

/// Data-only properties for a right-docked Metro settings flyout presented
/// through a modal <see cref="Portal"/>.
/// through a modal <see cref="Portal"/>.
[<Struct; NoComparison>]
type MetroSettingsFlyoutProps = {
  /// Displays the settings flyout portal when <c>true</c>; collapses when
  /// <c>false</c>.
  Open: bool
  /// Title displayed inside the accent header band beside the back button.
  Title: string
  /// Flyout panel width in logical pixels (defaults to <c>346.0</c>).
  Width: float
  /// Optional accessible name overriding <see cref="Title"/>.
  AccessibilityName: string voption
  /// Motion override selecting the slide spec. <c>Default</c> keeps the
  /// built-in 333 ms decelerate motion.
  Animation: MetroAnimation
}

/// Stateful right-docked Metro settings flyout cell that animates the panel
/// slide and backdrop fade on open and close over 333 ms, honoring reduced
/// motion. <c>MetroSettingsFlyout.createCell</c> makes the cell.
[<AbstractClass>]
type MetroSettingsFlyoutCell =
  inherit Cell<MetroSettingsFlyoutProps>

  /// <c>true</c> while the flyout portal is mounted (open or running its close
  /// animation).
  abstract IsVisible: bool

  /// The tree of the current state. Read it only inside a build,
  /// where the Metro theme is readable.
  abstract View: Blob

  /// Gives one dismiss request to the host cell, as a Goo.Widgets control
  /// does. The owner rule then rebuilds the host cell, so a host does not call
  /// <c>Rebuild</c> on itself in the dismiss callback.
  member Raise: callback: (unit -> unit) -> unit

/// Helpers for the right-docked Metro settings flyout: an animated cell and a
/// stateless portal, backed by <see cref="Portal"/> and a modal focus scope.
[<RequireQualifiedAccess>]
module MetroSettingsFlyout =

  /// Creates default <see cref="MetroSettingsFlyoutProps"/> with a 346 px panel
  /// width.
  val defaults: title: string * isOpen: bool -> MetroSettingsFlyoutProps

  /// Creates an animated <see cref="MetroSettingsFlyoutCell"/>. The cell gives
  /// <paramref name="onDismiss"/> to the host through
  /// <c>InvokeInputCallback</c>. Callbacks inside <paramref name="renderContent"/>
  /// belong to this cell. When they change the state of the host, the host must
  /// rebuild itself. The cell reads its properties at each mount and at each
  /// build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val createCell:
    onDismiss: (unit -> unit) * renderContent: (unit -> Blob) ->
      MetroSettingsFlyoutCell

  /// Builds a right-docked settings flyout portal from <paramref name="props"/>
  /// without the open and close animation. A closed flyout builds an empty
  /// container. The flyout gives each dismiss request to
  /// <paramref name="onDismiss"/> and builds its content through
  /// <paramref name="renderContent"/>.
  val create:
    props: MetroSettingsFlyoutProps *
    onDismiss: (unit -> unit) *
    renderContent: (unit -> Blob) ->
      Blob

/// Static form of the right-docked Metro settings flyout. `build` makes a
/// portal without the open and close animation. `mount` mounts an animated
/// <see cref="MetroSettingsFlyoutCell"/>. Each member takes the data of a
/// common call as direct arguments and calls the module function. An optional
/// argument that the host does not supply keeps the value of
/// <c>MetroSettingsFlyout.defaults</c>.
[<Sealed; AbstractClass>]
type MetroSettingsFlyout =
  /// Builds a portal for a settings flyout with <paramref name="title"/>
  /// without the open and close animation. A closed flyout builds an empty
  /// container. The flyout gives each dismiss request to
  /// <paramref name="onDismiss"/> and builds its content through
  /// <paramref name="renderContent"/>.
  static member inline build:
    [<InlineIfLambda>] onDismiss: (unit -> unit) *
    [<InlineIfLambda>] renderContent: (unit -> Blob) *
    title: string *
    isOpen: bool *
    [<Struct>] ?width: float *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

  /// Mounts an animated settings flyout under <paramref name="key"/>. The
  /// flyout gives each dismiss request to <paramref name="onDismiss"/> and
  /// builds its content through <paramref name="renderContent"/>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onDismiss: (unit -> unit) *
    [<InlineIfLambda>] renderContent: (unit -> Blob) *
    title: string *
    isOpen: bool *
    [<Struct>] ?width: float *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

[<Struct; NoComparison>]
type MetroContentDialogAction =
  /// The user activated the primary action button.
  | Primary
  /// The user activated the secondary action button.
  | Secondary
  /// The user dismissed the dialog via Escape or backdrop click.
  | Dismiss

/// Data-only properties for a full-width Metro modal band dialog.
[<Struct; NoComparison>]
type MetroContentDialogProps = {
  /// Displays the dialog portal when <c>true</c>; collapses when <c>false</c>.
  Open: bool
  /// Dialog heading rendered with <see cref="MetroTextRole.Header"/>.
  Title: string
  /// Optional label for the primary accent action button.
  PrimaryText: string voption
  /// Optional label for the secondary standard action button.
  SecondaryText: string voption
  /// Allows dismissing via scrim click or Escape when <c>true</c>.
  Dismissible: bool
  /// Optional accessible name overriding <see cref="Title"/>.
  AccessibilityName: string voption
  /// Motion override selecting the swivel spec. <c>Default</c> keeps the
  /// built-in 280 ms decelerate motion.
  Animation: MetroAnimation
}

/// Stateful full-width Metro content dialog cell that animates open and close
/// transitions over 280 ms using the compiled 3D perspective swivel shader
/// when embedded, or a 2D scale, slide, and fade fallback automatically.
/// <c>MetroContentDialog.createCell</c> makes the cell.
[<AbstractClass>]
type MetroContentDialogCell =
  inherit Cell<MetroContentDialogProps>

  /// <c>true</c> while the dialog portal is mounted (open or running its close
  /// animation).
  abstract IsVisible: bool

  /// Active transition rendering path (<see cref="MetroTiltMode.Perspective3D"/>
  /// when the perspective shader is available; otherwise
  /// <see cref="MetroTiltMode.Fallback2D"/>).
  abstract Mode: MetroTiltMode

  /// <c>true</c> while a 3D <see cref="ShaderEffect"/> is currently attached
  /// to the dialog band.
  abstract IsShaderAttached: bool

  /// The tree of the current state. Read it only inside a build,
  /// where the Metro theme is readable.
  abstract View: Blob

  /// Runs one dialog action through the same callback path as the buttons and
  /// backdrop.
  abstract Handle: action: MetroContentDialogAction -> unit

  /// Gives one dialog action to the host cell, as a Goo.Widgets control does.
  /// The owner rule then rebuilds the host cell, so a host does not call
  /// <c>Rebuild</c> on itself in the action callback.
  member Raise:
    callback: (MetroContentDialogAction -> unit) *
    action: MetroContentDialogAction ->
      unit

/// Data-only callbacks and content for <see cref="MetroContentDialog.build"/>:
/// the three dialog actions plus the body renderer. One record keeps the four
/// behavior parameters named at the call site.
[<Struct; NoComparison>]
type MetroContentDialogHandlers = {
  /// Invoked when the user activates the primary action button.
  OnPrimary: unit -> unit
  /// Invoked when the user activates the secondary action button.
  OnSecondary: unit -> unit
  /// Invoked when the user dismisses the dialog via Escape or backdrop click.
  OnDismiss: unit -> unit
  /// Renders the dialog body content below the header.
  RenderContent: unit -> Blob
}

/// Helpers for the full-width Metro content dialog: an animated cell and a
/// stateless portal, backed by <see cref="Portal"/> and a modal focus scope.
[<RequireQualifiedAccess>]
module MetroContentDialog =

  /// Creates default <see cref="MetroContentDialogProps"/> with an <c>"OK"</c>
  /// primary button and dismissal enabled.
  val defaults: title: string * isOpen: bool -> MetroContentDialogProps

  /// Pre-cached 280 ms Metro decelerate simulation factory for dialog swivel
  /// open and close transitions.
  val transitionSpec: Func<float, float, float, Simulation>

  /// Creates an animated <see cref="MetroContentDialogCell"/> that uses the
  /// embedded 3D perspective shader when available, or the 2D motion
  /// automatically. The cell gives <paramref name="onAction"/> to the host
  /// through <c>InvokeInputCallback</c>. The cell uses the embedded 3D
  /// perspective shader when it is available, or the 2D transition.
  /// The cell reads its properties at each mount and at each build. A host
  /// that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val createCell:
    onAction: (MetroContentDialogAction -> unit) * renderContent: (unit -> Blob) ->
      MetroContentDialogCell

  /// Builds a full-width modal dialog portal from <paramref name="props"/>
  /// without the open and close animation. A closed dialog builds an empty
  /// container. The dialog calls <paramref name="onPrimary"/>,
  /// <paramref name="onSecondary"/>, or <paramref name="onDismiss"/> for the
  /// action of the user. It builds the body through
  /// <paramref name="renderContent"/>.
  val create:
    props: MetroContentDialogProps *
    onPrimary: (unit -> unit) *
    onSecondary: (unit -> unit) *
    onDismiss: (unit -> unit) *
    renderContent: (unit -> Blob) ->
      Blob

/// Static form of the full-width Metro content dialog. `build` makes a portal
/// without the open and close animation. `mount` mounts an animated
/// <see cref="MetroContentDialogCell"/>. Each member takes the data of a
/// common call as direct arguments and calls the module function. An optional
/// argument that the host does not supply keeps the value of
/// <c>MetroContentDialog.defaults</c>.
[<Sealed; AbstractClass>]
type MetroContentDialog =
  /// Builds a portal for a modal dialog with <paramref name="title"/> without
  /// the open and close animation. A closed dialog builds an empty container.
  /// The dialog calls <paramref name="onPrimary"/>, <paramref name="onSecondary"/>,
  /// or <paramref name="onDismiss"/> for the action of the user. It builds the
  /// body through <paramref name="renderContent"/>.
  static member inline build:
    [<InlineIfLambda>] onPrimary: (unit -> unit) *
    [<InlineIfLambda>] onSecondary: (unit -> unit) *
    [<InlineIfLambda>] onDismiss: (unit -> unit) *
    [<InlineIfLambda>] renderContent: (unit -> Blob) *
    title: string *
    isOpen: bool *
    ?primaryText: string *
    ?secondaryText: string *
    [<Struct>] ?dismissible: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob

  /// Mounts an animated modal dialog under <paramref name="key"/>. The dialog
  /// gives each action to <paramref name="onAction"/> and builds the body
  /// through <paramref name="renderContent"/>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onAction: (MetroContentDialogAction -> unit) *
    [<InlineIfLambda>] renderContent: (unit -> Blob) *
    title: string *
    isOpen: bool *
    ?primaryText: string *
    ?secondaryText: string *
    [<Struct>] ?dismissible: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob
