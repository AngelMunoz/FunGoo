<p align="center">
  <img src="fungoo.jpeg" alt="FunGoo" width="720">
</p>

# FunGoo

F# helpers and bindings for [Goo](https://github.com/obselate/goo), a retained desktop UI framework rendered with Vulkan.

Goo is authored in G#. FunGoo is a thin layer of ease-ups for consuming it from F#, without hiding the framework:

- **Children helpers** — assign child blobs to `Container`, `Button`, `Column`, `Row`, and `Portal` in one call, from a sequence or inline.
- **Fluent setters** — chain configuration on the mutable Goo surface (`Window`, `TextEditorController`, `Shader`).
- **Interop helpers** — `voption` wrappers for Goo `TryParse` methods, and inline conversions for `Length` and `Color`.
- **Virtual lists** — `FunGoo.VirtualList` helpers for `Goo.Virtual.List`, with F# functions for the item extent and row builder.
- **Widgets** — `FunGoo.Widgets` and the RaznorGoo sample stay outside the solution until Goo.Widgets supports Goo 0.34.0.

## Getting started

Install the packages:

```sh
dotnet add package Goo
dotnet add package FunGoo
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

`FunGoo.Widgets` and [samples/RaznorGoo](samples/RaznorGoo) remain on Goo 0.33.1. They stay outside the solution until a Goo.Widgets release supports Goo 0.34.0.

## Building

Requires the .NET 10 SDK.
Building `FunGoo.Metro` also needs Slang 2026.16 or newer on `PATH` or in `SLANG_SDK`. Goo 0.34 auto-discovers and compiles the project `.slang` shader; a Vulkan SDK is not required.

```sh
dotnet tool restore
dotnet build
dotnet test tests/FunGoo.Metro.Tests/FunGoo.Metro.Tests.fsproj -c Release
dotnet run --project samples/MetroGallery
```

## License

MIT — see [LICENSE](LICENSE).
