namespace FunGoo.Metro

open System
open Goo

/// Descriptor for a single section tab in a <see cref="MetroPivotCell"/>.
[<Struct; NoComparison>]
type MetroPivotItem = {
  /// Stable unique identifier for the pivot item.
  Id: string
  /// Display header text rendered in the horizontal pivot strip.
  Header: string
}

/// Data-only input snapshot for <see cref="MetroPivotCell"/>.
[<Struct; NoComparison>]
type MetroPivotInput = {
  /// Optional uppercase application or view title rendered above the headers.
  Title: string voption
  /// Ordered pivot items displayed in the header strip.
  Items: MetroPivotItem array
  /// Identifier of the currently active pivot item.
  SelectedId: string
  /// Wraps keyboard and swipe navigation across ends when <c>true</c>;
  /// clamps at the first and last items when <c>false</c>.
  Loop: bool
  /// Optional accessible name for the pivot tab list.
  AccessibilityName: string voption
  /// Motion override selecting the transition spec. <c>Default</c> keeps the
  /// built-in 250 ms decelerate motion.
  Animation: MetroAnimation
}

/// Stateful Metro Pivot navigation cell with peeking light-weight headers,
/// horizontal header panning without a visible scrollbar, keyboard and
/// pointer-swipe navigation, and animated content transitions.
/// <c>MetroPivot.create</c> makes the cell. The type holds the surface that hosts use.
[<AbstractClass>]
type MetroPivotCell =
  inherit Cell<MetroPivotInput>

  /// Handle of the horizontally scrollable header strip. A host reads or
  /// scrolls it.
  abstract HeaderScrollHandle: ElementHandle

  /// Active transition rendering path (<see cref="MetroTiltMode.Perspective3D"/>
  /// when the perspective shader is available; otherwise
  /// <see cref="MetroTiltMode.Fallback2D"/>).
  abstract Mode: MetroTiltMode

  /// <c>true</c> while a 3D <see cref="ShaderEffect"/> is currently attached
  /// to the content panel.
  abstract IsShaderAttached: bool

  /// The tree of the current input: the title, the horizontal header strip,
  /// and the active content panel under key <c>"pivot-content"</c>. While a
  /// 3D turnstile runs, the content panel carries the <see cref="ShaderEffect"/>.
  /// Read it only inside a build, where the Metro theme is readable.
  abstract View: Blob

  /// Gives one selection of this cell to the host cell, as a Goo.Widgets
  /// control does. The owner rule then rebuilds the host cell, so a host
  /// does not call <c>Rebuild</c> on itself in the selection callback.
  member Raise: callback: (string -> unit) * value: string -> unit

/// Construction and mounting helpers for <see cref="MetroPivotCell"/>.
[<RequireQualifiedAccess>]
module MetroPivot =

  /// Creates default <see cref="MetroPivotInput"/> for
  /// <paramref name="items"/> and <paramref name="selectedId"/> with circular
  /// looping enabled.
  val defaults:
    items: MetroPivotItem array * selectedId: string -> MetroPivotInput

  /// Creates a pivot cell. The cell gives each navigation to
  /// <paramref name="onSelect"/>, and the owner rule then rebuilds the host
  /// cell. It builds the active panel through <paramref name="renderContent"/>.
  /// Inactive tab content unmounts on switch, so any <c>Cell.Mount</c> factory
  /// inside <paramref name="renderContent"/> must return a fresh <c>Cell</c>.
  /// The cell calls <paramref name="renderContent"/> inside its own
  /// <c>Build</c>. A callback that <paramref name="renderContent"/> creates
  /// belongs to this cell, so the owner rule rebuilds this cell and not the
  /// caller. Such a callback must rebuild the caller cell when it changes the
  /// state of the caller cell. The selection transition runs the 3D turnstile
  /// through the embedded perspective shader when available, or the 2D slide
  /// when the shader is absent or reduced motion is active. The cell reads
  /// its input at each mount and at each build. A host that keeps the cell
  /// mounts it with the Goo call
  /// <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create:
    onSelect: (string -> unit) * renderContent: (string -> Blob) ->
      MetroPivotCell

/// Static form of the <see cref="MetroPivotCell"/>. `mount` takes the data of
/// a common call as direct arguments and calls `MetroPivot.create` in the
/// module. An optional argument that the host does not supply keeps the value
/// of <c>MetroPivot.defaults</c>.
[<Sealed; AbstractClass>]
type MetroPivot =
  /// Mounts a <see cref="MetroPivotCell"/> under <paramref name="key"/>. The
  /// cell gives each navigation to <paramref name="onSelect"/> and builds the
  /// active panel through <paramref name="renderContent"/>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onSelect: (string -> unit) *
    [<InlineIfLambda>] renderContent: (string -> Blob) *
    items: MetroPivotItem array *
    selectedId: string *
    ?title: string *
    [<Struct>] ?loop: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob
