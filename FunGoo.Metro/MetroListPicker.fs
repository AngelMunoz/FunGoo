namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children
open FunGoo.Setters

[<Struct; NoComparison>]
type MetroListPickerItem = {
  Id: string
  Label: string
  IconName: string voption
  Disabled: bool
}

[<Struct>]
type MetroListPickerMode =
  | Auto
  | Inline
  | Overlay

[<Struct; NoComparison>]
type MetroListPickerInput = {
  Items: MetroListPickerItem array
  SelectedId: string
  Open: bool
  Mode: MetroListPickerMode
  Header: string voption
  Title: string voption
  Placeholder: string voption
  Disabled: bool
  Width: Length voption
  AccessibilityName: string voption
  Animation: MetroAnimation
}

[<Struct; NoComparison>]
type MetroListPickerEvent =
  | Selected of id: string
  | OpenChanged of isOpen: bool

module PickerConverters =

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
type MetroListPickerCell() =
  inherit Cell<MetroListPickerInput>()

  abstract IsOpen: bool

  abstract ResolvedMode: MetroListPickerMode

  abstract SheetHandle: ElementHandle

  abstract View: Blob

  abstract Handle: event: MetroListPickerEvent -> unit

  // Gives one event to the host cell, so the owner rule rebuilds the host
  // cell.
  member this.Raise
    (callback: MetroListPickerEvent -> unit, value: MetroListPickerEvent)
    =
    callback(value)

  member this.AnimateFloat(initial: float) : Anim<float> =
    this.Animate(initial, (ignore), PickerConverters.floatConverter)

  member this.AnimatePoint(initial: Point) : Anim<Point> =
    this.Animate(initial, (ignore), PickerConverters.pointConverter)

