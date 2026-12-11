namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open FunGoo.Children
open FunGoo.Setters

[<Struct; NoComparison>]
type MetroTreeNode = {
  Id: string
  Label: string
  IconName: string voption
  Children: MetroTreeNode array
  Disabled: bool
}

[<Struct>]
type MetroTreeSelectionMode =
  | Single
  | Multiple

[<Struct; NoComparison>]
type MetroTreeViewProps = {
  Nodes: MetroTreeNode array
  SelectedIds: string array
  ExpandedIds: string array
  Mode: MetroTreeSelectionMode
  RowHeight: float
  Indent: float
  Width: Length voption
  Height: Length voption
  Disabled: bool
  AccessibilityName: string voption
  Animation: MetroAnimation
}

[<Struct; NoComparison>]
type MetroTreeViewInput = {
  Nodes: MetroTreeNode array
  SelectedIds: string array
  ExpandedIds: string array
  Multiple: bool
  RowHeight: float
  Indent: float
  Width: Length voption
  Height: Length voption
  Disabled: bool
  AccessibilityName: string voption
}

[<Struct; NoComparison>]
type MetroTreeViewEvent =
  | SelectionChanged of ids: string array
  | ExpandedChanged of id: string * expanded: bool

[<Struct>]
type TreeEntry = {
  Key: string
  Node: MetroTreeNode
  ParentId: string voption
  Depth: int
  IsBranch: bool
  Expanded: bool
  Selected: bool
  Disabled: bool
  PositionInSet: int
  SizeOfSet: int
}

module TreeConverters =

  let floatConverter =
    MotionConverter<float>(
      1,
      (fun value arr -> arr[0] <- value),
      fun arr -> arr[0]
    )

  let pointConverter =
    MotionConverter<Point>(
      2,
      (fun p arr ->
        arr[0] <- p.X
        arr[1] <- p.Y),
      fun arr -> Point(X = arr[0], Y = arr[1])
    )

/// Stateful Metro tree view cell. `MetroTreeView.create` makes the cell.
[<AbstractClass>]
type MetroTreeViewCell() =
  inherit Cell<MetroTreeViewProps>()

  abstract View: Blob

  member val HostCallback: Callback<MetroTreeViewEvent> voption =
    ValueNone with get, set

  member this.Raise
    (callback: MetroTreeViewEvent -> unit, value: MetroTreeViewEvent)
    =
    match this.HostCallback with
    | ValueSome hostCallback -> hostCallback.Invoke(value)
    | ValueNone -> callback(value)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), TreeConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), TreeConverters.pointConverter)

type TreeState = {
  Handles: Dictionary<string, ElementHandle>
  RootHandle: ElementHandle
  ViewportHandle: ElementHandle
  mutable Raise: MetroTreeViewEvent -> unit
  mutable Multiple: bool
  mutable Disabled: bool
  mutable Animation: MetroAnimation
  mutable SelectedIds: string array
  mutable PreviousSelectedIds: string array
  mutable ExpandedIds: string array
  mutable Entries: TreeEntry array
  mutable Parents: Dictionary<string, string voption>
  mutable PreviousParents: Dictionary<string, string voption>
  mutable EnabledIds: string array
  mutable EnabledSet: HashSet<string>
  mutable LabelById: Dictionary<string, string>
  mutable ActiveId: string voption
  mutable AnchorId: string voption
  mutable RequestedSelection: string voption
  mutable RightToLeft: bool
  mutable PointerModifiers: KeyModifiers
  mutable PointerFromChild: bool
  mutable PointerFocus: bool
  mutable TypeAheadPrefix: string
  mutable TypeAheadTick: int64
  mutable LastExpanded: string array voption
  mutable LastReducedMotion: bool
  mutable ScopedReducedMotion: bool
  mutable EntryReduced: bool
  mutable Translate: Anim<Point>
  mutable Opacity: Anim<float>
  EntryTranslates: Dictionary<string, Anim<Point>>
  EntryOpacities: Dictionary<string, Anim<float>>
  PlayedIds: HashSet<string>
  EntryIndex: Dictionary<string, int>
  mutable Owner: MetroTreeViewCell voption
}

