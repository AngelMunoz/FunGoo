namespace FunGoo.Metro

open System
open Goo
open FunGoo.Children

[<Struct>]
type MetroIconSize =
  | Small
  | Normal
  | Large
  | XLarge
  | Pixels of px: float

[<Struct; NoComparison>]
type MetroIconProps = {
  Glyph: string
  Size: MetroIconSize
  Tone: MetroTextTone
  ColorOverride: Color voption
}

module PrimitivesInternals =

  let emptyShadows: BoxShadow array = Array.empty
  let zeroRadius = Length.Px 0.0
  let zeroBorder = Edges(Length.Px 0.0)
  let transparentBorder = Edges<Color>(Color.Transparent)

[<RequireQualifiedAccess>]
module MetroIcon =

  let pixelSize(size: MetroIconSize) : float =
    match size with
    | MetroIconSize.Small -> 16.0
    | MetroIconSize.Normal -> 20.0
    | MetroIconSize.Large -> 28.0
    | MetroIconSize.XLarge -> 40.0
    | MetroIconSize.Pixels px ->
      if Double.IsFinite px && px > 0.0 then px else 20.0

  let defaults(glyph: string) : MetroIconProps = {
    Glyph = glyph
    Size = MetroIconSize.Normal
    Tone = MetroTextTone.Primary
    ColorOverride = ValueNone
  }

  let sized(glyph: string, size: MetroIconSize) : MetroIconProps = {
    defaults glyph with
        Size = size
  }

  let create(props: MetroIconProps) : Blob =
    let theme = Metro.read()
    let px = pixelSize props.Size * theme.TextScaleFactor

    let color =
      props.ColorOverride
      |> ValueOption.defaultWith(fun () ->
        MetroText.resolveTone(theme, props.Tone))

    let name = if isNull props.Glyph then "" else props.Glyph

    if String.IsNullOrWhiteSpace name then
      Container(Width = Length.Px px, Height = Length.Px px)
    else
      MetroIcons.Create(name, px, color)

  let named(glyph: string) : Blob = create(defaults glyph)

[<Sealed; AbstractClass>]
type MetroIcon =

  static member inline build
    (
      glyph: string,
      [<Struct>] ?size: MetroIconSize,
      [<Struct>] ?tone: MetroTextTone,
      [<Struct>] ?colorOverride: Color
    ) : Blob =
    MetroIcon.create(
      {
        MetroIcon.defaults glyph with
            Size = size |> ValueOption.defaultValue MetroIconSize.Normal
            Tone = tone |> ValueOption.defaultValue MetroTextTone.Primary
            ColorOverride = colorOverride
      }
    )

[<Struct; NoComparison>]
type MetroBorderProps = {
  Thickness: Edges
  BorderColor: Color voption
  Background: Color voption
  Padding: Edges
  CornerRadius: float
}

[<RequireQualifiedAccess>]
module MetroBorder =

  let defaults() : MetroBorderProps = {
    Thickness = Edges(Length.Px 2.0)
    BorderColor = ValueNone
    Background = ValueNone
    Padding = Edges(Length.Px 12.0)
    CornerRadius = 0.0
  }

  let card() : MetroBorderProps = {
    Thickness = Edges(Length.Px 1.0)
    BorderColor = ValueNone
    Background = ValueNone
    Padding = Edges(Length.Px 16.0)
    CornerRadius = 0.0
  }

  let create(props: MetroBorderProps, child: Blob) : Container =
    let theme = Metro.read()
    let p = theme.Palette

    let borderCol =
      props.BorderColor
      |> ValueOption.defaultValue(
        if theme.HighContrast then p.Foreground else p.BorderStrong
      )

    let bgCol = props.Background |> ValueOption.defaultValue Color.Transparent

    let radius =
      if Double.IsFinite props.CornerRadius && props.CornerRadius > 0.0 then
        props.CornerRadius
      else
        0.0

    let box =
      Container(
        FlexDirection = FlexDirection.Column,
        Padding = props.Padding,
        BorderRadius = Length.Px radius,
        BorderWidth = props.Thickness,
        BorderColor = Edges<Color>(borderCol),
        BoxShadows = PrimitivesInternals.emptyShadows,
        BackgroundColor = bgCol
      )

    if not(isNull child) then
      box.Add(child)

    box


