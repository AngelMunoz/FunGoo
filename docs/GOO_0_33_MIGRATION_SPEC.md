# Goo 0.33.0 Migration — Implementation Spec

Status: ready for implementation, phase by phase.
Date: 2026-12-08.
Audience: one fast-tier implementer agent, and one reviewer (the user or the parent session).

## 0. How to use this spec

Work in this loop. Do not change it.

1. The reviewer names one phase, for example "do P1".
2. The implementer does only that phase. Nothing from a later phase.
3. The implementer runs the phase gate and stops.
4. The implementer reports with the report format in §0.1. No commit, no push.
5. The reviewer checks the diff and the gate output. The reviewer then says "next phase", "fix and report again", or "commit this phase".
6. Only then does the next phase start.

Rules for every phase:

- **Never push. Never commit unless the reviewer says so for that phase.** A commit for one phase is not permission for the next.
- Run `dotnet fantomas .` before you report a phase that changes `.fs` or `.fsi` files.
- New `.fs` files need a paired `.fsi` file. Comments go in the `.fsi` file.
- Prefer `ValueOption.map`, `bind`, `iter`, and `defaultValue` over nested `match` on `ValueSome` and `ValueNone`.
- Performance counts. Generated helpers are `[<Extension>] static member inline` and return `this`. No closures, no heap work in generated code.
- If a fact in §2 or §3 looks wrong, stop and report it. Do not guess. The published Goo binary wins over the Goo guide and changelog (§2.3).
- Do not touch the `Goo` or `goo-widgets` submodule pointers until P7 (D13). Do not restore the deleted `Goo/global.json` change in the submodule working tree.
- Keep each phase diff small enough to review in one sitting. If a phase grows past about 15 files, stop and report instead of finishing it.

### 0.1 Report format (use it exactly)

```text
Phase: P<n>
Files changed: <list, one per line>
Gate commands run: <each command, with exit code>
Gate result: <pass/fail, plus the last 10 lines of output if fail>
Deviations from spec: <none, or a list with reasons>
Risks or doubts: <none, or a list>
Ready for review: yes
```

### 0.2 Tool facts on this machine

- This host is Windows ARM64 (verified: `PROCESSOR_ARCHITECTURE` is `ARM64`). P7 runs the `win-arm64` publish on this host.
- Shell is PowerShell. There is no `rg` on PATH. Use `Select-String` (see §5 for the audit script).
- .NET SDK `10.0.404` and `11.0.100` are installed. `dotnet fantomas` works (v8.1.1 via `dotnet tool restore` state).
- NuGet access works. Goo `0.33.0` is published. Goo.Widgets has no release above `0.23.2`.

## 1. Settled decisions (do not re-decide)

| # | Decision |
| --- | --- |
| D1 | Target framework stays `net10.0`. Do not multi-target `net11.0` in this migration. |
| D2 | FunGoo stays, but its job changes: from "make Goo callable from F#" to "make Goo idiomatic from F#". Trees as expressions, callbacks as plain F# functions, `voption` for `Try*` results, grouped fluent setters where values belong together. See §3.4. |
| D3 | `Children.g`, `Setters.g`, and the `Interop.g` Try wrappers stay (generated). `Style.percent` and `Style.topEdge` are deleted (native replacements exist). The `Interop.g` implicit helpers stay for now; a removal decision is a later, separate phase. |
| D4 | Fluent setters only where a real setter exists. Init-only value types (`Grid`, `Transform`, `VirtualItem`, `BoxShadow`, options types) get constructor helpers, never setters. See §2.4. |
| D5 | The Goo guide errors in §2.3 are settled. Use the forms proven there. Do not write `Callback.From`. |
| D6 | Work order: P1, P2, P2b, P3 done. Then the §7 program: W1, W2 family by family, W3, W4, W5, then P7. P6 is cancelled. |
| D7 | Rebuild-count changes in tests are findings, not numbers to edit. Report each one; the reviewer decides. |
| D8 | Superseded by D19 (§7): widgets are dropped from Metro. The wait path is cancelled. |
| D9 | Grouped DSL setters are in, generated, on `Element` only: `Size` (Width, Height), `MinSize` (MinWidth, MinHeight), `MaxSize` (MaxWidth, MaxHeight). No other pairs in this migration. |
| D10 | No new test project and no new permanent core test. Compilation in P1 to P3 and the Metro tests in P4 prove the cell shape in this repo. A permanent test of Goo's own `Callback` rule would test upstream code, so it has no value here. |
| D11 | The generator emits the text hit-test `space` parameter as an optional parameter (`?space`), in both `.g.fs` and `.g.fsi`. The `Interop` Try wrapper signatures keep their old shape. |
| D12 | The `Interop` implicit helpers stay in this migration. P2 counts any compiler warnings about implicit conversions in the FunGoo core build and records the count in its report. A removal proposal is a separate later spec, and only if that count is zero. |
| D13 | Move the `Goo` submodule pointer to `v0.33.0` in P7. The repo does not build from the submodule; it is a source reference, so the move breaks nothing. |
| D14 | `Children.g` re-sets the `Children` property. It never mutates the existing collection. The `seq` form assigns a fresh array (`Seq.toArray`), and the ParamArray form assigns its array; Goo copies a read-only array into its owned list, so no caller list is aliased. Two `.Children(...)` calls on one element replace, they do not append. Verified against the 0.33.0 binary: assign after ctor children gives the new set only, and an assigned writable `ResizeArray` would alias, which is why the fresh array matters. |
| D15 | Nullable lowering: for every generated setter whose parameter is `Nullable<'T>`, the generator emits one member with a struct-optional parameter (`[<Struct>] ?value: 'T`) that assigns `ValueOption.toNullable value`. Call it with a value to set the property, or with no argument to clear it. This replaces both the nullable member and any plain overload: one member per property, the same shape as the widget setters in `FunGoo.Widgets`. Counts at P1: 261 nullable parameters. |
| D16 | Callback lowering: for every generated setter whose parameter is `Callback` or `Callback<'T>`, the generator also emits F# function overloads: `unit -> unit` and `unit -> Task` for `Callback`, and `'T -> unit` and `'T -> Task` for `Callback<'T>`. Each overload builds the `Callback` once, at assignment time. The rule for call sites: a handler used in a rebuild path stays a cached `Callback` value (converted once, as today), not a fresh function passed per build. |
| D17 | Sequence lowering: for every generated setter whose parameter is an array, `IList<'T>`, or `IReadOnlyList<'T>`, the generator also emits a `seq<'T>` overload that assigns a fresh array (the D14 rule). Exception: the `Children` property is excluded from `Setters.g`, because `Children.g` owns that name (D14). |
| D18 | D9 grouped setters take two struct-optional `Length` parameters (the D15 rule) and assign `ValueOption.toNullable` to each property, so each side can be set or cleared on its own. No mount helper is added in this migration: the P4 mount form uses `Func<'C>(fun () -> ...)` as proven in §2.2. |

## 2. Facts the implementer may trust

These were checked on 2026-12-08 against the Goo `v0.33.0` tag, its source, and the published NuGet binary. Do not re-derive them. If the binary disagrees during a phase, stop and report (§0).

### 2.1 Versions

| Item | Current in repo | Target |
| --- | --- | --- |
| Goo package | `0.32.13` | `0.33.0` |
| Goo source | tag `v0.32.13` (7171b9c), pinned by commit `9cae555` | tag `v0.33.0` (1813d864), fetched into the local submodule |
| Goo.Widgets package | `0.23.2` | no `0.33` release exists |
| Target framework | `net10.0` | `net10.0` |

The tree is on `0.32.13` (commit `9cae555`), which is the exact base of the Goo migration guide. Apply the `0.32.13` → `0.33.0` change set in §3 as it stands.

### 2.2 What the probe proved (F#, Goo 0.33.0, zero warnings)

