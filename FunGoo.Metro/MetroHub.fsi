namespace FunGoo.Metro

open System
open Goo

/// Descriptor for a horizontally arranged section inside a
/// <see cref="MetroHubCell"/>.
[<Struct; NoComparison>]
type MetroHubSection = {
  /// Stable unique identifier for the section.
  Id: string
  /// Display header rendered at the top of the section column.
  Header: string
  /// Explicit section width in logical pixels so adjacent sections peek in
  /// from the right edge.
  Width: float
}

/// Data-only input snapshot for <see cref="MetroHubCell"/>.
[<Struct; NoComparison>]
type MetroHubInput = {
  /// Large parallax title displayed above the horizontal section viewport.
  Title: string
  /// Ordered horizontal hub sections.
  Sections: MetroHubSection array
  /// Multiplier applied to horizontal scroll offset for header parallax motion
  /// (defaults to <c>0.35</c>).
  ParallaxFactor: float
  /// Horizontal gap between adjacent sections in logical pixels (defaults to
  /// <c>32.0</c>).
  SectionGap: float
  /// Optional accessible name for the hub region.
  AccessibilityName: string voption
}

/// Stateful Metro Hub (Panorama) layout cell with a paint-bound parallax
/// header and horizontally scrolling peeking sections. <c>MetroHub.create</c>
/// makes the cell. The type holds the surface that hosts use.
[<AbstractClass>]
type MetroHubCell =
  inherit Cell<MetroHubInput>

  /// Element handle attached to the horizontal scrolling viewport.
  abstract ScrollHandle: ElementHandle

  /// Runs one rebuild of this cell.
  member RebuildCell: unit -> unit

/// Construction and mounting helpers for <see cref="MetroHubCell"/>.
[<RequireQualifiedAccess>]
module MetroHub =

  /// Creates default <see cref="MetroHubInput"/> for <paramref name="title"/>
  /// and <paramref name="sections"/> with <c>0.35</c> parallax factor and
  /// <c>32.0</c> px section gap.
  val defaults: title: string * sections: MetroHubSection array -> MetroHubInput

  /// Creates a hub cell that renders each section body through
  /// <paramref name="renderSection"/>.
  /// The cell calls <paramref name="renderSection"/> inside its own
  /// <c>Build</c>. A callback that <paramref name="renderSection"/> creates
  /// belongs to this cell, so the owner rule rebuilds this cell and not the
  /// caller. Such a callback must rebuild the caller cell when it changes the
  /// state of the caller cell. The cell reads its input at each mount and at
  /// each build. A host that keeps the cell mounts it with the Goo call
  /// <c>Cell.Mount(key, input, fun () -> cell)</c>.
  val create: renderSection: (string -> Blob) -> MetroHubCell

/// Static form of the <see cref="MetroHubCell"/>. `mount` takes the data of a
/// common call as direct arguments and calls `MetroHub.create` in the module.
[<Sealed; AbstractClass>]
type MetroHub =
  /// Mounts a <see cref="MetroHubCell"/> under <paramref name="key"/>. The hub
  /// renders each section body through <paramref name="renderSection"/>. An
  /// optional argument that the host does not supply keeps the value of
  /// <c>MetroHub.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] renderSection: (string -> Blob) *
    title: string *
    sections: MetroHubSection array *
    [<Struct>] ?parallaxFactor: float *
    [<Struct>] ?sectionGap: float *
    ?accessibilityName: string ->
      Blob