module ListPickerInternals =

  // One Overlay virtual row: the option with its resolved selection flag.
  // The virtual list diffs these immutable values, so a SelectedId change
  // makes a new array and the changed rows rebuild.
  [<Struct; NoComparison>]
  type OverlayOptionRow = {
    Item: MetroListPickerItem
    Selected: bool
  }

  // The rows and the key and builder functions of the Overlay virtual list.
  // create makes the functions once per cell so every build reuses them.
  [<Struct; NoComparison>]
  type OverlayRows = {
    Rows: OverlayOptionRow array
    Key: OverlayOptionRow -> string
    Builder: OverlayOptionRow -> Blob
  }

  [<Struct; NoComparison>]
  type OptionRowArgs = {
    Key: string
    Item: MetroListPickerItem
    Selected: bool
  }

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let metroBorder = Edges(Length.Px 2.0)
  let zeroBorder = Edges(Length.Px 0.0)
  let transparentBorder = Edges<Color>(Color.Transparent)
  let zeroPoint = Point(X = 0.0, Y = 0.0)

  [<Literal>]
  let inlineLimit = 5

  let resolveMode(input: MetroListPickerInput) : MetroListPickerMode =
    match input.Mode with
    | MetroListPickerMode.Inline -> MetroListPickerMode.Inline
    | MetroListPickerMode.Overlay -> MetroListPickerMode.Overlay
    | MetroListPickerMode.Auto ->
      let count = if isNull input.Items then 0 else input.Items.Length

      if count <= inlineLimit then
        MetroListPickerMode.Inline
      else
        MetroListPickerMode.Overlay

  let findSelected
    (items: MetroListPickerItem array, selectedId: string)
    : MetroListPickerItem voption =
    if isNull items || String.IsNullOrEmpty selectedId then
      ValueNone
    else
      let mutable found = ValueNone
      let mutable i = 0

      while i < items.Length && found.IsNone do
        if items[i].Id = selectedId then
          found <- ValueSome items[i]

        i <- i + 1

      found

  let buildOptionRow(args: OptionRowArgs, onPick: string -> unit) : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent
    let item = args.Item
    let selected = args.Selected
    let label = if isNull item.Label then item.Id else item.Label

    let fg =
      if item.Disabled then
        p.ForegroundDisabled
      elif selected then
        (if theme.HighContrast then p.Foreground else a.OnAccent)
      else
        p.Foreground

    let bg =
      if not selected then Color.Transparent
      elif theme.HighContrast then p.Highlight
      else a.Base

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px -2.0
      )

    let btn =
      Button(
        Key = args.Key,
        Width = Length.Percent 100.0,
        MinHeight = Length.Px 40.0,
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.SpaceBetween,
        Gap = Length.Px 8.0,
        Padding = Edges(Length.Px 8.0, Length.Px 12.0),
        BorderRadius = zeroRadius,
        BorderWidth =
          Edges(Length.Px 0.0, Length.Px 0.0, Length.Px 1.0, Length.Px 0.0),
        BorderColor =
          Edges<Color>(
            Color.Transparent,
            Color.Transparent,
            p.Border,
            Color.Transparent
          ),
        BoxShadows = emptyShadows,
        BackgroundColor = bg,
        HoverStyle =
          Style(
            BackgroundColor =
              (if selected then
                 (if theme.IsDark then a.Light else a.Dark)
               else
                 p.Hover)
          ),
        ActiveStyle = Style(BackgroundColor = a.Dark),
        FocusStyle = focusStyle,
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if item.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not item.Disabled,
        TabStop = not item.Disabled,
        Disabled = item.Disabled,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.ListItem,
            Name = label,
            Selected = Nullable selected
          )
      )

    if not item.Disabled then
      let itemId = item.Id
      let pick = (fun () -> onPick itemId)
      btn.OnClick <- Callback(pick)

      btn.OnKeyDown <-
        fun e ->
          if e.Key = Key.Enter || e.Key = Key.Space then
            pick()
            true
          else
            false

    let leading =
      Container(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Gap = Length.Px 8.0,
        FlexGrow = 1.0,
        MinWidth = Length.Px 0.0
      )

    item.IconName
    |> ValueOption.iter(fun iconName ->
      leading.Add(MetroIcons.Create(iconName, 18.0, fg)))

    leading.Add(
      Text(
        Content = label,
        Color = fg,
        FontFamily = theme.FontFamily,
        FontSize =
          Length.Px(
            MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor
          ),
        FontWeight = (if selected then 600.0 else 400.0),
        TextWrap = TextWrap.NoWrap,
        TextTrimming = TextTrimming.Ellipsis
      )
    )

    btn.Add(leading)

    if selected then
      btn.Add(MetroIcons.Create("check", 16.0, fg))

    btn

  // One Overlay option row is exactly 40 px tall: the option button declares
  // MinHeight 40 px and its content never exceeds it.
  let overlayRowPx = 40.0

  let overlayRowKey(row: OverlayOptionRow) : string = row.Item.Id

  // Maps the options to immutable virtual rows carrying the selection flag.
  // A SelectedId change makes a new array, so the virtual list rebuilds the
  // changed rows even when the Items array is unchanged.
  let overlayRowsFor
    (items: MetroListPickerItem array, selectedId: string)
    : OverlayOptionRow array =
    let source = if isNull items then Array.empty else items

    source
    |> Array.map(fun item -> {
      Item = item
      Selected = item.Id = selectedId
    })

  // The key of the content of a virtual item must equal the item key (hard
  // fact 13), so an Overlay row uses item.Id as its key.
  let overlayRow(row: OverlayOptionRow, pick: string -> unit) : Blob =
    buildOptionRow(
      {
        Key = row.Item.Id
        Item = row.Item
        Selected = row.Selected
      },
      pick
    )

  // The input and the paint animations that the view builders read.
  [<Struct; NoComparison>]
  type ViewArgs = {
    Input: MetroListPickerInput
    ResolvedMode: MetroListPickerMode
    Translate: Anim<Point>
    Opacity: Anim<float>
    SheetHandle: ElementHandle
  }

  // The content of the Overlay portal: the dimmed backdrop with the sheet,
  // the header, the close button, and the option list.
  let buildOverlay
    (args: ViewArgs, onEvent: MetroListPickerEvent -> unit, rows: OverlayRows)
    : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let input = args.Input

    let accName =
      input.AccessibilityName
      |> ValueOption.orElse input.Header
      |> ValueOption.orElse input.Title
      |> ValueOption.defaultValue "List picker"

    let dismissAction =
      (fun () -> onEvent(MetroListPickerEvent.OpenChanged false))

    let titleText =
      input.Title
      |> ValueOption.orElse input.Header
      |> ValueOption.defaultValue "CHOOSE AN ITEM"

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px 2.0
      )

    let headerBar =
      Container(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.SpaceBetween,
        Width = Length.Percent 100.0,
        FlexShrink = 0.0,
        Padding = Edges(Length.Px 12.0, Length.Px 16.0),
        BorderWidth =
          Edges(Length.Px 0.0, Length.Px 0.0, Length.Px 2.0, Length.Px 0.0),
        BorderColor =
          Edges<Color>(
            Color.Transparent,
            Color.Transparent,
            p.BorderStrong,
            Color.Transparent
          )
      )
        .Children(
          Text(
            Key = "list-picker-overlay-title",
            Content = titleText,
            Color = p.Foreground,
            FontFamily = theme.FontFamily,
            FontSize =
              Length.Px(
                MetroTypography.size MetroTextRole.Medium
                * theme.TextScaleFactor
              ),
            FontWeight = 600.0
          ),
          Button(
            Key = "list-picker-close",
            Width = Length.Px 36.0,
            Height = Length.Px 36.0,
            AlignItems = AlignItems.Center,
            JustifyContent = JustifyContent.Center,
            BorderRadius = zeroRadius,
            BorderWidth = zeroBorder,
            BorderColor = transparentBorder,
            BoxShadows = emptyShadows,
            BackgroundColor = Color.Transparent,
            HoverStyle = Style(BackgroundColor = p.Hover),
            ActiveStyle = Style(BackgroundColor = p.Active),
            FocusStyle = focusStyle,
            Cursor = Cursor.Pointer,
            Focusable = true,
            TabStop = true,
            OnClick = Callback(dismissAction),
            Accessibility =
              Accessibility(Role = AccessibilityRole.Button, Name = "Close")
          )
            .Children(MetroIcons.Create("close", 20.0, p.Foreground))
        )

    // The Overlay mode serves long lists, so its options render through a
    // virtual list. One option row is exactly 40 px tall.
    let list =
      MetroVirtual
        .element(
          {
            Items = rows.Rows
            RowHeight = overlayRowPx
            KeyOf = rows.Key
            Build = rows.Builder
          }
        )
        .Width(Length.Percent 100.0)
        .Height(Length.Px(min 360.0 (float rows.Rows.Length * overlayRowPx)))
        .FlexShrink(1.0)
        .MinHeight(Length.Px 0.0)
        .FlexDirection(FlexDirection.Column)
        .FlexWrap(FlexWrap.NoWrap)
        .OverflowX(Overflow.Hidden)
        .Accessibility(
          Accessibility(Role = AccessibilityRole.List, Name = accName)
        )

    let sheet =
      Container(
        Key = "list-picker-overlay-sheet",
        FlexDirection = FlexDirection.Column,
        Width = Length.Percent 100.0,
        MaxWidth = Length.Px 560.0,
        MaxHeight = Length.Percent 100.0,
        Overflow = Overflow.Hidden,
        Handle = args.SheetHandle,
        BorderRadius = zeroRadius,
        BorderWidth = metroBorder,
        BorderColor =
          Edges<Color>(
            if theme.HighContrast then p.Foreground else p.BorderStrong
          ),
        BackgroundColor = p.Background,
        Animated = AnimatedStyle(Translate = args.Translate),
        Accessibility =
          Accessibility(Role = AccessibilityRole.Dialog, Name = titleText)
      )
        .Children(headerBar, list)

    let backdrop =
      Container(
        Key = "list-picker-backdrop",
        Position = PositionType.Absolute,
        Inset = Length.Px 0.0,
        Width = Length.Percent 100.0,
        Height = Length.Percent 100.0,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.End,
        BackgroundColor = Color.Black.WithAlpha(0.7),
        Animated = AnimatedStyle(Opacity = args.Opacity)
      )
        .Children([| sheet :> Blob |])

    backdrop.OnKeyDown <-
      fun e ->
        if e.Key = Key.Escape && e.Modifiers = KeyModifiers.None then
          dismissAction()
          true
        else
          false

    backdrop

  let buildView
    (args: ViewArgs, onEvent: MetroListPickerEvent -> unit, rows: OverlayRows)
    : Blob =
    if isNull args.Translate || isNull args.Opacity then
      raise(ArgumentNullException(nameof args))

    let theme = Metro.read()
    let p = theme.Palette
    let a = theme.Accent
    let input = args.Input
    let items = if isNull input.Items then Array.empty else input.Items
    let selectedItem = findSelected(items, input.SelectedId)
    let isOpen = input.Open && not input.Disabled

    let displayLabel =
      selectedItem
      |> ValueOption.map(fun item ->
        if isNull item.Label then item.Id else item.Label)
      |> ValueOption.orElse input.Placeholder
      |> ValueOption.defaultValue "Select..."

    let isPlaceholder = selectedItem.IsNone

    let accName =
      input.AccessibilityName
      |> ValueOption.orElse input.Header
      |> ValueOption.orElse input.Title
      |> ValueOption.defaultValue "List picker"

    let borderColor =
      if theme.HighContrast then p.Foreground
      elif isOpen then a.Base
      else p.BorderStrong

    let focusStyle =
      Style(
        OutlineWidth = Length.Px 2.0,
        OutlineColor = p.Foreground,
        OutlineOffset = Length.Px 2.0
      )

    let trigger =
      Button(
        Key = "list-picker-trigger",
        Width = Length.Percent 100.0,
        MinHeight = Length.Px 38.0,
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.SpaceBetween,
        Gap = Length.Px 8.0,
        Padding = Edges(Length.Px 6.0, Length.Px 12.0),
        BorderRadius = zeroRadius,
        BorderWidth = metroBorder,
        BorderColor = Edges<Color>(borderColor),
        BoxShadows = emptyShadows,
        BackgroundColor = p.BackgroundAlt,
        HoverStyle = Style(BackgroundColor = p.Hover),
        ActiveStyle = Style(BackgroundColor = p.Active),
        FocusStyle = focusStyle,
        DisabledStyle =
          Style(Opacity = (if theme.HighContrast then 1.0 else 0.4)),
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        Cursor = (if input.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not input.Disabled,
        TabStop = not input.Disabled,
        Disabled = input.Disabled,
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.ComboBox,
            Name = accName,
            Expanded = Nullable isOpen
          )
      )

    if not input.Disabled then
      let toggle =
        (fun () -> onEvent(MetroListPickerEvent.OpenChanged(not isOpen)))

      trigger.OnClick <- Callback(toggle)

      // The inline panel is a sibling of the focused trigger, and Goo tests a
      // key binding on the focused node and its ancestors only.
      let inlinePanelOpen =
        isOpen && args.ResolvedMode <> MetroListPickerMode.Overlay

      if inlinePanelOpen then
        let cancel = (fun () -> onEvent(MetroListPickerEvent.OpenChanged false))

        trigger.OnKeyDown <-
          fun e ->
            if e.Key = Key.Enter || e.Key = Key.Space then
              toggle()
              true
            elif e.Key = Key.Escape && e.Modifiers = KeyModifiers.None then
              cancel()
              true
            else
              false
      else
        trigger.OnKeyDown <-
          fun e ->
            if e.Key = Key.Enter || e.Key = Key.Space then
              toggle()
              true
            else
              false

    let triggerLeading =
      Container(
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        Gap = Length.Px 8.0,
        FlexGrow = 1.0,
        MinWidth = Length.Px 0.0
      )

    selectedItem
    |> ValueOption.bind(fun item -> item.IconName)
    |> ValueOption.iter(fun iconName ->
      triggerLeading.Add(MetroIcons.Create(iconName, 18.0, p.Foreground)))

    triggerLeading.Add(
      Text(
        Content = displayLabel,
        Color =
          (if isPlaceholder then
             p.ForegroundSecondary
           else
             p.Foreground),
        FontFamily = theme.FontFamily,
        FontSize =
          Length.Px(
            MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor
          ),
        FontWeight = 400.0,
        TextWrap = TextWrap.NoWrap,
        TextTrimming = TextTrimming.Ellipsis
      )
    )

    let chevronIcon = if isOpen then "expand_less" else "expand_more"

    trigger.Children(
      triggerLeading,
      MetroIcons.Create(chevronIcon, 18.0, p.ForegroundSecondary)
    )
    |> ignore

    let root =
      Container(
        FlexDirection = FlexDirection.Column,
        Gap = Length.Px 6.0,
        Width = (input.Width |> ValueOption.defaultValue(Length.Percent 100.0))
      )

    input.Header
    |> ValueOption.iter(fun hdr ->
      if not(String.IsNullOrWhiteSpace hdr) then
        root.Add(
          Text(
            Key = "list-picker-header",
            Content = hdr,
            Color = p.ForegroundSecondary,
            FontFamily = theme.FontFamily,
            FontSize =
              Length.Px(
                MetroTypography.size MetroTextRole.Caption
                * theme.TextScaleFactor
              ),
            FontWeight = 600.0
          )
        ))

    root.Add(trigger)

    let pickItem(id: string) =
      onEvent(MetroListPickerEvent.Selected id)
      onEvent(MetroListPickerEvent.OpenChanged false)

    if isOpen then
      match args.ResolvedMode with
      | MetroListPickerMode.Inline
      | MetroListPickerMode.Auto ->
        let cancelInline =
          (fun () -> onEvent(MetroListPickerEvent.OpenChanged false))

        let inlinePanel =
          Container(
            Key = "list-picker-inline-panel",
            FlexDirection = FlexDirection.Column,
            Width = Length.Percent 100.0,
            BorderRadius = zeroRadius,
            BorderWidth = metroBorder,
            BorderColor = Edges<Color>(a.Base),
            BackgroundColor = p.BackgroundAlt,
            Animated =
              AnimatedStyle(Translate = args.Translate, Opacity = args.Opacity),
            Accessibility =
              Accessibility(Role = AccessibilityRole.List, Name = accName)
          )

        inlinePanel.OnKeyDown <-
          fun e ->
            if e.Key = Key.Escape && e.Modifiers = KeyModifiers.None then
              cancelInline()
              true
            else
              false

        for i = 0 to items.Length - 1 do
          let item = items[i]

          inlinePanel.Add(
            buildOptionRow(
              {
                Key = $"list-picker-item-{item.Id}"
                Item = item
                Selected = item.Id = input.SelectedId
              },
              pickItem
            )
          )

        root.Add(inlinePanel)
      | MetroListPickerMode.Overlay ->
        let portal =
          Portal(
            Key = "list-picker-portal",
            ZIndex = 50,
            FocusScope = FocusScopeOptions(Modal = true, RestoreFocus = true),
            OnDismiss =
              Callback<PopupDismissReason>(
                (fun _ -> onEvent(MetroListPickerEvent.OpenChanged false))
              )
          )

        portal.Add(buildOverlay(args, onEvent, rows))
        root.Add(portal)

    root