[<Sealed; AbstractClass>]
type MetroBorder =

  static member inline build
    (
      child: Blob,
      [<Struct>] ?thickness: Edges,
      [<Struct>] ?borderColor: Color,
      [<Struct>] ?background: Color,
      [<Struct>] ?padding: Edges,
      [<Struct>] ?cornerRadius: float
    ) : Container =
    let d = MetroBorder.defaults()

    MetroBorder.create(
      {
        d with
            Thickness = ValueOption.defaultValue d.Thickness thickness
            BorderColor = borderColor
            Background = background
            Padding = ValueOption.defaultValue d.Padding padding
            CornerRadius = ValueOption.defaultValue d.CornerRadius cornerRadius
      },
      child
    )

[<Struct; NoComparison>]
type MetroExpanderProps = {
  Heading: string
  Expanded: bool
  Disabled: bool
  ContentPadding: float
  AccessibilityName: string voption
}

[<RequireQualifiedAccess>]
module MetroExpander =

  let defaults(heading: string, expanded: bool) : MetroExpanderProps = {
    Heading = heading
    Expanded = expanded
    Disabled = false
    ContentPadding = 16.0
    AccessibilityName = ValueNone
  }

  let create
    (props: MetroExpanderProps, content: Blob, onExpandedChange: bool -> unit)
    : Blob =
    let theme = Metro.read()
    let p = theme.Palette
    let heading = if isNull props.Heading then "" else props.Heading
    let a11yName = props.AccessibilityName |> ValueOption.defaultValue heading

    let pad =
      if
        Double.IsFinite props.ContentPadding && props.ContentPadding >= 0.0
      then
        props.ContentPadding
      else
        16.0

    let borderColor = if theme.HighContrast then p.Foreground else p.Border

    let borderWidth = if theme.HighContrast then 2.0 else 1.0

    let disabledTextColor =
      if theme.HighContrast then
        p.Foreground
      else
        p.ForegroundDisabled

    let textColor = if props.Disabled then disabledTextColor else p.Foreground

    let coreDirection =
      match Goo.Theme.Read() with
      | null -> Nullable()
      | coreTheme -> coreTheme.Direction

    let rightToLeft =
      (coreDirection |> ValueOption.ofNullable) =
        ValueSome Direction.RightToLeft

    let glyph =
      if props.Expanded then "expand_more"
      elif rightToLeft then "chevron_left"
      else "chevron_right"

    let indicator = MetroIcons.Create(glyph, 20.0, textColor)

    let headingText =
      Text(
        Content = heading,
        FontFamily = theme.FontFamily,
        FontSize =
          Length.Px(
            MetroTypography.size MetroTextRole.Body * theme.TextScaleFactor
          ),
        Color = textColor,
        TextWrap = TextWrap.NoWrap
      )

    let header =
      Button(
        Key = "header",
        FlexDirection = FlexDirection.Row,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.Start,
        Gap = Length.Px 8.0,
        MinHeight = Length.Px 44.0,
        FlexShrink = 0.0,
        Padding = Edges(Length.Px 12.0),
        BackgroundColor = Color.Transparent,
        Color = p.Foreground,
        BorderRadius = Length.Px 0.0,
        BorderWidth = Edges(Length.Px(if theme.HighContrast then 2.0 else 0.0)),
        BorderColor = Edges<Color>(Color.Transparent),
        BoxShadows = PrimitivesInternals.emptyShadows,
        Cursor = (if props.Disabled then Cursor.Default else Cursor.Pointer),
        Focusable = not props.Disabled,
        TabStop = not props.Disabled,
        Disabled = props.Disabled,
        DisabledStyle =
          Style(BackgroundColor = Color.Transparent, Color = textColor),
        HoverStyle = Style(BackgroundColor = p.Hover),
        FocusStyle =
          Style(
            OutlineWidth = Length.Px 2.0,
            OutlineColor = p.Foreground,
            OutlineOffset = Length.Px 2.0
          ),
        TransitionMs = MetroTheme.effectiveMs(theme, MetroTiming.fastMs),
        TransitionEasing = Easing.EaseOut,
        OnClick =
          Callback(fun () ->
            if not props.Disabled then
              onExpandedChange(not props.Expanded)),
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.Button,
            Name = a11yName,
            Expanded = Nullable props.Expanded
          )
      )
        .Children([| indicator :> Blob; headingText :> Blob |])

    let body =
      Container(
        Key = "content",
        Padding = Edges(Length.Px pad),
        MinWidth = Length.Px 0.0,
        Display = (if props.Expanded then Display.Flex else Display.None),
        Accessibility =
          Accessibility(
            Role = AccessibilityRole.Group,
            Hidden = not props.Expanded
          )
      )

    if not(isNull content) then
      body.Add(content)

    Container(
      Width = Length.Percent 100.0,
      MinWidth = Length.Px 0.0,
      FlexShrink = 0.0,
      BackgroundColor = p.BackgroundAlt,
      BorderColor = Edges<Color>(borderColor),
      BorderWidth = Edges(Length.Px borderWidth),
      BorderRadius = Length.Px 0.0,
      Overflow = Overflow.Hidden,
      BoxShadows = PrimitivesInternals.emptyShadows
    )
      .Children([| header :> Blob; body :> Blob |])