module TreeViewInternals =

  let zeroRadius = Length.Px 0.0
  let defaultHeightPx: float = 280.0
  let expanderMaxPx: float = 36.0

  let labelOfNode(node: MetroTreeNode) : string =
    if String.IsNullOrEmpty node.Label then
      if isNull node.Id then "" else node.Id
    else
      node.Label

  [<Struct>]
  type TreeWalk = {
    Node: MetroTreeNode
    ParentId: string voption
    Depth: int
    Visible: bool
    Disabled: bool
    PositionInSet: int
    SizeOfSet: int
  }

  // Flattens the visible rows in depth-first order. A row is visible when
  // every branch above it is expanded. Every node, visible or hidden, must
  // have a nonempty unique identifier. Disabled state inherits from every
  // ancestor and from the whole-tree disabled flag.
  let entriesOf
    (input: MetroTreeViewInput)
    : struct (TreeEntry array * Dictionary<string, string voption>) =
    let expanded = HashSet<string>(input.ExpandedIds, StringComparer.Ordinal)

    let selected = HashSet<string>(input.SelectedIds, StringComparer.Ordinal)

    let seen = HashSet<string>(StringComparer.Ordinal)
    let parents = Dictionary<string, string voption>(StringComparer.Ordinal)
    let entries = ResizeArray<TreeEntry>()
    let stack = Stack<TreeWalk>()

    let pushChildren(walk: TreeWalk, children: MetroTreeNode array) : unit =
      for index = children.Length - 1 downto 0 do
        stack.Push(
          {
            Node = children[index]
            ParentId = ValueSome walk.Node.Id
            Depth = walk.Depth + 1
            Visible = walk.Visible
            Disabled = walk.Disabled
            PositionInSet = index
            SizeOfSet = children.Length
          }
        )

    let roots = if isNull input.Nodes then Array.empty else input.Nodes

    for index = roots.Length - 1 downto 0 do
      stack.Push(
        {
          Node = roots[index]
          ParentId = ValueNone
          Depth = 0
          Visible = true
          Disabled = input.Disabled
          PositionInSet = index
          SizeOfSet = roots.Length
        }
      )

    while stack.Count > 0 do
      let walk = stack.Pop()
      let node = walk.Node

      if String.IsNullOrEmpty node.Id || not(seen.Add node.Id) then
        raise(ArgumentException("Tree node IDs must be nonempty and unique."))

      parents[node.Id] <- walk.ParentId

      let disabled = walk.Disabled || node.Disabled

      let children = if isNull node.Children then Array.empty else node.Children

      let isBranch = children.Length > 0
      let isExpanded = isBranch && expanded.Contains node.Id

      if walk.Visible then
        entries.Add(
          {
            Key = node.Id
            Node = node
            ParentId = walk.ParentId
            Depth = walk.Depth
            IsBranch = isBranch
            Expanded = isExpanded
            Selected = selected.Contains node.Id
            Disabled = disabled
            PositionInSet = walk.PositionInSet
            SizeOfSet = walk.SizeOfSet
          }
        )

      pushChildren(
        {
          walk with
              Disabled = disabled
              Visible = walk.Visible && isExpanded
        },
        children
      )

    struct (entries.ToArray(), parents)

