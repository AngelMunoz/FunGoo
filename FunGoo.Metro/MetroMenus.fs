namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroMenuCommand = {
  Id: string
  Label: string
  IconName: string voption
  Shortcut: string voption
  Disabled: bool
}

[<Struct; NoComparison>]
type MetroMenuEntry =
  | Command of item: MetroMenuCommand
  | Submenu of item: MetroMenuCommand * children: MetroMenuEntry array
  | Separator of id: string

[<Struct; NoComparison>]
type MetroMenuEvent =
  | ItemClicked of id: string
  | OpenChanged of isOpen: bool

[<Struct; NoComparison>]
type MetroMenuFlyoutProps = {
  Open: bool
  Anchor: ElementHandle
  Items: MetroMenuEntry array
  Placement: PortalPlacement
  Width: Length voption
  AccessibilityName: string voption
}

[<AbstractClass>]
type MetroMenuFlyoutCell() =
  inherit Cell<MetroMenuFlyoutProps>()

  abstract View: Blob

  member this.Raise(callback: MetroMenuEvent -> unit, value: MetroMenuEvent) =
    callback value

  member this.RebuildCell() = this.Rebuild()


[<Struct; NoComparison>]
type MetroContextMenuProps = {
  Open: bool
  Position: Point
  Items: MetroMenuEntry array
  Width: Length voption
  AccessibilityName: string voption
}

[<AbstractClass>]
type MetroContextMenuCell() =
  inherit Cell<MetroContextMenuProps>()

  abstract View: Blob

  member this.Raise(callback: MetroMenuEvent -> unit, value: MetroMenuEvent) =
    callback value

  member this.RebuildCell() = this.Rebuild()


module MenuInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let metroBorder = Edges(Length.Px 2.0)

  let idOf(entry: MetroMenuEntry) : string =
    match entry with
    | MetroMenuEntry.Command cmd -> if isNull cmd.Id then "" else cmd.Id
    | MetroMenuEntry.Submenu(cmd, _) -> if isNull cmd.Id then "" else cmd.Id
    | MetroMenuEntry.Separator id -> if isNull id then "" else id

  let labelOf(cmd: MetroMenuCommand) : string =
    if not(String.IsNullOrEmpty cmd.Label) then cmd.Label
    elif isNull cmd.Id then ""
    else cmd.Id

  let commandOf(entry: MetroMenuEntry) : MetroMenuCommand voption =
    match entry with
    | MetroMenuEntry.Command cmd -> ValueSome cmd
    | MetroMenuEntry.Submenu(cmd, _) -> ValueSome cmd
    | MetroMenuEntry.Separator _ -> ValueNone

  let childrenOf(entry: MetroMenuEntry) : MetroMenuEntry array =
    match entry with
    | MetroMenuEntry.Submenu(_, children) ->
      if isNull children then Array.empty else children
    | _ -> Array.empty

  let hasChildren(entry: MetroMenuEntry) : bool = (childrenOf entry).Length > 0

  let isEligible(entry: MetroMenuEntry) : bool =
    match entry with
    | MetroMenuEntry.Separator _ -> false
    | MetroMenuEntry.Command cmd -> not cmd.Disabled
    | MetroMenuEntry.Submenu(cmd, _) -> not cmd.Disabled

  let findEntry
    (entries: MetroMenuEntry array, id: string)
    : MetroMenuEntry voption =
    entries
    |> Array.tryFind(fun entry -> idOf entry = id)
    |> Option.toValueOption

  let firstEligibleId(entries: MetroMenuEntry array) : string =
    entries
    |> Array.tryFind isEligible
    |> Option.map idOf
    |> Option.toValueOption
    |> ValueOption.defaultValue ""

  let rec normalizeEntry(entry: MetroMenuEntry) : MetroMenuEntry =
    match entry with
    | MetroMenuEntry.Separator id ->
      MetroMenuEntry.Separator(if String.IsNullOrEmpty id then "sep" else id)
    | MetroMenuEntry.Command cmd -> MetroMenuEntry.Command cmd
    | MetroMenuEntry.Submenu(cmd, children) ->
      let mapped = normalizeEntries children

      if mapped.Length = 0 then
        MetroMenuEntry.Command cmd
      else
        MetroMenuEntry.Submenu(cmd, mapped)

  and normalizeEntries(entries: MetroMenuEntry array) : MetroMenuEntry array =
    if isNull entries || entries.Length = 0 then
      Array.empty
    else
      entries |> Array.map normalizeEntry

  let rec collectIds
    (entries: MetroMenuEntry array, acc: ResizeArray<string>)
    : unit =
    for entry in entries do
      acc.Add(idOf entry)
      collectIds(childrenOf entry, acc)

  type MenuState = {
    Handles: Dictionary<string, ElementHandle>
    Path: ResizeArray<string>
    Active: Dictionary<int, string>
    Prefixes: Dictionary<int, string>
    LastTicks: Dictionary<int, int64>
    mutable WasOpen: bool
  }

  let createState() : MenuState = {
    Handles = Dictionary<string, ElementHandle>(StringComparer.Ordinal)
    Path = ResizeArray<string>()
    Active = Dictionary<int, string>()
    Prefixes = Dictionary<int, string>()
    LastTicks = Dictionary<int, int64>()
    WasOpen = false
  }

  type MenuViewArgs = {
    Open: bool
    Anchor: ElementHandle voption
    Point: Point voption
    Entries: MetroMenuEntry array
    Placement: PortalPlacement
    Width: Length voption
    AccessibilityName: string voption
  }

  let buildView
    (
      state: MenuState,
      args: MenuViewArgs,
      rebuild: unit -> unit,
      raiseEvent: MetroMenuEvent -> unit
    ) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent

    let scaledFont =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let rightToLeft =
      (match Goo.Theme.Read() with
       | null -> Nullable()
       | coreTheme -> coreTheme.Direction
       |> ValueOption.ofNullable)
        =
        ValueSome Direction.RightToLeft

    let submenuPlacement =
      if rightToLeft then
        PortalPlacement.LeftStart
      else
        PortalPlacement.RightStart

    let opensLeft = submenuPlacement = PortalPlacement.LeftStart
    let entries = normalizeEntries args.Entries

    let handleFor(id: string) : ElementHandle =
      match state.Handles.TryGetValue id with
      | true, handle -> handle
      | false, _ ->
        let handle = ElementHandle()
        state.Handles[id] <- handle
        handle

    let truncate(depth: int) : unit =
      while state.Path.Count > depth do
        state.Path.RemoveAt(state.Path.Count - 1)

    let setActiveFocus(depth: int, id: string) : unit =
      state.Active[depth] <- id
      let handle = handleFor id
      handle.Focus() |> ignore
      handle.ScrollIntoView() |> ignore
      rebuild()

    let openChildBody
      (depth: int, id: string, children: MetroMenuEntry array)
      : unit =
      if not(state.Path.Count > depth && state.Path[depth] = id) then
        truncate(depth)
        state.Path.Add(id)
        state.Active[depth + 1] <- firstEligibleId children

    let closeLevel(depth: int) : unit =
      if depth = 0 then
        raiseEvent(MetroMenuEvent.OpenChanged false)
      else
        let parentId =
          if state.Path.Count >= depth then
            state.Path[depth - 1]
          else
            ""

        truncate(depth - 1)

        if parentId <> "" then
          setActiveFocus(depth - 1, parentId)

    let typeAheadChar(event: KeyEvent, prefix: string) : string voption =
      let shift = event.Modifiers.HasShift

      match event.Key with
      | Key.Space -> if prefix = "" then ValueNone else ValueSome " "
      | key when key >= Key.A && key <= Key.Z ->
        ValueSome(string(char(int 'a' + int key - int Key.A)))
      | key when key >= Key.Number0 && key <= Key.Number9 ->
        let digits = if shift then ")!@#$%^&*(" else "0123456789"
        ValueSome(string(digits[int key - int Key.Number0]))
      | Key.Apostrophe -> ValueSome(if shift then "\"" else "'")
      | Key.Comma -> ValueSome(if shift then "<" else ",")
      | Key.Minus -> ValueSome(if shift then "_" else "-")
      | Key.Period -> ValueSome(if shift then ">" else ".")
      | Key.Slash -> ValueSome(if shift then "?" else "/")
      | Key.Semicolon -> ValueSome(if shift then ":" else ";")
      | Key.Equal -> ValueSome(if shift then "+" else "=")
      | Key.LeftBracket -> ValueSome(if shift then "{" else "[")
      | Key.BackSlash -> ValueSome(if shift then "|" else "\\")
      | Key.RightBracket -> ValueSome(if shift then "}" else "]")
      | Key.GraveAccent -> ValueSome(if shift then "~" else "`")
      | _ -> ValueNone

    let typeAhead
      (
        levelEntries: MetroMenuEntry array,
        depth: int,
        currentId: string,
        event: KeyEvent
      ) : bool =
      if
        event.IsComposing
        || event.Modifiers.HasCtrl
        || event.Modifiers.HasAlt
        || event.Modifiers.HasSuper
      then
        false
      else
        let mutable prefix =
          match state.Prefixes.TryGetValue depth with
          | true, stored -> stored
          | false, _ -> ""

        let mutable lastTick =
          match state.LastTicks.TryGetValue depth with
          | true, stored -> stored
          | false, _ -> 0L

        let now = Environment.TickCount64

        if now - lastTick > 700L then
          prefix <- ""

        match typeAheadChar(event, prefix) with
        | ValueNone ->
          state.Prefixes[depth] <- ""
          false
        | ValueSome text ->
          let combined = if prefix = text then text else prefix + text
          prefix <- combined
          lastTick <- now
          state.Prefixes[depth] <- combined
          state.LastTicks[depth] <- now

          let searchable =
            levelEntries |> Array.filter isEligible |> Array.map idOf

          if searchable.Length = 0 then
            false
          else
            let activeIndex =
              searchable
              |> Array.tryFindIndex(fun candidate -> candidate = currentId)
              |> Option.defaultValue -1

            let start =
              if combined.Length = 1 then
                activeIndex + 1
              else
                max 0 activeIndex

            let mutable found = ""

            let mutable offset = 0

            while offset < searchable.Length && found = "" do
              let candidate = searchable[(start + offset) % searchable.Length]

              let label =
                findEntry(levelEntries, candidate)
                |> ValueOption.bind commandOf
                |> ValueOption.map labelOf
                |> ValueOption.defaultValue candidate

              if
                label.StartsWith(combined, StringComparison.OrdinalIgnoreCase)
              then
                found <- candidate

              offset <- offset + 1

            if found = "" then
              false
            else
              event.PreventDefault()
              event.StopPropagation()
              setActiveFocus(depth, found)
              true

    let hover
      (levelEntries: MetroMenuEntry array, depth: int, id: string)
      : unit =
      match findEntry(levelEntries, id) with
      | ValueSome entry when isEligible entry ->
        state.Active[depth] <- id
        let handle = handleFor id
        handle.Focus() |> ignore
        handle.ScrollIntoView() |> ignore

        if hasChildren entry then
          openChildBody(depth, id, childrenOf entry)
        else
          truncate(depth)

        rebuild()
      | _ -> ()

    let activate
      (levelEntries: MetroMenuEntry array, depth: int, id: string)
      : unit =
      match findEntry(levelEntries, id) with
      | ValueSome entry when isEligible entry ->
        if hasChildren entry then
          openChildBody(depth, id, childrenOf entry)
          rebuild()
        else
          raiseEvent(MetroMenuEvent.ItemClicked id)
          raiseEvent(MetroMenuEvent.OpenChanged false)
      | _ -> ()

    let keyDown
      (
        levelEntries: MetroMenuEntry array,
        depth: int,
        id: string,
        event: KeyEvent
      ) : bool =
      if event.Key = Key.Escape then
        event.PreventDefault()
        event.StopPropagation()
        closeLevel(depth)
        true
      elif typeAhead(levelEntries, depth, id, event) then
        true
      else
        let roving: MetroRovingFocus = {
          Ids = levelEntries |> Array.map idOf
          ActiveId = ValueSome id
          Orientation = AccessibilityOrientation.Vertical
          Columns = 1
          Wrap = true
          RightToLeft = rightToLeft
          IsDisabled =
            (fun candidate ->
              findEntry(levelEntries, candidate)
              |> ValueOption.map isEligible
              |> ValueOption.defaultValue false
              |> not)
          OnMove = (fun nextId -> setActiveFocus(depth, nextId))
        }

        if MetroRovingFocus.handle(roving, event) then
          true
        else
          let openKey = if opensLeft then Key.Left else Key.Right
          let closeKey = if opensLeft then Key.Right else Key.Left

          if event.Key = openKey then
            event.PreventDefault()
            event.StopPropagation()

            match findEntry(levelEntries, id) with
            | ValueSome entry when hasChildren entry ->
              openChildBody(depth, id, childrenOf entry)
              rebuild()
            | _ -> ()

            true
          elif event.Key = closeKey && depth > 0 then
            event.PreventDefault()
            event.StopPropagation()
            closeLevel(depth)
            true
          else
            false

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = a.Base,
        OutlineOffset = Length.Px 2.0
      )

    let rec level
      (
        depth: int,
        levelEntries: MetroMenuEntry array,
        anchor: ElementHandle voption,
        point: Point voption,
        name: string
      ) : Blob =
      let prior =
        match state.Active.TryGetValue depth with
        | true, stored -> stored
        | false, _ -> ""

      let eligiblePrior =
        findEntry(levelEntries, prior) |> ValueOption.exists isEligible

      let selected =
        if eligiblePrior then
          prior
        else
          firstEligibleId levelEntries

      state.Active[depth] <- selected

      let rows = ResizeArray<Blob>()

      for entry in levelEntries do
        let id = idOf entry

        match entry with
        | MetroMenuEntry.Separator _ ->
          rows.Add(
            Container(
              Key = id,
              Height = Length.Px 1.0,
              Margin = Edges(Length.Px 8.0, Length.Px 0.0),
              BackgroundColor = p.Border,
              Accessibility = Accessibility(Role = AccessibilityRole.None)
            )
          )
        | MetroMenuEntry.Command cmd
        | MetroMenuEntry.Submenu(cmd, _) ->
          let disabled = cmd.Disabled
          let label = labelOf cmd
          let fg = if disabled then p.ForegroundDisabled else p.Foreground
          let children = childrenOf entry
          let entryHasChildren = children.Length > 0

          let pathIsOpen =
            entryHasChildren
            && state.Path.Count > depth
            && state.Path[depth] = id

          let parts = ResizeArray<Blob>()

          cmd.IconName
          |> ValueOption.iter(fun iconName ->
            if
              not(String.IsNullOrEmpty iconName)
              && not(String.IsNullOrEmpty id)
            then
              parts.Add(MetroIcons.Create(iconName, 16.0, fg)))

          parts.Add(
            Text(
              Content = label,
              FontFamily = theme.FontFamily,
              FontSize = Length.Px scaledFont,
              Color = fg,
              FlexGrow = 1.0,
              TextWrap = TextWrap.NoWrap,
              TextTrimming = TextTrimming.Ellipsis
            )
          )

          cmd.Shortcut
          |> ValueOption.iter(fun shortcut ->
            if not(String.IsNullOrEmpty shortcut) then
              parts.Add(
                Text(
                  Content = shortcut,
                  FontFamily = theme.MonoFontFamily,
                  FontSize = Length.Px scaledFont,
                  Color =
                    (if disabled then
                       p.ForegroundDisabled
                     else
                       p.ForegroundSecondary),
                  TextWrap = TextWrap.NoWrap
                )
              ))

          if entryHasChildren then
            parts.Add(
              Text(
                Content = (if opensLeft then "‹" else "›"),
                FontFamily = theme.FontFamily,
                FontSize = Length.Px scaledFont,
                Color =
                  (if disabled then
                     p.ForegroundDisabled
                   else
                     p.ForegroundSecondary),
                Accessibility = Accessibility(Hidden = true)
              )
            )

          rows.Add(
            Button(
              Key = id,
              Handle = handleFor id,
              MinHeight = Length.Px 32.0,
              Padding = Edges(Length.Px 4.0, Length.Px 12.0),
              BackgroundColor =
                (if selected = id then p.Hover else Color.Transparent),
              Cursor = (if disabled then Cursor.Default else Cursor.Pointer),
              TabStop = (selected = id && not disabled),
              Focusable = not disabled,
              Disabled = disabled,
              BorderRadius = zeroRadius,
              BoxShadows = emptyShadows,
              Color = fg,
              FlexDirection = FlexDirection.Row,
              AlignItems = AlignItems.Center,
              Gap = Length.Px 8.0,
              HoverStyle = Style(BackgroundColor = p.Hover),
              ActiveStyle = Style(BackgroundColor = p.Active),
              FocusStyle = focusStyle,
              TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
              TransitionEasing = Easing.EaseOut,
              OnClick = Callback(fun () -> activate(levelEntries, depth, id)),
              OnFocus =
                Callback<FocusEvent>(fun (_: FocusEvent) ->
                  let current =
                    match state.Active.TryGetValue depth with
                    | true, stored -> stored
                    | false, _ -> ""

                  if current <> id then
                    state.Active[depth] <- id
                    rebuild()),
              OnPointerEnter =
                (fun (_: PointerEvent) -> hover(levelEntries, depth, id)),
              OnKeyDown =
                (fun keyEvent -> keyDown(levelEntries, depth, id, keyEvent)),
              Accessibility =
                Accessibility(
                  Role = AccessibilityRole.MenuItem,
                  Name = label,
                  Expanded =
                    (if entryHasChildren then
                       Nullable pathIsOpen
                     else
                       Nullable())
                )
            )
              .Children(parts.ToArray())
          )

      let rowsBox =
        Container(FlexDirection = FlexDirection.Column, Gap = Length.Px 2.0)
          .Children(rows.ToArray())

      let panelWidth = args.Width |> ValueOption.defaultValue Length.Auto

      let panelMinWidth =
        match args.Width with
        | ValueSome _ -> Length.Px 0.0
        | ValueNone -> Length.Px 180.0

      let panel =
        Container(
          Key = "menu-panel",
          FlexDirection = FlexDirection.Column,
          Width = panelWidth,
          MinWidth = panelMinWidth,
          Padding = Edges(Length.Px 4.0),
          BorderRadius = zeroRadius,
          BoxShadows = emptyShadows,
          BorderWidth = metroBorder,
          BorderColor =
            Edges<Color>(
              if theme.HighContrast then p.Foreground else p.BorderStrong
            ),
          BackgroundColor = p.BackgroundAlt,
          Accessibility =
            Accessibility(Role = AccessibilityRole.Menu, Name = name)
        )
          .Children([| rowsBox :> Blob |])

      let initialFocus =
        if selected = "" then
          (null: ElementHandle)
        else
          handleFor selected

      let portalBlob: Blob =
        match anchor, point with
        | ValueSome anchorHandle, _ ->
          let portal =
            Portal(
              Key = "menu-portal-" + string depth,
              Anchor = anchorHandle,
              Placement =
                (if depth = 0 then args.Placement else submenuPlacement),
              ZIndex = 20,
              BorderRadius = zeroRadius,
              BoxShadows = emptyShadows,
              FocusScope =
                FocusScopeOptions(
                  Modal = false,
                  RestoreFocus = true,
                  InitialFocus = initialFocus
                )
            )

          if depth = 0 then
            portal.OnDismiss <-
              Callback<PopupDismissReason>(fun (_: PopupDismissReason) ->
                raiseEvent(MetroMenuEvent.OpenChanged false))

          portal.Add(panel)
          portal
        | _, ValueSome origin ->
          let placed =
            Container(
              Position = PositionType.Absolute,
              Left = Length.Px origin.X,
              Top = Length.Px origin.Y
            )
              .Children([| panel :> Blob |])

          let portal =
            Portal(
              Key = "menu-portal-" + string depth,
              ZIndex = 20,
              BorderRadius = zeroRadius,
              BoxShadows = emptyShadows,
              FocusScope =
                FocusScopeOptions(
                  Modal = false,
                  RestoreFocus = true,
                  InitialFocus = initialFocus
                ),
              OnDismiss =
                Callback<PopupDismissReason>(fun (_: PopupDismissReason) ->
                  raiseEvent(MetroMenuEvent.OpenChanged false))
            )

          portal.Add(placed)
          portal
        | ValueNone, ValueNone -> panel

      let parts = ResizeArray<Blob>()
      parts.Add(portalBlob)

      if depth < 64 && state.Path.Count > depth then
        let parentId = state.Path[depth]

        match findEntry(levelEntries, parentId) with
        | ValueSome parent when hasChildren parent ->
          let parentLabel =
            commandOf parent
            |> ValueOption.map labelOf
            |> ValueOption.defaultValue parentId

          parts.Add(
            level(
              depth + 1,
              childrenOf parent,
              ValueSome(handleFor parentId),
              ValueNone,
              parentLabel
            )
          )
        | _ -> truncate(depth)

      Container(Key = "menu-level-" + string depth).Children(parts.ToArray())

    if not args.Open then
      state.Path.Clear()
      state.Active.Clear()
      state.Prefixes.Clear()
      state.LastTicks.Clear()
      state.WasOpen <- false

      Container(
        Key = "menu-closed",
        HitTestSelf = false,
        Accessibility =
          Accessibility(Role = AccessibilityRole.None, Hidden = true)
      )
    else
      if not state.WasOpen then
        state.Path.Clear()
        state.Active.Clear()
        state.WasOpen <- true

      let allIds = ResizeArray<string>()
      collectIds(entries, allIds)

      let staleIds = [|
        for id in state.Handles.Keys do
          if not(allIds.Contains id) then
            id
      |]

      for id in staleIds do
        state.Handles.Remove id |> ignore

      let menuName =
        args.AccessibilityName
        |> ValueOption.filter(fun value -> not(isNull value))
        |> ValueOption.defaultValue "Menu"

      level(0, entries, args.Anchor, args.Point, menuName)

