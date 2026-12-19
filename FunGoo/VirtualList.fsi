namespace FunGoo

/// F#-friendly wrappers around Goo.Virtual.List. Goo takes System.Func
/// delegates and has two overloads, so plain F# lambdas do not resolve.
/// These helpers accept F# functions and forward the scroll axis.
module VirtualList =

  /// Creates a fixed-extent virtualized list that scrolls vertically.
  val inline list:
    count: int ->
    itemExtent: float ->
    [<InlineIfLambda>] renderItem: (int -> Goo.Blob) ->
      Goo.Blob

  /// Creates a fixed-extent virtualized list on the given scroll axis.
  val inline listWithAxis:
    count: int ->
    itemExtent: float ->
    [<InlineIfLambda>] renderItem: (int -> Goo.Blob) ->
    axis: Goo.LayoutAxis ->
      Goo.Blob

  /// Creates a variable-extent virtualized list that scrolls vertically.
  val inline listVariable:
    count: int ->
    itemExtent: (int -> float) ->
    [<InlineIfLambda>] renderItem: (int -> Goo.Blob) ->
      Goo.Blob

  /// Creates a variable-extent virtualized list on the given scroll axis.
  val inline listVariableWithAxis:
    count: int ->
    itemExtent: (int -> float) ->
    [<InlineIfLambda>] renderItem: (int -> Goo.Blob) ->
    axis: Goo.LayoutAxis ->
      Goo.Blob
