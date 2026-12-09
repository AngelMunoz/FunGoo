module FunGoo.Metro.Tests.ThemeOverrideTests

open System
open Xunit
open Goo
open Goo.Embedding
open FunGoo.Metro
open FunGoo.Metro.Tests.TestHost
open FunGoo.Metro.Tests.TestSupport

/// One color field of the palette. The first function reads the palette.
/// The second function reads the overrides.
type private PaletteField = {
  Name: string
  ReadPalette: MetroPalette -> Color
  ReadOverrides: MetroPaletteOverrides -> Color voption
}

[<RequireQualifiedAccess>]
module private PaletteField =

  /// The 17 color fields of the palette, in record order.
  let all: PaletteField list = [
    {
      Name = "Background"
      ReadPalette = fun p -> p.Background
      ReadOverrides = fun o -> o.Background
    }
    {
      Name = "BackgroundAlt"
      ReadPalette = fun p -> p.BackgroundAlt
      ReadOverrides = fun o -> o.BackgroundAlt
    }
    {
      Name = "Surface"
      ReadPalette = fun p -> p.Surface
      ReadOverrides = fun o -> o.Surface
    }
    {
      Name = "Foreground"
      ReadPalette = fun p -> p.Foreground
      ReadOverrides = fun o -> o.Foreground
    }
    {
      Name = "ForegroundSecondary"
      ReadPalette = fun p -> p.ForegroundSecondary
      ReadOverrides = fun o -> o.ForegroundSecondary
    }
    {
      Name = "ForegroundDisabled"
      ReadPalette = fun p -> p.ForegroundDisabled
      ReadOverrides = fun o -> o.ForegroundDisabled
    }
    {
      Name = "Border"
      ReadPalette = fun p -> p.Border
      ReadOverrides = fun o -> o.Border
    }
    {
      Name = "BorderStrong"
      ReadPalette = fun p -> p.BorderStrong
      ReadOverrides = fun o -> o.BorderStrong
    }
    {
      Name = "Highlight"
      ReadPalette = fun p -> p.Highlight
      ReadOverrides = fun o -> o.Highlight
    }
    {
      Name = "Hover"
      ReadPalette = fun p -> p.Hover
      ReadOverrides = fun o -> o.Hover
    }
    {
      Name = "Active"
      ReadPalette = fun p -> p.Active
      ReadOverrides = fun o -> o.Active
    }
    {
      Name = "Info"
      ReadPalette = fun p -> p.Info
      ReadOverrides = fun o -> o.Info
    }
    {
      Name = "Success"
      ReadPalette = fun p -> p.Success
      ReadOverrides = fun o -> o.Success
    }
    {
      Name = "Warning"
      ReadPalette = fun p -> p.Warning
      ReadOverrides = fun o -> o.Warning
    }
    {
      Name = "Danger"
      ReadPalette = fun p -> p.Danger
      ReadOverrides = fun o -> o.Danger
    }
    {
      Name = "DangerFill"
      ReadPalette = fun p -> p.DangerFill
      ReadOverrides = fun o -> o.DangerFill
    }
    {
      Name = "DangerHover"
      ReadPalette = fun p -> p.DangerHover
      ReadOverrides = fun o -> o.DangerHover
    }
  ]

