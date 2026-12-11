namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open FunGoo.Children

[<Struct; NoComparison>]
type MetroComboOption = {
  Id: string
  Label: string
  Disabled: bool
}

[<Struct; NoComparison>]
type MetroComboBoxProps = {
  Options: MetroComboOption array
  SelectedId: string
  Searchable: bool
  Query: string
  Placeholder: string voption
  SearchPlaceholder: string voption
  EmptyText: string voption
  Disabled: bool
  Width: Length voption
  AccessibilityName: string voption
}

[<Struct; NoComparison>]
type MetroComboBoxEvent =
  | Selected of id: string
  | QueryChanged of query: string
  | OpenChanged of isOpen: bool

[<AbstractClass>]
type MetroComboBoxCell() =
  inherit Cell<MetroComboBoxProps>()

  abstract View: Blob

  member this.Raise
    (callback: MetroComboBoxEvent -> unit, value: MetroComboBoxEvent)
    =
    callback(value)

  member this.RebuildCell() = this.Rebuild()

module ComboInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let metroBorder = Edges(Length.Px 2.0)
  let defaultWidthPx = 280.0
  let controlHeightPx = 36.0
  let rowHeightPx = 32.0
  let maxListHeightPx = 256.0

  let idOf(option: MetroComboOption) : string =
    if isNull option.Id then "" else option.Id

  let labelOf(option: MetroComboOption) : string =
    if not(String.IsNullOrEmpty option.Label) then
      option.Label
    else
      idOf option

  let optionsOf(props: MetroComboBoxProps) : MetroComboOption array =
    if isNull props.Options then Array.empty else props.Options

  let queryOf(props: MetroComboBoxProps) : string =
    if isNull props.Query then "" else props.Query

  let filteredOf(props: MetroComboBoxProps) : MetroComboOption array =
    let options = optionsOf props

    if not props.Searchable then
      options
    else
      let query = queryOf props

      if query = "" then
        options
      else
        options
        |> Array.filter(fun option ->
          (labelOf option).IndexOf(query, StringComparison.OrdinalIgnoreCase)
          >= 0)

  let textOf(value: string voption, fallback: string) : string =
    value
    |> ValueOption.filter(fun text -> not(isNull text))
    |> ValueOption.defaultValue fallback

  type ComboState = {
    Handles: Dictionary<string, ElementHandle>
    TriggerHandle: ElementHandle
    ListHandle: ElementHandle
    SearchHandle: ElementHandle
    mutable IsOpen: bool
    mutable ActiveId: string
    mutable WasOpen: bool
  }

  let createState() : ComboState = {
    Handles = Dictionary<string, ElementHandle>(StringComparer.Ordinal)
    TriggerHandle = ElementHandle()
    ListHandle = ElementHandle()
    SearchHandle = ElementHandle()
    IsOpen = false
    ActiveId = ""
    WasOpen = false
  }

  let buildView
    (
      state: ComboState,
      props: MetroComboBoxProps,
      rebuild: unit -> unit,
      raiseEvent: MetroComboBoxEvent -> unit
    ) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent

    let scaledFont =
      MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor

    let rightToLeft =
      match Goo.Theme.Read() with
      | null -> false
      | coreTheme ->
        coreTheme.Direction
        |> ValueOption.ofNullable
        |> ValueOption.exists(fun direction ->
          direction = Direction.RightToLeft)

    let options = optionsOf props
    let rows = filteredOf props
    let query = queryOf props
    let isOpen = state.IsOpen && not props.Disabled

    let handleFor(id: string) : ElementHandle =
      match state.Handles.TryGetValue id with
      | true, handle -> handle
      | false, _ ->
        let handle = ElementHandle()
        state.Handles[id] <- handle
        handle

    let allIds = ResizeArray<string>()

    for option in options do
      allIds.Add(idOf option)

    let staleIds = [|
      for id in state.Handles.Keys do
        if not(allIds.Contains id) then
          id
    |]

    for id in staleIds do
      state.Handles.Remove id |> ignore

    let optionById(id: string) : MetroComboOption voption =
      rows
      |> Array.tryFind(fun option -> idOf option = id)
      |> Option.toValueOption

    let enabledById(id: string) : MetroComboOption voption =
      optionById id |> ValueOption.filter(fun option -> not option.Disabled)

    let firstEnabledId =
      rows
      |> Array.tryFind(fun option -> not option.Disabled)
      |> Option.map idOf
      |> Option.toValueOption

    let selectedEnabledId =
      if String.IsNullOrEmpty props.SelectedId then
        ValueNone
      else
        enabledById props.SelectedId |> ValueOption.map idOf

    let activeValid = enabledById state.ActiveId |> ValueOption.isSome

    if isOpen && not state.WasOpen then
      state.ActiveId <-
        selectedEnabledId
        |> ValueOption.orElse firstEnabledId
        |> ValueOption.defaultValue ""

      state.WasOpen <- true
    elif isOpen && not activeValid then
      state.ActiveId <- firstEnabledId |> ValueOption.defaultValue ""
    elif not isOpen then
      state.WasOpen <- false

    let activeHandle =
      if state.ActiveId = "" then
        null
      else
        handleFor state.ActiveId

    let revealActive() : unit =
      if state.ActiveId <> "" then
        let handle = handleFor state.ActiveId

        if handle.IsMounted then
          handle.ScrollIntoView() |> ignore

    let setOpen(value: bool) : unit =
      if not props.Disabled && state.IsOpen <> value then
        state.IsOpen <- value
        raiseEvent(MetroComboBoxEvent.OpenChanged value)
        rebuild()

    let commit(id: string) : unit =
      let enabled = enabledById id |> ValueOption.isSome

      if enabled && not props.Disabled then
        raiseEvent(MetroComboBoxEvent.Selected id)
        setOpen false

    let queryChanged(value: string) : unit =
      raiseEvent(
        MetroComboBoxEvent.QueryChanged(if isNull value then "" else value)
      )

      rebuild()

    let triggerKey(ev: KeyEvent) : bool =
      match ev.Key with
      | Key.Down
      | Key.Up
      | Key.Home
      | Key.End ->
        ev.PreventDefault()
        ev.StopPropagation()
        setOpen true
        true
      | _ -> false

    let listKey(ev: KeyEvent) : bool =
      if ev.Key = Key.Enter then
        ev.PreventDefault()
        ev.StopPropagation()
        commit state.ActiveId
        true
      else
        let roving: MetroRovingFocus = {
          Ids = rows |> Array.map idOf
          ActiveId = ValueSome state.ActiveId
          Orientation = AccessibilityOrientation.Vertical
          Columns = 1
          Wrap = true
          RightToLeft = rightToLeft
          IsDisabled =
            (fun candidate ->
              optionById candidate
              |> ValueOption.map(fun option -> option.Disabled)
              |> ValueOption.defaultValue true)
          OnMove =
            (fun nextId ->
              state.ActiveId <- nextId
              revealActive()
              rebuild())
        }

        MetroRovingFocus.handle(roving, ev)

    let accName =
      props.AccessibilityName
      |> ValueOption.filter(fun value -> not(isNull value))
      |> ValueOption.defaultValue "Choose an option"

    let placeholderText = textOf(props.Placeholder, "Choose an option")

    let searchPlaceholderText =
      textOf(props.SearchPlaceholder, "Search options")

    let emptyText = textOf(props.EmptyText, "No matches")

    let triggerWidth =
      props.Width |> ValueOption.defaultValue(Length.Px defaultWidthPx)

    let selectedOption =
      if String.IsNullOrEmpty props.SelectedId then
        ValueNone
      else
        optionById props.SelectedId

    let displayLabel =
      selectedOption
      |> ValueOption.map labelOf
      |> ValueOption.defaultValue placeholderText

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = a.Base,
        OutlineOffset = Length.Px 2.0
      )

    let borderColor =
      if props.Disabled then p.Border
      elif isOpen then a.Base
      else p.BorderStrong

    let triggerText: Blob =
      Text(
        Content = displayLabel,
        Color =
          (if props.Disabled then p.ForegroundDisabled
           elif selectedOption.IsNone then p.ForegroundSecondary
           else p.Foreground),
        FontFamily = theme.FontFamily,
        FontSize = Length.Px scaledFont,
        FontWeight = 400.0,
        TextWrap = TextWrap.NoWrap,
        TextTrimming = TextTrimming.Ellipsis,
        MinWidth = Length.Px 0.0,
        FlexShrink = 1.0
      )

    let triggerValue: Blob =
      Container(
        FlexGrow = 1.0,
        FlexShrink = 1.0,
        MinWidth = Length.Px 0.0,
        Overflow = Overflow.Hidden
      )
        .Children([| triggerText |])

    let triggerChildren: Blob array = [|
      triggerValue
      MetroIcons.Create(
        (if isOpen then "expand_less" else "expand_more"),
        16.0,
        p.ForegroundSecondary
      )
    |]

    let trigger =
      Button(
        Key = "trigger",
        Handle = state.TriggerHandle,
        Width = Length.Percent 100.0,
        Height = Length.Px controlHeightPx,
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Gap = Length.Px MetroSpacing.md,
        Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
        BackgroundColor = p.Background,
        BorderColor = Edges<Color>(borderColor),
        BorderWidth = metroBorder,
        BorderRadius = zeroRadius,
        BoxShadows = emptyShadows,
        HoverStyle = Style(BackgroundColor = p.Hover),
        ActiveStyle = Style(BackgroundColor = p.Active),
        FocusStyle = focusStyle,
        DisabledStyle =
          Style(BackgroundColor = p.BackgroundAlt, Color = p.ForegroundDisabled),
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if props.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not props.Disabled,
        TabStop = not props.Disabled,
        Disabled = props.Disabled,
        OnClick = Callback(fun () -> setOpen(not isOpen)),
        OnKeyDown = (fun ev -> triggerKey ev),
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.ComboBox,
            Name = accName,
            Value = displayLabel,
            Expanded = Nullable isOpen,
            HasPopup = Nullable true,
            Relationships =
              AccessibilityRelationships(Controls = [| state.ListHandle |])
          )
      )
        .Children(triggerChildren)

    let buildRow(index: int, option: MetroComboOption) : Blob =
      let id = idOf option
      let label = labelOf option

      let selected =
        not(String.IsNullOrEmpty props.SelectedId) && props.SelectedId = id

      let active = not option.Disabled && state.ActiveId = id

      let fg =
        if option.Disabled then
          p.ForegroundDisabled
        elif selected then
          (if theme.HighContrast then p.Foreground else a.OnAccent)
        else
          p.Foreground

      let bg =
        if selected then
          (if theme.HighContrast then p.Highlight else a.Base)
        elif active then
          p.Hover
        else
          Color.Transparent

      let rowText: Blob =
        Text(
          Content = label,
          Color = fg,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px scaledFont,
          FontWeight = (if selected then 600.0 else 400.0),
          TextWrap = TextWrap.NoWrap,
          TextTrimming = TextTrimming.Ellipsis,
          MinWidth = Length.Px 0.0,
          FlexShrink = 1.0
        )

      Container(
        Key = (if String.IsNullOrEmpty id then $"combo-row-{index}" else id),
        Handle = handleFor id,
        Height = Length.Px rowHeightPx,
        MinHeight = Length.Px rowHeightPx,
        MaxHeight = Length.Px rowHeightPx,
        FlexShrink = 0.0,
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
        BackgroundColor = bg,
        Cursor = (if option.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = false,
        Disabled = option.Disabled,
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        OnClick = Callback(fun () -> commit id),
        OnPointerEnter =
          (fun (_: PointerEvent) ->
            if not option.Disabled then
              state.ActiveId <- id
              rebuild()),
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.ListItem,
            Name = label,
            Selected = Nullable selected,
            Actions = [| AccessibilityAction.Select |],
            OnAction =
              (fun request ->
                if
                  request.Action = AccessibilityAction.Select
                  && not option.Disabled
                then
                  commit id
                  true
                else
                  false)
          )
      )
        .Children([| rowText |])

    let popupPortal() : Blob =
      let panelChildren = ResizeArray<Blob>()

      if props.Searchable then
        let searchEntry: Blob =
          TextEntry(
            Key = "search",
            Handle = state.SearchHandle,
            Height = Length.Px controlHeightPx,
            FlexShrink = 0.0,
            Padding = Edges(Length.Px 0.0, Length.Px MetroSpacing.md),
            BackgroundColor = Color.Transparent,
            Color = p.Foreground,
            SelectionColor = a.Base.WithAlpha(0.35),
            PlaceholderColor = p.ForegroundSecondary,
            Cursor = Cursor.Text,
            FontFamily = theme.FontFamily,
            FontSize = Length.Px scaledFont,
            FontWeight = 400.0,
            Value = query,
            Placeholder = searchPlaceholderText,
            Focusable = true,
            OnChange = Callback<string>(queryChanged),
            OnKeyDown = (fun ev -> listKey ev),
            TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
            TransitionEasing = Easing.EaseOut,
            FocusStyle = Style(OutlineWidth = Length.Px 0.0),
            Accessibility =
              Accessibility(
                Role = AccessibilityRole.SearchBox,
                Name = searchPlaceholderText,
                Relationships =
                  AccessibilityRelationships(ActiveDescendant = activeHandle)
              )
          )

        panelChildren.Add(searchEntry)

        panelChildren.Add(
          Container(
            Height = Length.Px 1.0,
            FlexShrink = 0.0,
            BackgroundColor = p.Border
          )
        )

      let listChildren: Blob array =
        if rows.Length = 0 then
          [|
            Text(
              Key = "empty",
              Content = emptyText,
              Padding = Edges(Length.Px MetroSpacing.md),
              Color = p.ForegroundSecondary,
              FontFamily = theme.FontFamily,
              FontSize = Length.Px scaledFont,
              FontWeight = 400.0
            )
          |]
        else
          rows |> Array.mapi(fun index option -> buildRow(index, option))

      let list =
        Container(
          Key = "list",
          Handle = state.ListHandle,
          FlexGrow = 1.0,
          FlexBasis = Length.Px 0.0,
          MinHeight = Length.Px 0.0,
          MaxHeight = Length.Px maxListHeightPx,
          OverflowY = Overflow.Scroll,
          OverflowX = Overflow.Hidden,
          Focusable = not props.Searchable,
          FocusTarget = activeHandle,
          OnKeyDown = (fun ev -> listKey ev),
          OnFocus = Callback<FocusEvent>(fun (_: FocusEvent) -> revealActive()),
          Accessibility =
            Accessibility(
              Role = AccessibilityRole.List,
              Name = accName,
              SizeOfSet = Nullable rows.Length,
              Relationships =
                AccessibilityRelationships(ActiveDescendant = activeHandle)
            )
        )
          .Children(listChildren)

      panelChildren.Add(list)

      let panel: Blob =
        Container(
          Key = "combo-popup-panel",
          FlexDirection = FlexDirection.Column,
          Width = triggerWidth,
          MinWidth = Length.Px 0.0,
          Padding = Edges(Length.Px 4.0),
          BackgroundColor = p.BackgroundAlt,
          BorderRadius = zeroRadius,
          BoxShadows = emptyShadows,
          BorderWidth = metroBorder,
          BorderColor =
            Edges<Color>(
              if theme.HighContrast then p.Foreground else p.BorderStrong
            ),
          Accessibility =
            Accessibility(Role = AccessibilityRole.Group, Name = accName)
        )
          .Children(panelChildren.ToArray())

      let initialFocus =
        if props.Searchable then
          state.SearchHandle
        else
          state.ListHandle

      let portal =
        Portal(
          Key = "combo-popup",
          Anchor = state.TriggerHandle,
          Placement =
            (if rightToLeft then
               PortalPlacement.BottomEnd
             else
               PortalPlacement.BottomStart),
          ZIndex = 20,
          BorderRadius = zeroRadius,
          BoxShadows = emptyShadows,
          FocusScope =
            FocusScopeOptions(
              Modal = true,
              RestoreFocus = true,
              InitialFocus = initialFocus
            ),
          OnDismiss =
            Callback<PopupDismissReason>(fun (_: PopupDismissReason) ->
              setOpen false)
        )

      portal.Add(panel)
      portal

    let rootChildren = ResizeArray<Blob>()
    rootChildren.Add(trigger)

    if isOpen then
      rootChildren.Add(popupPortal())

    Container(
      Key = "combo",
      Width = triggerWidth,
      MinWidth = Length.Px 0.0,
      Overflow = Overflow.Visible
    )
      .Children(rootChildren.ToArray())

