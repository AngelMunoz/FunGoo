namespace FunGoo.Metro

open System
open Goo
open Goo.Widgets.Inputs

/// One option of a Metro combo box.
[<Struct; NoComparison>]
type MetroComboOption = {
  /// Stable unique identifier of the option.
  Id: string
  /// Visible label of the option. An empty label shows the identifier.
  Label: string
  /// Rejects interaction for this option and dims its presentation.
  Disabled: bool
}

/// Data-only properties for a Metro combo box and for a Metro auto-suggest box.
[<Struct; NoComparison>]
type MetroComboBoxProps = {
  /// Options in display order.
  Options: MetroComboOption array
  /// Identifier of the selected option. An empty string clears the selection.
  SelectedId: string
  /// Shows a search entry in the popup, as an auto-suggest box does.
  Searchable: bool
  /// Controlled text of the search entry. The host updates it after each
  /// <see cref="MetroComboBoxEvent.QueryChanged"/> and supplies the matching
  /// options in <c>Options</c>.
  Query: string
  /// Optional placeholder of the trigger.
  Placeholder: string voption
  /// Optional hint of the search entry.
  SearchPlaceholder: string voption
  /// Optional message when no option matches.
  EmptyText: string voption
  /// Rejects interaction.
  Disabled: bool
  /// Width of the trigger. <c>ValueNone</c> uses the widget default.
  Width: Length voption
  /// Optional accessible name.
  AccessibilityName: string voption
}

/// Events raised by a Metro combo box.
[<Struct; NoComparison>]
type MetroComboBoxEvent =
  /// The user selected the option with this identifier.
  | Selected of id: string
  /// The user changed the text of the search entry.
  | QueryChanged of query: string
  /// The user requested the open state of the popup.
  | OpenChanged of isOpen: bool

/// Stateful Metro combo box cell. `MetroComboBox.create` makes the cell. The
/// cell keeps the mapped options and the callback delegates. The host owns the
/// selection and the query: update the properties after each event and
/// rebuild the owner cell. The events do not name the control, so two
/// controls that share one cell send their events to one handler.
[<AbstractClass>]
type MetroComboBoxCell =
  inherit Cell<MetroComboBoxProps>

  /// The tree of the current input. Read it only inside a build, where the
  /// Metro theme is readable.
  abstract View: Blob

  /// Gives one combo box event of this cell to the host cell, as a Goo.Widgets
  /// control does. The owner rule then rebuilds the host cell, so a host
  /// does not call <c>Rebuild</c> on itself in the event callback.
  member Raise:
    callback: Action<MetroComboBoxEvent> * value: MetroComboBoxEvent -> unit

  /// Mounts the combo box widget under <paramref name="key"/> with
  /// <paramref name="props"/>.
  abstract Mount: key: string * props: MetroComboBoxProps -> Blob

[<RequireQualifiedAccess>]
module MetroComboBox =

  /// Creates <see cref="MetroComboBoxProps"/> for <paramref name="options"/> and
  /// <paramref name="selectedId"/> as a combo box: single selection and no
  /// search entry.
  val defaults:
    options: MetroComboOption array * selectedId: string -> MetroComboBoxProps

  /// Creates <see cref="MetroComboBoxProps"/> for <paramref name="options"/> and
  /// <paramref name="query"/> as an auto-suggest box: the search entry is shown
  /// and the host controls the query.
  val autoSuggest:
    options: MetroComboOption array * query: string -> MetroComboBoxProps

  /// Maps <paramref name="props"/> to the widget data, without callbacks.
  val toData: props: MetroComboBoxProps -> ComboBoxInput

  /// Creates a <see cref="MetroComboBoxCell"/> that raises
  /// <paramref name="onEvent"/>. One cell gives every input the same callback
  /// instances. The cell reads its properties at each mount and at each build.
  /// A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, props, fun () -> cell)</c>.
  val create: onEvent: (MetroComboBoxEvent -> unit) -> MetroComboBoxCell

/// Static form of the Metro combo box and the Metro auto-suggest box. `mount`
/// takes the data of a common call as direct arguments and calls
/// `MetroComboBox.create` in the module.
[<Sealed; AbstractClass>]
type MetroComboBox =
  /// Mounts a combo box under <paramref name="key"/>. The box shows
  /// <paramref name="options"/> with the option <paramref name="selectedId"/>
  /// selected, and raises each event to <paramref name="onEvent"/>. Each
  /// optional parameter sets one property of the box. An omitted parameter
  /// keeps the value of <c>MetroComboBox.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroComboBoxEvent -> unit) *
    options: MetroComboOption array *
    selectedId: string *
    [<Struct>] ?searchable: bool *
    ?query: string *
    ?placeholder: string *
    ?searchPlaceholder: string *
    ?emptyText: string *
    [<Struct>] ?disabled: bool *
    [<Struct>] ?width: Length *
    ?accessibilityName: string ->
      Blob