/// The colors of the tests. Each color is different from the built-in colors.
[<RequireQualifiedAccess>]
module private Colors =

  /// Makes color number <c>n</c> of a set of distinct colors.
  let custom(n: int) : Color = Color.Rgb(10 + n, 100 + n, 200 + n)

  let background: Color = Color.Parse "#101820"

  let foreground: Color = Color.Parse "#e8f0f8"

  let danger: Color = Color.Rgb(250, 60, 10)

  let info: Color = Color.Rgb(20, 200, 90)

  /// Sets each of the 17 fields to a distinct color.
  let allFields: MetroPaletteOverrides = {
    Background = ValueSome(custom 0)
    BackgroundAlt = ValueSome(custom 1)
    Surface = ValueSome(custom 2)
    Foreground = ValueSome(custom 3)
    ForegroundSecondary = ValueSome(custom 4)
    ForegroundDisabled = ValueSome(custom 5)
    Border = ValueSome(custom 6)
    BorderStrong = ValueSome(custom 7)
    Highlight = ValueSome(custom 8)
    Hover = ValueSome(custom 9)
    Active = ValueSome(custom 10)
    Info = ValueSome(custom 11)
    Success = ValueSome(custom 12)
    Warning = ValueSome(custom 13)
    Danger = ValueSome(custom 14)
    DangerFill = ValueSome(custom 15)
    DangerHover = ValueSome(custom 16)
  }

  /// Sets no field.
  let noFields: MetroPaletteOverrides =
    {
      MetroThemeChange.empty with
          Mode = ValueNone
    }
      .Palette
    |> ValueOption.defaultValue Unchecked.defaultof<MetroPaletteOverrides>

  /// Sets three fields. The other 14 fields are <c>ValueNone</c>.
  let threeFields: MetroPaletteOverrides = {
    noFields with
        Background = ValueSome background
        Foreground = ValueSome foreground
        Danger = ValueSome danger
  }

  /// Sets one field only.
  let onlyInfo: MetroPaletteOverrides = { noFields with Info = ValueSome info }

  /// A dark configuration with <c>overrides</c>.
  let darkWith(overrides: MetroPaletteOverrides) : MetroConfig = {
    darkConfig with
        Palette = ValueSome overrides
  }

  /// A light configuration with <c>overrides</c>.
  let lightWith(overrides: MetroPaletteOverrides) : MetroConfig = {
    darkWith overrides with
        Mode = MetroMode.Light
  }

[<RequireQualifiedAccess>]
module private PaletteAssert =

  /// Asserts each color of <c>palette</c>. A <c>ValueSome</c> field of
  /// <c>overrides</c> gives the expected color. A <c>ValueNone</c> field
  /// expects the color of <c>basePalette</c>.
  let matches
    (
      palette: MetroPalette,
      basePalette: MetroPalette,
      overrides: MetroPaletteOverrides
    ) : unit =
    for field in PaletteField.all do
      let expected =
        field.ReadOverrides overrides
        |> ValueOption.defaultValue(field.ReadPalette basePalette)

      let actual = field.ReadPalette palette

      Assert.True(
        (expected = actual),
        $"{field.Name}: expected {expected}, got {actual}."
      )

/// A cell that reads the Metro theme in its Build. The tests read the
/// snapshot through <c>Snapshot</c>. <c>ThemeProbe.create</c> makes the cell.
[<AbstractClass>]
type private ThemeProbe() =
  inherit Cell()

  /// The Metro theme of the last build.
  abstract Snapshot: MetroTheme

[<RequireQualifiedAccess>]
module private ThemeProbe =

  let create() : ThemeProbe =
    let mutable snapshot = Unchecked.defaultof<MetroTheme>

    {
      new ThemeProbe() with
        override _.Snapshot = snapshot

        override _.Build() : Blob =
          snapshot <- Metro.read()
          Text(Content = "probe", Color = snapshot.Palette.Foreground)
    }

/// A host cell with one probe inside a <c>Metro.scopeWith</c> scope and one
/// probe that follows the scope. <c>ScopeHost.create</c> makes the cell.
[<AbstractClass>]
type private ScopeHost() =
  inherit Cell()

  /// The theme that the build function of the scope read with <c>Metro.read</c>.
  abstract Scoped: MetroTheme voption

  /// The probe inside the scope.
  abstract Inside: ThemeProbe

  /// The probe that follows the scope.
  abstract After: ThemeProbe

