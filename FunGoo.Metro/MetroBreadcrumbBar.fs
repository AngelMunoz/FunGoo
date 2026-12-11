namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroBreadcrumbItem = {
  Id: string
  Text: string
  IconName: string voption
}

[<Struct; NoComparison>]
type MetroBreadcrumbProps = {
  Items: MetroBreadcrumbItem array
  KeepStart: int
  KeepEnd: int
  AccessibilityName: string voption
}

[<AbstractClass>]
type MetroBreadcrumbCell() =
  inherit Cell<MetroBreadcrumbProps>()

  abstract View: Blob

  member this.Raise(callback: string -> unit, value: string) = callback value

  member this.RebuildCell() = this.Rebuild()

[<RequireQualifiedAccess>]
module MetroBreadcrumbBar =

  let item(id: string, label: string) : MetroBreadcrumbItem = {
    Id = id
    Text = label
    IconName = ValueNone
  }

  let iconItem
    (id: string, label: string, iconName: string)
    : MetroBreadcrumbItem = {
    Id = id
    Text = label
    IconName = ValueSome iconName
  }

  let defaults(items: MetroBreadcrumbItem array) : MetroBreadcrumbProps = {
    Items = items
    KeepStart = 1
    KeepEnd = 2
    AccessibilityName = ValueNone
  }

  let create(onSelect: string -> unit) : MetroBreadcrumbCell =
    let handles = Dictionary<string, ElementHandle>(StringComparer.Ordinal)
    let menuHandles = Dictionary<string, ElementHandle>(StringComparer.Ordinal)
    let widths = Dictionary<string, float>(StringComparer.Ordinal)
    let rootHandle = ElementHandle()
    let overflowHandle = ElementHandle()
    let separatorHandle = ElementHandle()
    let mutable active: string voption = ValueNone
    let mutable firstHidden = -1
    let mutable lastHidden = -1
    let mutable menuOpen = false
    let mutable subscribed = false
    let mutable self: MetroBreadcrumbCell voption = ValueNone
    let mutable lastView: Blob = Unchecked.defaultof<Blob>
    let mutable lastSourceItems: MetroBreadcrumbItem array = null
    let mutable lastFontPx = 0.0
    let mutable lastSpacingPx = 0.0
    let mutable stateIds: string array = Array.empty
    let mutable stateKeepStart = 1
    let mutable stateKeepEnd = 1
    let mutable stateSpacingPx = MetroSpacing.sm
    let mutable stateFontPx = 14.0
    let mutable stateControlPaddingPx = MetroSpacing.md

    let onSelectAction = onSelect

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<string> voption = ValueNone

    let rebuildCell() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let raiseSelect(id: string) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(id)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onSelectAction, id))

    let clampInt(value: int, low: int, high: int) : int =
      max low (min high value)

    let measure() : unit =
      if not(rootHandle.IsMounted) || rootHandle.ContentBox.Width <= 0.0 then
        ()
      else
        let items = stateIds
        let measured = widths.Count = items.Length

        for id in items do
          match handles.TryGetValue id with
          | true, handle when
            handle.IsMounted
            && handle.BorderBox.Width > 0.0
            && not(widths.ContainsKey id)
            ->
            widths[id] <- handle.BorderBox.Width
          | _ -> ()

        if widths.Count <> items.Length then
          ()
        else
          let gap =
            stateSpacingPx * 2.0
            + (if separatorHandle.IsMounted then
                 separatorHandle.BorderBox.Width
               else
                 stateFontPx)

          let mutable total = float(max 0 (items.Length - 1)) * gap

          for id in items do
            total <- total + widths[id]

          let mutable hiddenStart = -1
          let mutable hiddenEnd = -1

          if total > rootHandle.ContentBox.Width && items.Length > 2 then
            hiddenStart <- clampInt(stateKeepStart, 1, items.Length - 2)

            hiddenEnd <-
              items.Length
              - clampInt(stateKeepEnd, 1, items.Length - hiddenStart - 1)
              - 1

            let overflowWidth =
              if overflowHandle.IsMounted then
                overflowHandle.BorderBox.Width
              else
                stateFontPx + stateControlPaddingPx * 2.0

            let mutable shown = total + overflowWidth + gap

            for index in hiddenStart..hiddenEnd do
              shown <- shown - widths[items[index]] - gap

            while shown > rootHandle.ContentBox.Width
                  && hiddenEnd < items.Length - 2 do
              hiddenEnd <- hiddenEnd + 1
              shown <- shown - widths[items[hiddenEnd]] - gap

            while shown > rootHandle.ContentBox.Width && hiddenStart > 1 do
              hiddenStart <- hiddenStart - 1
              shown <- shown - widths[items[hiddenStart]] - gap

          if
            not measured
            || hiddenStart <> firstHidden
            || hiddenEnd <> lastHidden
          then
            firstHidden <- hiddenStart
            lastHidden <- hiddenEnd
            rebuildCell()

    let handleFor(id: string) : ElementHandle =
      match handles.TryGetValue id with
      | true, handle -> handle
      | false, _ ->
        let handle = ElementHandle()
        handle.add_MetricsChanged(fun _ -> measure())
        handles[id] <- handle
        handle

    let menuHandleFor(id: string) : ElementHandle =
      match menuHandles.TryGetValue id with
      | true, handle -> handle
      | false, _ ->
        let handle = ElementHandle()
        menuHandles[id] <- handle
        handle

    let view(props: MetroBreadcrumbProps) : Blob =
      let theme = Metro.read()
      let p = theme.Palette
      let a = theme.Accent

      let items: MetroBreadcrumbItem array =
        if isNull props.Items then Array.empty else props.Items

      let idOf(item: MetroBreadcrumbItem) : string =
        if isNull item.Id then "" else item.Id

      let labelOf(item: MetroBreadcrumbItem) : string =
        if isNull item.Text then idOf item else item.Text

      let seen = HashSet<string>(StringComparer.Ordinal)

      for item in items do
        let id = item.Id

        if String.IsNullOrEmpty id || not(seen.Add id) then
          raise(ArgumentException("Breadcrumb IDs must be nonempty and unique"))

      let ids = items |> Array.map idOf

      let staleIds = [|
        for id in handles.Keys do
          if not(Array.contains id ids) then
            id
      |]

      for id in staleIds do
        handles.Remove id |> ignore

      let scaledFont =
        MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

      let spacingPx = MetroSpacing.sm
      let controlPaddingPx = MetroSpacing.md

      if
        not(Object.ReferenceEquals(lastSourceItems, props.Items))
        || lastFontPx <> scaledFont
        || lastSpacingPx <> spacingPx
      then
        widths.Clear()
        firstHidden <- -1
        lastHidden <- -1
        menuOpen <- false
        lastSourceItems <- props.Items
        lastFontPx <- scaledFont
        lastSpacingPx <- spacingPx

      stateIds <- ids
      stateKeepStart <- max 1 props.KeepStart
      stateKeepEnd <- max 1 props.KeepEnd
      stateSpacingPx <- spacingPx
      stateFontPx <- scaledFont
      stateControlPaddingPx <- controlPaddingPx

      let mutable overflowId = "overflow"

      while Array.contains overflowId ids do
        overflowId <- overflowId + ":"

      active <-
        active
        |> ValueOption.filter(fun candidate ->
          candidate = overflowId || Array.contains candidate ids)

      let visibleIds = ResizeArray<string>()

      for index = 0 to items.Length - 1 do
        if index = firstHidden then
          visibleIds.Add(overflowId)

        if firstHidden < 0 || index < firstHidden || index > lastHidden then
          visibleIds.Add(ids[index])

      let coreDirection =
        match Goo.Theme.Read() with
        | null -> Nullable()
        | coreTheme -> coreTheme.Direction

      let rightToLeft =
        (coreDirection |> ValueOption.ofNullable) =
          ValueSome Direction.RightToLeft

      let focusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = a.Base,
          OutlineOffset = Length.Px 2.0
        )

      let groupName =
        props.AccessibilityName
        |> ValueOption.filter(fun name -> not(isNull name))
        |> ValueOption.defaultValue "Breadcrumb"

      let moveTo(nextId: string) : unit =
        active <- ValueSome nextId

        let handle =
          if nextId = overflowId then
            overflowHandle
          else
            handleFor nextId

        handle.Focus() |> ignore
        rebuildCell()

      let sharedFocus: MetroRovingFocus = {
        Ids = visibleIds.ToArray()
        ActiveId = active
        Orientation = AccessibilityOrientation.Horizontal
        Columns = 1
        Wrap = true
        RightToLeft = rightToLeft
        IsDisabled = (fun _ -> false)
        OnMove = moveTo
      }

      let segmentContent(item: MetroBreadcrumbItem, isCurrent: bool) : Blob =
        let id = idOf item
        let label = labelOf item

        let text =
          Text(
            Content = label,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px scaledFont,
            Color = (if isCurrent then p.Foreground else a.Base),
            TextWrap = TextWrap.NoWrap,
            TextTrimming = TextTrimming.Ellipsis
          )

        let parts = ResizeArray<Blob>()

        item.IconName
        |> ValueOption.iter(fun name ->
          if
            not(String.IsNullOrWhiteSpace name) && not(String.IsNullOrEmpty id)
          then
            parts.Add(MetroIcons.Create(name, 16.0, p.Foreground)))

        parts.Add(text)

        Container(
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          Gap = Length.Px spacingPx
        )
          .Children(parts.ToArray())

      let segmentButton(item: MetroBreadcrumbItem) : Blob =
        let id = idOf item
        let label = labelOf item

        let roving: MetroRovingFocus = {
          sharedFocus with
              ActiveId = ValueSome id
        }

        Button(
          Key = id,
          Handle = handleFor id,
          FlexShrink = 0.0,
          MinHeight = Length.Px 32.0,
          Padding = Edges(Length.Px 0.0, Length.Px controlPaddingPx),
          BackgroundColor = Color.Transparent,
          Cursor = Cursor.Pointer,
          TabStop = MetroRovingFocus.tabStop(sharedFocus, id),
          HoverStyle = Style(BackgroundColor = p.Hover),
          ActiveStyle = Style(BackgroundColor = p.Active),
          FocusStyle = focusStyle,
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          OnClick = Callback(fun () -> raiseSelect id),
          OnFocus =
            Callback<FocusEvent>(fun (_: FocusEvent) ->
              if active <> ValueSome id then
                active <- ValueSome id
                rebuildCell()),
          OnKeyDown =
            (fun keyEvent -> MetroRovingFocus.handle(roving, keyEvent)),
          Accessibility =
            Accessibility(Role = AccessibilityRole.Link, Name = label)
        )
          .Children([| segmentContent(item, false) |])

      let currentSegment(item: MetroBreadcrumbItem) : Blob =
        let id = idOf item
        let label = labelOf item

        Container(
          Key = id,
          Handle = handleFor id,
          MinWidth = Length.Px 0.0,
          FlexShrink = (if widths.Count = items.Length then 1.0 else 0.0),
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.Text,
              Name = label,
              Description = "Current location"
            )
        )
          .Children([| segmentContent(item, true) |])

      let overflowButton() : Blob =
        let roving: MetroRovingFocus = {
          sharedFocus with
              ActiveId = ValueSome overflowId
        }

        Button(
          Key = overflowId,
          Handle = overflowHandle,
          FlexShrink = 0.0,
          MinHeight = Length.Px 32.0,
          Padding = Edges(Length.Px 0.0, Length.Px controlPaddingPx),
          BackgroundColor = Color.Transparent,
          Cursor = Cursor.Pointer,
          TabStop = MetroRovingFocus.tabStop(sharedFocus, overflowId),
          HoverStyle = Style(BackgroundColor = p.Hover),
          ActiveStyle = Style(BackgroundColor = p.Active),
          FocusStyle = focusStyle,
          TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
          TransitionEasing = Easing.EaseOut,
          OnClick =
            Callback(fun () ->
              menuOpen <- true
              rebuildCell()),
          OnFocus =
            Callback<FocusEvent>(fun (_: FocusEvent) ->
              if active <> ValueSome overflowId then
                active <- ValueSome overflowId
                rebuildCell()),
          OnKeyDown =
            (fun keyEvent -> MetroRovingFocus.handle(roving, keyEvent)),
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.Button,
              Name = "Show hidden path",
              Expanded = menuOpen
            )
        )
          .Children(
            [|
              Text(
                Content = "…",
                FontFamily = theme.FontFamily,
                FontSize = Length.Px scaledFont,
                Color = p.ForegroundSecondary
              )
              :> Blob

            |]
          )

      let chevron(isFirst: bool) : Blob =
        Text(
          Content = "›",
          FlexShrink = 0.0,
          Color = p.ForegroundSecondary,
          Handle = (if isFirst then separatorHandle else (null: ElementHandle)),
          Accessibility = Accessibility(Hidden = true)
        )

      let children = ResizeArray<Blob>()

      for index = 0 to items.Length - 1 do
        if index = firstHidden then
          children.Add(overflowButton())
          children.Add(chevron(children.Count = 1))

        if firstHidden < 0 || index < firstHidden || index > lastHidden then
          let item = items[index]
          let isCurrent = index = items.Length - 1

          if isCurrent then
            children.Add(currentSegment item)
          else
            children.Add(segmentButton item)

            if index < items.Length - 1 then
              children.Add(chevron(children.Count = 1))

      let root =
        Container(
          Handle = rootHandle,
          Direction = coreDirection,
          Width = Length.Percent 100.0,
          MinWidth = Length.Px 0.0,
          FlexDirection = FlexDirection.Row,
          AlignItems = AlignItems.Center,
          Gap = Length.Px spacingPx,
          OverflowX = Overflow.Hidden,
          OverflowY = Overflow.Hidden,
          Accessibility =
            Accessibility(Role = AccessibilityRole.Group, Name = groupName)
        )
          .Children(children.ToArray())

      let menuPortal() : Blob =
        let hiddenItems = [|
          for index in firstHidden..lastHidden do
            items[index]
        |]

        let hiddenIds = hiddenItems |> Array.map idOf

        let staleMenuIds = [|
          for id in menuHandles.Keys do
            if not(Array.contains id hiddenIds) then
              id
        |]

        for id in staleMenuIds do
          menuHandles.Remove id |> ignore

        let pickMenu(id: string) : unit =
          menuOpen <- false
          raiseSelect id

        let rows = ResizeArray<Blob>()

        for index = 0 to hiddenItems.Length - 1 do
          let item = hiddenItems[index]
          let id = idOf item
          let label = labelOf item

          let roving: MetroRovingFocus = {
            Ids = hiddenIds
            ActiveId = ValueSome id
            Orientation = AccessibilityOrientation.Vertical
            Columns = 1
            Wrap = true
            RightToLeft = false
            IsDisabled = (fun _ -> false)
            OnMove = (fun nextId -> (menuHandleFor nextId).Focus() |> ignore)
          }

          let row =
            Button(
              Key = "menu-" + id,
              Handle = menuHandleFor id,
              MinHeight = Length.Px 32.0,
              Padding = Edges(Length.Px 0.0, Length.Px controlPaddingPx),
              BackgroundColor = Color.Transparent,
              Cursor = Cursor.Pointer,
              TabStop = (index = 0),
              HoverStyle = Style(BackgroundColor = p.Hover),
              ActiveStyle = Style(BackgroundColor = p.Active),
              FocusStyle = focusStyle,
              TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
              TransitionEasing = Easing.EaseOut,
              OnClick = Callback(fun () -> pickMenu id),
              OnKeyDown =
                (fun keyEvent ->
                  if keyEvent.Key = Key.Escape then
                    menuOpen <- false
                    rebuildCell()
                    true
                  else
                    MetroRovingFocus.handle(roving, keyEvent)),
              Accessibility =
                Accessibility(Role = AccessibilityRole.MenuItem, Name = label)
            )
              .Children(
                [|
                  Text(
                    Content = label,
                    FontFamily = theme.FontFamily,
                    FontSize = Length.Px scaledFont,
                    Color = p.Foreground,
                    TextWrap = TextWrap.NoWrap,
                    TextTrimming = TextTrimming.Ellipsis
                  )
                  :> Blob

                |]
              )

          rows.Add(row)

        let panel =
          Container(
            Key = "breadcrumb-menu",
            FlexDirection = FlexDirection.Column,
            MinWidth = Length.Px 180.0,
            Padding = Edges(Length.Px 4.0),
            BackgroundColor = p.BackgroundAlt,
            BorderWidth = Edges(Length.Px 2.0),
            BorderColor =
              Edges<Color>(
                if theme.HighContrast then p.Foreground else p.BorderStrong
              ),
            Accessibility =
              Accessibility(
                Role = AccessibilityRole.Menu,
                Name = "Path locations"
              )
          )
            .Children(rows.ToArray())

        let portal =
          Portal(
            Key = "breadcrumb-menu-portal",
            Anchor = overflowHandle,
            Placement =
              (if rightToLeft then
                 PortalPlacement.BottomEnd
               else
                 PortalPlacement.BottomStart),
            ZIndex = 20,
            FocusScope = FocusScopeOptions(Modal = false, RestoreFocus = true),
            OnDismiss =
              Callback<PopupDismissReason>(fun _ ->
                menuOpen <- false
                rebuildCell())
          )

        portal.Add(panel)
        portal

      let outerChildren = ResizeArray<Blob>()
      outerChildren.Add(root)

      if menuOpen && firstHidden >= 0 && lastHidden >= firstHidden then
        outerChildren.Add(menuPortal())

      Container(MinWidth = Length.Px 0.0, Width = Length.Percent 100.0)
        .Children(outerChildren.ToArray())

    {
      new MetroBreadcrumbCell() with
        override _.View = lastView

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <- ValueSome(Callback<string>(onSelectAction))

        override this.Build() : Blob =
          self <- ValueSome this

          if not subscribed then
            rootHandle.add_MetricsChanged(fun _ -> measure())
            overflowHandle.add_MetricsChanged(fun _ -> measure())
            separatorHandle.add_MetricsChanged(fun _ -> measure())
            subscribed <- true

          let built = view(this.Props)
          lastView <- built
          built
    }



[<Sealed; AbstractClass>]
type MetroBreadcrumbBar =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onSelect: string -> unit,
      items: MetroBreadcrumbItem array,
      [<Struct>] ?keepStart: int,
      [<Struct>] ?keepEnd: int,
      ?accessibilityName: string
    ) : Blob =
    let props = {
      MetroBreadcrumbBar.defaults(items) with
          KeepStart = ValueOption.defaultValue 1 keepStart
          KeepEnd = ValueOption.defaultValue 2 keepEnd
          AccessibilityName = accessibilityName |> Option.toValueOption
    }

    Cell.Mount<MetroBreadcrumbProps, MetroBreadcrumbCell>(
      props,
      factory = (fun () -> MetroBreadcrumbBar.create(onSelect)),
      key = key
    )