- `override _.Build()` compiles against the new `protected Build`. `this.Props`, `PropsChanged(previous)`, and `Cell.Mount<'Props, 'Cell>(props, "key")` compile.
- `Callback(fun () -> ...)` and `Callback<'T>(fun x -> ...)` compile. An object-expression cell can call `this.Animate(0.0)` and set `AnimatedStyle(Opacity = a)`.
- `Cell.Mount<'Cell>(fun () -> Cell(), "k")` fails. The factory form needs `Func<'Cell>(fun () -> Cell())`. Use that form everywhere a factory is a lambda.
- Native child forms compile: `Container(Children = [| Text("hi") :> Blob |])`, `c.Children <- [| ... |]`, and `c.Add(child)`.
- `Column(Width = Length.Px(320.0), Padding = Edges.Horizontal(12.0))`, `Edges.Only(top = Length.Px(4.0))`, `Length.Percent`, `Scrollbar.Always`, `Transform`, `ContentFit.Contain`, `Color.Hex(0x22c55e)`, `Color.FromVector4`, `TextEntry(Value = "x")`, `TextEntry(null, Callback<string>(...))`, `OnKeyDown = Func<KeyEvent, bool>(fun ev -> ev.Is(Key.S, KeyModifiers.Primary))`, and `Cell.Scope(...)` all compile.
- `let l : Length = 12.0` compiles, so F# applies `op_Implicit` when the target type is annotated.
- These do not exist and each fails to compile: `PanelTransform`, `Key.D0`, `State<'T>`, `AnimateValue`, `KeyBinding`, `Blob.KeyBindings`, `Callback.From`.

### 2.3 Guide and changelog errors (settled)

| Claim | Truth |
| --- | --- |
| Guide (all languages): use `Callback.From(...)` | No such member. Use `Callback(fun () -> ...)` or `Callback(Action(fun () -> ...))`. |
| Changelog: adds `State<'T>.Update`, `Cell.Set<'T>`, `AnimateValue<'T>`, `KeyBinding(key, onPress)` | None exist in the binary. `State`, `AnimateValue`, and `KeyBinding` are gone. |
| Guide: `Cell` is abstract | Only `Cell<'T>` is abstract. Plain `Cell` is open with a default empty `Build`. Mount order still changes. |
| Guide: mixed-unit `Length` math is removed | It compiles and throws `ArgumentException` at run time. Only the §5 search finds it. |

### 2.4 Init-only facts (settled)

- Element and style types have **zero** init-only properties in `0.33.0`: `Element` has 145 real setters, `Style` has 121, and `Container`, `Blob`, `Text`, `TextEntry`, `Button` have only real setters.
- Late assignment works: build `Container()`, then set `Width` and `Children` in later statements.
- Init-only remains on value and options types (328 in the assembly): `Grid`, `Transform`, `VirtualItem`, `BoxShadow`, `ImageDecodeOptions`, and friends. This is by design.
- `Window` has 11 init-only properties (`Root`, `Icon`, `Icons`, `Owner`, `Modal`, `Topmost`, `InitiallyVisible`, `SizeToContent`, `Scenes`, `ForeignParentHandle`, `LayerShell`). Set them at construction.
- Real setters check mutation: they work after construction, but not after Goo freezes the blob. DSL calls run at build time, as today.

## 3. Reference: the 0.33.0 change set

Phases refer to these tables. This section is a lookup, not a work list.

### 3.1 Namespaces and removed parts

- Shipped namespaces: `Goo`, `Goo.Embedding`, `Goo.Audio`, `Goo.Android`, `Goo.Wasm`. Most files open only `Goo`.
- Moved into `Goo`: `Goo.Svg`, `Goo.RichText`, `Goo.Gestures`, `Goo.Images`. Audio moves to `Goo.Audio`. Embedding types move to `Goo.Embedding`.
- Removed: `Goo.SoftwareRenderer` (core has a CPU renderer now), `Goo.Printing`, `Goo.SpellCheck`, `osx-x64` accessibility runtime.

### 3.2 Elements, cells, callbacks

- `Blob : Style` is gone. `Blob` is abstract and closed; `Element : Blob` holds style and interaction; concrete elements are sealed (`Container`, `Row`, `Column`, `Button`, `Text`, `TextEntry`, `TextEditor`, `Image`, `GpuSurface`, `Shape`, `Svg`, `Portal`, `Virtual`).
- Gone: `Spacer()` (use `Flex`), `Sized(...)`, `Each(...)` (use a `for` loop with `Key`), `SetLayoutTrait` family (use `LayoutKey<'T>.Set/Get/TryGet/Clear`), `Window.DragRegion` (use `DragsWindow = true`), `Window.MaximizeButton` (use `MaximizesWindow = true`).
- `VirtualItem.Content.Key` must be empty or equal to `VirtualItem.Key`. A different key throws at run time.
- `Cell<'Props>`: `Build(input)` and `InputChanged(input)` are gone. `Build()` reads `this.Props`. `PropsChanged(previous)` and `ShouldRebuild(previous, next)` replace `InputChanged`. `Build` is `protected` now.
- `Cell.Mount`: key moves last and is optional. Forms: `Mount<'P, 'C>(props, "key")`, `Mount<'C>("key")`, `Mount<'C>(factory, "key")`, with `Func<'C>` for lambda factories.
- `State<'T>` is gone. Local state is a plain mutable field. Shared state uses `Observable` (`Track`, `Set`, `Notify`, `Post`).
- `InvokeInputCallback(...)` is gone. Event props are `Callback` / `Callback<'T>`. Call `.Invoke()` on the callback, or pass it on. A `Callback` rebuilds the cell that declared it. `SkipRebuild()` only when a handler changes no local field. Async faults go to `Cell.OnError`; `OnError(error, source)` plus `Retry()` is the error boundary.
- `AnimateValue(...)` and `*Anim` fields are gone. Use protected `Animate(initial)` plus one `AnimatedStyle` on the element. `anim.Running` becomes `anim.IsRunning`.
- `Context<'T>` takes a default: `Context<'T>(defaultValue)`, `TryRead`, `Clear(window)`, `Scope(value, build, key)`. Use `Window.Current`.

### 3.3 Style, input, window

- `Length.Pixels` → `Length.Px`. Factories: `Px`, `Percent`, `Em`, `Rem`, `Vw`, `Vh`, `Vmin`, `Vmax`, `Auto`, `MinContent`, `MaxContent`, `FitContent(Length.Px(v))`. Mixed-unit `+` and `-` throw at run time.
- `Color` is 4 bytes with `byte` channels. `Color.FromNormalized` → `Color.FromVector4`. New: `Color.Hex`, `Hsl`, `Oklch`, `Lerp`, `WithAlpha`. `Color.TryParse(s, out c)` returns `bool`.
- `FlexStart` and `FlexEnd` → `Start` and `End` on `AlignItems`, `AlignSelf`, `AlignContent`, `JustifyContent`.
- `PanelTransform` → `Transform`. `ImageFit` and `ShapeFit` → `ContentFit`. `BoxShadow` and `TextShadow` take `double` values.
- `Scrollbar` loses `Track` and `Thumb` blobs; `Style` loses `ScrollbarVisibility*`. Use direct `Scrollbar` properties or `Scrollbar.Default`, `Always`, `Gutter`, `Hidden`.
- Core `Theme : Style` replaces the widgets theme: `Window.Theme`, `Window.ThemeMode`, `Theme.Dark`, `Theme.Read()`, `Theme.Scope`, `Element.Class`, `Element.DefaultStyle`. It collides with `Goo.Widgets.Theme`, so old widgets cannot load.
- Vectors: `Svg.Load` and `VectorAsset` are gone. Use `SvgSource.Load` or `Parse`, then `Svg(Source = ..., Fit = ContentFit.Contain)`. `PathBuilder`, `VectorPaint`, `VectorStroke`, `DashPattern` → `Painter`, `Paint`, `Stroke.Solid`, `Stroke.Dashed`, `Shape.Circle()` and friends, `VectorPath.Parse`. `Shape` uses `Fill`, `Stroke`, `CornerRadius`; the old paint property names are hard errors.
- Images: `ImageDecodeLimits` and `*ColorManaged*` → `ImageDecodeOptions` with `ImageSource.Load/LoadAsync/Decode/TryDecode/Crop/Resize/SavePng`. `ExternalImage*` → `GpuSurface` element plus `window.CreateGpuSurfaceSession()`.
- Window: `IconPng` → `Icon` and `Icons` (`ImageSource`). `RequestCapture` and `PollCapture` → `await window.CaptureAsync()`. `Placement.Restore(w, s)` → `w.RestorePlacement(s)`. `CancelFileDialog` is gone; pass a `CancellationToken`. The `GOO_VK_*`, `GOO_FRAME_PROFILE`, `GOO_PROFILE_START` variables are gone; use `Application.Renderer` and DevTools.
- Input: `KeyBinding` and `Blob.KeyBindings` are gone. Use `OnKeyDown` and `OnKeyUp` with `ev.Is(Key.S, KeyModifiers.Primary)`, and return `true` when handled. Core `Button` activates on Enter, KeypadEnter, and Space by itself. `Key.D0` → `Key.Number0`. `KeyModifiers` is flags: `Primary ||| Shift`, `HasShift`, `HasCtrl`, `HasAlt`, `HasSuper`, `HasPrimary`.
- Text: `TextEntry` loses `Controlled`. Null `Value` means uncontrolled (seed with `DefaultValue`); non-null means controlled. `TextEditorController.OnCommand` is `Func<TextCommand, bool>`; `TextCommandEvent` is gone; focus via `ElementHandle.Focus()`; `TextEditor.AcceptsTab` is new. `AccessibilityAttachment` → `Accessibility.Attach(...)`. Text hit-test helpers take `space` as an optional last argument.

