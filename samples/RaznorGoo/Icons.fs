[<RequireQualifiedAccess>]
module GooRes.Icons

open Goo

let fill = "#DCE2F0"

let document(pathData: string) : string =
  $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\"><path fill=\"{fill}\" d=\"{pathData}\"/></svg>"

let inline private symbol(pathData: string) : Blob =
  Svg(
    Source = SvgSource.Parse(document pathData),
    Width = Length.Px 24.0,
    Height = Length.Px 24.0,
    Fit = ContentFit.Contain
  )

let play = symbol "M8 5v14l11-7z"

let pause = symbol "M6 19h4V5H6v14zm8-14v14h4V5h-4z"

let previous = symbol "M6 6h2v12H6zm3.5 6l8.5 6V6z"

let next = symbol "M16 6h2v12h-2zM6 18l8.5-6L6 6z"

let shuffle =
  symbol
    "M10.59 9.17L5.41 4 4 5.41l5.17 5.17 1.42-1.41zM14.5 4l2.04 2.04L4 18.59 5.41 20 17.96 7.46 20 9.5V4h-5.5zm.33 9.41l-1.41 1.41 3.13 3.13L14.5 20H20v-5.5l-2.04 2.04-3.13-3.13z"

let repeat =
  symbol "M7 7h10v3l4-4-4-4v3H5v6h2V7zm10 10H7v-3l-4 4 4 4v-3h12v-6h-2v4z"

let repeatOne =
  symbol
    "M7 7h10v3l4-4-4-4v3H5v6h2V7zm10 10H7v-3l-4 4 4 4v-3h12v-6h-2v4zm-4-2V9h-1l-2 1v1h1.5v4H13z"

let repeatOff: Blob =
  symbol
    "M2,5.27L3.28,4L20,20.72L18.73,22L15.73,19H7V22L3,18L7,14V17H13.73L7,10.27V11H5V8.27L2,5.27M17,13H19V17.18L17,15.18V13M17,5V2L21,6L17,10V7H8.82L6.82,5H17Z"

let folder =
  symbol
    "M10 4H4c-1.1 0-1.99.9-1.99 2L2 18c0 1.1.9 2 2 2h16c1.1 0 2-.9 2-2V8c0-1.1-.9-2-2-2h-8l-2-2z"
