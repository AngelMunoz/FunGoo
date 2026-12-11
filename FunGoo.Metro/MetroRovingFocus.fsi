namespace FunGoo.Metro

open Goo

/// One Tab stop with disabled-aware arrow, Home and End navigation among a
/// list of item identifiers (decision D22). This is the Metro-internal
/// replacement for the roving-focus contract the former widget controls used:
/// a stable id list, one active id, a single Tab stop on the active item,
/// arrow and Home/End movement, a right-to-left flag, and a callback that
/// receives the next id after a handled navigation key. Later Metro
/// families reuse the same helper: the breadcrumb row and the menus
/// (horizontal and vertical lists), the calendar grid (columns above one),
/// and the list and tree views (a vertical active item).
type internal MetroRovingFocus = {
  /// Stable item identifiers in navigation order. An empty list has no
  /// navigation targets and no Tab stop.
  Ids: string array
  /// Current keyboard-active identifier. <c>ValueNone</c>, an identifier
  /// that is not in <see cref="Ids"/>, or a disabled identifier makes the
  /// first enabled identifier the Tab stop.
  ActiveId: string voption
  /// Layout direction that selects the arrow keys: horizontal layout uses
  /// Left and Right, vertical layout uses Up and Down. Home and End work in
  /// both layouts.
  Orientation: AccessibilityOrientation
  /// Number of columns for vertical movement in a grid layout. Values
  /// below one count as one.
  Columns: int
  /// Wraps navigation at either end of the list.
  Wrap: bool
  /// Reverses horizontal arrow movement for right-to-left layout.
  RightToLeft: bool
  /// Tests whether an identifier must be skipped during navigation.
  IsDisabled: string -> bool
  /// Receives the next enabled identifier after a handled navigation key.
  OnMove: string -> unit
}

/// Roving-focus decisions over a <see cref="MetroRovingFocus"/>.
module internal MetroRovingFocus =

  /// <c>true</c> when <paramref name="id"/> carries the single Tab stop:
  /// the active identifier when it is enabled, otherwise the first enabled
  /// identifier. No identifier carries the stop when every item is
  /// disabled.
  val tabStop: focus: MetroRovingFocus * id: string -> bool

  /// Handles one key event as roving navigation from the active
  /// identifier. When an enabled target exists, the event is prevented and
  /// stopped, <c>OnMove</c> receives the target identifier, and the result
  /// is <c>true</c>. Otherwise the result is <c>false</c> and the event is
  /// left untouched.
  val handle: focus: MetroRovingFocus * event: KeyEvent -> bool