### 3.4 The FunGoo DSL rule (from decision D2)

Goo `0.33.0` works from F#, so FunGoo no longer exists to make calls possible. It exists to make calls idiomatic. Keep these forms, in this order of value:

1. `Children.g`: `.Children(seq)` for computed children, `.Children(a, b, ...)` for inline children. Both re-set the `Children` property (D14), are one expression, and return the element.
2. `Setters.g`: one inline fluent setter per real property (§2.4), plus the three grouped setters from D9 in Phase P2b.
3. `Interop.g`: `voption` wrappers for `Try*` methods. F#-only, so Goo will never provide them.
4. Constructor helpers for init-only value types (D4), where a fluent setter cannot exist.

DSL limits: stay thin (Goo names stay visible), stay generated first (no hand drift), stay `inline` (no run-time cost), and run at build time (before a blob freezes).

### 3.5 Impact counts (hand-written `.fs`, generated files excluded)

| Old symbol | Count | Main location |
| --- | --- | --- |
| `Length.Pixels` | 753 | Metro 513, samples 206, tests 34 |
| `Cell.Mount` | 230 | Metro, samples |
| `KeyBinding` | 145 | Metro |
| `AnimateValue` | 59 | Metro, samples |
| `*Anim =` or `*Anim <-` | 54 | Metro |
| `InvokeInputCallback` | 48 | Metro |
| `InputChanged` | 48 | Metro (incl. comments) |
| `Build(input)` forms | 40 | Metro |
| `PanelTransform` | 15 | Metro |
| `ImageFit` / `ShapeFit` | 5 | MetroPrimitives |
| `Color.FromNormalized` | 1 | MetroAccent |

## 4. Phases

Each phase card has the same parts: goal, scope, steps, gate, and reviewer checks. The implementer does the steps and the gate. The reviewer does the checks. A phase is done only when the reviewer says so.

---

### P0 — Widgets path (settled, no work)

Settled as D8: wait for a widgets release that targets Goo `0.33.0`.

Until that release exists, these projects stay untouched: `FunGoo.Widgets`, `FunGoo.Metro`, `tests/FunGoo.Metro.Tests`, `samples/MetroGallery`, `samples/RaznorGoo`. They keep `Goo.Widgets 0.23.2` and `Goo 0.32.13`. Never mix Goo `0.33.0` into them.

To check whether the release exists, read the version list and take the highest version:

```powershell
(Invoke-RestMethod "https://api.nuget.org/v3-flatcontainer/goo.widgets/index.json").versions | Select-Object -Last 3
```

The release is ready when a version there targets Goo `0.33.0`. Its own package metadata states that. When it appears, P6 unlocks P4 and P5.

---

### P1 — Generator decoupling and core bump

**Goal.** FunGoo core (not widgets, not Metro) builds on Goo `0.33.0`, with the generator re-run.

**Scope.** `codegen/Generate.fsx`, `FunGoo/FunGoo.fsproj`, and the generated files `FunGoo/Widgets/Children.g.fs`, `Children.g.fsi`, `Setters.g.fs`, `Setters.g.fsi`, `Interop.g.fs`, `Interop.g.fsi`. Nothing else.

**Steps.**

1. In `codegen/Generate.fsx`, change the Goo NuGet line from `0.32.13` to `0.33.0`. In the children member, re-set the property per D14: the `seq` form assigns `Seq.toArray children`, and the ParamArray form assigns its array. No `Children.Add` loop in generated code.
2. Make the widgets scan optional. Add a clear switch at the top of the script (for example a `widgetsVersion` value that may be empty). When it is empty: do not load any widgets assembly, do not write `FunGoo.Widgets/Widgets.g.*`, and print one line that says the widgets scan was skipped. When it is set, keep the old behavior.
3. Run the script once with the widgets scan off. Fix only generator breakages. Known risks, in order:
   - `open type Goo.Blob` (now line 29): `Blob` lost its static helpers. Remove the line or open the type that now holds them.
   - Setter scan: skip indexer properties (a property named `Item` with index parameters). Extensions for `Element` properties must be usable on the sealed elements.
   - Try scan: the text hit-test methods now have an optional last `space` parameter. Emit it as an optional parameter (`?space`) in the `.g.fs` member and in the `.g.fsi` slot (D11). If the generator cannot emit an optional parameter, stop and report. Do not fall back to a required parameter.
   - Type rendering: new types (`Callback`, `AnimatedStyle`, `Theme`, `GpuSurface`) and `byte` color channels. `fsType` uses full names, so it should hold; the run proves it.
4. In `FunGoo/FunGoo.fsproj`, change only the `Goo` package version to `0.33.0`. Keep `net10.0`. Do not change the `Goo.Widgets` reference in any other project.
5. Re-run the generator so the committed generated files come from the final script.
6. Build the gate. Fix compile errors in the generator or the hand-written core files only. If an error is inside a generated file, fix the generator and re-run; never edit a `.g.fs` file by hand.

**Gate.**

```powershell
dotnet fsi codegen/Generate.fsx
dotnet build FunGoo/FunGoo.fsproj -c Release -p:TreatWarningsAsErrors=true
```

Both must pass with zero warnings. The generator output must show the widgets scan was skipped.

**Reviewer checks.**

- Diff touches only the scope files.
- Generated diff: removed setters match the removed API in §3. Any other removal is a bug until the implementer explains it.
- No `.g.fs` file was hand-edited (ask the implementer to confirm the generator re-run was clean and idempotent: a second run gives no new diff).

---

### P1b — DSL lowering in the generator

**Goal.** The generated setters speak F# types, per D15 to D17. This phase is part of P1 for commit purposes: it lands in the same commit as P1 if the reviewer has not committed P1 yet.

**Scope.** `codegen/Generate.fsx` and the regenerated `FunGoo/Widgets/Setters.g.fs` and `Setters.g.fsi`. Nothing else.

**Steps.**

1. Nullable lowering (D15): for each setter with a `Nullable<'T>` parameter, emit one member with a struct-optional parameter named after the property (for example `[<Struct>] ?top: Goo.Length`) that assigns `ValueOption.toNullable top`. Emit no nullable member and no plain member for that property.
2. Callback lowering (D16): beside each setter with a `Callback` parameter, emit two members that take `unit -> unit` and `unit -> Task`. Beside each `Callback<'T>` setter, emit two members that take `'T -> unit` and `'T -> Task`. Each builds the callback in the body, once.
3. Sequence lowering (D17): beside each setter with an array, `IList<'T>`, or `IReadOnlyList<'T>` parameter, emit a member that takes `seq<'T>` and assigns a fresh array. Exclude the `Children` property from the setter scan: `Children.g` owns it, and the two modules must not both offer `Children` members for one element type.
4. Re-run the generator, then `dotnet fantomas .`, and revert formatting outside the scope files.