[<RequireQualifiedAccess>]
module MetroMenuFlyout =

  let item(id: string, label: string) : MetroMenuEntry =
    MetroMenuEntry.Command {
      Id = id
      Label = label
      IconName = ValueNone
      Shortcut = ValueNone
      Disabled = false
    }

  let iconItem(id: string, label: string, iconName: string) : MetroMenuEntry =
    MetroMenuEntry.Command {
      Id = id
      Label = label
      IconName = ValueSome iconName
      Shortcut = ValueNone
      Disabled = false
    }

  let submenu
    (id: string, label: string, children: MetroMenuEntry array)
    : MetroMenuEntry =
    MetroMenuEntry.Submenu(
      {
        Id = id
        Label = label
        IconName = ValueNone
        Shortcut = ValueNone
        Disabled = false
      },
      (if isNull children then Array.empty else children)
    )

  let separator(id: string) : MetroMenuEntry = MetroMenuEntry.Separator id

  let defaults
    (anchor: ElementHandle, items: MetroMenuEntry array, isOpen: bool)
    : MetroMenuFlyoutProps = {
    Open = isOpen
    Anchor = anchor
    Items = items
    Placement = PortalPlacement.BottomStart
    Width = ValueNone
    AccessibilityName = ValueNone
  }

  let mapEntries(entries: MetroMenuEntry array) : MetroMenuEntry array =
    MenuInternals.normalizeEntries entries

  let create(onEvent: MetroMenuEvent -> unit) : MetroMenuFlyoutCell =
    let state = MenuInternals.createState()
    let mutable self: MetroMenuFlyoutCell voption = ValueNone
    let mutable lastView: Blob = Unchecked.defaultof<Blob>
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroMenuEvent> voption = ValueNone

    let rebuild() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let raiseEvent(value: MetroMenuEvent) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, value))

    {
      new MetroMenuFlyoutCell() with
        override _.View = lastView

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<MetroMenuEvent>(onEventAction))

        override this.Build() : Blob =
          self <- ValueSome this

          let props = this.Props

          let effectiveOpen = props.Open && not(isNull props.Anchor)

          let view =
            MenuInternals.buildView(
              state,
              {
                Open = effectiveOpen
                Anchor =
                  (if isNull props.Anchor then
                     ValueNone
                   else
                     ValueSome props.Anchor)
                Point = ValueNone
                Entries = props.Items
                Placement = props.Placement
                Width = props.Width
                AccessibilityName = props.AccessibilityName
              },
              rebuild,
              raiseEvent
            )

          lastView <- view
          view
    }