[<RequireQualifiedAccess>]
module private ScopeHost =

  /// Builds the scope, then the sibling that follows it.
  let buildTree
    (
      change: MetroThemeChange,
      inside: ThemeProbe,
      after: ThemeProbe,
      scoped: MetroTheme voption ref
    ) : Blob =
    let scopedBlob =
      Metro.scopeWith(
        change,
        fun () ->
          scoped.Value <- ValueSome(Metro.read())
          Cell.Mount<Cell>(Func<Cell>(fun () -> inside :> Cell), "inside")
      )

    scopedBlob.Key <- "scope-with"

    let container = Container()
    container.Children.Add scopedBlob

    container.Children.Add(
      Cell.Mount<Cell>(Func<Cell>(fun () -> after :> Cell), "after")
    )

    container

  let create(change: MetroThemeChange) : ScopeHost =
    let inside = ThemeProbe.create()
    let after = ThemeProbe.create()
    let scoped = ref ValueNone

    {
      new ScopeHost() with
        override _.Scoped = scoped.Value
        override _.Inside = inside
        override _.After = after

        override _.Build() : Blob =
          buildTree(change, inside, after, scoped)
    }

/// A window that is attached to a headless host.
type private MountedWindow = {
  /// The headless host. Renders the frames.
  Host: EmbeddedWindowHost
  /// The window.
  Window: Window
  /// The root cell of the window.
  Root: CaptureCell
}

[<RequireQualifiedAccess>]
module private MountedWindow =

  /// Attaches <c>config</c> to a new window with an empty root cell, then
  /// renders five frames.
  let create(config: MetroConfig) : MountedWindow =
    let host = createHost(480, 320)
    let root = CaptureCell.create(fun () -> Container())
    let window = Window(Root = root)
    Metro.attach(window, config)
    window.Attach(host) |> ignore
    pumpFrames(host, 5)

    {
      Host = host
      Window = window
      Root = root
    }

/// A dark Metro theme for the tests of the pure functions.
let private baseTheme: MetroTheme = {
  IsDark = true
  Palette = MetroPalette.dark
  Accent = MetroAccent.resolve(MetroAccentKind.Blue, ValueNone)
  FontFamily = "Selawik"
  MonoFontFamily = "monospace"
  TileUnit = 150.0
  ReducedMotion = false
  HighContrast = false
  TextScaleFactor = 1.0
}

[<Fact>]
let ``MetroPalette withOverrides replaces each ValueSome field and keeps each ValueNone field``
  ()
  =
  for basePalette in [ MetroPalette.dark; MetroPalette.light ] do
    // All fields are ValueSome. Each color of the result is the override color.
    let replaced = MetroPalette.withOverrides(basePalette, Colors.allFields)
    PaletteAssert.matches(replaced, basePalette, Colors.allFields)

    // No field is ValueSome. The result is the base palette.
    let kept = MetroPalette.withOverrides(basePalette, Colors.noFields)
    Assert.Equal(basePalette, kept)

    // Three fields are ValueSome. The other 14 fields keep the base color.
    let mixed = MetroPalette.withOverrides(basePalette, Colors.threeFields)
    PaletteAssert.matches(mixed, basePalette, Colors.threeFields)

[<Fact>]
let ``MetroConfig Palette reaches readWindow and read in dark mode and light mode``
  ()
  =
  let cases = [
    Colors.darkWith Colors.threeFields, MetroPalette.dark, true
    Colors.lightWith Colors.threeFields, MetroPalette.light, false
    Colors.darkWith Colors.noFields, MetroPalette.dark, true
    Colors.lightWith Colors.noFields, MetroPalette.light, false
  ]

  for config, basePalette, isDark in cases do
    let mounted = MountedWindow.create config
    use host = mounted.Host

    // readWindow shows the replacements. The other colors keep the base color.
    let fromWindow = Metro.readWindow mounted.Window
    Assert.Equal(isDark, fromWindow.IsDark)

    PaletteAssert.matches(
      fromWindow.Palette,
      basePalette,
      config.Palette |> ValueOption.defaultValue Colors.noFields
    )

    // read inside a build shows the same palette.
    let mutable fromBuild = Unchecked.defaultof<MetroTheme>

    mounted.Root.DuringBuild(mounted.Host, fun () -> fromBuild <- Metro.read())

    Assert.Equal(fromWindow, fromBuild)