**Gate.**

```powershell
dotnet fsi codegen/Generate.fsx
dotnet build FunGoo/FunGoo.fsproj -c Release -p:TreatWarningsAsErrors=true
```

**Reviewer checks.** In the generated `.fsi`: `Style.Top` is one member with `[<Struct>] ?top: Goo.Length` and no nullable or plain twin, beside the callback one for `Element.OnClick`, and a `seq` overload beside `Style.BoxShadows`. The generated `.fs` bodies show `ValueOption.toNullable`, one `Callback(...)` construction, and a fresh array. No `Children` member remains in `Setters.g`.

---

### P2 — Core surface cleanup

**Goal.** The hand-written core matches the DSL rule in §3.4.

**Scope.** `FunGoo/Style.fs`, `FunGoo/Style.fsi`, and `README.md` examples for FunGoo core only.

**Steps.**

1. Delete `Style.percent` (use native `Length.Percent`) and `Style.topEdge` (use `Edges.Only`). Update the `Style.fsi` comments: they describe an old Goo version. Fix core call sites of the two helpers.
2. Check the regenerated files render the DSL forms: `.Children(seq)`, `.Children(a, b)`, fluent setters, and `voption` Try wrappers all exist for the new surface. If a form is missing, it is a generator fix in P1 style: change the generator, re-run, and report it as a deviation.
3. In the gate build output, count warnings about implicit conversions and record the count in the report (D12). The implicit helpers stay either way in this migration.
4. Update the FunGoo core README example to the proven forms: `Callback(fun () -> ...)`, `Length.Px`, `.Children(...)`. Do not use `Callback.From`.

**Gate.**

```powershell
dotnet build FunGoo/FunGoo.fsproj -c Release -p:TreatWarningsAsErrors=true
```

**Reviewer checks.** The two helpers are gone and no call site remains (run the §5 audit, first pattern set, scoped to `FunGoo/`).

### P2b — Grouped DSL setters

**Goal.** Add the three grouped fluent setters from D9, generated, next to the one-to-one setters.

**Steps.**

1. In `codegen/Generate.fsx`, generate these members on `Element` only: `Size(this, width, height)` sets `Width` and `Height`; `MinSize(this, minWidth, minHeight)` sets `MinWidth` and `MinHeight`; `MaxSize(this, maxWidth, maxHeight)` sets `MaxWidth` and `MaxHeight`. Both parameters are struct-optional `Length` values (D18), assigned with `ValueOption.toNullable`. Each member is `inline` and returns `this`.
2. Re-run the generator. The three members appear in `Setters.g.fs` and `Setters.g.fsi`, and nowhere by hand.
3. Do not add other pairs. Do not add them to `Style` or to widget types in this phase.

**Gate.** Same build as P2, plus a search shows each of the three names exists only in the generated files and the generator.

**Reviewer checks.** The three members set each property once and return `this`. No hand-written duplicate exists.

---

### P3 — FunGoo.Mvu

**Goal.** `FunGoo.Mvu` and `samples/MvuSpike` build and behave on `0.33.0`.

**Scope.** `FunGoo.Mvu/*.fs`, `FunGoo.Mvu/*.fsi`, `FunGoo.Mvu/FunGoo.Mvu.fsproj` (Goo version only), `samples/MvuSpike/*.fs` and its project Goo version.

**Steps.**

1. Bump the Goo package to `0.33.0` in both projects.
2. Build. `MvuCell` uses plain `Cell` with `override Build()`, so expect few errors. Fix what appears.
3. Check dispatch behavior by reading the code, then by one test or sample run: a dispatch from inside a callback rebuilds the cell once, and disposal still stops the Elmish loop. If rebuild now happens twice (old manual rebuild plus new `Callback` rule), remove the manual one and report it under D7.

**Gate.**

```powershell
dotnet build FunGoo.Mvu/FunGoo.Mvu.fsproj -c Release -p:TreatWarningsAsErrors=true
dotnet build samples/MvuSpike/MvuSpike.fsproj -c Release
```

**Reviewer checks.** No public `.fsi` surface change unless the report explains it. The dispatch and disposal behavior is stated in the report with evidence (test name or run output).

---

### P4 — FunGoo.Metro (replaced by §7 W1 to W5; kept for the rename groups)

**Goal.** Metro builds and its tests pass on `0.33.0`.

**Scope.** `FunGoo.Metro/*.fs`, `*.fsi`, its project file, and `tests/FunGoo.Metro.Tests/*`. Split the work into P4a to P4e. Report after each sub-phase; do not merge two sub-phases into one report.

**Start condition.** Replaced by §7. The rename, cell-shape, callback, keyboard, and motion groups below are the per-file instructions inside W1 to W4. Read them with the family row in §7.2.

**P4a — Scripted renames.** `Length.Pixels` → `Length.Px` in Metro and its tests. `PanelTransform` → `Transform`. `ImageFit` and `ShapeFit` → `ContentFit`. `Color.FromNormalized(...)` → `Color.FromVector4(...)` (one site, in `MetroAccent.fs`; the argument shape changes, so check it by hand). `FlexStart`/`FlexEnd` → `Start`/`End`. `Key.D0` to `Key.D9` → `Key.Number0` to `Key.Number9`. Gate: build; fix fallout only.

**P4b — Cell shape and mount order.** Per control file: `Build(input)` → `Build()` that reads `this.Props`; `InputChanged(input)` → `PropsChanged(previous)` that reads the new value from `this.Props`. Mounts: old `(key, props, factory)` order → `(props, factory, "key")`, and `Mount<'P, 'C>(key, props)` → `Mount<'P, 'C>(props, "key")`. Lambda factories become `Func<'C>(fun () -> ...)`. Gate: build after each file or small file group.

**P4c — Callbacks.** Replace each `this.InvokeInputCallback(callback, value)` with a direct call on the `Callback` value. Where a props record field is a plain `Action` or `Action<'T>`, change the field type to `Callback` or `Callback<'T>` at the control boundary (in the `.fsi` first, per repo rules). Delete manual rebuilds that existed only for the old rule. Gate: build, then run the Metro tests. Report every rebuild-count change under D7.

**P4d — Keyboard and text.** Delete Enter and Space `KeyBinding`s on `Button`s (core now handles them). Convert every other `KeyBinding` to an `OnKeyDown` handler that returns `true` when handled. Keep each handler body as small as the old binding. For `TextEntry`: delete `Controlled`; controlled uses keep a non-null `Value`, uncontrolled uses take `DefaultValue`. Gate: build and Metro tests.

**P4e — Motion and theme.** `cell.AnimateValue(x)` → the protected `Animate(x)` form; `*Anim` assignments → one `AnimatedStyle` value per element; `Running` → `IsRunning`. Replace `Goo.Widgets.Theme.Read()` in `MetroTheme.fs` with core `Theme.Read()` (and `Theme.Scope` where a scope is set). Gate: build, Metro tests, and the render check in P7 step 3 for one motion control (for example FlipView or Pivot).

**Gate (each sub-phase).**

```powershell
dotnet build FunGoo.Metro/FunGoo.Metro.fsproj -c Release -p:TreatWarningsAsErrors=true
```

P4c onward also runs `dotnet test tests/FunGoo.Metro.Tests/FunGoo.Metro.Tests.fsproj -c Release`.

**Reviewer checks.** Diff stays inside Metro and its tests. Each sub-phase report lists the files and any behavior change. Spot-check one cell conversion and one keyboard conversion against §3.2 and §3.3 by reading the code.

---

### P5 — Samples

**Goal.** Samples build on `0.33.0`.

**Scope and order.**

