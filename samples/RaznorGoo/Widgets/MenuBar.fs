module GooRes.Widgets.MenuBar

open Goo
open Goo.Widgets
open FunGoo.Children

let inline item
  (label: string, [<InlineIfLambda>] onClick: unit -> unit)
  : Blob =
  ActionButton(
    Content = label,
    Style =
      Style(
        BackgroundColor = Color.Rgb(30, 38, 54),
        Color = Color.Rgb(230, 235, 245),
        HoverStyle = Style(BackgroundColor = Color.Rgb(40, 52, 74))
      ),
    OnClick = Callback(fun () -> onClick())
  )
    .Build()

// Data-free bar: the two menu destinations arrive as callback parameters.
let inline create
  (
    [<InlineIfLambda>] onSelectFiles: unit -> unit,
    [<InlineIfLambda>] onSelectFolder: unit -> unit
  ) : Blob =
  Container(
    Key = "menu-bar",
    FlexDirection = FlexDirection.Row,
    Gap = 8,
    Padding = 12,
    BackgroundColor = Color.Rgb(16, 21, 31)
  )
    .Children(
      item("Select Files", onSelectFiles),
      item("Select Folder", onSelectFolder)
    )