[<Sealed; AbstractClass>]
type MetroMenuFlyout =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: MetroMenuEvent -> unit,
      anchor: ElementHandle,
      items: MetroMenuEntry array,
      isOpen: bool,
      [<Struct>] ?placement: PortalPlacement,
      [<Struct>] ?width: Length,
      ?accessibilityName: string
    ) : Blob =
    let props = {
      MetroMenuFlyout.defaults(anchor, items, isOpen) with
          Placement =
            ValueOption.defaultValue PortalPlacement.BottomStart placement
          Width = width
          AccessibilityName = accessibilityName |> Option.toValueOption
    }

    Cell.Mount<MetroMenuFlyoutProps, MetroMenuFlyoutCell>(
      props,
      factory = (fun () -> MetroMenuFlyout.create(onEvent)),
      key = key
    )

[<RequireQualifiedAccess>]
module MetroContextMenu =

  let defaults
    (position: Point, items: MetroMenuEntry array, isOpen: bool)
    : MetroContextMenuProps = {
    Open = isOpen
    Position = position
    Items = items
    Width = ValueNone
    AccessibilityName = ValueSome "Context menu"
  }

  let target(child: Blob, onRequest: Point -> unit) : Blob =
    let wrapper =
      Container(
        FlexDirection = FlexDirection.Column,
        OnPointerDown =
          Callback<PointerEvent>(
            (fun e ->
              if e.Button = PointerButton.Secondary then
                onRequest e.WindowPosition)
          )
      )

    if not(isNull child) then
      wrapper.Add(child)

    wrapper

  let create(onEvent: MetroMenuEvent -> unit) : MetroContextMenuCell =
    let state = MenuInternals.createState()
    let mutable self: MetroContextMenuCell voption = ValueNone
    let mutable lastView: Blob = Unchecked.defaultof<Blob>
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroMenuEvent> voption = ValueNone

    let rebuild() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let raiseEvent(value: MetroMenuEvent) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, value))

    {
      new MetroContextMenuCell() with
        override _.View = lastView

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<MetroMenuEvent>(onEventAction))

        override this.Build() : Blob =
          self <- ValueSome this

          let props = this.Props

          let view =
            MenuInternals.buildView(
              state,
              {
                Open = props.Open
                Anchor = ValueNone
                Point = ValueSome props.Position
                Entries = props.Items
                Placement = PortalPlacement.BottomStart
                Width = props.Width
                AccessibilityName = props.AccessibilityName
              },
              rebuild,
              raiseEvent
            )

          lastView <- view
          view
    }



[<Sealed; AbstractClass>]
type MetroContextMenu =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: MetroMenuEvent -> unit,
      position: Point,
      items: MetroMenuEntry array,
      isOpen: bool,
      [<Struct>] ?width: Length,
      ?accessibilityName: string
    ) : Blob =
    let props = {
      MetroContextMenu.defaults(position, items, isOpen) with
          Width = width
          AccessibilityName =
            accessibilityName
            |> Option.map ValueSome
            |> Option.defaultValue(ValueSome "Context menu")
    }

    Cell.Mount<MetroContextMenuProps, MetroContextMenuCell>(
      props,
      factory = (fun () -> MetroContextMenu.create(onEvent)),
      key = key
    )