1. `samples/MvuSpike`: done in P3. Skip here.
2. `samples/MetroGallery`: after P4. Apply the same groups as P4a to P4e to its own cells (its gallery mounts pages with the old order, for example `Cell.Mount<Cell>("input-page", ...)`). Bump its Goo and widgets versions (the widgets bump is P6 step 2).
3. `samples/RaznorGoo`: after P6. It opens `Goo.Widgets.*` and `FunGoo.Widgets` in most files.

**Gate.**

```powershell
dotnet build samples/MetroGallery/MetroGallery.fsproj -c Release
dotnet build samples/RaznorGoo/RaznorGoo.fsproj -c Release
```

**Reviewer checks.** No sample uses a §3.1 removed namespace. One gallery page mounts and one RaznorGoo widget list builds, per the report.

---

### P6 — Widgets (cancelled by §7; FunGoo.Widgets stays on 0.32.13)

**Goal.** `FunGoo.Widgets` regenerates and builds on the new widgets release.

**Start condition.** A `Goo.Widgets` package that targets Goo `0.33.0` is on NuGet. If it is not, this phase does not start. The implementer does not build widgets from source and does not use the `feat/remove-themes` branch.

**Steps.**

1. Record the widgets release version in the report.
2. Set `widgetsVersion` in `codegen/Generate.fsx` to that version, bump `Goo.Widgets` in `FunGoo.Widgets/FunGoo.Widgets.fsproj`, `FunGoo.Metro/FunGoo.Metro.fsproj`, and the tests and samples that use it, and bump `Goo` to `0.33.0` in the same projects if P4 has not done it.
3. Re-run the generator. Expect a large generated diff in `FunGoo.Widgets/Widgets.g.*` from type renames such as `PanelTransform` → `Transform` and `ImageFit` → `ContentFit`. The generator derives names, so a clean large diff is normal.
4. Re-check the hand-written `FunGoo.Widgets/Virtual.fs` against the release. Keep it unless the release changed `VirtualItems`. Check every `VirtualItem` use for the §3.2 key rule.
5. Build and fix fallout in the widget bindings only.

**Gate.**

```powershell
dotnet fsi codegen/Generate.fsx
dotnet build FunGoo.Widgets/FunGoo.Widgets.fsproj -c Release -p:TreatWarningsAsErrors=true
```

**Reviewer checks.** The widgets version is a published release (ask for the NuGet version string in the report). The generated diff comes from a generator run, not hand edits.

---

### P7 — Platform verification, changelog, docs

**Goal.** Prove the whole migration, then write it down for users.

**Steps.**

1. Full build with warnings as errors:

```powershell
dotnet build FunGoo.slnx -c Release -p:TreatWarningsAsErrors=true
dotnet test tests/FunGoo.Metro.Tests/FunGoo.Metro.Tests.fsproj -c Release
```

2. Run the §5 audit over the whole repo. Every hit in a migrated project must be gone or explained in the report.
3. Render check: render the MetroGallery scenes with the Goo render tool before and after (the Metro plan in `docs/METRO_PLAN.md` names the scenes) and attach or name the frames in the report. Exercise one sample by hand or by check: button keyboard activation (Enter and Space), text entry focus, scroll, resize, and one forced run of the software renderer through `Application.Renderer`.
4. ARM64 check: publish MetroGallery for `win-arm64` and list the native files in the output. Goo `0.33.0` ships Windows ARM64 payloads (`SDL3.dll`, `goo-harfbuzz.dll`, `goo-harfbuzz-gpu.dll`), and the output must hold the ARM64 builds of those files. This host is ARM64 (§0.2), so run the published sample on this host and report that it started.

```powershell
dotnet publish samples/MetroGallery/MetroGallery.fsproj -c Release -r win-arm64
```

5. Changelog: add entries under `[Unreleased]` in `CHANGELOG.md`, one bullet per user area, each with a bold area prefix such as `**Core:**` or `**Metro:**`, and mark breaks with `**Breaking:**`. List the D3 deletions there. Follow the style rules in `AGENTS.md`.
6. README: update the FunGoo and FunGoo.Widgets examples to `0.33.0` forms if P2 did not finish them.
7. Move the `Goo` submodule pointer to tag `v0.33.0` (D13). Leave the `goo-widgets` submodule where it is. Do not restore the deleted `Goo/global.json` working-tree change. If the checkout conflicts with that change, stop and report it.
8. Update this spec: mark each done phase done and record the widgets version used.

**Gate.** Steps 1 and 2 pass. Steps 3 and 4 produce named evidence in the report.

**Reviewer checks.** The changelog says what a user sees, not file names. The ARM64 evidence names the actual files seen in the publish output.

## 7. Drop-widgets program for Metro (supersedes D8, P4 start condition, and P6)

Settled 2026-12-09 by the user: dropping the widgets dependency is baggage removal, not a rewrite. This section is the authority for Metro from here on. P4 as written above is replaced by W2 to W5 below. P6 is cancelled. P5 RaznorGoo keeps its widgets dependency and stays out of this program; FunGoo.Widgets stays at Goo 0.32.13 until its own later decision.

### 7.1 Decisions

| # | Decision |
| --- | --- |
| D19 | FunGoo.Metro drops Goo.Widgets and FunGoo.Widgets. It builds on Goo 0.33.0 core only. The reference removal is the last step (W5), after the last widget use is gone. |
| D20 | Behavior parity is defined by the Metro tests as they pass on the 0.32.13 base today, plus the widget contracts in §7.2. A behavior the tests do not cover and §7.2 does not name is not preserved by accident; if the implementer finds one, it goes in the report. |
| D21 | Icons: Metro gets its own icon module in FunGoo.Metro. Icon path data is taken from the goo-widgets source in this repo (same ecosystem), with the source named in the file header. Only names used by Metro and MetroGallery are vendored. |
| D22 | Roving focus: Metro gets one internal helper with the widget contract (id list, active id, one TabStop, arrow/Home/End handling, RTL flag). It is Metro-internal, in the .fsi as an internal type. It is written from the contract in §7.2, not copied line by line. |
| D23 | The theme bridge to widgets dies: `toWidgetTheme`, `ThemeScope`, and `inheritedWidget` reads are deleted in W1. Metro scope keeps only `MetroThemeContext` and core `Theme.Read()` for direction. |
| D24 | Each W phase keeps the project building and its tests passing at every step. A control family is replaced in one phase, in its own files, with the tests for that family as the gate. No phase touches two families. |

### 7.2 Hard facts (checked 2026-12-09)

Sources: Metro files in this repo, widget sources in `goo-widgets/src` (0.23.2), Goo 0.33.0 source, and the Metro test files. Line counts are source file sizes.