[<RequireQualifiedAccess>]
module MetroTreeView =

  let defaultRowHeightPx: float = 36.0
  let defaultIndentPx: float = 20.0
  let indicatorWidthPx: float = 3.0
  let slideOffsetPx: float = 12.0

  [<Literal>]
  let maxEntryStaggerIndex = 12

  let leaf(id: string, label: string) : MetroTreeNode = {
    Id = id
    Label = label
    IconName = ValueNone
    Children = Array.empty
    Disabled = false
  }

  let branch
    (id: string, label: string, children: MetroTreeNode array)
    : MetroTreeNode = {
    Id = id
    Label = label
    IconName = ValueNone
    Children = (if isNull children then Array.empty else children)
    Disabled = false
  }

  let defaults(nodes: MetroTreeNode array) : MetroTreeViewProps = {
    Nodes = nodes
    SelectedIds = Array.empty
    ExpandedIds = Array.empty
    Mode = MetroTreeSelectionMode.Single
    RowHeight = defaultRowHeightPx
    Indent = defaultIndentPx
    Width = ValueNone
    Height = ValueNone
    Disabled = false
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let toData(props: MetroTreeViewProps) : MetroTreeViewInput = {
    Nodes = (if isNull props.Nodes then Array.empty else props.Nodes)
    SelectedIds =
      (if isNull props.SelectedIds then
         Array.empty
       else
         props.SelectedIds)
    ExpandedIds =
      (if isNull props.ExpandedIds then
         Array.empty
       else
         props.ExpandedIds)
    Multiple = (props.Mode = MetroTreeSelectionMode.Multiple)
    RowHeight =
      (if Double.IsFinite props.RowHeight && props.RowHeight > 0.0 then
         props.RowHeight
       else
         defaultRowHeightPx)
    Indent =
      (if Double.IsFinite props.Indent && props.Indent >= 0.0 then
         props.Indent
       else
         defaultIndentPx)
    Width = props.Width
    Height = props.Height
    Disabled = props.Disabled
    AccessibilityName = props.AccessibilityName
  }

  let applyExpanded
    (expandedIds: string array, id: string, expanded: bool)
    : string array =
    let current = if isNull expandedIds then Array.empty else expandedIds

    let contains =
      let mutable found = false
      let mutable i = 0

      while i < current.Length && not found do
        found <- current[i] = id
        i <- i + 1

      found

    if expanded then
      if contains then current else Array.append current [| id |]
    elif not contains then
      current
    else
      current |> Array.filter(fun existing -> existing <> id)

  let handleFor(state: TreeState, id: string) : ElementHandle =
    match state.Handles.TryGetValue id with
    | true, handle -> handle
    | false, _ ->
      let handle = ElementHandle()
      state.Handles[id] <- handle
      handle

  let activate(state: TreeState, id: string) : unit =
    if state.EnabledSet.Contains id then
      state.ActiveId <- ValueSome id
      state.RootHandle.Focus() |> ignore

      state.RootHandle.SetFocusTarget(handleFor(state, id)) |> ignore

      let handle = handleFor(state, id)

      if handle.IsMounted then
        handle.ScrollIntoView() |> ignore
      else
        state.ViewportHandle.ScrollToItem(id, ScrollAlignment.Start, true)
        |> ignore

  let revealActive(state: TreeState) : unit =
    state.ActiveId
    |> ValueOption.iter(fun id ->
      if state.EnabledSet.Contains id then
        let handle = handleFor(state, id)

        if handle.IsMounted then
          handle.ScrollIntoView() |> ignore
        else
          state.ViewportHandle.ScrollToItem(id, ScrollAlignment.Start, true)
          |> ignore)

  let entryOf(state: TreeState, id: string) : TreeEntry voption =
    state.Entries
    |> Array.tryFind(fun entry -> entry.Key = id)
    |> Option.toValueOption

  let expand(state: TreeState, id: string, expanded: bool) : unit =
    if state.EnabledSet.Contains id then
      activate(state, id)
      state.Raise(MetroTreeViewEvent.ExpandedChanged(id, expanded))

  let select(state: TreeState, id: string, toggle: bool, extend: bool) : unit =
    if state.EnabledSet.Contains id then
      let previousActive = state.ActiveId
      activate(state, id)
      state.RequestedSelection <- ValueSome id

      let values = HashSet<string>(StringComparer.Ordinal)

      if state.Multiple && toggle then
        values.UnionWith(state.SelectedIds)

      if state.Multiple && extend then
        let anchorId =
          state.AnchorId
          |> ValueOption.filter(fun anchor -> state.EnabledSet.Contains anchor)
          |> ValueOption.orElse previousActive

        let anchorIndex =
          anchorId
          |> ValueOption.bind(fun anchor ->
            state.EnabledIds
            |> Array.tryFindIndex(fun candidate -> candidate = anchor)
            |> Option.toValueOption)
          |> ValueOption.defaultValue 0

        let targetIndex =
          state.EnabledIds |> Array.findIndex(fun candidate -> candidate = id)

        let lo = min anchorIndex targetIndex
        let hi = max anchorIndex targetIndex

        for index in lo..hi do
          values.Add(state.EnabledIds[index]) |> ignore
      else
        if not(values.Add id) then
          values.Remove(id) |> ignore

        state.AnchorId <- ValueSome id

      let ordered =
        state.EnabledIds
        |> Array.filter(fun candidate -> values.Contains candidate)

      state.Raise(MetroTreeViewEvent.SelectionChanged ordered)

  let resetTypeAhead(state: TreeState) : unit =
    state.TypeAheadPrefix <- ""
    state.TypeAheadTick <- 0L

  let keyText(ev: KeyEvent) : string =
    let key = ev.Key
    let code = int key

    if code >= int Key.A && code <= int Key.Z then
      string(char(int 'a' + code - int Key.A))
    elif code >= int Key.Number0 && code <= int Key.Number9 then
      let digits = "0123456789"
      let symbols = ")!@#$%^&*("

      string(
        if ev.Modifiers.HasShift then
          symbols[code - int Key.Number0]
        else
          digits[code - int Key.Number0]
      )
    else
      match key with
      | Key.Space -> " "
      | Key.Apostrophe -> (if ev.Modifiers.HasShift then "\"" else "'")
      | Key.Comma -> (if ev.Modifiers.HasShift then "<" else ",")
      | Key.Minus -> (if ev.Modifiers.HasShift then "_" else "-")
      | Key.Period -> (if ev.Modifiers.HasShift then ">" else ".")
      | Key.Slash -> (if ev.Modifiers.HasShift then "?" else "/")
      | Key.Semicolon -> (if ev.Modifiers.HasShift then ":" else ";")
      | Key.Equal -> (if ev.Modifiers.HasShift then "+" else "=")
      | Key.LeftBracket -> (if ev.Modifiers.HasShift then "{" else "[")
      | Key.BackSlash -> (if ev.Modifiers.HasShift then "|" else "\\")
      | Key.RightBracket -> (if ev.Modifiers.HasShift then "}" else "]")
      | Key.GraveAccent -> (if ev.Modifiers.HasShift then "~" else "`")
      | _ -> ""

  let typeAheadHandle(state: TreeState, ev: KeyEvent) : bool =
    if
      ev.IsComposing
      || ev.Modifiers.HasCtrl
      || ev.Modifiers.HasAlt
      || ev.Modifiers.HasSuper
    then
      false
    else
      let now = Environment.TickCount64

      if now - state.TypeAheadTick > 700L then
        state.TypeAheadPrefix <- ""

      if ev.Key = Key.Space && state.TypeAheadPrefix.Length = 0 then
        false
      else
        let text = keyText ev

        if text.Length = 0 then
          resetTypeAhead state
          false
        else
          state.TypeAheadTick <- now

          let cycling = state.TypeAheadPrefix = text

          state.TypeAheadPrefix <-
            if cycling then text else state.TypeAheadPrefix + text

          let ids = state.EnabledIds

          if ids.Length = 0 then
            false
          else
            let activeIndex =
              state.ActiveId
              |> ValueOption.bind(fun active ->
                ids
                |> Array.tryFindIndex(fun candidate -> candidate = active)
                |> Option.toValueOption)
              |> ValueOption.defaultValue -1

            let start =
              if state.TypeAheadPrefix.Length = 1 then
                activeIndex + 1
              else
                max 0 activeIndex

            let mutable found: string voption = ValueNone
            let mutable offset = 0

            while offset < ids.Length && found.IsNone do
              let candidate = ids[(start + offset) % ids.Length]

              let label =
                match state.LabelById.TryGetValue candidate with
                | true, value -> value
                | false, _ -> candidate

              if
                label.StartsWith(
                  state.TypeAheadPrefix,
                  StringComparison.OrdinalIgnoreCase
                )
              then
                found <- ValueSome candidate

              offset <- offset + 1

            match found with
            | ValueSome id ->
              ev.PreventDefault()
              ev.StopPropagation()
              activate(state, id)
              true
            | ValueNone -> false

  let rootKeyDown(state: TreeState, ev: KeyEvent) : bool =
    match state.ActiveId with
    | ValueNone -> false
    | ValueSome active ->
      let primary = ev.Modifiers.HasPrimary
      let shift = ev.Modifiers.HasShift

      if primary && ev.Key = Key.A && state.Multiple then
        state.Raise(MetroTreeViewEvent.SelectionChanged state.EnabledIds)
        ev.PreventDefault()
        ev.StopPropagation()
        true
      elif typeAheadHandle(state, ev) then
        true
      elif
        ev.Key = Key.Up
        || ev.Key = Key.Down
        || ev.Key = Key.Home
        || ev.Key = Key.End
      then
        let roving: MetroRovingFocus = {
          Ids = state.EnabledIds
          ActiveId = ValueSome active
          Orientation = AccessibilityOrientation.Vertical
          Columns = 1
          Wrap = false
          RightToLeft = state.RightToLeft
          IsDisabled =
            (fun candidate -> not(state.EnabledSet.Contains candidate))
          OnMove =
            (fun nextId ->
              if primary && not shift then
                activate(state, nextId)
              else
                select(state, nextId, primary, shift))
        }

        let handled = MetroRovingFocus.handle(roving, ev)

        if not handled then
          ev.PreventDefault()
          ev.StopPropagation()

        true
      elif ev.Key = (if state.RightToLeft then Key.Right else Key.Left) then
        match entryOf(state, active) with
        | ValueSome entry when entry.IsBranch && entry.Expanded ->
          expand(state, active, false)
        | ValueSome entry ->
          match entry.ParentId with
          | ValueSome parent when state.EnabledSet.Contains parent ->
            activate(state, parent)
          | _ -> activate(state, active)
        | ValueNone -> activate(state, active)

        ev.PreventDefault()
        ev.StopPropagation()
        true
      elif ev.Key = (if state.RightToLeft then Key.Left else Key.Right) then
        match entryOf(state, active) with
        | ValueSome entry when entry.IsBranch && not entry.Expanded ->
          expand(state, active, true)
        | ValueSome entry when entry.IsBranch ->
          match
            state.Entries
            |> Array.tryFind(fun candidate ->
              candidate.ParentId = ValueSome active && not candidate.Disabled)
          with
          | Option.Some child -> activate(state, child.Key)
          | Option.None -> activate(state, active)
        | _ -> activate(state, active)

        ev.PreventDefault()
        ev.StopPropagation()
        true
      elif ev.Key = Key.Enter then
        select(state, active, false, false)
        ev.PreventDefault()
        ev.StopPropagation()
        true
      elif ev.Key = Key.Space then
        select(state, active, primary, shift)
        ev.PreventDefault()
        ev.StopPropagation()
        true
      elif ev.Key = Key.F2 then
        ev.PreventDefault()
        ev.StopPropagation()
        true
      else
        false

  let rowPointerDown(state: TreeState, ev: PointerEvent) : unit =
    state.PointerModifiers <- ev.Modifiers
    state.PointerFromChild <- ev.IsFromInteractiveChild

  let rowClick(state: TreeState, id: string) : unit =
    if state.EnabledSet.Contains id && not state.PointerFromChild then
      select(
        state,
        id,
        state.PointerModifiers.HasPrimary,
        state.PointerModifiers.HasShift
      )

  let rowAction
    (state: TreeState, id: string, request: AccessibilityActionRequest)
    : bool =
    if not(state.EnabledSet.Contains id) then
      false
    else
      match request.Action with
      | AccessibilityAction.Focus ->
        activate(state, id)
        true
      | AccessibilityAction.Select ->
        select(state, id, false, false)
        true
      | AccessibilityAction.Activate ->
        select(state, id, false, false)
        true
      | AccessibilityAction.Expand ->
        match entryOf(state, id) with
        | ValueSome entry when entry.IsBranch ->
          expand(state, id, true)
          true
        | _ -> false
      | AccessibilityAction.Collapse ->
        match entryOf(state, id) with
        | ValueSome entry when entry.IsBranch ->
          expand(state, id, false)
          true
        | _ -> false
      | _ -> false

  let snapTreeEntries(state: TreeState) : unit =
    for pair in state.EntryTranslates do
      pair.Value.Snap(Point(X = 0.0, Y = 0.0))

    for pair in state.EntryOpacities do
      pair.Value.Snap(1.0)

  let snapToRest(state: TreeState) : unit =
    state.Translate.Snap(Point(X = 0.0, Y = 0.0))
    state.Opacity.Snap(1.0)

  let rebuildTreeEntryIndex(state: TreeState, entries: TreeEntry array) : unit =
    state.EntryIndex.Clear()

    if not(isNull entries) then
      for i = 0 to entries.Length - 1 do
        let key = entries[i].Key

        if
          not(String.IsNullOrEmpty key) && not(state.EntryIndex.ContainsKey key)
        then
          state.EntryIndex[key] <- Math.Min(i, maxEntryStaggerIndex)

  let treeEntryIndexOf(state: TreeState, key: string) : int =
    let mutable index = 0

    if state.EntryIndex.TryGetValue(key, &index) then
      index
    else
      0

  let ensureTreeEntry
    (state: TreeState, nodeId: string)
    : struct (Anim<Point> * Anim<float>) =
    let animation = state.Animation

    match state.Owner with
    | ValueNone ->
      struct (Unchecked.defaultof<Anim<Point>>, Unchecked.defaultof<Anim<float>>)
    | ValueSome owner ->
      let mutable translate = Unchecked.defaultof<Anim<Point>>

      if not(state.EntryTranslates.TryGetValue(nodeId, &translate)) then
        translate <- owner.AnimatePoint(Point(X = 0.0, Y = 0.0))
        let opacity = owner.AnimateFloat(1.0)
        state.EntryTranslates[nodeId] <- translate
        state.EntryOpacities[nodeId] <- opacity

      let opacity = state.EntryOpacities[nodeId]

      if not(state.PlayedIds.Contains nodeId) then
        match animation with
        | MetroAnimation.Instant ->
          translate.Snap(Point(X = 0.0, Y = 0.0))
          opacity.Snap(1.0)
          state.PlayedIds.Add nodeId |> ignore
        | _ when state.EntryReduced ->
          translate.Snap(Point(X = 0.0, Y = 0.0))
          opacity.Snap(1.0)
          state.PlayedIds.Add nodeId |> ignore
        | _ ->
          let theme = Metro.read()

          let spec =
            MetroMotion.resolveSpec(
              {
                theme with
                    ReducedMotion = state.EntryReduced
              },
              animation,
              MetroMotion.fast
            )

          let staggered =
            MetroMotion.staggered(treeEntryIndexOf(state, nodeId), spec)

          translate.Play(
            Point(X = 0.0, Y = slideOffsetPx),
            Point(X = 0.0, Y = 0.0),
            staggered
          )

          opacity.Play(0.0, 1.0, staggered)
          state.PlayedIds.Add nodeId |> ignore

      struct (translate, opacity)

  let buildRow
    (state: TreeState, entry: TreeEntry, input: MetroTreeViewInput)
    : Blob =
    let node = entry.Node
    let id = entry.Key
    let label = TreeViewInternals.labelOfNode node
    let theme = Metro.read()
    let p = theme.Palette
    let accent = theme.Accent.Base
    let selected = entry.Selected
    let disabled = entry.Disabled

    let foreground = if disabled then p.ForegroundDisabled else p.Foreground

    let background =
      if not selected then Color.Transparent
      elif theme.HighContrast then p.Highlight
      else accent.WithAlpha(0.3)

    let hoverBackground = if selected then background else p.Hover
    let pressedBackground = if selected then background else p.Active

    let startColor =
      if not selected then Color.Transparent
      elif theme.HighContrast then p.Foreground
      else accent

    let scaledBody =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let expanderSize =
      Math.Min(TreeViewInternals.expanderMaxPx, input.RowHeight)

    let expanderSlot: Blob =
      if entry.IsBranch then
        let glyph =
          if entry.Expanded then "expand_more"
          elif state.RightToLeft then "chevron_left"
          else "chevron_right"

        let glyphIcon: Blob = MetroIcons.Create(glyph, 16.0, foreground)

        Button(
          Key = "expander",
          Width = Length.Px expanderSize,
          Height = Length.Px expanderSize,
          FlexShrink = 0.0,
          Padding = Edges(Length.Px 4.0),
          BackgroundColor = Color.Transparent,
          BorderRadius = TreeViewInternals.zeroRadius,
          Cursor = (if disabled then Cursor.Default else Cursor.Pointer),
          Focusable = false,
          TabStop = false,
          Disabled = disabled,
          OnClick = Callback(fun () -> expand(state, id, not entry.Expanded)),
          Accessibility = Accessibility(Hidden = true)
        )
          .Children([| glyphIcon |])
      else
        Container(
          Key = "expander",
          Width = Length.Px expanderSize,
          FlexShrink = 0.0,
          Accessibility = Accessibility(Hidden = true)
        )

    let labelText: Blob =
      Text(
        Content = label,
        Color = foreground,
        FontFamily = theme.FontFamily,
        FontSize = Length.Px scaledBody,
        FontWeight = 400.0,
        TextWrap = TextWrap.NoWrap,
        TextTrimming = TextTrimming.Ellipsis,
        MinWidth = Length.Px 0.0,
        FlexShrink = 1.0
      )

    let content: Blob =
      node.IconName
      |> ValueOption.filter(fun icon -> not(String.IsNullOrEmpty icon))
      |> ValueOption.map(fun iconName ->
        let iconBlob: Blob = MetroIcons.Create(iconName, 16.0, foreground)

        Container(
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          Gap = Length.Px 8.0,
          MinWidth = Length.Px 0.0
        )
          .Children([| iconBlob; labelText |])
        : Blob)
      |> ValueOption.defaultValue labelText

    let contentSlot: Blob =
      Container(
        Key = "content",
        FlexGrow = 1.0,
        FlexShrink = 1.0,
        MinWidth = Length.Px 0.0
      )
        .Children([| content |])

    let rowActions = ResizeArray<AccessibilityAction>()

    if not disabled then
      rowActions.Add(AccessibilityAction.Focus)
      rowActions.Add(AccessibilityAction.Select)
      rowActions.Add(AccessibilityAction.Activate)

      if entry.IsBranch then
        rowActions.Add(
          if entry.Expanded then
            AccessibilityAction.Collapse
          else
            AccessibilityAction.Expand
        )

    let struct (entryTranslate, entryOpacity) = ensureTreeEntry(state, id)

    Container(
      Key = entry.Key,
      Handle = handleFor(state, id),
      Width = Length.Percent 100.0,
      Height = Length.Px input.RowHeight,
      MinHeight = Length.Px input.RowHeight,
      MaxHeight = Length.Px input.RowHeight,
      FlexShrink = 0.0,
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.Center,
      Gap = Length.Px MetroSpacing.sm,
      Padding = Edges(Length.Px 0.0, Length.Px 0.0),
      PaddingStart =
        Length.Px(MetroSpacing.sm + float entry.Depth * input.Indent),
      PaddingEnd = Length.Px MetroSpacing.sm,
      BorderRadius = TreeViewInternals.zeroRadius,
      BorderWidth = Edges(Length.Px 0.0),
      BorderColor = Edges<Color>(Color.Transparent),
      BorderStartWidth = Length.Px indicatorWidthPx,
      BorderStartColor = startColor,
      BackgroundColor = background,
      HoverStyle = Style(BackgroundColor = hoverBackground),
      ActiveStyle = Style(BackgroundColor = pressedBackground),
      Cursor = (if disabled then Cursor.Default else Cursor.Pointer),
      Focusable = false,
      TabStop = false,
      Disabled = disabled,
      TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
      TransitionEasing = Easing.EaseOut,
      Animated =
        AnimatedStyle(Translate = entryTranslate, Opacity = entryOpacity),
      OnPointerDown =
        Callback<PointerEvent>(fun ev -> rowPointerDown(state, ev)),
      OnClick = Callback(fun () -> rowClick(state, id)),
      Accessibility =
        Accessibility(
          Role = AccessibilityRole.TreeItem,
          Name = label,
          Level = entry.Depth + 1,
          PositionInSet = Nullable entry.PositionInSet,
          SizeOfSet = Nullable entry.SizeOfSet,
          Selected = Nullable selected,
          Expanded =
            (if entry.IsBranch then
               Nullable entry.Expanded
             else
               Nullable()),
          Actions = rowActions.ToArray(),
          OnAction = (fun request -> rowAction(state, id, request))
        )
    )
      .Children([| expanderSlot; contentSlot |])

  let sameExpanded(previous: string array, next: string array) : bool =
    if obj.ReferenceEquals(previous, next) then true
    elif previous.Length <> next.Length then false
    else (previous |> Array.sort) = (next |> Array.sort)

  let sameSelection(previous: string array, next: string array) : bool =
    if obj.ReferenceEquals(previous, next) then true
    elif previous.Length <> next.Length then false
    else (previous |> Array.sort) = (next |> Array.sort)

  let buildView
    (state: TreeState, props: MetroTreeViewProps, hostReduced: bool voption)
    : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let input = toData props

    let struct (entries, parents) = TreeViewInternals.entriesOf input

    state.Multiple <- input.Multiple
    state.Disabled <- input.Disabled
    state.Animation <- props.Animation
    state.SelectedIds <- input.SelectedIds
    state.ExpandedIds <- input.ExpandedIds
    state.PreviousParents <- state.Parents
    state.Parents <- parents
    state.Entries <- entries

    let enabledIds: string array =
      entries
      |> Array.choose(fun entry ->
        if entry.Disabled then
          Option.None
        else
          Option.Some entry.Key)

    state.EnabledIds <- enabledIds

    state.EnabledSet <- HashSet<string>(enabledIds, StringComparer.Ordinal)

    let labels = Dictionary<string, string>(StringComparer.Ordinal)

    for entry in entries do
      labels[entry.Key] <- TreeViewInternals.labelOfNode entry.Node

    state.LabelById <- labels

    let staleIds = [|
      for id in state.Handles.Keys do
        if not(parents.ContainsKey id) then
          id
    |]

    for id in staleIds do
      state.Handles.Remove(id) |> ignore

    let firstEnabled = enabledIds |> Array.tryHead |> Option.toValueOption

    let selectedCandidate =
      if input.Multiple then
        ValueNone
      else
        input.SelectedIds
        |> Array.tryFind(fun id -> state.EnabledSet.Contains id)
        |> Option.toValueOption

    let selectionChanged =
      not(sameSelection(state.PreviousSelectedIds, input.SelectedIds))

    let revealSelection =
      state.RootHandle.IsMounted
      && selectionChanged
      && selectedCandidate.IsSome
      && selectedCandidate <> state.RequestedSelection

    let ancestorFallback(start: string voption) : string voption =
      let mutable ancestor = start
      let mutable found: string voption = ValueNone
      let mutable searching = true

      while searching do
        match ancestor with
        | ValueSome id when state.EnabledSet.Contains id ->
          found <- ValueSome id
          searching <- false
        | ValueSome id ->
          match state.PreviousParents.TryGetValue id with
          | true, parent -> ancestor <- parent
          | false, _ -> searching <- false
        | ValueNone -> searching <- false

      found

    let previousActive = state.ActiveId

    let resolvedActive =
      (if revealSelection then selectedCandidate else ValueNone)
      |> ValueOption.orElse(
        previousActive
        |> ValueOption.filter(fun active -> state.EnabledSet.Contains active)
      )
      |> ValueOption.orElse(ancestorFallback previousActive)
      |> ValueOption.orElse selectedCandidate
      |> ValueOption.orElse firstEnabled

    state.ActiveId <- resolvedActive
    state.RequestedSelection <- ValueNone
    state.PreviousSelectedIds <- input.SelectedIds

    state.AnchorId <-
      state.AnchorId
      |> ValueOption.filter(fun anchor -> state.EnabledSet.Contains anchor)

    let coreDirection =
      match Goo.Theme.Read() with
      | null -> Nullable()
      | coreTheme -> coreTheme.Direction

    let rightToLeft =
      (coreDirection |> ValueOption.ofNullable) =
        ValueSome Direction.RightToLeft

    state.RightToLeft <- rightToLeft

    if revealSelection then
      revealActive(state)

    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    state.EntryReduced <-
      state.ScopedReducedMotion
      || ValueOption.defaultValue state.LastReducedMotion hostReduced

    rebuildTreeEntryIndex(state, entries)

    if state.EntryReduced || props.Animation = MetroAnimation.Instant then
      snapTreeEntries state

    let next = input.ExpandedIds

    let changed =
      state.LastExpanded
      |> ValueOption.map(fun prev -> not(sameExpanded(prev, next)))
      |> ValueOption.defaultValue false

    if theme.ReducedMotion || state.LastExpanded.IsNone then
      snapToRest state
    elif changed then
      let reduced =
        state.ScopedReducedMotion
        || ValueOption.defaultValue state.LastReducedMotion hostReduced

      let spec =
        MetroMotion.resolveSpec(
          { theme with ReducedMotion = reduced },
          props.Animation,
          MetroMotion.fast
        )

      if reduced then
        snapToRest state
      else
        state.Translate.Play(
          Point(X = 0.0, Y = -slideOffsetPx),
          Point(X = 0.0, Y = 0.0),
          spec
        )

        state.Opacity.Play(0.0, 1.0, spec)

    state.LastExpanded <- ValueSome next

    let activeHandle =
      state.ActiveId
      |> ValueOption.map(fun active -> handleFor(state, active))
      |> ValueOption.defaultValue null

    let treeName =
      input.AccessibilityName
      |> ValueOption.filter(fun name -> not(isNull name))
      |> ValueOption.defaultValue "Tree"

    let rootHeight =
      input.Height
      |> ValueOption.defaultValue(Length.Px TreeViewInternals.defaultHeightPx)

    let rootWidth =
      input.Width |> ValueOption.defaultValue(Length.Percent 100.0)

    let rows: MetroRows<TreeEntry> = {
      Items = entries
      RowHeight = input.RowHeight
      KeyOf = (fun entry -> entry.Key)
      Build = (fun entry -> buildRow(state, entry, input))
    }

    let virtualElement: Blob =
      MetroVirtual
        .element(rows)
        .FlexDirection(FlexDirection.Column)
        .FlexWrap(FlexWrap.NoWrap)
        .FlexGrow(1.0)
        .MinHeight(Length.Px 0.0)
        .OverflowY(Overflow.Scroll)
        .OverflowX(Overflow.Hidden)
        .Handle(state.ViewportHandle)

    Container(
      Handle = state.RootHandle,
      Width = rootWidth,
      Height = rootHeight,
      MinWidth = Length.Px 0.0,
      MinHeight = Length.Px 0.0,
      FlexGrow = (if input.Height.IsNone then 1.0 else 0.0),
      FlexShrink = 1.0,
      FlexDirection = FlexDirection.Column,
      Overflow = Overflow.Hidden,
      BackgroundColor = p.BackgroundAlt,
      BorderRadius = TreeViewInternals.zeroRadius,
      Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.sm),
      Animated =
        AnimatedStyle(Translate = state.Translate, Opacity = state.Opacity),
      Focusable = not input.Disabled,
      FocusTarget = activeHandle,
      OnPointerDown =
        Callback<PointerEvent>(fun _ -> state.PointerFocus <- true),
      OnKeyDown = (fun ev -> rootKeyDown(state, ev)),
      OnFocus =
        Callback<FocusEvent>(fun _ ->
          if not state.PointerFocus then
            revealActive(state)),
      OnBlur =
        Callback<FocusEvent>(fun _ ->
          resetTypeAhead state
          state.PointerFocus <- false),
      Accessibility =
        Accessibility(
          Role = AccessibilityRole.Tree,
          Name = treeName,
          MultiSelectable = Nullable input.Multiple,
          Relationships =
            AccessibilityRelationships(ActiveDescendant = activeHandle)
        )
    )
      .Children([| virtualElement |])

  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  let create(onEvent: MetroTreeViewEvent -> unit) : MetroTreeViewCell =
    let state: TreeState = {
      Handles = Dictionary<string, ElementHandle>(StringComparer.Ordinal)
      RootHandle = ElementHandle()
      ViewportHandle = ElementHandle()
      Raise = Unchecked.defaultof<MetroTreeViewEvent -> unit>
      Multiple = false
      Disabled = false
      Animation = MetroAnimation.Default
      SelectedIds = Array.empty
      PreviousSelectedIds = Array.empty
      ExpandedIds = Array.empty
      Entries = Array.empty
      Parents = Dictionary<string, string voption>(StringComparer.Ordinal)
      PreviousParents =
        Dictionary<string, string voption>(StringComparer.Ordinal)
      EnabledIds = Array.empty
      EnabledSet = HashSet<string>(StringComparer.Ordinal)
      LabelById = Dictionary<string, string>(StringComparer.Ordinal)
      ActiveId = ValueNone
      AnchorId = ValueNone
      RequestedSelection = ValueNone
      RightToLeft = false
      PointerModifiers = Unchecked.defaultof<KeyModifiers>
      PointerFromChild = false
      PointerFocus = false
      TypeAheadPrefix = ""
      TypeAheadTick = 0L
      LastExpanded = ValueNone
      LastReducedMotion = false
      ScopedReducedMotion = false
      EntryReduced = false
      Translate = Unchecked.defaultof<Anim<Point>>
      Opacity = Unchecked.defaultof<Anim<float>>
      EntryTranslates = Dictionary<string, Anim<Point>>(StringComparer.Ordinal)
      EntryOpacities = Dictionary<string, Anim<float>>(StringComparer.Ordinal)
      PlayedIds = HashSet<string>(StringComparer.Ordinal)
      EntryIndex = Dictionary<string, int>(StringComparer.Ordinal)
      Owner = ValueNone
    }

    let callback = onEvent

    let cell = {
      new MetroTreeViewCell() with

        override this.View =
          buildView(state, this.Props, reducedMotionOf this.Host)

        // Wrapped into a host-owned Callback on the first props change.
        override this.PropsChanged(_previous) =
          if this.HostCallback.IsNone then
            this.HostCallback <-
              ValueSome(Callback<MetroTreeViewEvent>(callback))

        override this.Build() : Blob =
          buildView(state, this.Props, reducedMotionOf this.Host)

    }

    // The cell exists now: Goo ties each animation to it.
    state.Translate <- cell.AnimatePoint(Point(X = 0.0, Y = 0.0))
    state.Opacity <- cell.AnimateFloat(1.0)
    state.Owner <- ValueSome cell
    state.Raise <- (fun event -> cell.Raise(callback, event))
    cell