[<RequireQualifiedAccess>]
module MetroComboBox =

  let baseProps(options: MetroComboOption array) : MetroComboBoxProps = {
    Options = options
    SelectedId = ""
    Searchable = false
    Query = ""
    Placeholder = ValueNone
    SearchPlaceholder = ValueNone
    EmptyText = ValueNone
    Disabled = false
    Width = ValueNone
    AccessibilityName = ValueNone
  }

  let defaults
    (options: MetroComboOption array, selectedId: string)
    : MetroComboBoxProps = {
    baseProps options with
        SelectedId = selectedId
  }

  let autoSuggest
    (options: MetroComboOption array, query: string)
    : MetroComboBoxProps = {
    baseProps options with
        Searchable = true
        Query = (if isNull query then "" else query)
  }

  let create(onEvent: MetroComboBoxEvent -> unit) : MetroComboBoxCell =
    let state = ComboInternals.createState()
    let mutable self: MetroComboBoxCell voption = ValueNone
    let mutable lastView: Blob = Unchecked.defaultof<Blob>
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroComboBoxEvent> voption = ValueNone

    let rebuild() : unit =
      self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let raiseEvent(value: MetroComboBoxEvent) : unit =
      match hostCallback with
      | ValueSome callback -> callback.Invoke(value)
      | ValueNone ->
        self |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, value))

    {
      new MetroComboBoxCell() with
        override _.View = lastView

        override _.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroComboBoxEvent>(onEventAction))

        override this.Build() : Blob =
          self <- ValueSome this

          let view =
            ComboInternals.buildView(state, this.Props, rebuild, raiseEvent)

          lastView <- view
          view
    }



[<Sealed; AbstractClass>]
type MetroComboBox =

  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: MetroComboBoxEvent -> unit,
      options: MetroComboOption array,
      selectedId: string,
      [<Struct>] ?searchable: bool,
      ?query: string,
      ?placeholder: string,
      ?searchPlaceholder: string,
      ?emptyText: string,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?width: Length,
      ?accessibilityName: string
    ) : Blob =
    let props = {
      MetroComboBox.defaults(options, selectedId) with
          Searchable = ValueOption.defaultValue false searchable
          Query = Option.defaultValue "" query
          Placeholder = placeholder |> Option.toValueOption
          SearchPlaceholder = searchPlaceholder |> Option.toValueOption
          EmptyText = emptyText |> Option.toValueOption
          Disabled = ValueOption.defaultValue false disabled
          Width = width
          AccessibilityName = accessibilityName |> Option.toValueOption
    }

    Cell.Mount<MetroComboBoxProps, MetroComboBoxCell>(
      props,
      factory = (fun () -> MetroComboBox.create(onEvent)),
      key = key
    )