[<Fact>]
let ``MetroConfig Palette survives setMode and setAccent and yields to high contrast``
  ()
  =
  let mounted = MountedWindow.create(Colors.darkWith Colors.threeFields)
  use host = mounted.Host
  let window = mounted.Window

  let assertOverrides
    (theme: MetroTheme, basePalette: MetroPalette, isDark: bool)
    : unit =
    Assert.Equal(isDark, theme.IsDark)
    PaletteAssert.matches(theme.Palette, basePalette, Colors.threeFields)

  // A change of the mode keeps the replacements in each mode.
  assertOverrides(Metro.readWindow window, MetroPalette.dark, true)

  Metro.setMode(window, MetroMode.Light)
  pumpFrames(host, 5)
  assertOverrides(Metro.readWindow window, MetroPalette.light, false)

  Metro.setMode(window, MetroMode.Dark)
  pumpFrames(host, 5)
  assertOverrides(Metro.readWindow window, MetroPalette.dark, true)

  // A change of the accent keeps the replacements.
  Metro.setAccent(window, MetroAccentKind.Crimson)
  pumpFrames(host, 5)

  let afterAccent = Metro.readWindow window
  Assert.Equal(Color.Parse "#a20025", afterAccent.Accent.Base)
  assertOverrides(afterAccent, MetroPalette.dark, true)

  // High contrast on: the palette is the built-in dark palette, with no replacement.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, HighContrast = Nullable true)
  )

  pumpFrames(host, 5)

  let highContrast = Metro.readWindow window
  Assert.True(highContrast.HighContrast)
  Assert.Equal(MetroPalette.dark, highContrast.Palette)

  let mutable inBuildHighContrast = Unchecked.defaultof<MetroTheme>

  mounted.Root.DuringBuild(host, fun () -> inBuildHighContrast <- Metro.read())

  Assert.Equal(MetroPalette.dark, inBuildHighContrast.Palette)

  // High contrast off: the replacements come back.
  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, HighContrast = Nullable false)
  )

  pumpFrames(host, 5)
  Assert.False(Metro.readWindow(window).HighContrast)
  assertOverrides(Metro.readWindow window, MetroPalette.dark, true)

[<Fact>]
let ``Metro attach with high contrast on ignores the palette replacements``() =
  let host = createHost(480, 320)
  use _ = host

  host.UpdatePreferences(
    PlatformPreferences(Theme = SystemTheme.Dark, HighContrast = Nullable true)
  )

  let root = CaptureCell.create(fun () -> Container())
  let window = Window(Root = root)
  Metro.attach(window, Colors.darkWith Colors.threeFields)
  window.Attach(host) |> ignore
  pumpFrames(host, 5)

  let theme = Metro.readWindow window
  Assert.True(theme.HighContrast)
  Assert.Equal(MetroPalette.dark, theme.Palette)

[<Fact>]
let ``MetroTheme withChange empty and ValueNone fields keep the theme``() =
  let changed = MetroTheme.withChange(baseTheme, MetroThemeChange.empty)
  Assert.Equal(baseTheme, changed)

  // The palette of the theme is not the built-in palette. A ValueNone Palette
  // field keeps it.
  let customTheme = {
    baseTheme with
        Palette =
          MetroPalette.withOverrides(MetroPalette.dark, Colors.threeFields)
  }

  let same = MetroTheme.withChange(customTheme, MetroThemeChange.empty)
  Assert.Equal(customTheme, same)
  Assert.Equal(Colors.background, same.Palette.Background)

[<Fact>]
let ``MetroTheme withChange Mode selects the dark or the light palette``() =
  let toLight =
    MetroTheme.withChange(
      baseTheme,
      {
        MetroThemeChange.empty with
            Mode = ValueSome MetroMode.Light
      }
    )

  Assert.False(toLight.IsDark)
  Assert.Equal(MetroPalette.light, toLight.Palette)

  let toDark =
    MetroTheme.withChange(
      toLight,
      {
        MetroThemeChange.empty with
            Mode = ValueSome MetroMode.Dark
      }
    )

  Assert.True(toDark.IsDark)
  Assert.Equal(MetroPalette.dark, toDark.Palette)

  // The other values of the theme do not change.
  Assert.Equal(baseTheme.Accent, toDark.Accent)
  Assert.Equal(baseTheme.FontFamily, toDark.FontFamily)
  Assert.Equal(baseTheme.MonoFontFamily, toDark.MonoFontFamily)
  Assert.Equal(baseTheme.TileUnit, toDark.TileUnit)
  Assert.Equal(baseTheme.ReducedMotion, toDark.ReducedMotion)
  Assert.Equal(baseTheme.HighContrast, toDark.HighContrast)
  Assert.Equal(baseTheme.TextScaleFactor, toDark.TextScaleFactor)

