namespace FunGoo

module VirtualList =

  open System
  open Goo

  let inline list
    (count: int)
    (itemExtent: float)
    ([<InlineIfLambda>] renderItem: int -> Blob)
    : Blob =
    Virtual.List(count, itemExtent, Func<int, Blob>(renderItem)) :> Blob

  let inline listWithAxis
    (count: int)
    (itemExtent: float)
    ([<InlineIfLambda>] renderItem: int -> Blob)
    (axis: LayoutAxis)
    : Blob =
    Virtual.List(count, itemExtent, Func<int, Blob>(renderItem), axis) :> Blob

  let inline listVariable
    (count: int)
    (itemExtent: int -> float)
    ([<InlineIfLambda>] renderItem: int -> Blob)
    : Blob =
    Virtual.List(
      count,
      Func<int, float>(itemExtent),
      Func<int, Blob>(renderItem)
    )
    :> Blob

  let inline listVariableWithAxis
    (count: int)
    (itemExtent: int -> float)
    ([<InlineIfLambda>] renderItem: int -> Blob)
    (axis: LayoutAxis)
    : Blob =
    Virtual.List(
      count,
      Func<int, float>(itemExtent),
      Func<int, Blob>(renderItem),
      axis
    )
    :> Blob
