namespace FunGoo.Metro

open System
open Goo

/// Descriptor for one item in a <see cref="MetroFlipViewCell"/>.
[<Struct; NoComparison>]
type MetroFlipViewItem = {
  /// Stable unique identifier for the item.
  Id: string
  /// Accessible name announced for the item, for example a short title.
  AccessibilityName: string
}

/// Data-only input snapshot for <see cref="MetroFlipViewCell"/>.
[<Struct; NoComparison>]
type MetroFlipViewInput = {
  /// Ordered items shown one at a time.
  Items: MetroFlipViewItem array
  /// Identifier of the active item. An unknown identifier activates the first
  /// item.
  SelectedId: string
  /// Shows the previous and next edge buttons when the view holds two or more
  /// items.
  ShowNavigation: bool
  /// Shows the bottom indicator dots when the view holds two or more items.
  ShowIndicators: bool
  /// Optional accessible name of the flip view.
  AccessibilityName: string voption
  /// Motion override selecting the slide spec. <c>Default</c> keeps the
  /// built-in 333 ms decelerate motion.
  Animation: MetroAnimation
}

/// Events raised by a flip view tree.
[<Struct; NoComparison>]
type MetroFlipViewEvent =
  /// Requests a move to the item at the zero-based <paramref name="index"/>.
  | Navigate of index: int
  /// A pointer went down on the content area.
  | PointerDown of pointer: PointerEvent
  /// A pointer moved over the content area.
  | PointerMoved of pointer: PointerEvent
  /// A pointer went up over the content area.
  | PointerUp of pointer: PointerEvent
  /// The platform canceled the pointer gesture on the content area.
  | PointerCanceled of pointer: PointerEvent

/// Stateful Metro FlipView cell. The FlipView shows one item at a time with a
/// sliding transition, edge navigation buttons, indicator dots, a horizontal
/// swipe, and keyboard navigation. Only the active item mounts, plus the
/// outgoing item while a slide runs, so a <c>Cell.Mount</c> factory inside
/// <c>renderItem</c> must return a fresh <c>Cell</c>.
/// <c>MetroFlipView.create</c> makes the cell. The type holds the surface that
/// hosts use.
[<AbstractClass>]
type MetroFlipViewCell =
  inherit Cell<MetroFlipViewInput>

  /// Identifier of the item that slides out. <c>ValueNone</c> when no slide
  /// runs.
  abstract OutgoingId: string voption

  /// <c>true</c> from the start of a slide until its timer completes.
  abstract IsSliding: bool

  /// Handle of the content viewport. A host reads its size.
  abstract ViewportHandle: ElementHandle

  /// Builds the flip view tree for the current input of the cell. Call it
  /// inside a <c>Cell.Build</c>, because it reads the active Metro
  /// theme.
  abstract View: Blob

  /// Event handler of the view tree. A navigation request goes to the host.
  abstract Handle: event: MetroFlipViewEvent -> unit

  /// Gives one navigation request of this cell to the host cell, as a
  /// Goo.Widgets control does. The owner rule then rebuilds the host cell, so
  /// a host does not call <c>Rebuild</c> on itself in the selection callback.
  member Raise: callback: (string -> unit) * value: string -> unit

/// Metro FlipView construction helpers.
[<RequireQualifiedAccess>]
module MetroFlipView =

  /// Creates <see cref="MetroFlipViewInput"/> for <paramref name="items"/> and
  /// <paramref name="selectedId"/> with navigation buttons and indicator dots.
  val defaults:
    items: MetroFlipViewItem array * selectedId: string -> MetroFlipViewInput

  /// Returns the index of the item with identifier <paramref
  /// name="selectedId"/>
  /// in <paramref name="items"/>. Returns <c>0</c> for an unknown identifier
  /// and
  /// <c>-1</c> when there are no items.
  val indexOf: items: MetroFlipViewItem array * selectedId: string -> int

  /// Horizontal pointer travel in logical pixels that starts a flip.
  val swipeThresholdPx: float

  /// Creates a flip view cell. Each navigation request goes to
  /// <paramref name="onSelect"/>, and the owner rule then rebuilds the host
  /// cell. <paramref name="renderItem"/> builds the content of one item.
  /// The cell calls <paramref name="renderItem"/> inside its own
  /// <c>Build</c>. A callback that <paramref name="renderItem"/> creates
  /// belongs to this cell, so the owner rule rebuilds this cell and not the
  /// caller. Such a callback must rebuild the caller cell when it changes the
  /// state of the caller cell.
  val create:
    onSelect: (string -> unit) * renderItem: (string -> Blob) ->
      MetroFlipViewCell

/// Static builder for a flip view. <c>mount</c> makes the
/// <see cref="MetroFlipViewInput"/> record from its parameters. Then
/// <c>mount</c> calls
/// <c>Cell.Mount</c> with <c>MetroFlipView.create</c>.
[<Sealed; AbstractClass>]
type MetroFlipView =
  /// Mounts a flip view under <paramref name="key"/>.
  /// Each navigation request goes to <paramref name="onSelect"/>. <paramref
  /// name="renderItem"/> builds the content of one item.
  /// A parameter that the host does not set keeps the value of
  /// <c>MetroFlipView.defaults</c>.
  static member inline mount:
    key: string *
    [<InlineIfLambda>] onSelect: (string -> unit) *
    [<InlineIfLambda>] renderItem: (string -> Blob) *
    items: (MetroFlipViewItem array) *
    ?selectedId: (string) *
    [<Struct>] ?showNavigation: (bool) *
    [<Struct>] ?showIndicators: (bool) *
    ?accessibilityName: (string) *
    [<Struct>] ?animation: (MetroAnimation) ->
      Blob
