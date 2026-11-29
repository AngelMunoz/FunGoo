namespace FunGoo.Metro

open System
open Goo
open Goo.Widgets.Inputs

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
    (callback: Action<MetroComboBoxEvent>, value: MetroComboBoxEvent)
    =
    this.InvokeInputCallback(callback, value)

  abstract Mount: key: string * props: MetroComboBoxProps -> Blob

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

  let optionsOf(props: MetroComboBoxProps) : ComboBoxOption array =
    if isNull props.Options then
      Array.empty
    else
      props.Options
      |> Array.map(fun option ->
        ComboBoxOption(
          Id = option.Id,
          Label =
            (if String.IsNullOrEmpty option.Label then
               null
             else
               option.Label),
          Disabled = option.Disabled
        ))

  let dataOf
    (props: MetroComboBoxProps, items: ComboBoxOption array)
    : ComboBoxInput =
    ComboBoxInput(
      Items = items,
      SelectedId =
        (if String.IsNullOrEmpty props.SelectedId then
           null
         else
           props.SelectedId),
      Searchable = props.Searchable,
      // A combo box without the search entry leaves the query to the widget.
      Query = (if props.Searchable then props.Query else null),
      Placeholder = ValueOption.defaultValue null props.Placeholder,
      SearchPlaceholder = ValueOption.defaultValue null props.SearchPlaceholder,
      EmptyText = ValueOption.defaultValue null props.EmptyText,
      Disabled = props.Disabled,
      Width =
        (match props.Width with
         | ValueSome width -> Nullable width
         | ValueNone -> Nullable()),
      AccessibilityName = ValueOption.defaultValue null props.AccessibilityName
    )

  let toData(props: MetroComboBoxProps) : ComboBoxInput =
    dataOf(props, optionsOf props)

  /// The delegates of a combo box cell. `create` makes them once: every input
  /// carries the same callback instances, so an unchanged input
  /// does not rebuild the control.
  type ComboHandlers = {
    OnSelect: Action<string>
    OnQueryChange: Action<string>
    OnOpenChange: Action<bool>
  }

  /// The values that the functions of a combo box cell work on. The mapped
  /// options stay the same instance while the option array does.
  type FactoryState = {
    Handlers: ComboHandlers
    mutable Mapped: (MetroComboOption array * ComboBoxOption array) voption
  }

  // The compiler requires the constructors here: a lambda does not convert to
  // a delegate in a record field (FS0002).
  let handlersOf(onEvent: MetroComboBoxEvent -> unit) : ComboHandlers = {
    OnSelect = Action<string>(fun id -> onEvent(MetroComboBoxEvent.Selected id))

    OnQueryChange =
      Action<string>(fun query ->
        onEvent(MetroComboBoxEvent.QueryChanged query))

    OnOpenChange =
      Action<bool>(fun isOpen -> onEvent(MetroComboBoxEvent.OpenChanged isOpen))
  }

  // The cell maps an option array once. The mapped options stay the same
  // instance while the option array does.
  let itemsFor
    (state: FactoryState, props: MetroComboBoxProps)
    : ComboBoxOption array =
    let options = props.Options

    match state.Mapped with
    | ValueSome(cachedOptions, cachedItems) when
      obj.ReferenceEquals(options, cachedOptions)
      ->
      cachedItems
    | _ ->
      let items = optionsOf props
      state.Mapped <- ValueSome(options, items)
      items

  let createInput
    (state: FactoryState, props: MetroComboBoxProps)
    : ComboBoxInput =
    let data = dataOf(props, itemsFor(state, props))

    ComboBoxInput(
      Items = data.Items,
      SelectedId = data.SelectedId,
      OnSelect = state.Handlers.OnSelect,
      Searchable = data.Searchable,
      Query = data.Query,
      OnQueryChange =
        (if data.Searchable then
           state.Handlers.OnQueryChange
         else
           null),
      Placeholder = data.Placeholder,
      SearchPlaceholder = data.SearchPlaceholder,
      EmptyText = data.EmptyText,
      Disabled = data.Disabled,
      OnOpenChange = state.Handlers.OnOpenChange,
      Width = data.Width,
      AccessibilityName = data.AccessibilityName
    )

  let mountWidget
    (state: FactoryState, key: string, props: MetroComboBoxProps)
    : Blob =
    Cell.Mount<ComboBoxInput, ComboBox>(key, createInput(state, props))

  let create(onEvent: MetroComboBoxEvent -> unit) : MetroComboBoxCell =
    let state: FactoryState = {
      Handlers = handlersOf onEvent
      Mapped = ValueNone
    }

    let mutable lastView: Blob = Unchecked.defaultof<Blob>

    {
      new MetroComboBoxCell() with
        override _.View = lastView

        override _.Build(props: MetroComboBoxProps) : Blob =
          let view = mountWidget(state, "combo", props)
          lastView <- view
          view

        override _.Mount(key: string, props: MetroComboBoxProps) : Blob =
          mountWidget(state, key, props)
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

    Cell.Mount(key, props, fun () -> MetroComboBox.create(onEvent))
