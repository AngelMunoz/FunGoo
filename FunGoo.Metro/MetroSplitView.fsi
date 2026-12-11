namespace FunGoo.Metro

open System
open Goo

/// Presentation mode of the side pane in a <see cref="MetroSplitViewCell"/>.
[<Struct>]
type MetroSplitViewMode =
  /// Pane floats above the main content with a dim backdrop. Known limit: the
  /// slide takes its direction from the former widget theme direction. An
  /// ancestor container with <c>Direction = RightToLeft</c> moves the pane to
  /// the other edge, but the slide keeps its direction.
  | Overlay
  /// Pane sits inline beside the main content, pushing it when open.
  | Inline
  /// Pane stays visible at <c>CompactPaneLength</c> when closed and expands to
  /// <c>OpenPaneLength</c> when open. The pane shows the first
  /// <c>CompactPaneLength</c> pixels of the pane content and clips the rest.
  /// The host selects the content that fits a compact pane.
  | Compact

/// Logical inline edge where the split-view pane is placed. Automatically
/// flips in right-to-left layouts.
[<Struct>]
type MetroSplitViewPlacement =
  | Start
  | End

/// Data-only input of <see cref="MetroSplitViewCell"/>.
[<Struct; NoComparison>]
type MetroSplitViewInput = {
  /// Whether the pane is expanded/open.
  Open: bool
  /// Display mode of the pane.
  DisplayMode: MetroSplitViewMode
  /// Logical edge hosting the pane.
  PanePlacement: MetroSplitViewPlacement
  /// Expanded pane width in logical pixels (defaults to <c>280.0</c>).
  OpenPaneLength: float
  /// Collapsed pane width in <see cref="MetroSplitViewMode.Compact"/> mode
  /// (defaults to <c>48.0</c>).
  CompactPaneLength: float
  /// When <c>true</c>, clicking the backdrop or pressing Escape dismisses an
  /// open <see cref="MetroSplitViewMode.Overlay"/> pane.
  LightDismissOverlay: bool
  /// Optional accessible name for the navigation pane.
  AccessibilityName: string voption
  /// Motion override selecting the overlay spec. <c>Default</c> keeps the
  /// built-in 333 ms decelerate motion.
  Animation: MetroAnimation
}

/// Retained Metro split-view container supporting <c>Overlay</c>,
/// <c>Inline</c>, and <c>Compact</c> pane modes with logical RTL-aware
/// placement and <c>333 ms</c> Metro transitions.
[<AbstractClass>]
type MetroSplitViewCell =
  inherit Cell<MetroSplitViewInput>

  internal new: unit -> MetroSplitViewCell

  /// <c>true</c> while the overlay pane or its close animation is visible.
  abstract IsOverlayVisible: bool

  /// Handle attached to the pane container.
  abstract PaneHandle: ElementHandle

  /// Dismisses an open overlay pane through the host callback.
  abstract DismissOverlay: unit -> unit

/// Helpers for the Metro split view.
[<RequireQualifiedAccess>]
module MetroSplitView =

  /// Returns default split-view input in <see cref="MetroSplitViewMode.Overlay"/>
  /// mode placed at <see cref="MetroSplitViewPlacement.Start"/>.
  val defaults: isOpen: bool -> MetroSplitViewInput

  /// Creates a <see cref="MetroSplitViewCell"/> whose dismiss callbacks report
  /// to the host through <c>InvokeInputCallback</c>. The cell calls
  /// <paramref name="renderPane"/> and <paramref name="renderContent"/> inside
  /// its own <c>Build</c>. A Blob callback that either function creates
  /// belongs to this cell, so the owner rule rebuilds this cell and not the
  /// host. When such a callback changes the state of the host, it must also
  /// rebuild the host. The cell reads its input at each mount and at each
  /// build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create:
    onOpenChange: (bool -> unit) *
    renderPane: (unit -> Blob) *
    renderContent: (unit -> Blob) ->
      MetroSplitViewCell

/// Static form of the <see cref="MetroSplitViewCell"/>. `mount` takes the
/// data of a common call as direct arguments and calls `MetroSplitView.create`
/// in the module.
[<Sealed; AbstractClass>]
type MetroSplitView =
  /// Mounts a <see cref="MetroSplitViewCell"/> under <paramref name="key"/>.
  /// The cell calls <paramref name="renderPane"/> and
  /// <paramref name="renderContent"/> inside its own <c>Build</c>. An
  /// optional argument that the host does not supply keeps the value of
  /// <c>MetroSplitView.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onOpenChange: (bool -> unit) *
    [<InlineIfLambda>] renderPane: (unit -> Blob) *
    [<InlineIfLambda>] renderContent: (unit -> Blob) *
    isOpen: bool *
    [<Struct>] ?displayMode: MetroSplitViewMode *
    [<Struct>] ?panePlacement: MetroSplitViewPlacement *
    [<Struct>] ?openPaneLength: float *
    [<Struct>] ?compactPaneLength: float *
    [<Struct>] ?lightDismissOverlay: bool *
    ?accessibilityName: string *
    [<Struct>] ?animation: MetroAnimation ->
      Blob