[<Fact>]
let ``MetroTheme withChange Accent selects the accent family``() =
  for kind in
    [ MetroAccentKind.Crimson; MetroAccentKind.Teal; MetroAccentKind.Lime ] do
    let changed =
      MetroTheme.withChange(
        baseTheme,
        {
          MetroThemeChange.empty with
              Accent = ValueSome kind
        }
      )

    Assert.Equal(MetroAccent.resolve(kind, ValueNone), changed.Accent)

    // The palette and the other values do not change.
    Assert.Equal(baseTheme.Palette, changed.Palette)
    Assert.Equal(baseTheme.IsDark, changed.IsDark)
    Assert.Equal(baseTheme.FontFamily, changed.FontFamily)

[<Fact>]
let ``MetroTheme withChange Palette replaces only the ValueSome colors``() =
  // Dark theme: the base palette is the dark palette.
  let darkChanged =
    MetroTheme.withChange(
      baseTheme,
      {
        MetroThemeChange.empty with
            Palette = ValueSome Colors.threeFields
      }
    )

  PaletteAssert.matches(
    darkChanged.Palette,
    MetroPalette.dark,
    Colors.threeFields
  )

  // Light theme: the base palette is the light palette.
  let lightTheme = {
    baseTheme with
        IsDark = false
        Palette = MetroPalette.light
  }

  let lightChanged =
    MetroTheme.withChange(
      lightTheme,
      {
        MetroThemeChange.empty with
            Palette = ValueSome Colors.threeFields
      }
    )

  PaletteAssert.matches(
    lightChanged.Palette,
    MetroPalette.light,
    Colors.threeFields
  )

  Assert.False(lightChanged.IsDark)

  // Mode and Palette together: the base palette is the palette of the new mode.
  let both =
    MetroTheme.withChange(
      baseTheme,
      {
        MetroThemeChange.empty with
            Mode = ValueSome MetroMode.Light
            Palette = ValueSome Colors.onlyInfo
      }
    )

  Assert.False(both.IsDark)
  PaletteAssert.matches(both.Palette, MetroPalette.light, Colors.onlyInfo)

[<Fact>]
let ``MetroTheme withChange Palette does not replace the high contrast palette``
  ()
  =
  let highContrastTheme = { baseTheme with HighContrast = true }

  let changed =
    MetroTheme.withChange(
      highContrastTheme,
      {
        MetroThemeChange.empty with
            Palette = ValueSome Colors.threeFields
      }
    )

  Assert.Equal(MetroPalette.dark, changed.Palette)
  Assert.True(changed.HighContrast)

[<Fact>]
let ``MetroTheme withChange Mode System follows the window inside a build``() =
  let mounted = MountedWindow.create(Colors.lightWith Colors.noFields)
  use host = mounted.Host

  // The window is light. The input theme is dark. System mode selects the
  // mode of the window.
  let mutable result = ValueNone

  mounted.Root.DuringBuild(
    host,
    fun () ->
      result <-
        ValueSome(
          MetroTheme.withChange(
            baseTheme,
            {
              MetroThemeChange.empty with
                  Mode = ValueSome MetroMode.System
            }
          )
        )
  )

  result
  |> ValueOption.iter(fun theme ->
    Assert.False(theme.IsDark)
    Assert.Equal(MetroPalette.light, theme.Palette))

  Assert.True(result.IsSome, "The build did not run the action.")