| Family (Metro file) | Widget provides (contract to preserve) | Metro already owns | Core 0.33.0 replacement | Size signal |
| --- | --- | --- | --- | --- |
| Icons (16 files open `Goo.Widgets.Icons`; 9 of them icons-only) | `MaterialIcons.Create(name, size)` returns an icon Blob by dynamic name. 24 call sites in Metro, 3 literal names, the rest by variable. | The choice of icon per control. | Own module (D21) over `SvgSource.Parse` and `Svg`. | One new file plus call-site renames. |
| Theme bridge (`MetroTheme.fs:169,422,569`) | Widget `Theme.Read()`, `ThemeScope`, `PlatformTextScaleFactor` inheritance for widget children. | `MetroTheme`, its palette, and `MetroThemeContext` scope. | Delete the bridge (D23). Direction comes from core `Theme.Read()`. | Deletion only. |
| TextField (`MetroInputs.fs:55`) | One text entry with focus ring, password, read-only, error and label relationships, commit on Enter or blur. Widget source 599 lines, most of it entry plumbing that core now has. | Label, error text, layout, and the controlled value contract. | Core `TextEntry` (`Value`/`DefaultValue`, `OnChange`, `OnSubmit`) inside Metro chrome. | Small. |
| TabBar (`MetroTabView.fs:179`) | Strip with one TabStop, roving focus (`focusedId`), select-on-focus or on-activation, pinned and closable tabs, selected indicator, overflow. | Item mapping, icon injection through `ConfigureItem`, select/close/add events, the panel. | Row of core `Button`s plus the D22 roving helper and a Metro indicator. | Medium. |
| Breadcrumb (`MetroBreadcrumbBar.fs:136`) | Roving focus path bar; hidden middle segments collapse into an overflow menu. | Segment data and selection event. | Row of `Button`s, D22 helper, `Portal` for the overflow menu. | Medium. |
| Menu (`MetroMenus.fs:299,392`) | Anchored and context menus with roving focus, submenus, type-ahead search, initial focus. Widget source 562 lines. | Item model, events, Metro styling through hooks. | `Portal` plus a Metro list with the D22 helper; submenus as nested portals. | Medium to high. |
| RatingControl (`MetroNumberRating.fs:169`) | Pointer preview, pointer and keyboard commit, read-only keeps focus. 250 lines. | Star rendering and value events. | Row of `Button`s with pointer move preview and arrow keys. | Small to medium. |
| NumberInput (`MetroNumberRating.fs:71`) | Culture-aware numeric editor, stepping by keyboard and pointer, scrub drag, range accessibility. 470 lines. | Value contract, formatting at the Metro boundary, step events. | Core `TextEntry` plus step `Button`s; stepping rules in Metro. Scrub drag only if a test names it. | Medium. |
| Slider (`MetroInputs.fs`, `Slider` mount) | Pointer-drag track with capture, keyboard increments, preview then commit, range accessibility. 546 lines. | Value contract and track styling. | Metro track `Container` with `OnPointerDrag`, step keys, D22-style single focus. | Medium. |
| Calendar and DatePicker (`MetroCalendar.fs:246,444`) | Six-week grid, roving date focus, month navigation, disabled dates, host-owned selection. 693 lines. | Date math, selected date, events, day cell styling. | Grid of `Button`s, D22 helper with a date id per cell, month buttons. | Medium. |
| ComboBox (`MetroComboBox.fs:195`) | Anchored popup with a text entry, virtual options, commit and cancel keyboard paths, focus scope in the popup. 900 lines. | Item model, search text contract, selection events, styling. | `Portal` plus core `TextEntry` plus the W4 list (below) in its simple form, or a plain list under the virtual limit in §7.3. | High. |
| ListView (`MetroListView.fs:327`) | Virtualized rows (`VirtualRows`, 772 lines), controlled multi-selection, one keyboard-active item independent of selection, sections, reveal, position-in-set accessibility. Built on a retained source. | Row mapping, sections computation, row factories, selection events, row styling. | Core `Virtual` with a Metro `VirtualState` (fixed row height), Metro selection set, D22 active-item rule. `VirtualItem.Content.Key` rule from §3.2 applies. | High. The hardest family. |
| TreeView (`MetroTreeView.fs:443`) | Flattened visible rows, expansion state, controlled selection with reveal, roving focus, virtualization. 1022 lines, the largest widget. | Tree data, expansion at the Metro boundary (check per file), row styling, events. | Core `Virtual` over a flattened row list owned by Metro, D22 helper. | High. |
| GridView tiles (`MetroCollections.fs:310`) | `VirtualItems` fixed-extent tiles. 416 lines. | Tile content and selection events. | Core `Virtual` with a fixed-extent Metro `VirtualState`, or the ListView state from W4 with a tile placer. | Medium to high. |
| RovingFocus (widget internal, 104 lines) | Id list, active id, one TabStop for the active item, arrow/Home/End moves, RTL, focus-on-move callback. | Nothing; every family above needs it. | D22: one Metro-internal helper with this contract. | One small file. |

Core facts that make this a drop, not a rewrite:

- Core `Virtual` retains one `VirtualState` per element, and the state places items in `Realize`. Fixed-height rows and fixed tiles are the two placers Metro needs.
- Core `Button` activates on Enter, KeypadEnter, and Space. Core `TextEntry` covers value, password, read-only, submit, and change. Core `Portal` covers anchored popups. None of this existed as core when Metro chose widgets.
- There is no roving-focus helper in core 0.33.0. That is the one shared piece Metro must write (D22, about 100 lines of contract).

Test facts: the Metro test suite is the parity gate. Family test files: `CalendarTests` (139 lines), `ComboBoxTests` (93), `ListViewTests` (226), `NumberRatingTests` (149), `TreeViewMotionTests` (81), plus shared behavior in `ControlsTests`, `NavigationControlsTests`, `SelectionControlsTests`, `DialogsAndMenusTests`, `NavigationAndOverlaysTests`, and `CollectionsTests`. Tests call the public Metro API only, so a family replacement that keeps the Metro props and events keeps its tests.

### 7.3 Phases

Do W1 first. Then W2 families in any order the reviewer names, one per dispatch. W3 and W4 in order. W5 last.

**W1 — Icons, theme bridge, project prep.** Add the Metro icon module (D21): inventory icon names used by FunGoo.Metro and samples/MetroGallery, vendor those paths, and rename `MaterialIcons.Create` call sites in Metro to the local module. Delete the widget theme bridge (D23): `toWidgetTheme`, `ThemeScope`, `inheritedWidget`. Replace the two `Goo.Widgets.Theme.Read()` reads (`MetroTheme.fs:569`, `MetroSplitView.fs:450`) with the Metro context and core direction. Bump the Goo package in FunGoo.Metro and the Metro tests to 0.33.0. Apply the P4a scripted renames and the P4b cell-shape and mount changes only where a file is already touched in this phase; files with widget mounts keep their old mounts until their W phase. Gate: the Metro project builds; tests that do not touch a mounted widget family pass. Report which tests still fail and name the widget family each belongs to. Those failures are the expected remainder, listed, not hidden.

**W2 — Single-control families, one per dispatch.** In this order unless the reviewer names another: TextField, RatingControl, TabBar, Breadcrumb, Calendar with DatePicker, NumberInput, Slider, Menu. Each dispatch: replace the widget mount in that family's files with the core replacement from §7.2, add the D22 roving helper in the first dispatch that needs it (TabBar or Breadcrumb, whichever comes first), and keep the Metro props, events, and .fsi surface stable. Gate per dispatch: the family test file passes, plus the full Metro test suite shows no new failure beyond the W1 remainder list.

**W3 — ComboBox.** Replace the widget with `Portal`, core `TextEntry`, and a plain list. If the item count in tests or samples exceeds 200 items, use the W4 list state instead and say so in the report. Gate: `ComboBoxTests` passes, plus one manual check named in the report: open, type to filter, Enter commits, Escape cancels.

**W4 — Virtualized families.** ListView first, then TreeView, then GridView tiles. Build one Metro `VirtualState` for fixed-height rows and reuse it: ListView uses it as it is, TreeView flattens its rows into it, GridView adds a tile placer beside it. Preserve: controlled selection, keyboard-active item separate from selection, sections (ListView), expansion and reveal (TreeView), and the `VirtualItem` key rule. Gate per family: its test file passes (`ListViewTests`, `TreeViewMotionTests`, `CollectionsTests`), no new failures elsewhere.

**W5 — Reference removal and close-out.** Remove the `Goo.Widgets` and `FunGoo.Widgets` references from FunGoo.Metro, the Metro tests, and samples/MetroGallery. Bump MetroGallery to Goo 0.33.0 and apply the P5 sample changes. Run the §5 audit: zero `Goo.Widgets` hits in FunGoo.Metro and samples/MetroGallery. Gate: full solution build and the full Metro test suite pass. Then P7 runs as written (render checks, ARM64, submodule move, changelog). FunGoo.Widgets and samples/RaznorGoo are untouched by W5 and stay on 0.32.13; their fate is a separate later decision, stated here so nobody has to ask.

### 7.4 Risks specific to this program