[<Sealed; AbstractClass>]
type MetroExpander =

  static member inline build
    (
      content: Blob,
      [<InlineIfLambda>] onExpandedChange: bool -> unit,
      heading: string,
      expanded: bool,
      [<Struct>] ?disabled: bool,
      [<Struct>] ?contentPadding: float,
      ?accessibilityName: string
    ) : Blob =
    MetroExpander.create(
      {
        MetroExpander.defaults(heading, expanded) with
            Disabled = ValueOption.defaultValue false disabled
            ContentPadding = ValueOption.defaultValue 16.0 contentPadding
            AccessibilityName = accessibilityName |> Option.toValueOption
      },
      content,
      onExpandedChange
    )

[<Struct; NoComparison>]
type MetroImageProps = {
  Source: ImageSourceProvider voption
  Fit: ContentFit
  Width: Length voption
  Height: Length voption
  Bordered: bool
  AccessibilityLabel: string voption
  Placeholder: Blob voption
  Fallback: Blob voption
}

[<RequireQualifiedAccess>]
module MetroImage =

  let defaults(source: ImageSourceProvider voption) : MetroImageProps = {
    Source = source
    Fit = ContentFit.Cover
    Width = ValueNone
    Height = ValueNone
    Bordered = false
    AccessibilityLabel = ValueNone
    Placeholder = ValueNone
    Fallback = ValueNone
  }

  let create
    (props: MetroImageProps, placeholder: Blob voption, fallback: Blob voption)
    : Container =
    let theme = Metro.read()
    let p = theme.Palette

    let placeholderSlot = placeholder |> ValueOption.orElse props.Placeholder

    let fallbackSlot = fallback |> ValueOption.orElse props.Fallback

    let frame =
      Container(
        Overflow = Overflow.Hidden,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.Center,
        BorderRadius = PrimitivesInternals.zeroRadius,
        BoxShadows = PrimitivesInternals.emptyShadows,
        BorderWidth =
          (if props.Bordered then
             Edges(Length.Px 1.0)
           else
             PrimitivesInternals.zeroBorder),
        BorderColor =
          (if props.Bordered then
             Edges<Color>(if theme.HighContrast then p.Foreground else p.Border)
           else
             PrimitivesInternals.transparentBorder),
        BackgroundColor = p.BackgroundAlt
      )

    props.Width |> ValueOption.iter(fun w -> frame.Width <- w)
    props.Height |> ValueOption.iter(fun h -> frame.Height <- h)

    props.AccessibilityLabel
    |> ValueOption.iter(fun lbl ->
      frame.Accessibility <-
        Accessibility(Role = AccessibilityRole.Image, Name = lbl))

    match props.Source with
    | ValueSome src when not(isNull src) ->
      let img =
        Image(
          Source = src,
          Fit = props.Fit,
          Width = Length.Percent 100.0,
          Height = Length.Percent 100.0
        )

      placeholderSlot |> ValueOption.iter(fun ph -> img.Placeholder <- ph)
      fallbackSlot |> ValueOption.iter(fun fb -> img.Fallback <- fb)
      frame.Add(img)
    | _ ->
      placeholderSlot
      |> ValueOption.orElse fallbackSlot
      |> ValueOption.iter(fun fb ->
        if not(isNull fb) then
          frame.Add(fb))

    frame

