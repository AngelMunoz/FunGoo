namespace FunGoo.Metro

open Goo

type MetroRovingFocus = {
  Ids: string array
  ActiveId: string voption
  Orientation: AccessibilityOrientation
  Columns: int
  Wrap: bool
  RightToLeft: bool
  IsDisabled: string -> bool
  OnMove: string -> unit
}

module MetroRovingFocus =

  let tabStop(focus: MetroRovingFocus, id: string) : bool =
    let ids = if isNull focus.Ids then Array.empty else focus.Ids

    let firstEnabled =
      ids
      |> Array.tryFind(fun candidate -> not(focus.IsDisabled candidate))
      |> Option.toValueOption

    let stop =
      focus.ActiveId
      |> ValueOption.filter(fun active ->
        Array.contains active ids && not(focus.IsDisabled active))
      |> ValueOption.orElse firstEnabled

    stop
    |> ValueOption.map(fun candidate -> candidate = id)
    |> ValueOption.defaultValue false

  let handle(focus: MetroRovingFocus, event: KeyEvent) : bool =
    let ids = if isNull focus.Ids then Array.empty else focus.Ids

    let stepFor(key: Key) : int =
      let columns = max 1 focus.Columns

      let horizontal = focus.Orientation <> AccessibilityOrientation.Vertical
      let vertical = focus.Orientation <> AccessibilityOrientation.Horizontal

      if horizontal && key = Key.Left then
        if focus.RightToLeft then 1 else -1
      elif horizontal && key = Key.Right then
        if focus.RightToLeft then -1 else 1
      elif vertical && key = Key.Up then
        -columns
      elif vertical && key = Key.Down then
        columns
      else
        0

    let currentIndex =
      focus.ActiveId
      |> ValueOption.bind(fun active ->
        ids
        |> Array.tryFindIndex(fun candidate -> candidate = active)
        |> Option.toValueOption)
      |> ValueOption.defaultValue -1

    let startIndex, step =
      match event.Key with
      | Key.Home -> -1, 1
      | Key.End -> ids.Length, -1
      | key -> currentIndex, stepFor key

    let nextIndex =
      if step = 0 || ids.Length = 0 then
        -1
      else
        let mutable index = startIndex
        let mutable found = -1
        let mutable attempt = 0

        while attempt < ids.Length && found < 0 do
          index <- index + step

          let candidate =
            if focus.Wrap then
              ((index % ids.Length) + ids.Length) % ids.Length
            else
              index

          if candidate < 0 || candidate >= ids.Length then
            attempt <- ids.Length
          else if not(focus.IsDisabled ids[candidate]) then
            found <- candidate

          attempt <- attempt + 1

        found

    if nextIndex < 0 then
      false
    else
      event.PreventDefault()
      event.StopPropagation()
      focus.OnMove(ids[nextIndex])
      true