[<RequireQualifiedAccess>]
module MetroListPicker =

  let inlineThreshold = ListPickerInternals.inlineLimit

  let defaults
    (items: MetroListPickerItem array, selectedId: string)
    : MetroListPickerInput = {
    Items = items
    SelectedId = selectedId
    Open = false
    Mode = MetroListPickerMode.Auto
    Header = ValueNone
    Title = ValueNone
    Placeholder = ValueNone
    Disabled = false
    Width = ValueNone
    AccessibilityName = ValueNone
    Animation = MetroAnimation.Default
  }

  let resolveMode(input: MetroListPickerInput) : MetroListPickerMode =
    ListPickerInternals.resolveMode input

  let buildOverlayRow
    (
      item: MetroListPickerItem,
      selectedId: string,
      onEvent: MetroListPickerEvent -> unit
    ) : Blob =
    let pickItem(id: string) =
      onEvent(MetroListPickerEvent.Selected id)
      onEvent(MetroListPickerEvent.OpenChanged false)

    ListPickerInternals.overlayRow(
      {
        Item = item
        Selected = item.Id = selectedId
      },
      pickItem
    )

  type PickerInternalState = {
    mutable Input: MetroListPickerInput
    mutable Theme: MetroTheme
    mutable CachedRows:
      (MetroListPickerItem array *
      string *
      ListPickerInternals.OverlayOptionRow array) voption
    mutable LastOpen: bool voption
    mutable LastReducedMotion: bool
    mutable ScopedReducedMotion: bool
    mutable Translate: Anim<Point>
    mutable Opacity: Anim<float>
    mutable SheetHandle: ElementHandle
  }

  type PickerContext = {
    State: PickerInternalState
    Raise: MetroListPickerEvent -> unit
    RowKey: ListPickerInternals.OverlayOptionRow -> string
    RowBuilder: ListPickerInternals.OverlayOptionRow -> Blob
  }

  let initialState() : PickerInternalState = {
    Input = defaults(Array.empty, "")
    Theme = Unchecked.defaultof<MetroTheme>
    CachedRows = ValueNone
    LastOpen = ValueNone
    LastReducedMotion = false
    ScopedReducedMotion = false
    Translate = Unchecked.defaultof<Anim<Point>>
    Opacity = Unchecked.defaultof<Anim<float>>
    SheetHandle = ElementHandle()
  }

  // The Overlay virtual rows of the input, cached on the Items reference and
  // the SelectedId value like MetroLongListSelector caches its rows.
  let rowsFor
    (state: PickerInternalState, input: MetroListPickerInput)
    : ListPickerInternals.OverlayOptionRow array =
    match state.CachedRows with
    | ValueSome(items, selectedId, rows) when
      obj.ReferenceEquals(items, input.Items) && selectedId = input.SelectedId
      ->
      rows
    | _ ->
      let rows =
        ListPickerInternals.overlayRowsFor(input.Items, input.SelectedId)

      state.CachedRows <- ValueSome(input.Items, input.SelectedId, rows)
      rows

  // The input and the paint animations that the view builders read.
  let viewArgs(ctx: PickerContext) : ListPickerInternals.ViewArgs = {
    Input = ctx.State.Input
    ResolvedMode = resolveMode ctx.State.Input
    Translate = ctx.State.Translate
    Opacity = ctx.State.Opacity
    SheetHandle = ctx.State.SheetHandle
  }

  let snapToRest(state: PickerInternalState) : unit =
    state.Translate.Snap(ListPickerInternals.zeroPoint)
    state.Opacity.Snap(1.0)

  let handle(ctx: PickerContext, event: MetroListPickerEvent) : unit =
    ctx.Raise(event)

  let view(ctx: PickerContext) : Blob =
    let rows = {
      ListPickerInternals.OverlayRows.Rows = rowsFor(ctx.State, ctx.State.Input)
      ListPickerInternals.OverlayRows.Key = ctx.RowKey
      ListPickerInternals.OverlayRows.Builder = ctx.RowBuilder
    }

    ListPickerInternals.buildView(
      viewArgs ctx,
      (fun event -> handle(ctx, event)),
      rows
    )

  let inputChanged
    (ctx: PickerContext, input: MetroListPickerInput, hostReduced: bool voption)
    : unit =
    let state = ctx.State
    state.Input <- input
    let nextOpen = input.Open && not input.Disabled

    let changed =
      state.LastOpen
      |> ValueOption.map(fun prev -> prev <> nextOpen)
      |> ValueOption.defaultValue false

    if changed && nextOpen then
      let reducedMotion =
        state.ScopedReducedMotion
        || ValueOption.defaultValue state.LastReducedMotion hostReduced

      let spec =
        MetroMotion.resolveSpec(
          {
            state.Theme with
                ReducedMotion = reducedMotion
          },
          input.Animation,
          MetroMotion.normal
        )

      if reducedMotion then
        snapToRest state
      else
        let startY =
          if resolveMode input = MetroListPickerMode.Overlay then
            40.0
          else
            -8.0

        state.Translate.Play(
          Point(X = 0.0, Y = startY),
          ListPickerInternals.zeroPoint,
          spec
        )

        state.Opacity.Play(0.0, 1.0, spec)
    elif state.LastOpen.IsNone || not nextOpen then
      snapToRest state

    state.LastOpen <- ValueSome nextOpen

  let build
    (ctx: PickerContext, input: MetroListPickerInput, hostReduced: bool voption)
    : Blob =
    let state = ctx.State
    state.Input <- input
    let theme = Metro.read()
    state.Theme <- theme
    let windowReduced = ValueOption.defaultValue false hostReduced
    state.ScopedReducedMotion <- theme.ReducedMotion && not windowReduced
    state.LastReducedMotion <- theme.ReducedMotion

    if theme.ReducedMotion then
      snapToRest state

    view ctx

  let reducedMotionOf(host: Window) : bool voption =
    if isNull host then
      ValueNone
    else
      ValueSome(Metro.readWindow(host).ReducedMotion)

  let create(onEvent: MetroListPickerEvent -> unit) : MetroListPickerCell =
    let state = initialState()
    let mutable self: MetroListPickerCell voption = ValueNone
    let onEventAction = onEvent

    // Wrapped into a host-owned Callback on the first props change.
    let mutable hostCallback: Callback<MetroListPickerEvent> voption = ValueNone

    let raise =
      (fun event ->
        match hostCallback with
        | ValueSome callback -> callback.Invoke(event)
        | ValueNone ->
          self
          |> ValueOption.iter(fun cell -> cell.Raise(onEventAction, event)))

    let pickItem(id: string) =
      raise(MetroListPickerEvent.Selected id)
      raise(MetroListPickerEvent.OpenChanged false)

    // The row delegates of the Overlay virtual list are made once per cell,
    // before the object expression, so every build reuses them. The rows
    // carry the selection flag, so the builder reads no changing state.
    let context: PickerContext = {
      State = state
      Raise = raise
      RowKey =

        ListPickerInternals.overlayRowKey

      RowBuilder = fun row -> ListPickerInternals.overlayRow(row, pickItem)
    }

    let cell = {
      new MetroListPickerCell() with
        override _.IsOpen = state.Input.Open && not state.Input.Disabled
        override _.ResolvedMode = resolveMode state.Input
        override _.SheetHandle = state.SheetHandle
        override _.View = view context
        override _.Handle(event) = handle(context, event)

        override this.PropsChanged(_previous) =
          if hostCallback.IsNone then
            hostCallback <-
              ValueSome(Callback<MetroListPickerEvent>(onEventAction))

          let input = this.Props
          inputChanged(context, input, reducedMotionOf this.Host)

        override this.Build() : Blob =
          let input = this.Props
          build(context, input, reducedMotionOf this.Host)
    }

    state.Translate <- cell.AnimatePoint(ListPickerInternals.zeroPoint)
    state.Opacity <- cell.AnimateFloat(1.0)
    self <- ValueSome cell
    cell

