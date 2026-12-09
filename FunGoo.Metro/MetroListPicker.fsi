namespace FunGoo.Metro

open System
open Goo

/// Descriptor for a selectable item in a <see cref="MetroListPickerCell"/>.
[<Struct; NoComparison>]
type MetroListPickerItem = {
  /// Stable unique item identifier.
  Id: string
  /// Visible item label rendered in the trigger and picker rows.
  Label: string
  /// Optional Material symbol icon name rendered before the label.
  IconName: string voption
  /// Disables selection of this item when <c>true</c>.
  Disabled: bool
}

/// Expansion presentation mode for <see cref="MetroListPickerCell"/>.
[<Struct>]
type MetroListPickerMode =
  /// Expands inline when <c>Items.Length &lt;= 5</c>; opens a full modal sheet
  /// when <c>Items.Length &gt; 5</c>.
  | Auto
  /// Always expands the option list inline inside the layout flow.
  | Inline
  /// Always opens a full-window modal sheet via <see cref="Portal"/>. The
  /// Overlay closes immediately, with no close animation.
  | Overlay

/// Data-only input snapshot for <see cref="MetroListPickerCell"/>.
[<Struct; NoComparison>]
type MetroListPickerInput = {
  /// Selectable options presented in the picker.
  Items: MetroListPickerItem array
  /// Currently selected item identifier (or <c>""</c> when unselected). A
  /// selected option gets a full accent fill with text in Accent.OnAccent,
  /// where the Metro lists use a 3 px accent bar and a 30 percent tint.
  SelectedId: string
  /// Expands the inline list or modal overlay when <c>true</c>.
  Open: bool
  /// Expansion mode (<see cref="MetroListPickerMode.Auto"/> by default).
  Mode: MetroListPickerMode
  /// Optional field label rendered above the trigger button.
  Header: string voption
  /// Optional heading shown at the top of the modal overlay sheet.
  Title: string voption
  /// Optional placeholder text shown when no item matches <see
  /// cref="SelectedId"/>.
  Placeholder: string voption
  /// Disables opening and keyboard activation when <c>true</c>.
  Disabled: bool
  /// Optional explicit control width.
  Width: Length voption
  /// Optional accessible name overriding <see cref="Header"/> or <see
  /// cref="Title"/>.
  AccessibilityName: string voption
  /// Motion override selecting the panel spec. <c>Default</c> keeps the
  /// built-in 250 ms decelerate panel slide with a fade.
  Animation: MetroAnimation
}

/// User interaction emitted by <see cref="MetroListPickerCell"/>.
[<Struct; NoComparison>]
type MetroListPickerEvent =
  /// An item was chosen.
  | Selected of id: string
  /// The open state of the picker changed.
  | OpenChanged of isOpen: bool

/// Stateful Windows Phone / Metro list picker cell supporting inline expansion
/// for short lists and a full modal <see cref="Portal"/> sheet for long lists.
/// <c>MetroListPicker.create</c> makes the cell.
[<AbstractClass>]
type MetroListPickerCell =
  inherit Cell<MetroListPickerInput>

  /// <c>true</c> when the picker is open.
  abstract IsOpen: bool

  /// Effective resolved presentation mode (<c>Inline</c> or <c>Overlay</c>).
  abstract ResolvedMode: MetroListPickerMode

  /// Handle of the Overlay sheet.
  abstract SheetHandle: ElementHandle

  /// The tree of the current state. Call inside a build where the Metro theme
  /// is readable.
  abstract View: Blob

  /// Drives one event through the same path as pointer and keyboard actions.
  /// A host calls it to change the picker from code.
  abstract Handle: event: MetroListPickerEvent -> unit

  /// Gives one event to the host cell through <c>InvokeInputCallback</c>, so
  /// the owner rule rebuilds the host cell.
  member Raise:
    callback: (MetroListPickerEvent -> unit) * value: MetroListPickerEvent ->
      unit

/// Builders and cell constructors for <see cref="MetroListPickerCell"/>.
[<RequireQualifiedAccess>]
module MetroListPicker =

  /// Maximum item count before <see cref="MetroListPickerMode.Auto"/> switches
  /// from inline expansion to the modal overlay sheet (<c>5</c>).
  val inlineThreshold: int

  /// Creates default <see cref="MetroListPickerInput"/> for
  /// <paramref name="items"/> and <paramref name="selectedId"/> in
  /// <see cref="MetroListPickerMode.Auto"/> mode.
  val defaults:
    items: MetroListPickerItem array * selectedId: string ->
      MetroListPickerInput

  /// Resolves <see cref="MetroListPickerMode.Auto"/> to either
  /// <see cref="MetroListPickerMode.Inline"/> or
  /// <see cref="MetroListPickerMode.Overlay"/> based on item count.
  val resolveMode: input: MetroListPickerInput -> MetroListPickerMode

  /// Builds one option row of the Overlay list, the same row that the
  /// virtual list of the Overlay builds.
  val buildOverlayRow:
    item: MetroListPickerItem *
    selectedId: string *
    onEvent: (MetroListPickerEvent -> unit) ->
      Blob

  /// Creates a <see cref="MetroListPickerCell"/> delivering events to
  /// <paramref name="onEvent"/> through <c>InvokeInputCallback</c>.
  val create: onEvent: (MetroListPickerEvent -> unit) -> MetroListPickerCell

/// Static builder for a list picker. <c>mount</c> makes the
/// <see cref="MetroListPickerInput"/> record from its parameters. Then
/// <c>mount</c> calls
/// <c>Cell.Mount</c> with <c>MetroListPicker.create</c>.
[<Sealed; AbstractClass>]
type MetroListPicker =
  /// Mounts a list picker under <paramref name="key"/>.
  /// The host owns the state, so update the data after each event and rebuild
  /// the owner cell. An identifier that is empty selects no item.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroListPicker.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onEvent: (MetroListPickerEvent -> unit) *
    items: (MetroListPickerItem array) *
    ?selectedId: (string) *
    [<Struct>] ?isOpen: (bool) *
    [<Struct>] ?mode: (MetroListPickerMode) *
    ?header: (string) *
    ?title: (string) *
    ?placeholder: (string) *
    [<Struct>] ?disabled: (bool) *
    [<Struct>] ?width: (Length) *
    ?accessibilityName: (string) *
    [<Struct>] ?animation: (MetroAnimation) ->
      Blob