| Risk | Where | Rule |
| --- | --- | --- |
| Behavior hidden in a widget that no test covers | W2 to W4 | Name it in the report when found (D20). The reviewer decides if it is preserved. |
| Keyboard focus regressions (roving, TabStop, reveal) | W2, W4 | The D22 helper is written once and reused; each family gate names one keyboard check. |
| Scroll and virtualization drift (anchor, pixel rounding) | W4 | Core `Virtual` retains scroll anchors; the family tests plus one render check in P7 are the proof. |
| Double theme work: Metro chrome styled twice during transition | W1, W2 | The bridge dies in W1, before any family is replaced, so no control reads two themes. |

### 7.5 W2 hard facts (checked 2026-12-09, after the W1+S1 commit `75f883a`)

Baseline at `75f883a`: Metro Release build clean; tests 184 passed / 27 failed. The 27: ListView family 11, TreeView 4, Calendar+DatePicker 2, NumberInput+Rating 2, TextField+Slider inputs 2 (ControlsTests), TabBar 1 (RtlTests), Menu 1, ComboBox 1, GridView 1, ListBox 1 (mounts MetroListView), Disclosure 1 (PrimitivesAndLayoutTests). Each W2 dispatch removes its family from this list and adds no failure.

Widget entry points per W2 family (mount or value-widget site, Metro file):

| Family | Site | Widget form | Gate test file |
| --- | --- | --- | --- |
| TextField | `MetroInputs.fs:55` (`TextField(...)` then `.Build()` at :97) | value widget | `ControlsTests` |
| RatingControl | `MetroNumberRating.fs:167` `Cell.Mount<RatingControlInput, RatingControl>` | mounted cell | `NumberRatingTests` |
| TabBar | `MetroTabView.fs:183` `Cell.Mount<TabBarInput, TabBar>` | mounted cell | `NavigationControlsTests`, `RtlTests` |
| Breadcrumb | `MetroBreadcrumbBar.fs:140` `Cell.Mount<BreadcrumbInput, Breadcrumb>` | mounted cell | `NavigationControlsTests` |
| Calendar+DatePicker | `MetroCalendar.fs:241` and `:432` | mounted cells | `CalendarTests` |
| NumberInput | `MetroNumberRating.fs:69` `Cell.Mount<NumberInputInput, NumberInput>` | mounted cell | `NumberRatingTests` |
| Slider | `MetroInputs.fs:564` `Cell.Mount<SliderInput, Slider>` | mounted cell | `ControlsTests` |
| Menu | `MetroMenus.fs:290` and `:388` `Cell.Mount<MenuInput, Menu>` | mounted cell | `DialogsAndMenusTests` |
| Expander (Disclosure) | `MetroPrimitives.fs:217` (`Disclosure(...)` then `.Build()` at :237) | value widget | `PrimitivesAndLayoutTests` |
| Checkbox and RadioButton | `MetroInputs.fs:656` and `:736` (`Checkbox(...)`, `RadioButton(...)` value widgets) | value widgets | `ControlsTests` (shared with TextField and Slider) |

Found during the TextField dispatch (2026-12-09): the spec missed the Checkbox and RadioButton value widgets in `MetroInputs.fs`. They block the `ControlsTests` inputs test together with Slider, so they form one extra W2 dispatch of their own, before Slider.

Notes: TextField and Slider share `MetroInputs.fs`; one dispatch touches only its own family region in that file. The D22 roving helper lands in the first dispatch that needs it (TabBar). Widget contracts come from the `goo-widgets/src` sources in this repo, not from the 0.23.2 binary. Core replacement shapes are the §7.2 rows. MetroGallery still names widget icon paths through `MetroIcons`; family work does not touch samples.

### 7.6 Remaining virtual-list hard facts (checked 2026-12-10, after GridView)

Baseline after GridView: Metro Release build clean; tests 201 passed / 10 failed. All 10 failures are ListPicker (4) and LongListSelector (6). `MetroVirtualState` now has both shapes: `MetroRows` with `MetroFixedRowsState` and `MetroVirtual.element` for fixed-height rows (used by ListView and TreeView), and `MetroTiles` with `MetroFixedTilesState` and `MetroVirtual.tiles` for fixed tiles (used by GridView). Do not write a third virtual state.

| Family | Widget use left | Replacement shape | Gate tests |
| --- | --- | --- | --- |
| ListPicker | `MetroListPicker.fs:406`: `VirtualLists.Rows<OverlayOptionRow>(rows.Rows, overlayRowPx, rows.Key, rows.Builder, false, Nullable(), null)`, where `overlayRowPx` is 40 px. Only widget use in the file (`open Goo.Widgets.Data`). | `MetroVirtual.element` with a `MetroRows` snapshot: same rows, same 40 px row height, `rows.Key`, `rows.Builder`. Keep the overlay portal, sheet, trigger label update, and allocation behavior. | `ListPickerFixTests` 4 tests |
| LongListSelector | `MetroLongListSelector.fs:869`: `VirtualLists.Rows<MetroLongListRow>(rows, rowHeight, ctx.RowKey, ctx.RowBuilder, false, Nullable(), null)`, where `rowHeight` is the resolved, text-scaled row height. Only widget use in the file (`open Goo.Widgets.Data`). | `MetroVirtual.element` with a `MetroRows` snapshot: same rows, same row height, `ctx.RowKey`, `ctx.RowBuilder`. Keep `list.Handle <- state.ScrollHandle`, the PendingJump `ScrollToItem` flow, visibility swap while the jump grid is open, and the jump grid itself. | `LongListSelectorFixTests` 2, `SelectionControlsTests` 1, `MetroAnimationTests` 3 (long-list entry, jump grid open, instant jump grid) |

After these two families, no `Goo.Widgets` use should remain in FunGoo.Metro source. W5 then removes the package and project references and runs close-out.

### 7.7 W5 hard facts (checked 2026-12-10, after LongListSelector)

After LongListSelector: Metro Release build clean; tests 211 passed / 0 failed. No `Goo.Widgets` code use remains in `FunGoo.Metro` `.fs` or `.fsi`. The text `Goo.Widgets` still appears in comments and one icon error string; W5 must reword those hits if the section 5 audit must read zero.

References to remove or change:

| Project | Current lines | W5 change |
| --- | --- | --- |
| `FunGoo.Metro/FunGoo.Metro.fsproj` | `ProjectReference ..\FunGoo.Widgets\FunGoo.Widgets.fsproj` (:128); `PackageReference Goo.Widgets 0.23.2` (:133) | Remove both. Keep `Goo 0.33.0`. |
| `tests/FunGoo.Metro.Tests/FunGoo.Metro.Tests.fsproj` | `ProjectReference FunGoo.Widgets` (:43); `PackageReference Goo.Widgets 0.23.2` (:55) | Remove both. Keep `Goo 0.33.0`. Tests name no `Goo.Widgets` type. |
| `samples/MetroGallery/MetroGallery.fsproj` | `ProjectReference FunGoo.Widgets` (:25); `Goo 0.32.13` (:31); `Goo.Widgets 0.23.2` (:32) | Remove the widget project and package references; move `Goo` to `0.33.0`. |

MetroGallery source still opens `Goo.Widgets.Data` in `CollectionsPage.fs:5`, `Goo.Widgets.Navigation` in `DialogsPage.fs:5` and `NavigatePage.fs:5`, and `Goo.Widgets.Inputs` in `InputPage.fs:7`. Check each open: if it is stale, delete it; if a page still calls a widget type, move that call to the Metro control that replaced the family. Do not change `FunGoo.Widgets`, `samples/RaznorGoo`, or the widget library itself. W5 gates: Metro build clean, Metro tests 211/211, MetroGallery Release build clean, and full solution build. Then stop for the user review before P7.

### 7.8 MetroGallery Goo 0.33 hard facts (checked 2026-12-10, during W5)

W5 removed the Gallery references and stale opens. `dotnet build samples/MetroGallery/MetroGallery.fsproj -c Release` then fails with 100 errors, all stale Goo 0.32 and pre-W Metro forms. No error names a widget namespace. Error counts by file: InputPage.fs 61, TypePage.fs 13, StaggerDemo.fs 11, ContinuumDemo.fs 9, HubPage.fs 6. The forms to migrate, by the compiler messages:

| Old form | New form | Notes |
| --- | --- | --- |
| `Length.Pixels x` | `Length.Px x` | Many sites across all pages. `Length.Percent` stays. |
| `AlignItems.FlexStart`, `JustifyContent.FlexStart` style cases | The 0.33 enum cases (`Start`) | Compiler names the missing cases. |
| `this.AnimateValue(...)`, `TranslateAnim`, other removed `*Anim` reads | `this.Animate(...)` with an `AnimateValue`, per the core P3 pattern in FunGoo.Mvu | Read `FunGoo.Mvu/MvuCell.fs` and the Goo 0.33 cell source before editing. |
| `Cell.Mount(key, props, factoryFn)` and `Cell.Mount(props, Func<Cell>(fun () -> c), key)` old orders | `Cell.Mount(props, factory = (fun () -> ...), key = ...)` named form | Same rule as the Metro cells. A bare positional lambda is not the fix. |
| `Action<Metro...Event>` handler fields and `Action<Metro...Event>(fun ...)` wrappers in Gallery page cells | Plain F# function types | Metro event types are Metro's own; no Goo boundary needs a delegate in the Gallery. |
| Gallery reads of removed widget/theme helpers | Metro theme reads (`Metro.read()`, `Theme.Read()` direction) | Match the W1 theme-bridge removal. |

Gate: `dotnet build samples/MetroGallery/MetroGallery.fsproj -c Release` clean, then `dotnet build FunGoo.slnx -c Release`. RaznorGoo (13 errors: deleted `Style.percent`, `Style.topEdge`, `lengthFromFloat`) is out of this program by section 7 line 426; if the solution build still fails only there, report it as the stop point for user review instead of editing RaznorGoo.

## 8. Code style rules for Metro (user review, 2026-12-09)

These rules bind all Metro code, old and new. "The codebase was already like that" is not a reason to keep a violation. Counts are from FunGoo.Metro `.fs` and `.fsi` files on 2026-12-09.

| # | Rule |
| --- | --- |
| D25 | Build Goo elements and styles with constructor named arguments or with the DSL fluent setters (`FunGoo.Setters`). No bind-then-assign ladders on a Goo element or style in Build or view code (no `let node = Text(...)` followed by `node.Color <- ...` lines). Exceptions: a conditional assignment that neither form can express, and assignments to Metro-owned state (fields, records, handles). Each exception stays in the report. Count at decision time: 646 element-assignment lines, most of them state, the element ladders among them are the target. |
| D26 | F# function types in Metro signatures and internal APIs. A `Raise` member takes `'T -> unit`, not `Action<'T>`. `Action` and `Func` appear only where a Goo API type demands one, and the conversion happens at that one boundary. Never write `Func<'T>(fun () -> ...)` where a plain `(fun () -> ...)` or a let-bound F# function is passed, and never `Callback(Action(fun () -> ...))`: write `Callback(fun () -> ...)`. Counts: 115 `Func<...>(fun` wrappers, 347 `Action<` mentions, 4 `Callback(Action`. |
| D27 | No redundant upcast. Where the return annotation, the member signature, or the expected type already gives `Blob` or `Element`, write no `:> Blob`. Keep a cast only where the build proves it is needed, and name it in the report. Count: 77 `:> Blob` lines. |
| D28 | Visibility lives in the signature file. No `private` on modules, types, values, or members in a `.fs` file that has a paired `.fsi`. Where no `.fsi` exists, `private` stays. Counts: 21 `module private`, 10 `let private`, 1 `member private`. |
| D29 | Phase S1 applies these rules to all of FunGoo.Metro, not only to files the migration touched. The Metro tests keep their current style; only Metro source is in scope. |
| D30 | The S1 gate is the W1c baseline: Metro Release build clean with warnings as errors, and tests at 184 passed with the same 27 widget-family failures. Any new failure stops the phase. Behavior must not change: this is a form-only sweep. If a conversion would change behavior (a delegate identity a caller compares, a `Callback` owner captured at a different point), keep the old form at that site and list it in the report with the reason. |

### S1 — Style sweep (runs on top of the uncommitted W1 change)

Scope: `FunGoo.Metro/*.fs`, `FunGoo.Metro/*.fsi`, and `FunGoo.Metro/Controls/*.fs`, `*.fsi` where they exist. Steps, in order:

1. Delegate forms (D26): replace `Func<'T>(fun ...)` wrappers and `Callback(Action(...))` forms; change `Action<'T>` and `Func<...>` parameters in Metro-internal signatures to F# function types, converting once where a Goo boundary needs the delegate. `Raise`-style members first, then props and helpers.
2. Construction form (D25): turn element and style bind-then-assign ladders into constructor named arguments or one DSL chain. Keep statement order semantics: a ladder that reads a value it just set stays a ladder and goes in the report.
3. Casts (D27): remove `:> Blob` and sibling upcasts the build does not need.
4. Visibility (D28): remove `private` annotations where a paired `.fsi` exists.

Gate: `dotnet build FunGoo.Metro/FunGoo.Metro.fsproj -c Release -p:TreatWarningsAsErrors=true` clean, and `dotnet test tests/FunGoo.Metro.Tests/FunGoo.Metro.Tests.fsproj -c Release` at the D30 baseline. Report the before and after counts for the four patterns in §8, every kept exception with its reason (D30), and any public signature change the sweep forced. No commit: the user reviews W1 and S1 together.

Status (2026-12-09): implemented, uncommitted, gate at baseline. Made by the parent session after the user stopped the implementer. Kept exceptions and counts are in the session report.

## 5. Audit script (PowerShell, run before and after P4)

There is no `rg` on this machine. Save nothing; run this in the repo root.

```powershell
$files = Get-ChildItem FunGoo, FunGoo.Widgets, FunGoo.Mvu, FunGoo.Metro, samples, tests -Recurse -Include *.fs, *.fsi, *.fsproj -File |
  Where-Object { $_.FullName -notmatch '\\bin\\|\\obj\\|\.g\.fs' }
$old = 'Goo\.SoftwareRenderer|Goo\.Svg|Goo\.RichText|Goo\.Gestures|Goo\.Images|State\[|InvokeInputCallback|InputChanged|KeyBindings?|AnimateValue|OpacityAnim|TranslateAnim|ScaleAnim|BackgroundColorAnim|BorderColorAnim|ColorAnim|Length\.Pixels|PanelTransform|ImageFit|ShapeFit|VectorAsset|PathBuilder|DashPattern|\bSpacer\b|\bSized\b|ScrollbarVisibility|RequestCapture|PollCapture|Placement\.Restore|CancelFileDialog|FromNormalized|AccessibilityAttachment|TextCommandEvent|PrimaryShift|Key\.D[0-9]|Controlled\s*=|Callback\.From'
$files | Select-String -Pattern $old | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
# Mixed-unit length math compiles but throws at run time. Search it apart:
$files | Select-String -Pattern 'Length\.(Px|Percent|Em|Rem|Vw|Vh)\([^)]*\)\s*[-+]' | ForEach-Object { "$($_.Path):$($_.LineNumber): $($_.Line.Trim())" }
```

## 6. Risks the implementer must watch

| Risk | Where | What to do |
| --- | --- | --- |
| Widgets release not on NuGet yet | P4, P5, P6 | Do not start a gated phase. Check with the P0 command and wait. Never mix Goo versions in one build. |
| Mixed-unit length math throws at run time | All phases | Run the second §5 search. No build error will show it. |
| `VirtualItem.Content.Key` mismatch throws at run time | P6 | Check each `VirtualItem` use by reading code. |
| Double rebuilds under the new `Callback` rule | P3, P4c | Delete manual rebuilds from the old rule. Report count changes (D7). |
| Guide or changelog errors beyond §2.3 | All phases | Trust the binary. Stop and report the conflict. |
| Setter set after a blob freezes throws | P2, P2b, P4 | Keep DSL and setter calls at build time, before the blob returns to Goo. |
| Grouped setter names drift from Goo names | P2b | Use only the D9 names: `Size`, `MinSize`, `MaxSize`. Add no other pair in this migration. |


