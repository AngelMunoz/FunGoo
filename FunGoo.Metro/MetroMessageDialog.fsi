namespace FunGoo.Metro

open System
open Goo

/// Command button descriptor for <see cref="MetroMessageDialogCell"/>.
[<Struct; NoComparison>]
type MetroDialogCommand = {
  /// Stable command identifier emitted when the user activates this button.
  /// Unique inside <c>Commands</c>: Goo throws when two sibling buttons share
  /// a key.
  Id: string
  /// Visible button caption.
  Label: string
  /// Styles the button as an accent primary command when <c>true</c>.
  IsPrimary: bool
}

/// Resolution emitted by <see cref="MetroMessageDialogCell"/>.
[<Struct; NoComparison>]
type MetroMessageDialogResult =
  /// One of the dialog's <see cref="MetroDialogCommand"/> buttons was invoked.
  | CommandInvoked of id: string
  /// Dismissed via Escape or backdrop click when <c>Dismissible</c> is
  /// <c>true</c>.
  | Dismissed

/// Data-only properties for a Metro modal message dialog.
[<Struct; NoComparison>]
type MetroMessageDialogProps = {
  /// Displays the message dialog when <c>true</c>.
  Open: bool
  /// Optional heading text rendered above the message body.
  Title: string voption
  /// Message body text rendered inside the modal band.
  Message: string
  /// Up to three action commands displayed at the end of the footer row
  /// (defaults to a single primary <c>"ok"</c> command when empty).
  Commands: MetroDialogCommand array
  /// Allows dismissing via Escape or backdrop click when <c>true</c>.
  Dismissible: bool
  /// Optional accessible name overriding <see cref="Title"/>.
  AccessibilityName: string voption
  /// Motion override selecting the dialog spec. <c>Default</c> keeps the
  /// built-in 280 ms decelerate motion.
  Animation: MetroAnimation
}

/// Stateful animated Metro message dialog cell presented via modal
/// <see cref="Portal"/> over 280 ms. <c>MetroMessageDialog.create</c> makes
/// the cell.
[<AbstractClass>]
type MetroMessageDialogCell =
  inherit Cell<MetroMessageDialogProps>

  /// <c>true</c> while the dialog portal is mounted (open or running its close
  /// animation).
  abstract IsVisible: bool

  /// The tree of the current state. Call inside a build where the Metro theme
  /// is readable.
  abstract View: Blob

  /// Drives one dialog result through the same callback path as buttons,
  /// Escape, and backdrop clicks.
  abstract Handle: result: MetroMessageDialogResult -> unit

  /// Gives one dialog result to the host cell through
  /// <c>InvokeInputCallback</c>, so the owner rule rebuilds the host cell.
  member Raise:
    callback: (MetroMessageDialogResult -> unit) *
    result: MetroMessageDialogResult ->
      unit

/// Helpers for Metro message dialogs: an animated cell and a stateless portal.
/// The stateless portal has no open and close animation.
[<RequireQualifiedAccess>]
module MetroMessageDialog =

  /// Helper creating a primary accent <see cref="MetroDialogCommand"/>.
  val primaryCommand: id: string * label: string -> MetroDialogCommand

  /// Helper creating a standard secondary <see cref="MetroDialogCommand"/>.
  val command: id: string * label: string -> MetroDialogCommand

  /// Creates default <see cref="MetroMessageDialogProps"/> with a single
  /// <c>"OK"</c> primary command and dismissal enabled.
  val defaults:
    title: string voption * message: string * isOpen: bool ->
      MetroMessageDialogProps


  /// Creates an animated <see cref="MetroMessageDialogCell"/> that gives each
  /// result to <paramref name="onResult"/> through <c>InvokeInputCallback</c>.
  /// The cell reads its input at each mount and at each build. A host that
  /// keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val createCell:
    onResult: (MetroMessageDialogResult -> unit) -> MetroMessageDialogCell

  /// Builds a portal for a message dialog from <paramref name="props"/> without
  /// the open and close animation. The dialog gives each result to
  /// <paramref name="onResult"/>. A closed dialog builds an empty container.
  val create:
    props: MetroMessageDialogProps *
    onResult: (MetroMessageDialogResult -> unit) ->
      Blob

/// Static form of the Metro message dialog. `build` makes a portal without the
/// open and close animation. `mount` mounts an animated
/// <see cref="MetroMessageDialogCell"/>. Each member takes the data of a common
/// call as direct arguments and calls the module function. An optional argument
/// that the host does not supply keeps the value of
/// <c>MetroMessageDialog.defaults</c>.
[<Sealed; AbstractClass>]
type MetroMessageDialog =
  /// Builds a portal for a message dialog with <paramref name="message"/>
  /// without the open and close animation. The dialog gives each result to
  /// <paramref name="onResult"/>.
  static member inline build:
    [<InlineIfLambda>] onResult: (MetroMessageDialogResult -> unit) *
    message: string *
    isOpen: bool *
    ?commands: MetroDialogCommand array *
    [<Struct>] ?dismissible: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation *
    ?title: string ->
      Blob

  /// Mounts an animated message dialog under <paramref name="key"/>. The dialog
  /// gives each result to <paramref name="onResult"/>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onResult: (MetroMessageDialogResult -> unit) *
    message: string *
    isOpen: bool *
    ?commands: MetroDialogCommand array *
    [<Struct>] ?dismissible: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation *
    ?title: string ->
      Blob
