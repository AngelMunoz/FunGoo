namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open FunGoo.Children
open FunGoo.Setters

[<Struct; NoComparison>]
type MetroListItem = {
  Id: string
  Label: string
  Caption: string voption
  Count: int voption
  Disabled: bool
}

[<Struct>]
type MetroListSelectionMode =
  | Activate
  | Single
  | Multiple

[<Struct; NoComparison>]
type MetroListViewProps = {
  Items: MetroListItem array
  SelectedIds: string array
  Mode: MetroListSelectionMode
  RowHeight: float
  Height: Length voption
  AccessibilityName: string voption
  GroupKey: (MetroListItem -> string) voption
}

[<Struct; NoComparison>]
type MetroListViewSection = {
  Id: string
  Label: string
  Items: MetroListItem array
}

[<Struct; NoComparison>]
type MetroListViewInput = {
  Items: MetroListItem array
  Sections: MetroListViewSection array
  SelectedIds: string array
  Multiple: bool
  RowHeight: float
  Height: Length voption
  AccessibilityName: string voption
}

[<Struct; NoComparison>]
type MetroListEvent =
  | SelectionChanged of ids: string array
  | ItemClick of id: string

[<Struct>]
type ListEntry = {
  Key: string
  HeaderLabel: string voption
  Item: MetroListItem voption
  Selected: bool
  PositionInSet: int
  SizeOfSet: int
}

type ListState = {
  Handles: Dictionary<string, ElementHandle>
  RootHandle: ElementHandle
  ViewportHandle: ElementHandle
  mutable Raise: MetroListEvent -> unit
  mutable Mode: MetroListSelectionMode
  mutable SelectedIds: string array
  mutable Entries: ListEntry array
  mutable EnabledIds: string array
  mutable EnabledSet: HashSet<string>
  mutable LabelById: Dictionary<string, string>
  mutable ActiveId: string voption
  mutable AnchorId: string voption
  mutable RightToLeft: bool
  mutable PointerModifiers: KeyModifiers
  mutable PointerFromChild: bool
  mutable PointerPresses: int
  mutable TypeAheadPrefix: string
  mutable TypeAheadTick: int64
}

/// Stateful Metro list view cell. `MetroListView.create` makes the cell.
[<AbstractClass>]
type MetroListViewCell() =
  inherit Cell<MetroListViewProps>()

  abstract View: Blob

  member this.Raise(callback: MetroListEvent -> unit, value: MetroListEvent) =
    callback value

module ListViewInternals =

  let zeroRadius = Length.Px 0.0
  let defaultHeightPx: float = 280.0

  // Section key for rows without a key.
  let ungroupedKey = "#"

  let keyOfRow
    (keyOfItem: MetroListItem -> string, item: MetroListItem)
    : string =
    let key = keyOfItem item

    if String.IsNullOrEmpty key then ungroupedKey else key

  // Files rows under one section per key, sorted with the current
  // culture like the metrino grouping. Each header shows its key.
  let sectionsOfItems
    (items: MetroListItem array, keyOfItem: MetroListItem -> string)
    : MetroListViewSection array =
    items
    |> Array.mapi(fun i item -> (keyOfRow(keyOfItem, item), i))
    |> Array.groupBy fst
    |> Array.sortWith(fun (left, _) (right, _) ->
      String.Compare(left, right, StringComparison.CurrentCulture))
    |> Array.map(fun (key, pairs) -> {
      Id = key
      Label = key
      Items = pairs |> Array.map(fun (_, i) -> items[i])
    })

  let labelOfItem(item: MetroListItem) : string =
    if String.IsNullOrEmpty item.Label then
      if isNull item.Id then "" else item.Id
    else
      item.Label

