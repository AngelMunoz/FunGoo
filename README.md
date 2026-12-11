<p align="center">
  <img src="fungoo.jpeg" alt="FunGoo" width="720">
</p>

# FunGoo

F# helpers and bindings for [Goo](https://github.com/obselate/goo), a retained desktop UI framework rendered with Vulkan, and for [Goo.Widgets](https://github.com/obselate/goo-widgets), its composable widget library.

Goo is authored in G#. FunGoo is a thin layer of ease-ups for consuming it from F#, without hiding the framework:

- **Children helpers** — assign child blobs to `Container` and `Button` in one call, from a sequence or inline.
- **Fluent setters** — chain configuration on the mutable Goo surface (`Window`, `TextEditorController`, `ShaderEffect`).
- **Interop helpers** — `voption` wrappers for `Try*` out-parameter methods, and inline conversions for `Length` and `Color`.
- **Virtual lists** — F# bindings for Goo's virtualized collections over an `IReadOnlyList`, a sequence, or a count and indexer.
- **Widgets** — a separate `FunGoo.Widgets` package with the F# `Virtual` helper for Goo.Widgets collections. Widgets are plain structs: set their values through constructor assignment and their `Style` property.

## Getting started

Install the packages:

```sh
dotnet add package Goo
dotnet add package FunGoo
# optional: widget bindings
dotnet add package Goo.Widgets
dotnet add package FunGoo.Widgets
```

Describe your UI with plain F# values:

```fsharp
open Goo
open FunGoo.Children
open FunGoo.Setters

let view =
  Container(Width = Length.Percent 100.0, Padding = 24, Gap = Length.Px 12.0)
    .Children(
      Text(Content = "Hello from F#", FontSize = 24),
      Button()
        .Children(Text(Content = "Click me"))
        .OnClick(fun () -> printfn "clicked")
    )
```

Compose Goo.Widgets the same way. All widgets live in the one `Goo.Widgets` namespace as plain structs. Constructor assignment covers properties and callbacks, and style values go in the `Style` property; call `Build()` to get the `Blob`.

```fsharp
open Goo
open Goo.Widgets

let reset =
  ActionButton(
    Content = "Reset",
    Style =
      Style(Height = Length.Px 42.0, BackgroundColor = Color.Hex(0x22c55e)),
    OnClick = Callback(fun () -> printfn "reset")
  )
    .Build()
```

See [samples/RaznorGoo](samples/RaznorGoo) for a complete media player: Goo widgets, adaptive state, LibVLCSharp audio, its own SVG icons, and a custom file picker.

## Building

Requires the .NET 10 SDK.

```sh
dotnet tool restore
dotnet build
dotnet run --project samples/RaznorGoo
```

## License

MIT — see [LICENSE](LICENSE).
