namespace FunGoo.Metro

open System
open System.Collections.Generic
open Goo
open Goo.Widgets.Navigation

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

module BreadcrumbInternals =

  let newBreadcrumb() : Breadcrumb = new Breadcrumb()
  let subKey = "breadcrumb"

  let mapItems
    (source: MetroBreadcrumbItem array, iconsById: Dictionary<string, string>)
    : BreadcrumbItem array =
    iconsById.Clear()

    if isNull source || source.Length = 0 then
      Array.empty
    else
      let mapped = Array.zeroCreate<BreadcrumbItem> source.Length

      for i = 0 to source.Length - 1 do
        let seg = source[i]

        seg.IconName
        |> ValueOption.iter(fun name ->
          if
            not(String.IsNullOrWhiteSpace name)
            && not(String.IsNullOrEmpty seg.Id)
          then
            iconsById[seg.Id] <- name)

        mapped[i] <- BreadcrumbItem(Id = seg.Id, Label = seg.Text)

      mapped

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

  type CacheState = {
    IconsById: Dictionary<string, string>
    mutable IconColor: Color
    mutable SourceItems: MetroBreadcrumbItem array
    mutable MappedItems: BreadcrumbItem array
  }

  let create(onSelect: string -> unit) : MetroBreadcrumbCell =
    let cache: CacheState = {
      IconsById = Dictionary<string, string>(StringComparer.Ordinal)
      IconColor = Color.Transparent
      SourceItems = null
      MappedItems = Array.empty
    }

    let selectDelegate = onSelect

    // Builds fresh icon Blobs inside Breadcrumb.Build so focus/theme rebuilds
    // never reuse a frozen Blob.
    let createItem =
      fun (_: BreadcrumbInput) (seg: BreadcrumbItem) (prepared: Blob) ->
        if not(isNull seg.Id) && prepared :? Container then
          match cache.IconsById.TryGetValue seg.Id with
          | true, iconName ->
            let c = prepared :?> Container

            c.Children.Insert(
              0,
              MetroIcons.Create(iconName, 16.0, cache.IconColor)
            )
          | false, _ -> ()

        prepared

    let createInput(props: MetroBreadcrumbProps) : BreadcrumbInput =
      cache.IconColor <- (Metro.read()).Palette.Foreground

      if not(Object.ReferenceEquals(cache.SourceItems, props.Items)) then
        cache.SourceItems <- props.Items

        cache.MappedItems <-
          BreadcrumbInternals.mapItems(props.Items, cache.IconsById)

      let a11yName = props.AccessibilityName |> ValueOption.toObj

      BreadcrumbInput(
        Items = cache.MappedItems,
        OnSelect = selectDelegate,
        KeepStart = max 1 props.KeepStart,
        KeepEnd = max 1 props.KeepEnd,
        AccessibilityName = a11yName,
        CreateItem = createItem
      )

    let mountWidget(key: string, props: MetroBreadcrumbProps) : Blob =
      Cell.Mount<BreadcrumbInput, Breadcrumb>(
        createInput props,
        factory = (fun () -> BreadcrumbInternals.newBreadcrumb()),
        key = key
      )

    let mutable lastView: Blob = Unchecked.defaultof<Blob>

    {
      new MetroBreadcrumbCell() with
        override _.View = lastView

        override this.Build() : Blob =
          let props = this.Props
          let view = mountWidget(BreadcrumbInternals.subKey, props)
          lastView <- view
          view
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