[<RequireQualifiedAccess>]
module MetroListView =

  let defaultRowHeightPx: float = 44.0
  let indicatorWidthPx: float = 3.0

  let defaults(items: MetroListItem array) : MetroListViewProps = {
    Items = items
    SelectedIds = Array.empty
    Mode = MetroListSelectionMode.Single
    RowHeight = defaultRowHeightPx
    Height = ValueNone
    AccessibilityName = ValueNone
    GroupKey = ValueNone
  }

  let toInput(props: MetroListViewProps) : MetroListViewInput =
    let items = if isNull props.Items then Array.empty else props.Items

    let rowHeight =
      if Double.IsFinite props.RowHeight && props.RowHeight > 0.0 then
        props.RowHeight
      else
        defaultRowHeightPx

    // Activation mode keeps the selection empty, so no row stays selected.
    let selectedIds =
      if
        props.Mode = MetroListSelectionMode.Activate || isNull props.SelectedIds
      then
        Array.empty
      else
        props.SelectedIds

    let grouped = props.GroupKey.IsSome

    let sections =
      props.GroupKey
      |> ValueOption.map(fun keyOfItem ->
        ListViewInternals.sectionsOfItems(items, keyOfItem))
      |> ValueOption.defaultValue Array.empty

    {
      Items = (if grouped then Array.empty else items)
      Sections = (if grouped then sections else Array.empty)
      SelectedIds = selectedIds
      Multiple = (props.Mode = MetroListSelectionMode.Multiple)
      RowHeight = rowHeight
      Height = props.Height
      AccessibilityName = props.AccessibilityName
    }

  // Flattens the normalized input to virtual entries. Headers carry
  // their section label; rows carry their position in the full set.
  let entriesOf(input: MetroListViewInput) : ListEntry array =
    let seen = HashSet<string>(StringComparer.Ordinal)

    let selectedIds =
      if isNull input.SelectedIds then
        Array.empty
      else
        input.SelectedIds

    let selected = HashSet<string>(selectedIds, StringComparer.Ordinal)

    let entries = ResizeArray<ListEntry>()
    let mutable position = 0

    let addRow(item: MetroListItem) : unit =
      if
        String.IsNullOrEmpty item.Id
        || item.Id.Contains('\u0000')
        || not(seen.Add item.Id)
      then
        raise(ArgumentException("List item IDs must be nonempty and unique."))

      entries.Add(
        {
          Key = item.Id
          HeaderLabel = ValueNone
          Item = ValueSome item
          Selected = selected.Contains item.Id
          PositionInSet = position
          SizeOfSet = 0
        }
      )

      position <- position + 1

    let sections =
      if isNull input.Sections then
        Array.empty
      else
        input.Sections

    let flatItems = if isNull input.Items then Array.empty else input.Items

    if sections.Length > 0 then
      for section in sections do
        if String.IsNullOrEmpty section.Id then
          raise(
            ArgumentException("List section IDs must be nonempty and unique.")
          )

        let headerKey = "\u0000" + section.Id

        if not(seen.Add headerKey) then
          raise(
            ArgumentException("List section IDs must be nonempty and unique.")
          )

        let sectionItems =
          if isNull section.Items then Array.empty else section.Items

        if sectionItems.Length > 0 then
          let label = if isNull section.Label then section.Id else section.Label

          entries.Add(
            {
              Key = headerKey
              HeaderLabel = ValueSome label
              Item = ValueNone
              Selected = false
              PositionInSet = 0
              SizeOfSet = 0
            }
          )

          for item in sectionItems do
            addRow item
    else
      for item in flatItems do
        addRow item

    let total = position

    entries
    |> Array.ofSeq
    |> Array.map(fun entry ->
      if entry.Item.IsSome then
        { entry with SizeOfSet = total }
      else
        entry)

  let handleFor(state: ListState, id: string) : ElementHandle =
    match state.Handles.TryGetValue id with
    | true, handle -> handle
    | false, _ ->
      let handle = ElementHandle()
      state.Handles[id] <- handle
      handle

  let activate(state: ListState, id: string) : unit =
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

  let raiseClick(state: ListState, id: string) : unit =
    if state.EnabledSet.Contains id then
      state.Raise(MetroListEvent.ItemClick id)

  let select(state: ListState, id: string, toggle: bool, extend: bool) : unit =
    if state.EnabledSet.Contains id then
      let previousActive = state.ActiveId
      activate(state, id)

      let multiple = state.Mode = MetroListSelectionMode.Multiple

      let values = HashSet<string>(StringComparer.Ordinal)

      if multiple && toggle then
        values.UnionWith(state.SelectedIds)

      if multiple && extend then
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

      if state.Mode <> MetroListSelectionMode.Activate then
        let ordered =
          state.EnabledIds
          |> Array.filter(fun candidate -> values.Contains candidate)

        state.Raise(MetroListEvent.SelectionChanged ordered)

  let resetTypeAhead(state: ListState) : unit =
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

  let typeAheadHandle(state: ListState, ev: KeyEvent) : bool =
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

  let rootKeyDown(state: ListState, ev: KeyEvent) : bool =
    match state.ActiveId with
    | ValueNone -> false
    | ValueSome active ->
      let primary = ev.Modifiers.HasPrimary
      let shift = ev.Modifiers.HasShift

      if
        primary
        && ev.Key = Key.A
        && state.Mode = MetroListSelectionMode.Multiple
      then
        state.Raise(MetroListEvent.SelectionChanged state.EnabledIds)
        ev.PreventDefault()
        ev.StopPropagation()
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
      elif ev.Key = Key.Space then
        select(state, active, primary, shift)
        ev.PreventDefault()
        ev.StopPropagation()
        true
      elif ev.Key = Key.Enter then
        raiseClick(state, active)
        ev.PreventDefault()
        ev.StopPropagation()
        true
      else
        typeAheadHandle(state, ev)

  let rowPointerDown(state: ListState, ev: PointerEvent) : unit =
    state.PointerModifiers <- ev.Modifiers
    state.PointerFromChild <- ev.IsFromInteractiveChild
    state.PointerPresses <- ev.ClickCount

  let rowClick(state: ListState, id: string) : unit =
    if state.EnabledSet.Contains id && not state.PointerFromChild then
      select(
        state,
        id,
        state.PointerModifiers.HasPrimary,
        state.PointerModifiers.HasShift
      )

      if state.PointerPresses = 2 then
        raiseClick(state, id)

  let rowAction
    (state: ListState, id: string, request: AccessibilityActionRequest)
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
        raiseClick(state, id)
        true
      | _ -> false

  let buildHeader(entry: ListEntry, rowHeight: float) : Blob =
    let label = entry.HeaderLabel.Value
    let theme = Metro.read()
    let p = theme.Palette

    let scaledBody =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let headerText: Blob =
      Text(
        Content = label,
        Color = p.ForegroundSecondary,
        FontFamily = theme.FontFamily,
        FontSize = Length.Px scaledBody,
        FontWeight = 600.0,
        TextWrap = TextWrap.NoWrap,
        TextTrimming = TextTrimming.Ellipsis
      )

    Container(
      Key = entry.Key,
      Height = Length.Px rowHeight,
      MinHeight = Length.Px rowHeight,
      MaxHeight = Length.Px rowHeight,
      FlexShrink = 0.0,
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.Center,
      Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
      Accessibility =
        Accessibility(Role = AccessibilityRole.Heading, Name = label)
    )
      .Children([| headerText |])

  let buildRow(state: ListState, entry: ListEntry, rowHeight: float) : Blob =
    let item = entry.Item.Value
    let id = item.Id
    let label = ListViewInternals.labelOfItem item
    let theme = Metro.read()
    let p = theme.Palette
    let accent = theme.Accent.Base
    let selected = entry.Selected

    let foreground =
      if item.Disabled then p.ForegroundDisabled else p.Foreground

    let mutedForeground =
      if item.Disabled then
        p.ForegroundDisabled
      else
        p.ForegroundSecondary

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

    let scaledCaption =
      MetroTypography.size MetroTextRole.Caption * theme.TextScaleFactor

    let title: Blob =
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

    let textChildren = ResizeArray<Blob>()
    textChildren.Add(title)

    item.Caption
    |> ValueOption.iter(fun caption ->
      if not(isNull caption) then
        textChildren.Add(
          Text(
            Content = caption,
            Color = mutedForeground,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px scaledCaption,
            FontWeight = 400.0,
            TextWrap = TextWrap.NoWrap,
            TextTrimming = TextTrimming.Ellipsis,
            MinWidth = Length.Px 0.0,
            FlexShrink = 1.0
          )
        ))

    let textColumn: Blob =
      Container(
        FlexDirection = FlexDirection.Column,
        JustifyContent = JustifyContent.Center,
        Gap = Length.Px 2.0,
        FlexGrow = 1.0,
        FlexShrink = 1.0,
        MinWidth = Length.Px 0.0
      )
        .Children(textChildren.ToArray())

    let rowChildren = ResizeArray<Blob>()
    rowChildren.Add(textColumn)

    item.Count
    |> ValueOption.iter(fun count ->
      rowChildren.Add(
        Text(
          Content = string count,
          Color = mutedForeground,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px scaledBody,
          FontWeight = 400.0,
          TextWrap = TextWrap.NoWrap,
          FlexShrink = 0.0
        )
      ))

    Container(
      Key = entry.Key,
      Handle = handleFor(state, id),
      Width = Length.Percent 100.0,
      Height = Length.Px rowHeight,
      MinHeight = Length.Px rowHeight,
      MaxHeight = Length.Px rowHeight,
      FlexShrink = 0.0,
      FlexDirection = FlexDirection.Row,
      AlignItems = AlignItems.Center,
      Gap = Length.Px MetroSpacing.md,
      Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
      BorderRadius = ListViewInternals.zeroRadius,
      BorderWidth = Edges(Length.Px 0.0),
      BorderColor = Edges<Color>(Color.Transparent),
      BorderStartWidth = Length.Px indicatorWidthPx,
      BorderStartColor = startColor,
      BackgroundColor = background,
      HoverStyle = Style(BackgroundColor = hoverBackground),
      ActiveStyle = Style(BackgroundColor = pressedBackground),
      Cursor = (if item.Disabled then Cursor.Default else Cursor.Pointer),
      Focusable = false,
      TabStop = false,
      Disabled = item.Disabled,
      TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
      TransitionEasing = Easing.EaseOut,
      OnPointerDown =
        Callback<PointerEvent>(fun ev -> rowPointerDown(state, ev)),
      OnClick = Callback(fun () -> rowClick(state, id)),
      Accessibility =
        Accessibility(
          Role = AccessibilityRole.ListItem,
          Name = label,
          Selected = Nullable selected,
          PositionInSet = Nullable entry.PositionInSet,
          SizeOfSet = Nullable entry.SizeOfSet,
          Actions = [|
            AccessibilityAction.Focus
            AccessibilityAction.Select
            AccessibilityAction.Activate
          |],
          OnAction = (fun request -> rowAction(state, id, request))
        )
    )
      .Children(rowChildren.ToArray())

  let buildEntry(state: ListState, entry: ListEntry, rowHeight: float) : Blob =
    match entry.HeaderLabel with
    | ValueSome _ -> buildHeader(entry, rowHeight)
    | ValueNone -> buildRow(state, entry, rowHeight)

  let buildView(state: ListState, props: MetroListViewProps) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let input = toInput props
    let entries = entriesOf input

    state.Mode <- props.Mode
    state.SelectedIds <- input.SelectedIds
    state.Entries <- entries

    let enabledIds: string array =
      entries
      |> Array.choose(fun entry ->
        entry.Item
        |> ValueOption.toOption
        |> Option.bind(fun item ->
          if item.Disabled then Option.None else Option.Some item.Id))

    state.EnabledIds <- enabledIds

    state.EnabledSet <- HashSet<string>(enabledIds, StringComparer.Ordinal)

    let labels = Dictionary<string, string>(StringComparer.Ordinal)

    for entry in entries do
      entry.Item
      |> ValueOption.iter(fun item ->
        labels[item.Id] <- ListViewInternals.labelOfItem item)

    state.LabelById <- labels

    let rowIds = HashSet<string>(StringComparer.Ordinal)

    for entry in entries do
      entry.Item |> ValueOption.iter(fun item -> rowIds.Add(item.Id) |> ignore)

    let staleIds = [|
      for id in state.Handles.Keys do
        if not(rowIds.Contains id) then
          id
    |]

    for id in staleIds do
      state.Handles.Remove(id) |> ignore

    let firstEnabled = enabledIds |> Array.tryHead |> Option.toValueOption

    state.ActiveId <-
      state.ActiveId
      |> ValueOption.filter(fun active -> state.EnabledSet.Contains active)
      |> ValueOption.orElse firstEnabled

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

    let activeHandle =
      state.ActiveId
      |> ValueOption.map(fun active -> handleFor(state, active))
      |> ValueOption.defaultValue null

    let listName =
      props.AccessibilityName
      |> ValueOption.filter(fun name -> not(isNull name))
      |> ValueOption.defaultValue "List"

    let rootHeight =
      input.Height
      |> ValueOption.defaultValue(Length.Px ListViewInternals.defaultHeightPx)

    let rowHeight = input.RowHeight

    let rows: MetroRows<ListEntry> = {
      Items = entries
      RowHeight = rowHeight
      KeyOf = (fun entry -> entry.Key)
      Build = (fun entry -> buildEntry(state, entry, rowHeight))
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
      Width = Length.Percent 100.0,
      Height = rootHeight,
      MinWidth = Length.Px 0.0,
      MinHeight = Length.Px 0.0,
      FlexGrow = (if input.Height.IsNone then 1.0 else 0.0),
      FlexShrink = 1.0,
      FlexDirection = FlexDirection.Column,
      Overflow = Overflow.Hidden,
      BackgroundColor = p.BackgroundAlt,
      BorderRadius = ListViewInternals.zeroRadius,
      Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.sm),
      Focusable = true,
      FocusTarget = activeHandle,
      OnKeyDown = (fun ev -> rootKeyDown(state, ev)),
      OnBlur = Callback<FocusEvent>(fun (_: FocusEvent) -> resetTypeAhead state),
      Accessibility =
        Accessibility(
          Role = AccessibilityRole.List,
          Name = listName,
          MultiSelectable = Nullable input.Multiple,
          Relationships =
            AccessibilityRelationships(ActiveDescendant = activeHandle)
        )
    )
      .Children([| virtualElement |])

  let create(onEvent: MetroListEvent -> unit) : MetroListViewCell =
    let state: ListState = {
      Handles = Dictionary<string, ElementHandle>(StringComparer.Ordinal)
      RootHandle = ElementHandle()
      ViewportHandle = ElementHandle()
      Raise = Unchecked.defaultof<MetroListEvent -> unit>
      Mode = MetroListSelectionMode.Single
      SelectedIds = Array.empty
      Entries = Array.empty
      EnabledIds = Array.empty
      EnabledSet = HashSet<string>(StringComparer.Ordinal)
      LabelById = Dictionary<string, string>(StringComparer.Ordinal)
      ActiveId = ValueNone
      AnchorId = ValueNone
      RightToLeft = false
      PointerModifiers = Unchecked.defaultof<KeyModifiers>
      PointerFromChild = false
      PointerPresses = 0
      TypeAheadPrefix = ""
      TypeAheadTick = 0L
    }

    let callback = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroListEvent> voption = ValueNone

    let cell = {
      new MetroListViewCell() with
        override this.View = buildView(state, this.Props)

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<MetroListEvent>(callback))

        override this.Build() : Blob = buildView(state, this.Props)
    }

    state.Raise <-
      (fun event ->
        match hostCallback with
        | ValueSome host -> host.Invoke(event)
        | ValueNone -> cell.Raise(callback, event))

    cell

[<Sealed; AbstractClass>]
type MetroListView =
  static member inline mount
    (
      [<InlineIfLambda>] onEvent: MetroListEvent -> unit,
      key: string,
      items: MetroListItem array,
      ?selectedIds: string array,
      [<Struct>] ?mode: MetroListSelectionMode,
      [<Struct>] ?rowHeight: float,
      [<Struct>] ?height: Length,
      ?accessibilityName: string,
      ?groupKey: (MetroListItem -> string)
    ) : Blob =
    Cell.Mount<MetroListViewProps, MetroListViewCell>(
      {
        MetroListView.defaults(items) with
            SelectedIds = Option.defaultValue Array.empty selectedIds
            Mode = ValueOption.defaultValue MetroListSelectionMode.Single mode
            RowHeight =
              ValueOption.defaultValue
                MetroListView.defaultRowHeightPx
                rowHeight
            Height = height
            AccessibilityName = accessibilityName |> Option.toValueOption
            GroupKey = ValueOption.ofOption groupKey
      },
      factory = (fun () -> MetroListView.create onEvent),
      key = key
    )