[<Sealed; AbstractClass>]
type MetroImage =

  static member inline build
    (
      ?source: ImageSourceProvider,
      [<Struct>] ?fit: ContentFit,
      [<Struct>] ?width: Length,
      [<Struct>] ?height: Length,
      [<Struct>] ?bordered: bool,
      ?accessibilityLabel: string,
      ?placeholder: Blob,
      ?fallback: Blob
    ) : Container =
    MetroImage.create(
      {
        MetroImage.defaults(source |> Option.toValueOption) with
            Fit = fit |> ValueOption.defaultValue ContentFit.Cover
            Width = width
            Height = height
            Bordered = ValueOption.defaultValue false bordered
            AccessibilityLabel = accessibilityLabel |> Option.toValueOption
            Placeholder = placeholder |> Option.toValueOption
            Fallback = fallback |> Option.toValueOption
      },
      ValueNone,
      ValueNone
    )

[<Struct>]
type MetroPresence =
  | NoPresence
  | Available
  | Away
  | Busy
  | Offline

[<Struct>]
type MetroAvatarSize =
  | Small
  | Normal
  | Large
  | XLarge

[<Struct; NoComparison>]
type MetroPersonPictureProps = {
  DisplayName: string
  InitialsOverride: string voption
  Source: ImageSourceProvider voption
  AvatarSize: MetroAvatarSize
  Presence: MetroPresence
  AccentOverride: Color voption
}

