namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroTabItem = {
  Id: string
  Header: string
  IconName: string voption
  Closable: bool
  Disabled: bool
}

[<Struct; NoComparison>]
type MetroTabViewEvent =
  | Selected of id: string
  | Closed of id: string
  | AddRequested

[<Struct; NoComparison>]
type MetroTabViewProps = {
  Items: MetroTabItem array
  SelectedId: string
  ShowAddButton: bool
  AccessibilityName: string voption
}

[<AbstractClass>]
type MetroTabViewCell() =
  inherit Cell<MetroTabViewProps>()

  abstract View: Blob

  member this.Raise
    (callback: MetroTabViewEvent -> unit, value: MetroTabViewEvent)
    =
    callback(value)

  member this.RebuildCell() = this.Rebuild()

module TabViewInternals =

  let zeroRadius = Length.Px 0.0
  let emptyShadows: BoxShadow array = Array.empty
  let rootKey = "metro-tabview"

[<RequireQualifiedAccess>]
module MetroTabView =

  let item(id: string, header: string) : MetroTabItem = {
    Id = id
    Header = header
    IconName = ValueNone
    Closable = true
    Disabled = false
  }

  let pinnedItem(id: string, header: string) : MetroTabItem = {
    item(id, header) with
        Closable = false
  }

  let iconItem(id: string, header: string, iconName: string) : MetroTabItem = {
    item(id, header) with
        IconName = ValueSome iconName
  }

  let defaults
    (items: MetroTabItem array, selectedId: string)
    : MetroTabViewProps = {
    Items = items
    SelectedId = selectedId
    ShowAddButton = false
    AccessibilityName = ValueNone
  }

  let create
    (onEvent: MetroTabViewEvent -> unit, renderPanel: string -> Blob)
    : MetroTabViewCell =
    let handles = Dictionary<string, ElementHandle>(StringComparer.Ordinal)
    let mutable focusedId: string voption = ValueNone
    let mutable hasFocus = false
    let mutable self: MetroTabViewCell voption = ValueNone
    let mutable lastView: Blob = Unchecked.defaultof<Blob>

    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroTabViewEvent> voption = ValueNone

    let rebuildCell() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let raiseEvent(value: MetroTabViewEvent) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, value))

    let handleFor(id: string) : ElementHandle =
      match handles.TryGetValue id with
      | true, handle -> handle
      | false, _ ->
        let handle = ElementHandle()
        handles[id] <- handle
        handle

    let view(key: string, props: MetroTabViewProps) : Blob =
      let theme = Metro.read()
      let p = theme.Palette
      let a = theme.Accent

      let items: MetroTabItem array =
        if isNull props.Items then Array.empty else props.Items

      let idOf(item: MetroTabItem) : string =
        if isNull item.Id then "" else item.Id

      let headerOf(item: MetroTabItem) : string =
        if isNull item.Header then idOf item else item.Header

      let ids = items |> Array.map idOf

      let disabledIds = HashSet<string>(StringComparer.Ordinal)

      for item in items do
        if item.Disabled then
          disabledIds.Add(idOf item) |> ignore

      let isEnabledId(id: string) : bool =
        Array.contains id ids && not(disabledIds.Contains id)

      let staleIds = [|
        for id in handles.Keys do
          if not(Array.contains id ids) then
            id
      |]

      for id in staleIds do
        handles.Remove id |> ignore

      focusedId <- focusedId |> ValueOption.filter isEnabledId

      let focused = focusedId

      let selected =
        props.SelectedId |> ValueOption.ofObj |> ValueOption.filter isEnabledId

      let firstEnabled =
        ids
        |> Array.tryFind(fun id -> not(disabledIds.Contains id))
        |> Option.toValueOption

      let tabStopId =
        if hasFocus then
          focused
          |> ValueOption.orElse selected
          |> ValueOption.orElse firstEnabled
        else
          selected |> ValueOption.orElse firstEnabled

      let select(id: string) : unit =
        if isEnabledId id then
          (handleFor id).ScrollIntoView() |> ignore
          raiseEvent(MetroTabViewEvent.Selected id)

      let coreDirection =
        match Goo.Theme.Read() with
        | null -> Nullable()
        | coreTheme -> coreTheme.Direction

      let rightToLeft =
        (coreDirection |> ValueOption.ofNullable) =
          ValueSome Direction.RightToLeft

      let scaledFont =
        MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

      let focusStyle =
        Style(
          OutlineWidth = Length.Px 2.0,
          OutlineColor = a.Base,
          OutlineOffset = Length.Px 2.0
        )

      let listName =
        props.AccessibilityName
        |> ValueOption.filter(fun name -> not(isNull name))
        |> ValueOption.defaultValue "Tabs"

      let tabView(item: MetroTabItem) : Blob =
        let id = idOf item
        let header = headerOf item

        let active = not(isNull props.SelectedId) && id = props.SelectedId

        let closable = item.Closable

        let accName = if closable then header else header + ", pinned"

        let contentChildren: Blob array =
          match item.IconName with
          | ValueSome iconName when
              not(String.IsNullOrWhiteSpace iconName)
              && not(String.IsNullOrEmpty id)
              ->
              [|
                MetroIcons.Create(iconName, 16.0, p.Foreground)
                Text(
                  Content = header,
                  TextWrap = TextWrap.NoWrap,
                  TextTrimming = TextTrimming.Ellipsis,
                  MinWidth = Length.Px 0.0,
                  FlexShrink = 1.0,
                  FontFamily = theme.FontFamily,
                  FontSize = Length.Px scaledFont
                )
              |]
          | _ -> [|
              Text(
                Content = header,
                TextWrap = TextWrap.NoWrap,
                TextTrimming = TextTrimming.Ellipsis,
                MinWidth = Length.Px 0.0,
                FlexShrink = 1.0,
                FontFamily = theme.FontFamily,
                FontSize = Length.Px scaledFont
              )
            |]

        let indicator: Blob voption =
          if active then
            ValueSome(
              Container(
                Position = PositionType.Absolute,
                Left = Length.Px 0.0,
                Right = Length.Px 0.0,
                Bottom = Length.Px 0.0,
                Height = Length.Px 2.0,
                BackgroundColor = a.Base,
                HitTestSelf = false
              )
            )
          else
            ValueNone

        let roving: MetroRovingFocus = {
          Ids = ids
          ActiveId = ValueSome id
          Orientation = AccessibilityOrientation.Horizontal
          Columns = 1
          Wrap = true
          RightToLeft = rightToLeft
          IsDisabled = (fun candidate -> disabledIds.Contains candidate)
          OnMove =
            (fun nextId ->
              (handleFor nextId).Focus() |> ignore
              select nextId)
        }

        let buttonChildren = ResizeArray<Blob>(contentChildren)

        if not closable then
          indicator
          |> ValueOption.iter(fun marker -> buttonChildren.Add(marker))

        let button =
          Button(
            Key = id,
            Handle = handleFor id,
            Position = PositionType.Relative,
            MinHeight = Length.Px 40.0,
            MinWidth = Length.Px 0.0,
            MaxWidth = Length.Percent 100.0,
            FlexShrink = (if closable then 1.0 else 0.0),
            Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
            BorderRadius = TabViewInternals.zeroRadius,
            BoxShadows = TabViewInternals.emptyShadows,
            BorderWidth =
              (if theme.HighContrast then
                 Edges(Length.Px 2.0)
               else
                 Edges(Length.Px 0.0)),
            BorderColor =
              Edges<Color>(
                if theme.HighContrast then
                  p.Foreground
                else
                  Color.Transparent
              ),
            BackgroundColor =
              (if closable || not active then
                 Color.Transparent
               else
                 p.Background),
            Color = (if active then p.Foreground else p.ForegroundSecondary),
            FontFamily = theme.FontFamily,
            FontSize = Length.Px scaledFont,
            Cursor = (if item.Disabled then Cursor.Default else Cursor.Pointer),
            FlexDirection = FlexDirection.Row,
            AlignItems = AlignItems.Center,
            JustifyContent = JustifyContent.Center,
            Gap = Length.Px MetroSpacing.sm,
            Focusable = not item.Disabled,
            TabStop = (tabStopId = ValueSome id),
            Disabled = item.Disabled,
            DisabledStyle =
              Style(
                BackgroundColor = Color.Transparent,
                Color = p.ForegroundDisabled
              ),
            HoverStyle =
              (if closable then
                 Style()
               else
                 Style(BackgroundColor = p.Hover)),
            ActiveStyle =
              (if closable then
                 Style(BackgroundColor = Color.Transparent)
               else
                 Style(BackgroundColor = p.Active)),
            FocusStyle = focusStyle,
            TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
            TransitionEasing = Easing.EaseOut,
            OnClick = Callback(fun () -> select id),
            OnFocus =
              Callback<FocusEvent>(fun (_: FocusEvent) ->
                focusedId <- ValueSome id
                hasFocus <- true
                rebuildCell()),
            OnBlur =
              Callback<FocusEvent>(fun (_: FocusEvent) ->
                hasFocus <- false
                rebuildCell()),
            OnKeyDown =
              (fun keyEvent ->
                if item.Disabled then
                  false
                else
                  MetroRovingFocus.handle(roving, keyEvent)),
            Accessibility =
              Accessibility(
                Role = AccessibilityRole.Tab,
                Name = accName,
                Selected = Nullable active
              )
          )
            .Children(buttonChildren.ToArray())

        if not closable then
          button
        else
          let closeButton =
            Button(
              Key = "close-" + id,
              Width = Length.Px 20.0,
              Height = Length.Px 20.0,
              BorderRadius = TabViewInternals.zeroRadius,
              BoxShadows = TabViewInternals.emptyShadows,
              BorderWidth = Edges(Length.Px 0.0),
              BackgroundColor = Color.Transparent,
              Color = p.ForegroundSecondary,
              AlignItems = AlignItems.Center,
              JustifyContent = JustifyContent.Center,
              Cursor =
                (if item.Disabled then Cursor.Default else Cursor.Pointer),
              Focusable = not item.Disabled,
              TabStop = false,
              Disabled = item.Disabled,
              DisabledStyle =
                Style(
                  BackgroundColor = Color.Transparent,
                  Color = p.ForegroundDisabled
                ),
              HoverStyle = Style(BackgroundColor = p.Hover),
              ActiveStyle = Style(BackgroundColor = p.Active),
              FocusStyle = focusStyle,
              TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
              TransitionEasing = Easing.EaseOut,
              OnClick =
                Callback(fun () -> raiseEvent(MetroTabViewEvent.Closed id)),
              Accessibility =
                Accessibility(
                  Role = AccessibilityRole.Button,
                  Name = "Close " + header
                )
            )
              .Children(
                [|
                  Text(Content = "×", FontSize = Length.Px scaledFont) :> Blob
                |]
              )

          let wrapperChildren = ResizeArray<Blob>()
          wrapperChildren.Add(button)
          wrapperChildren.Add(closeButton)

          indicator
          |> ValueOption.iter(fun marker -> wrapperChildren.Add(marker))

          Container(
            Key = id,
            Position = PositionType.Relative,
            FlexDirection = FlexDirection.Row,
            FlexShrink = 0.0,
            MaxWidth = Length.Percent 100.0,
            AlignItems = AlignItems.Center,
            Padding =
              Edges(
                Length.Px 0.0,
                Length.Px MetroSpacing.xl,
                Length.Px 0.0,
                Length.Px 0.0
              ),
            BackgroundColor =
              (if active then p.Background else Color.Transparent),
            HoverStyle =
              Style(
                BackgroundColor = (if active then p.Background else p.Hover)
              ),
            Disabled = item.Disabled,
            DisabledStyle = Style(Color = p.ForegroundDisabled)
          )
            .Children(wrapperChildren.ToArray())

      let tabBlobs = ResizeArray<Blob>()

      for item in items do
        tabBlobs.Add(tabView item)

      let stripScroll =
        Container(
          Direction = coreDirection,
          Width =
            (if props.ShowAddButton then
               Length.Auto
             else
               Length.Percent 100.0),
          MinWidth = Length.Px 0.0,
          MinHeight = Length.Px 0.0,
          FlexDirection = FlexDirection.Row,
          FlexGrow = (if props.ShowAddButton then 1.0 else 0.0),
          FlexShrink = 1.0,
          FlexBasis = Length.Px 0.0,
          Gap = Length.Px 2.0,
          BackgroundColor =
            (if props.ShowAddButton then
               Color.Transparent
             else
               p.BackgroundAlt),
          OverflowX = Overflow.Scroll,
          OverflowY = Overflow.Hidden,
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.TabList,
              Name = listName,
              Orientation = AccessibilityOrientation.Horizontal
            )
        )
          .Children(tabBlobs.ToArray())

      let strip: Blob =
        if props.ShowAddButton then
          let addButton =
            Button(
              MinWidth = Length.Px 32.0,
              MinHeight = Length.Px 40.0,
              FlexShrink = 0.0,
              Padding = Edges(Length.Px 0.0),
              BorderRadius = TabViewInternals.zeroRadius,
              BoxShadows = TabViewInternals.emptyShadows,
              BorderWidth = Edges(Length.Px 0.0),
              BackgroundColor = Color.Transparent,
              Color = p.ForegroundSecondary,
              AlignItems = AlignItems.Center,
              JustifyContent = JustifyContent.Center,
              FocusStyle = focusStyle,
              TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
              TransitionEasing = Easing.EaseOut,
              HoverStyle = Style(BackgroundColor = p.Hover),
              ActiveStyle = Style(BackgroundColor = p.Active),
              OnClick =
                Callback(fun () -> raiseEvent MetroTabViewEvent.AddRequested),
              Accessibility =
                Accessibility(Role = AccessibilityRole.Button, Name = "Add tab")
            )
              .Children(
                [|
                  Text(
                    Content = "+",
                    FontFamily = theme.FontFamily,
                    FontSize = Length.Px scaledFont
                  )
                  :> Blob
                |]
              )

          let stripChildren: Blob array = [| stripScroll; addButton |]

          Container(
            Direction = coreDirection,
            Width = Length.Percent 100.0,
            MinWidth = Length.Px 0.0,
            FlexDirection = FlexDirection.Row,
            BackgroundColor = p.BackgroundAlt
          )
            .Children(stripChildren)
        else
          stripScroll

      let mutable selectedHeader = ""

      if not(isNull props.SelectedId) then
        for item in items do
          if idOf item = props.SelectedId then
            selectedHeader <- headerOf item

      let panel =
        Container(
          Key = $"{key}-panel",
          Width = Length.Percent 100.0,
          FlexDirection = FlexDirection.Column,
          FlexGrow = 1.0,
          Padding = Edges(Length.Px 12.0, Length.Px 0.0),
          BorderWidth =
            Edges(Length.Px 2.0, Length.Px 0.0, Length.Px 0.0, Length.Px 0.0),
          BorderColor = Edges<Color>(p.Border),
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.TabPanel,
              Name = selectedHeader
            )
        )

      if not(String.IsNullOrEmpty props.SelectedId) then
        let content = renderPanel props.SelectedId

        if not(isNull content) then
          panel.Add(content)

      let rootChildren: Blob array = [| strip; panel |]

      Container(
        Key = $"{key}-root",
        Width = Length.Percent 100.0,
        FlexDirection = FlexDirection.Column
      )
        .Children(rootChildren)

    {
      new MetroTabViewCell() with
        override _.View = lastView

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroTabViewEvent>(onEventAction))

        override this.Build() : Blob =
          self <- ValueSome this
          let built = view(TabViewInternals.rootKey, this.Props)
          lastView <- built
          built
    }



[<Sealed; AbstractClass>]
type MetroTabView =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: MetroTabViewEvent -> unit,
      [<InlineIfLambda>] renderPanel: string -> Blob,
      items: MetroTabItem array,
      selectedId: string,
      [<Struct>] ?showAddButton: bool,
      ?accessibilityName: string
    ) : Blob =
    let props = {
      MetroTabView.defaults(items, selectedId) with
          ShowAddButton = ValueOption.defaultValue false showAddButton
          AccessibilityName = accessibilityName |> Option.toValueOption
    }

    Cell.Mount<MetroTabViewProps, MetroTabViewCell>(
      props,
      factory = (fun () -> MetroTabView.create(onEvent, renderPanel)),
      key = key
    )
