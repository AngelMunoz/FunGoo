namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open Goo.Widgets.Data
open FunGoo.Children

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
type MetroTreeViewEvent =
  | SelectionChanged of ids: string array
  | ExpandedChanged of id: string * expanded: bool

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

[<AbstractClass>]
type MetroTreeViewCell() =
  inherit Cell<MetroTreeViewProps>()

  abstract View: Blob

  // Gives an event of this cell to the host cell, as a Goo.Widgets control
  // does. The owner rule then rebuilds the host cell.
  member this.Raise
    (callback: MetroTreeViewEvent -> unit, value: MetroTreeViewEvent)
    =
    callback(value)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), TreeConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), TreeConverters.pointConverter)

[<RequireQualifiedAccess>]
module MetroTreeView =

  let defaultRowHeightPx: float = 36.0
  let defaultIndentPx: float = 20.0
  let indicatorWidthPx: float = 3.0
  let slideOffsetPx: float = 12.0
  let treeKey = "tree"
  let zeroRadius = Length.Px 0.0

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

  let rec mapNode
    (icons: Dictionary<string, string>, node: MetroTreeNode)
    : TreeNode =
    node.IconName
    |> ValueOption.iter(fun icon ->
      if
        not(String.IsNullOrEmpty icon) && not(String.IsNullOrEmpty node.Id)
      then
        icons[node.Id] <- icon)

    let mappedChildren =
      if isNull node.Children || node.Children.Length = 0 then
        null
      else
        node.Children |> Array.map(fun child -> mapNode(icons, child))

    TreeNode(
      Id = node.Id,
      Label = (if String.IsNullOrEmpty node.Label then null else node.Label),
      Disabled = node.Disabled,
      Children = mappedChildren
    )

  let mapNodes
    (nodes: MetroTreeNode array)
    : struct (TreeNode array * Dictionary<string, string>) =
    let icons = Dictionary<string, string>(StringComparer.Ordinal)

    let mapped =
      if isNull nodes || nodes.Length = 0 then
        Array.empty
      else
        nodes |> Array.map(fun node -> mapNode(icons, node))

    struct (mapped, icons)

  let dataOf(props: MetroTreeViewProps, nodes: TreeNode array) : TreeViewInput =
    let rowHeight =
      if Double.IsFinite props.RowHeight && props.RowHeight > 0.0 then
        props.RowHeight
      else
        defaultRowHeightPx

    let indent =
      if Double.IsFinite props.Indent && props.Indent >= 0.0 then
        props.Indent
      else
        defaultIndentPx

    let selectedIds =
      if isNull props.SelectedIds then
        Array.empty
      else
        props.SelectedIds

    let expandedIds =
      if isNull props.ExpandedIds then
        Array.empty
      else
        props.ExpandedIds

    TreeViewInput(
      Nodes = nodes,
      SelectedIds = selectedIds,
      ExpandedIds = expandedIds,
      Multiple = (props.Mode = MetroTreeSelectionMode.Multiple),
      RowHeight = Nullable rowHeight,
      Indent = Nullable indent,
      Width =
        (props.Width
         |> ValueOption.map Nullable
         |> ValueOption.defaultValue(Nullable())),
      Height =
        (props.Height
         |> ValueOption.map Nullable
         |> ValueOption.defaultValue(Nullable())),
      Disabled = props.Disabled,
      AccessibilityName = ValueOption.defaultValue null props.AccessibilityName
    )

  let toData(props: MetroTreeViewProps) : TreeViewInput =
    let struct (nodes, _) = mapNodes props.Nodes
    dataOf(props, nodes)

  type TreeHandlers = {
    OnSelectionChange: string array -> unit
    OnExpandedChange: (string * bool) -> unit
    ConfigureRow: (TreeViewInput * TreeViewRow * Container) -> unit
    ConfigureRoot: (TreeViewInput * Container) -> unit
    CreateContent: (TreeViewInput * TreeViewRow * Blob) -> Blob
  }

  type TreeCellState = {
    mutable Input: MetroTreeViewProps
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

  type FactoryState = {
    mutable Icons: Dictionary<string, string>
    mutable Mapped: (MetroTreeNode array * TreeNode array) voption
    mutable Handlers: TreeHandlers
    mutable Self: MetroTreeViewCell voption
    mutable CurrentState: TreeCellState voption
    EventAction: MetroTreeViewEvent -> unit
  }

  type TreeCellContext = {
    Shared: FactoryState
    State: TreeCellState
  }

  let styleRow
    (_input: TreeViewInput, row: TreeViewRow, root: Container)
    : unit =
    let theme = Metro.read()
    root.BorderRadius <- zeroRadius
    root.BorderStartWidth <- Length.Px indicatorWidthPx

    if row.Selected then
      let p = theme.Palette
      let accent = theme.Accent.Base

      root.BorderStartColor <-
        (if theme.HighContrast then p.Foreground else accent)

      root.BackgroundColor <-
        (if theme.HighContrast then
           p.Highlight
         else
           accent.WithAlpha(0.3))
    else
      root.BorderStartColor <- Color.Transparent

  let styleRoot(_input: TreeViewInput, root: Container) : unit =
    root.BorderRadius <- zeroRadius

  [<Literal>]
  let maxEntryStaggerIndex = 12

  let snapTreeEntries(state: TreeCellState) : unit =
    for pair in state.EntryTranslates do
      pair.Value.Snap(Point(X = 0.0, Y = 0.0))

    for pair in state.EntryOpacities do
      pair.Value.Snap(1.0)

  let visibleTreeIds(props: MetroTreeViewProps) : string array =
    let expanded = HashSet<string>(StringComparer.Ordinal)

    if not(isNull props.ExpandedIds) then
      for id in props.ExpandedIds do
        if not(String.IsNullOrEmpty id) then
          expanded.Add id |> ignore

    let ordered = ResizeArray<string>()

    let rec walk(nodes: MetroTreeNode array) : unit =
      if not(isNull nodes) then
        for node in nodes do
          if not(String.IsNullOrEmpty node.Id) then
            ordered.Add node.Id

          if not(isNull node.Children) && node.Children.Length > 0 then
            if
              not(String.IsNullOrEmpty node.Id) && expanded.Contains node.Id
            then
              walk node.Children

    walk props.Nodes
    ordered.ToArray()

  let rebuildTreeEntryIndex(state: TreeCellState, ids: string array) : unit =
    state.EntryIndex.Clear()

    if not(isNull ids) then
      for i = 0 to ids.Length - 1 do
        let key = ids[i]

        if
          not(String.IsNullOrEmpty key) && not(state.EntryIndex.ContainsKey key)
        then
          state.EntryIndex[key] <- Math.Min(i, maxEntryStaggerIndex)

  let treeEntryIndexOf(state: TreeCellState, key: string) : int =
    let mutable index = 0

    if state.EntryIndex.TryGetValue(key, &index) then
      index
    else
      0

  let ensureTreeEntry
    (state: TreeCellState, nodeId: string, root: Container)
    : unit =
    match state.Owner with
    | ValueNone -> ()
    | ValueSome owner ->
      let mutable translate = Unchecked.defaultof<Anim<Point>>

      if not(state.EntryTranslates.TryGetValue(nodeId, &translate)) then
        translate <- owner.AnimatePoint(Point(X = 0.0, Y = 0.0))
        let opacity = owner.AnimateFloat(1.0)
        state.EntryTranslates[nodeId] <- translate
        state.EntryOpacities[nodeId] <- opacity

      let opacity = state.EntryOpacities[nodeId]

      if not(state.PlayedIds.Contains nodeId) then
        match state.Input.Animation with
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
              state.Input.Animation,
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

      root.Animated <- AnimatedStyle(Translate = translate, Opacity = opacity)

  let decorateContent
    (state: FactoryState, row: TreeViewRow, defaultContent: Blob)
    : Blob =
    let mutable iconName = ""

    if
      not(isNull row.Node.Id) && state.Icons.TryGetValue(row.Node.Id, &iconName)
    then
      let theme = Metro.read()
      let p = theme.Palette
      let fg = if row.Disabled then p.ForegroundDisabled else p.Foreground

      Container(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Gap = Length.Px 8.0,
        MinWidth = Length.Px 0.0
      )
        .Children(MetroIcons.Create(iconName, 16.0, fg), defaultContent)
    else
      defaultContent

  let nodesFor
    (state: FactoryState, props: MetroTreeViewProps)
    : TreeNode array =
    match state.Mapped with
    | ValueSome(cachedSource, cachedNodes) when
      obj.ReferenceEquals(props.Nodes, cachedSource)
      ->
      cachedNodes
    | _ ->
      let struct (mapped, icons) = mapNodes props.Nodes
      state.Icons <- icons
      state.Mapped <- ValueSome(props.Nodes, mapped)
      mapped

  let createInput
    (state: FactoryState, props: MetroTreeViewProps)
    : TreeViewInput =
    let data = dataOf(props, nodesFor(state, props))
    let h = state.Handlers

    TreeViewInput(
      Nodes = data.Nodes,
      SelectedIds = data.SelectedIds,
      ExpandedIds = data.ExpandedIds,
      Multiple = data.Multiple,
      OnSelectionChange = h.OnSelectionChange,
      OnExpandedChange = (fun id expanded -> h.OnExpandedChange(id, expanded)),
      RowHeight = data.RowHeight,
      Indent = data.Indent,
      Width = data.Width,
      Height = data.Height,
      Disabled = data.Disabled,
      AccessibilityName = data.AccessibilityName,
      ConfigureRow = (fun input row root -> h.ConfigureRow(input, row, root)),
      ConfigureRoot = (fun input root -> h.ConfigureRoot(input, root)),
      CreateContent =
        (fun input row content -> h.CreateContent(input, row, content))
    )

  let mount
    (state: FactoryState, key: string, props: MetroTreeViewProps)
    : Blob =
    Cell.Mount<TreeViewInput, TreeView>(createInput(state, props), key)

  let freshShared(onEvent: MetroTreeViewEvent -> unit) : FactoryState =
    let shared: FactoryState = {
      Icons = Dictionary<string, string>(StringComparer.Ordinal)
      Mapped = ValueNone
      Handlers = Unchecked.defaultof<TreeHandlers>
      Self = ValueNone
      CurrentState = ValueNone
      EventAction = (onEvent)
    }



    // Each handler gives its event to the host cell through the mounted cell,
    // so the owner rule rebuilds the host with the new props.
    shared.Handlers <- {
      OnSelectionChange =
        (fun ids ->
          shared.Self
          |> ValueOption.iter(fun cell ->
            cell.Raise(
              shared.EventAction,
              MetroTreeViewEvent.SelectionChanged ids
            )))
      OnExpandedChange =
        (fun (id, expanded) ->
          shared.Self
          |> ValueOption.iter(fun cell ->
            cell.Raise(
              shared.EventAction,
              MetroTreeViewEvent.ExpandedChanged(id, expanded)
            )))
      ConfigureRow =
        (fun (input, row, root) ->
          styleRow(input, row, root)

          let nodeId = row.Node.Id

          if not(String.IsNullOrEmpty nodeId) then
            shared.CurrentState
            |> ValueOption.iter(fun state ->
              ensureTreeEntry(state, nodeId, root)))
      ConfigureRoot = (fun (input, root) -> styleRoot(input, root))
      CreateContent =
        fun (_input, row, content) -> decorateContent(shared, row, content)
    }

    shared

  let expandedOf(props: MetroTreeViewProps) : string array =
    if isNull props.ExpandedIds then
      Array.empty
    else
      props.ExpandedIds

  let sameExpanded(previous: string array, next: string array) : bool =
    if obj.ReferenceEquals(previous, next) then true
    elif previous.Length <> next.Length then false
    else (previous |> Array.sort) = (next |> Array.sort)

  let initialCellState() : TreeCellState = {
    Input = defaults(Array.empty)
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

  let snapToRest(state: TreeCellState) : unit =
    state.Translate.Snap(Point(X = 0.0, Y = 0.0))
    state.Opacity.Snap(1.0)

  let playExpand
    (state: TreeCellState, spec: Func<float, float, float, Simulation>)
    : unit =
    state.Translate.Play(
      Point(X = 0.0, Y = -slideOffsetPx),
      Point(X = 0.0, Y = 0.0),
      spec
    )

    state.Opacity.Play(0.0, 1.0, spec)

  let viewOf(ctx: TreeCellContext) : Blob =
    Container(
      Animated =
        AnimatedStyle(
          Translate = ctx.State.Translate,
          Opacity = ctx.State.Opacity
        )
    )
      .Children([| mount(ctx.Shared, treeKey, ctx.State.Input) |])

  let build
    (ctx: TreeCellContext, input: MetroTreeViewProps, hostReduced: bool voption)
    : Blob =
    let state = ctx.State
    state.Input <- input
    let theme = Metro.read()
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    state.EntryReduced <-
      state.ScopedReducedMotion
      || ValueOption.defaultValue state.LastReducedMotion hostReduced

    ctx.Shared.CurrentState <- ValueSome state
    rebuildTreeEntryIndex(state, visibleTreeIds input)

    if state.EntryReduced || input.Animation = MetroAnimation.Instant then
      snapTreeEntries state

    let next = expandedOf input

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
          input.Animation,
          MetroMotion.fast
        )

      if reduced then
        snapToRest state
      else
        playExpand(state, spec)

    state.LastExpanded <- ValueSome next
    viewOf ctx

  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  let createWith(shared: FactoryState) : MetroTreeViewCell =
    let state = initialCellState()
    let ctx: TreeCellContext = { Shared = shared; State = state }

    let cell = {
      new MetroTreeViewCell() with

        override _.View = viewOf ctx

        override this.Build() : Blob =
          let input = this.Props
          build(ctx, input, reducedMotionOf this.Host)

    }

    // The cell exists now: Goo ties each animation to it.
    state.Translate <- cell.AnimatePoint(Point(X = 0.0, Y = 0.0))
    state.Opacity <- cell.AnimateFloat(1.0)
    shared.Self <- ValueSome cell
    state.Owner <- ValueSome cell
    cell

  let create(onEvent: MetroTreeViewEvent -> unit) : MetroTreeViewCell =
    createWith(freshShared onEvent)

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