[<RequireQualifiedAccess>]
module MetroPersonPicture =

  let initialsOf(displayName: string) : string =
    if String.IsNullOrWhiteSpace displayName then
      ""
    else
      let parts =
        displayName.Split(
          [| ' '; '\t'; '-'; '_' |],
          StringSplitOptions.RemoveEmptyEntries
        )

      if parts.Length = 0 then
        ""
      elif parts.Length = 1 then
        let w = parts[0]
        Char.ToUpperInvariant(w[0]).ToString()
      else
        let first = Char.ToUpperInvariant(parts[0][0])
        let last = Char.ToUpperInvariant(parts[parts.Length - 1][0])
        String([| first; last |])

  let pixelSize(size: MetroAvatarSize) : float =
    match size with
    | MetroAvatarSize.Small -> 32.0
    | MetroAvatarSize.Normal -> 48.0
    | MetroAvatarSize.Large -> 64.0
    | MetroAvatarSize.XLarge -> 96.0

  let fontSizeFor(size: MetroAvatarSize) : float =
    match size with
    | MetroAvatarSize.Small -> 12.0
    | MetroAvatarSize.Normal -> 18.0
    | MetroAvatarSize.Large -> 24.0
    | MetroAvatarSize.XLarge -> 36.0

  let presenceColor(presence: MetroPresence, p: MetroPalette) : Color voption =
    match presence with
    | MetroPresence.NoPresence -> ValueNone
    | MetroPresence.Available -> ValueSome p.Success
    | MetroPresence.Away -> ValueSome p.Warning
    | MetroPresence.Busy -> ValueSome p.Danger
    | MetroPresence.Offline -> ValueSome p.ForegroundDisabled

  let defaults(displayName: string) : MetroPersonPictureProps = {
    DisplayName = displayName
    InitialsOverride = ValueNone
    Source = ValueNone
    AvatarSize = MetroAvatarSize.Normal
    Presence = MetroPresence.NoPresence
    AccentOverride = ValueNone
  }

  let create(props: MetroPersonPictureProps) : Container =
    let theme = Metro.read()
    let p = theme.Palette
    let edge = pixelSize props.AvatarSize

    let accent =
      props.AccentOverride
      |> ValueOption.map MetroAccent.fromColor
      |> ValueOption.defaultValue theme.Accent

    let name = if isNull props.DisplayName then "" else props.DisplayName
    let nameIsBlank = String.IsNullOrWhiteSpace name

    let hasImage =
      match props.Source with
      | ValueSome src when not(isNull src) -> true
      | _ -> false

    // The initials render only without an image, and the accessible name
    // uses them only for a blank name.
    let initials =
      if not hasImage || nameIsBlank then
        props.InitialsOverride
        |> ValueOption.defaultWith(fun () -> initialsOf name)
      else
        ""

    let baseLabel = if nameIsBlank then initials else name

    let a11yLabel =
      match props.Presence with
      | MetroPresence.NoPresence -> baseLabel
      | presence -> $"{baseLabel}, {presence}"

    let box =
      Container(
        Position = PositionType.Relative,
        Width = Length.Px edge,
        Height = Length.Px edge,
        FlexShrink = 0.0,
        AlignItems = AlignItems.Center,
        JustifyContent = JustifyContent.Center,
        Overflow = Overflow.Hidden,
        BorderRadius = PrimitivesInternals.zeroRadius,
        BorderWidth =
          (if theme.HighContrast then
             Edges(Length.Px 2.0)
           else
             PrimitivesInternals.zeroBorder),
        BorderColor =
          (if theme.HighContrast then
             Edges<Color>(p.Foreground)
           else
             PrimitivesInternals.transparentBorder),
        BoxShadows = PrimitivesInternals.emptyShadows,
        BackgroundColor = accent.Base,
        Accessibility =
          Accessibility(Role = AccessibilityRole.Image, Name = a11yLabel)
      )

    match props.Source with
    | ValueSome src when not(isNull src) ->
      box.Add(
        Image(
          Source = src,
          Fit = ContentFit.Cover,
          Width = Length.Percent 100.0,
          Height = Length.Percent 100.0
        )
      )
    | _ ->
      box.Add(
        Text(
          Content = initials,
          Color = accent.OnAccent,
          FontFamily = theme.FontFamily,
          FontSize = Length.Px(fontSizeFor props.AvatarSize),
          FontWeight = 300.0,
          TextWrap = TextWrap.NoWrap
        )
      )

    presenceColor(props.Presence, p)
    |> ValueOption.iter(fun dotColor ->
      let badgeEdge = max 10.0 (Math.Round(edge * 0.25))

      box.Add(
        Container(
          Key = "metro-person-picture-presence",
          Position = PositionType.Absolute,
          End = Length.Px 0.0,
          Bottom = Length.Px 0.0,
          Width = Length.Px badgeEdge,
          Height = Length.Px badgeEdge,
          BorderRadius = PrimitivesInternals.zeroRadius,
          BorderWidth = Edges(Length.Px 2.0),
          BorderColor = Edges<Color>(p.Background),
          BackgroundColor = dotColor
        )
      ))

    box

[<Sealed; AbstractClass>]
type MetroPersonPicture =

  static member inline build
    (
      displayName: string,
      ?initialsOverride: string,
      ?source: ImageSourceProvider,
      [<Struct>] ?avatarSize: MetroAvatarSize,
      [<Struct>] ?presence: MetroPresence,
      [<Struct>] ?accentOverride: Color
    ) : Container =
    MetroPersonPicture.create(
      {
        MetroPersonPicture.defaults displayName with
            InitialsOverride = initialsOverride |> Option.toValueOption
            Source = source |> Option.toValueOption
            AvatarSize =
              avatarSize |> ValueOption.defaultValue MetroAvatarSize.Normal
            Presence =
              presence |> ValueOption.defaultValue MetroPresence.NoPresence
            AccentOverride = accentOverride
      }
    )

[<Struct; NoComparison>]
type MetroRichSpan = {
  RunText: string
  Bold: bool
  Italic: bool
  Underline: bool
  Monospace: bool
  Accent: bool
  Secondary: bool
}

[<Struct; NoComparison>]
type MetroRichTextProps = {
  Spans: MetroRichSpan array
  Role: MetroTextRole
  Selectable: bool
  MaxLines: int voption
  TrimEllipsis: bool
}

