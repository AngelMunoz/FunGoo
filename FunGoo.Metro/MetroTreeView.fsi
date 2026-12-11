namespace FunGoo.Metro

open Goo

/// Descriptor for a hierarchical node in a <see cref="MetroTreeView"/>.
[<Struct; NoComparison>]
type MetroTreeNode = {
  /// Stable unique node identifier across all levels of the tree.
  Id: string
  /// Visible node label.
  Label: string
  /// Optional Material symbol icon name rendered before the label.
  IconName: string voption
  /// Child nodes nested beneath this node (empty array for leaf nodes).
  Children: MetroTreeNode array
  /// Disables selection and expansion of this node and its descendants when
  /// <c>true</c>.
  Disabled: bool
}

/// Selection mode for <see cref="MetroTreeView"/>.
[<Struct>]
type MetroTreeSelectionMode =
  /// At most one tree node may be selected at a time.
  | Single
  /// Zero or more tree nodes may be selected simultaneously.
  | Multiple

/// Data-only properties for mounting a Metro hierarchical tree view.
[<Struct; NoComparison>]
type MetroTreeViewProps = {
  /// Root-level tree nodes.
  Nodes: MetroTreeNode array
  /// Identifiers of currently selected nodes.
  SelectedIds: string array
  /// Identifiers of currently expanded branch nodes.
  ExpandedIds: string array
  /// Selection mode (<see cref="MetroTreeSelectionMode.Single"/> or
  /// <see cref="MetroTreeSelectionMode.Multiple"/>).
  Mode: MetroTreeSelectionMode
  /// Row height in logical pixels (defaults to <c>36.0</c>).
  RowHeight: float
  /// Per-level indentation in logical pixels (defaults to <c>20.0</c>).
  Indent: float
  /// Optional explicit control width.
  Width: Length voption
  /// Optional explicit control height.
  Height: Length voption
  /// Disables all interaction when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding <c>"Tree"</c>.
  AccessibilityName: string voption
  /// Motion override selecting the expand spec. <c>Default</c> keeps the
  /// built-in short slide with a fade.
  Animation: MetroAnimation
}

/// Normalized Metro tree input. <c>MetroTreeView.toData</c> maps the props
/// to this record: an invalid row height or indent selects the default, a
/// null array becomes empty, and <see cref="Multiple"/> reflects the mode.
/// This record replaces the former widget tree input type; it keeps
/// the same field shape with F# types.
[<Struct; NoComparison>]
type MetroTreeViewInput = {
  /// Root-level tree nodes.
  Nodes: MetroTreeNode array
  /// Identifiers of currently selected nodes.
  SelectedIds: string array
  /// Identifiers of currently expanded branch nodes.
  ExpandedIds: string array
  /// <c>true</c> when any number of rows select.
  Multiple: bool
  /// Row height in logical pixels.
  RowHeight: float
  /// Per-level indentation in logical pixels.
  Indent: float
  /// Optional explicit control width.
  Width: Length voption
  /// Optional explicit control height.
  Height: Length voption
  /// Disables all interaction when <c>true</c>.
  Disabled: bool
  /// Optional accessible name overriding <c>"Tree"</c>.
  AccessibilityName: string voption
}

/// User interaction emitted by a tree view.
[<Struct; NoComparison>]
type MetroTreeViewEvent =
  /// The selected node identifiers changed.
  | SelectionChanged of ids: string array
  /// A branch node requested expanding or collapsing.
  | ExpandedChanged of id: string * expanded: bool

/// Stateful Metro tree view cell with an animated expand surface.
/// <c>MetroTreeView.create</c> makes the cell. The type holds the surface
/// that hosts use.
[<AbstractClass>]
type MetroTreeViewCell =
  inherit Cell<MetroTreeViewProps>

  /// The tree of the current input: the animated surface wrapping the
  /// virtual tree rows. Read it only inside a build, where the Metro theme
  /// is readable.
  abstract View: Blob

  /// Gives one tree event of this cell to the host cell. The owner rule
  /// then rebuilds the host cell, so a host does not call <c>Rebuild</c> on
  /// itself in the event callback.
  member Raise:
    callback: (MetroTreeViewEvent -> unit) * value: MetroTreeViewEvent -> unit