[<Sealed; AbstractClass>]
type MetroTreeView =
  static member inline mount
    (
      [<InlineIfLambda>] onEvent: MetroTreeViewEvent -> unit,
      key: string,
      nodes: MetroTreeNode array,
      ?selectedIds: string array,
      ?expandedIds: string array,
      [<Struct>] ?mode: MetroTreeSelectionMode,
      [<Struct>] ?rowHeight: float,
      [<Struct>] ?width: Length,
      [<Struct>] ?height: Length,
      [<Struct>] ?disabled: bool,
      ?accessibilityName: string,
      [<Struct>] ?indent: float,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    Cell.Mount<MetroTreeViewProps, MetroTreeViewCell>(
      {
        MetroTreeView.defaults(nodes) with
            SelectedIds = Option.defaultValue Array.empty selectedIds
            ExpandedIds = Option.defaultValue Array.empty expandedIds
            Mode = ValueOption.defaultValue MetroTreeSelectionMode.Single mode
            RowHeight =
              ValueOption.defaultValue
                MetroTreeView.defaultRowHeightPx
                rowHeight
            Width = width
            Height = height
            Disabled = ValueOption.defaultValue false disabled
            AccessibilityName = accessibilityName |> Option.toValueOption
            Indent =
              ValueOption.defaultValue MetroTreeView.defaultIndentPx indent
            Animation =
              ValueOption.defaultValue MetroAnimation.Default animation
      },
      factory = (fun () -> MetroTreeView.create onEvent),
      key = key
    )