[<Sealed; AbstractClass>]
type MetroListPicker =
  static member inline mount
    (
      key: string,
      [<InlineIfLambda>] onEvent: (MetroListPickerEvent -> unit),
      items: MetroListPickerItem array,
      ?selectedId: string,
      [<Struct>] ?isOpen: bool,
      [<Struct>] ?mode: MetroListPickerMode,
      ?header: string,
      ?title: string,
      ?placeholder: string,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?width: Length,
      ?accessibilityName: string,
      [<Struct>] ?animation: MetroAnimation
    ) : Blob =
    Cell.Mount<MetroListPickerInput, MetroListPickerCell>(
      {
        MetroListPicker.defaults(items, Option.defaultValue "" selectedId) with
            Open = ValueOption.defaultValue false isOpen
            Mode = ValueOption.defaultValue MetroListPickerMode.Auto mode
            Header = header |> Option.toValueOption
            Title = title |> Option.toValueOption
            Placeholder = placeholder |> Option.toValueOption
            Disabled = ValueOption.defaultValue false disabled
            Width = width
            AccessibilityName = accessibilityName |> Option.toValueOption
            Animation =
              ValueOption.defaultValue MetroAnimation.Default animation
      },
      factory = (fun () -> MetroListPicker.create onEvent),
      key = key
    )