/// Pure mappers and the cell constructor for Metro hierarchical tree views.
[<RequireQualifiedAccess>]
module MetroTreeView =

  /// Default row height (<c>36.0</c> logical pixels).
  val defaultRowHeightPx: float

  /// Default per-level indentation (<c>20.0</c> logical pixels).
  val defaultIndentPx: float

  /// Width of the start-edge accent indicator on selected rows (<c>3.0</c>
  /// px).
  val indicatorWidthPx: float

  /// Helper creating a leaf <see cref="MetroTreeNode"/> with no children.
  val leaf: id: string * label: string -> MetroTreeNode

  /// Helper creating a branch <see cref="MetroTreeNode"/> with
  /// <paramref name="children"/>.
  val branch:
    id: string * label: string * children: MetroTreeNode array -> MetroTreeNode

  /// Creates default <see cref="MetroTreeViewProps"/> for
  /// <paramref name="nodes"/> in single-selection mode.
  val defaults: nodes: MetroTreeNode array -> MetroTreeViewProps

  /// Purely maps <paramref name="props"/> to <see cref="MetroTreeViewInput"/>
  /// data fields without callbacks.
  val toData: props: MetroTreeViewProps -> MetroTreeViewInput

  /// Toggles <paramref name="id"/> in <paramref name="expandedIds"/>
  /// according to <paramref name="expanded"/>, returning a new array
  /// without mutating the input array.
  val applyExpanded:
    expandedIds: string array * id: string * expanded: bool -> string array

  /// Creates a tree view cell that raises its events to
  /// <paramref name="onEvent"/>. The cell gives each event to the host
  /// cell, so the owner rule rebuilds the host cell. A host that keeps the
  /// cell mounts it with <c>Cell.Mount</c> and a factory that returns the
  /// cell.
  /// When <c>ExpandedIds</c> changes, the cell plays a short vertical slide
  /// with a fade of the tree container surface, resolved from
  /// <c>Animation</c> through <c>MetroMotion.resolveSpec</c> with the
  /// built-in <c>MetroMotion.fast</c> spec.
  /// Each visible row also plays a once-per-identifier translate and fade
  /// entry through its row container, staggered by visible index and capped
  /// at index 12 with the same resolved spec.
  /// Selection-only changes and the first mount snap the container to rest
  /// with no container animation. Reduced motion snaps instantly with no
  /// animation.
  val create: onEvent: (MetroTreeViewEvent -> unit) -> MetroTreeViewCell

/// Static builder for a tree view. <c>mount</c> makes the
/// <see cref="MetroTreeViewProps"/> record from its parameters. Then
/// <c>mount</c> calls <c>Cell.Mount</c> with <c>MetroTreeView.create</c>.
[<Sealed; AbstractClass>]
type MetroTreeView =
  /// Mounts a tree view under <paramref name="key"/>. The tree raises its
  /// events to <paramref name="onEvent"/>. The host owns the selection and
  /// the expanded nodes, so update the data after each event and rebuild
  /// the owner cell.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroTreeView.defaults</c>.
  static member inline mount:
    [<InlineIfLambda>] onEvent: (MetroTreeViewEvent -> unit) *
    key: string *
    nodes: (MetroTreeNode array) *
    ?selectedIds: (string array) *
    ?expandedIds: (string array) *
    [<Struct>] ?mode: (MetroTreeSelectionMode) *
    [<Struct>] ?rowHeight: (float) *
    [<Struct>] ?width: (Length) *
    [<Struct>] ?height: (Length) *
    [<Struct>] ?disabled: (bool) *
    ?accessibilityName: (string) *
    [<Struct>] ?indent: (float) *
    [<Struct>] ?animation: (MetroAnimation) ->
      Blob