[<Fact>]
let ``Metro scopeWith shows the theme of the change inside and the window theme after``
  ()
  =
  let host = createHost(480, 320)
  use _ = host

  let change = {
    MetroThemeChange.empty with
        Mode = ValueSome MetroMode.Light
        Accent = ValueSome MetroAccentKind.Crimson
        Palette = ValueSome Colors.onlyInfo
  }

  let root = ScopeHost.create change
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 5)

  // The window theme does not change.
  let windowTheme = Metro.readWindow window
  Assert.True(windowTheme.IsDark)
  Assert.Equal(MetroPalette.dark, windowTheme.Palette)
  Assert.Equal(Color.Parse "#0078d4", windowTheme.Accent.Base)

  // The build function of the scope reads the theme of the change.
  root.Scoped
  |> ValueOption.iter(fun theme ->
    Assert.False(theme.IsDark)
    PaletteAssert.matches(theme.Palette, MetroPalette.light, Colors.onlyInfo)
    Assert.Equal(Color.Parse "#a20025", theme.Accent.Base))

  Assert.True(root.Scoped.IsSome, "The scope did not run its build function.")

  // The subtree inside the scope reads the theme of the change.
  let inside = root.Inside.Snapshot
  Assert.False(inside.IsDark)
  PaletteAssert.matches(inside.Palette, MetroPalette.light, Colors.onlyInfo)
  Assert.Equal(Color.Parse "#a20025", inside.Accent.Base)

  // The sibling that follows the scope reads the window theme.
  let after = root.After.Snapshot
  Assert.Equal(windowTheme, after)
  Assert.True(after.IsDark)
  Assert.Equal(MetroPalette.dark, after.Palette)
  Assert.Equal(Color.Parse "#0078d4", after.Accent.Base)

[<Fact>]
let ``Metro scopeWith with one Palette color keeps the mode and the accent of the window``
  ()
  =
  let host = createHost(480, 320)
  use _ = host

  let change = {
    MetroThemeChange.empty with
        Palette = ValueSome Colors.threeFields
  }

  let root = ScopeHost.create change
  let window = Window(Root = root)
  Metro.attach(window, darkConfig)
  window.Attach(host) |> ignore
  pumpFrames(host, 5)

  let inside = root.Inside.Snapshot
  Assert.True(inside.IsDark)
  PaletteAssert.matches(inside.Palette, MetroPalette.dark, Colors.threeFields)
  Assert.Equal(Color.Parse "#0078d4", inside.Accent.Base)

  // The sibling keeps the built-in dark palette.
  Assert.True(root.After.Snapshot.IsDark)
  Assert.Equal(MetroPalette.dark, root.After.Snapshot.Palette)

[<Fact>]
let ``Metro scopeWith empty shows the window theme inside and after``() =
  let host = createHost(480, 320)
  use _ = host

  let root = ScopeHost.create MetroThemeChange.empty
  let window = Window(Root = root)
  Metro.attach(window, Colors.darkWith Colors.threeFields)
  window.Attach(host) |> ignore
  pumpFrames(host, 5)

  let windowTheme = Metro.readWindow window

  // An empty change keeps the window theme, with its replacements.
  let inside = root.Inside.Snapshot
  Assert.Equal(windowTheme.Palette, inside.Palette)
  Assert.Equal(windowTheme.Accent, inside.Accent)
  Assert.Equal(windowTheme.Palette, root.After.Snapshot.Palette)

[<Fact>]
let ``Metro scopeWith with one Palette color keeps the other replacements of the window``
  ()
  =
  let config = Colors.darkWith Colors.threeFields
  let host = createHost(480, 320)
  use _ = host

  // The window replaces Background, Foreground, and Danger. The change
  // replaces Info only. The scope keeps the three replacements of the window.
  let change = {
    MetroThemeChange.empty with
        Palette = ValueSome Colors.onlyInfo
  }

  let root = ScopeHost.create change
  let window = Window(Root = root)
  Metro.attach(window, config)
  window.Attach(host) |> ignore
  pumpFrames(host, 5)

  let inside = root.Inside.Snapshot
  // Each color: the replacement of the change, else the replacement of the
  // window, else the built-in color.
  let expected = {
    Colors.threeFields with
        Info = ValueSome Colors.info
  }

  PaletteAssert.matches(inside.Palette, MetroPalette.dark, expected)
  Assert.Equal(Colors.info, inside.Palette.Info)