[<RequireQualifiedAccess>]
module MetroRichTextBlock =

  let plain(text: string) : MetroRichSpan = {
    RunText = text
    Bold = false
    Italic = false
    Underline = false
    Monospace = false
    Accent = false
    Secondary = false
  }

  let bold(text: string) : MetroRichSpan = { plain text with Bold = true }

  let italic(text: string) : MetroRichSpan = { plain text with Italic = true }

  let accent(text: string) : MetroRichSpan = {
    plain text with
        Accent = true
        Underline = true
  }

  let code(text: string) : MetroRichSpan = { plain text with Monospace = true }

  let defaults(spans: MetroRichSpan array) : MetroRichTextProps = {
    Spans = spans
    Role = MetroTextRole.Body
    Selectable = false
    MaxLines = ValueNone
    TrimEllipsis = false
  }

  // Inline styles on TextSpan must set inline text properties ONLY (never box or
  // TextTransform fields — TextPipeline.gs line 183).
  let toSpanStyle(run: MetroRichSpan, theme: MetroTheme) : Style =
    let hasCustom =
      run.Bold
      || run.Italic
      || run.Underline
      || run.Monospace
      || run.Accent
      || run.Secondary

    if not hasCustom then
      null
    else
      let st = Style()

      if run.Bold then
        st.FontWeight <- 700.0

      if run.Italic then
        st.FontStyle <- FontStyle.Italic

      if run.Underline then
        st.TextDecoration <- TextDecoration.Underline

      if run.Monospace then
        st.FontFamily <- theme.MonoFontFamily

      if run.Accent then
        st.Color <- theme.Accent.Base
      elif run.Secondary then
        st.Color <- theme.Palette.ForegroundSecondary

      st

  let create(props: MetroRichTextProps) : Text =
    let theme = Metro.read()
    let p = theme.Palette
    let spec = MetroTypography.spec props.Role
    let runs = if isNull props.Spans then Array.empty else props.Spans
    let spans = Array.zeroCreate<TextSpan> runs.Length

    for i = 0 to runs.Length - 1 do
      let r = runs[i]
      let txt = if isNull r.RunText then "" else r.RunText
      spans[i] <- TextSpan(txt, toSpanStyle(r, theme))

    let node =
      Text(
        spans,
        Color = p.Foreground,
        FontFamily = theme.FontFamily,
        FontSize = Length.Px(spec.FontSize * theme.TextScaleFactor),
        FontWeight = float spec.FontWeight,
        LineHeight = spec.LineHeight,
        LetterSpacing = Length.Px(spec.LetterSpacing * theme.TextScaleFactor),
        TextTransform =
          (if spec.Uppercase then
             TextTransform.Uppercase
           else
             TextTransform.None),
        Selectable = props.Selectable,
        TextTrimming =
          (if props.TrimEllipsis then
             TextTrimming.Ellipsis
           else
             TextTrimming.None)
      )

    // The concatenated text of the runs is the accessible name.
    let name = node.Content

    node.Accessibility <-
      MetroText.defaultHeadingLevel props.Role
      |> ValueOption.map(fun level ->
        Accessibility(
          Role = AccessibilityRole.Heading,
          Level = Nullable level,
          Name = name
        ))
      |> ValueOption.defaultWith(fun () ->
        Accessibility(Role = AccessibilityRole.Text, Name = name))

    props.MaxLines
    |> ValueOption.iter(fun maxL ->
      if maxL > 0 then
        node.TextMaxLines <- maxL)

    node


[<Sealed; AbstractClass>]
type MetroRichTextBlock =

  static member inline build
    (
      spans: MetroRichSpan array,
      [<Struct>] ?role: MetroTextRole,
      [<Struct>] ?selectable: bool,
      [<Struct>] ?maxLines: int,
      [<Struct>] ?trimEllipsis: bool
    ) : Text =
    MetroRichTextBlock.create(
      {
        MetroRichTextBlock.defaults spans with
            Role = role |> ValueOption.defaultValue MetroTextRole.Body
            Selectable = ValueOption.defaultValue false selectable
            MaxLines = maxLines
            TrimEllipsis = ValueOption.defaultValue false trimEllipsis
      }
    )
