---
name: goo-fsharp
description: Author F# applications on the Goo 0.34.0 retained GUI framework through the FunGoo bindings. Covers the Cell/Build/Blob model, the shape of a view file with plain functions and a create function that returns an object expression, abstract cell types for public behavior, who rebuilds after an owned delegate, the self slot and Animate for an object expression, data-only props records with callbacks as parameters, closure state, State<T>/Cell.Observe for shared state, env capabilities with an Application.Post marshaller, the composition-root skeleton, mount identity and keys, and the F#/Goo interop friction families. Use whenever you write, review, or debug F# code that opens Goo or FunGoo, makes a Cell or View, overrides Build, mounts a child Cell, chooses between an object expression and a class, or constructs a Window — also when the user says Goo, FunGoo, Cell, View, Blob, mount, rebuild, State<T>, Dispatch, or Goo window.
compatibility: Requires the .NET 10 SDK and a project referencing Goo 0.34.0. Goo is written in G# and compiled to ordinary .NET IL; F# consumes it directly. FunGoo supplies thin generated bindings.
---

# Goo from F#

Goo is a retained GUI tree with a React-style reconciler, rendered on Vulkan, laid out with
flexbox. F# code declares trees; Goo diffs, lays out, and renders them. This skill holds the
programming model and the application architecture for Goo 0.34.0. `FunGoo.Widgets` and
`samples/RaznorGoo` remain outside the solution until Goo.Widgets supports Goo 0.34.0.
Worked applications live in `samples/MetroGallery` and `samples/MvuSpike`.

## Mental model

- A stateful component is a `Cell`; a stateless one is a `View`. `Build()` returns a `Blob`
  tree (`Container`, `Text`, `Button`, `Shape`). `Build` runs only when the Cell is dirty —
  not every frame.
- Blobs are declarations. Goo diffs them against retained nodes, then discards them. A fresh
  tree per `Build` is the design, so declaring the tree allocates by design. Extra passes,
  closure churn, and per-row formatting are not part of that budget.
- The reconciler reuses a retained node when the kind and the key match. Unkeyed children
  match by sibling index. Never mix keyed and unkeyed siblings under one parent.
- The owner rule: after an owned UI delegate runs, Goo rebuilds the cell that owns it. The
  owner is the cell whose `Build` created the Blob that carries the delegate. `Cell.Dispatch`
  and `DispatchAsync` give an upward callback to the mounting owner. See "Who rebuilds after
  an owned delegate".
- `Rebuild()` marks one cell dirty. It throws when called during `Build`. A second call does
  nothing while the cell is dirty.
- One process-wide UI thread. Tracked async delegates resume on the window's
  `SynchronizationContext`. Background code returns through `Application.Post`, or through
  `Cell.Post` inside a cell.
- Layout is CSS flexbox as style properties: `FlexDirection`, `Gap`, `FlexGrow`, `Padding`,
  `Overflow`. There are no constraint objects. `Style` is a declaration sink whose mutable
  properties freeze after `Build`. Set a base style with `Element.Style`; `Style.BasedOn` and
  `Theme.BasedOn` derive styles and are order-independent. Transition durations use
  `TimeSpan`: `TransitionDuration` and `TransitionDelay`.

## The shape of a view file

A stateful cell is not a class. It is a module of plain functions and one `create` function
that returns an object expression. The parameters of `create` are the inputs of the cell,
and its closure holds the state, mutable included. A test calls each plain function with no
cell and no window. A stateless component subclasses Goo's `View` and overrides `Build()`; it
has no retained fields. This section describes a stateful `Cell`.

A file has four parts, in this order:

1. **Data.** The state record (one mutable field per concern) and one DU for the events.
2. **The contract, when outside code drives the state of the cell.** An abstract cell type:
   it inherits `Cell`, declares the members, and holds no logic and no state. This case is
   rare, but it exists: a shell that the composition root navigates, a page that the root
   starts, a cell that a headless check reads.
3. **Plain functions.** One transition function for the events, the view pieces, and the
   page. Each view piece takes its callback as a parameter.
4. **`create`, last.** It returns an object expression. Each member calls one plain function.

```fsharp
module App.Views.Search

open Goo
open FunGoo.Children

// 1. Data.
type SearchResult = { Id: string; Title: string }
type SearchState = { mutable Query: string; mutable Results: SearchResult array }

type SearchEvent =
    | QueryChanged of string
    | Cleared

// 2. The contract. Outside code calls `Start`.
[<AbstractClass>]
type SearchCell() =
    inherit Cell()
    abstract Start: unit -> unit

// 3. Plain functions. A test calls each one with no cell and no window.
let apply (env: #IProvideSearch, state: SearchState, event: SearchEvent) =
    match event with
    | QueryChanged query ->
        state.Query <- query
        state.Results <- env.Search.Find query
    | Cleared ->
        state.Query <- ""
        state.Results <- Array.empty

let resultRow (result: SearchResult) : Blob =
    Text(Key = $"result-{result.Id}", Content = result.Title)

let page (state: SearchState, onEvent: SearchEvent -> unit) : Blob =
    let rows = state.Results |> Array.map resultRow

    Container(FlexDirection = FlexDirection.Column, Gap = 8)
        .Children
            [|
                Text(Content = state.Query) :> Blob

                // A Blob of this cell. The owner rule rebuilds the cell after the click.
                Button(OnClick = (fun () -> onEvent Cleared))
                    .Children(Text(Content = "Clear")) :> Blob

                yield! rows
            |]

// 4. `create` is last. The closure holds the state.
let create env : SearchCell =
    let state = { Query = ""; Results = Array.empty }

    // Created once.
    let onEvent (event: SearchEvent) = apply (env, state, event)

    { new SearchCell() with
        override this.Start() =
            state.Results <- env.Search.Find state.Query
            this.Rebuild()

        override _.Build() : Blob = page (state, onEvent) }
```

`IProvideSearch` is a capability (see "Services"). The mixed child list needs the array form
with `:> Blob` and `yield!`, because F# does not permit `yield!` in an argument list.

Why not a class: a class moves the logic into `let` bindings and `override` bodies that no
test reaches without the cell, and it starts with `as this`, because only a class gives
`this` to a `let` binding. "The cell inside its own callbacks" gives the same reach inside
an object expression. Do not write a named class that holds logic or state. An object
expression behaves like the type that it expresses, thus a G# base type also takes one, for
example `{ new EmbeddedWindowHost() with override _.RequestFrame() = () ... }`.

**Typed input.** A plain cell owns all its state. A typed cell receives an immutable data
snapshot from its parent and rebuilds when `EqualityComparer<'TInput>.Default` reports the
snapshot changed. This choice is independent of the shape of the file:

```fsharp
type LogPageInput = { Log: LogKind; Commits: Commit[] }   // data only

let logCell () : Cell<LogPageInput> =
    { new Cell<LogPageInput>() with
        override this.Build() : Blob = page this.Props
        override _.PropsChanged(previous: LogPageInput) = ... }
```

`Build()` takes no input: it reads `this.Props`. `PropsChanged(previous)` replaces the
old `InputChanged`: it runs after a new snapshot arrives and reads the new value from
`this.Props`. Mount with the props first, then the factory, then the key:

```fsharp
Cell.Mount<LogPageInput, Cell<LogPageInput>>(
    input, factory = logCell, key = "page-log")
```

Rules:

- Keep the props a data-only record so that comparison is cheap and precise. `Build` does
  no I/O, blocks nothing, calls no `Rebuild`.
- An annotated `Blob` return upcasts a `Container`; inside child lists a derived Blob needs
  no cast at member calls.
- The form of `Cell.Mount` without a factory needs a class that F# can construct. Use the
  factory form.
- An abstract cell type is necessary in two cases only: outside code drives the state of
  the cell through members (including calling a `RebuildCell()` forwarding member for
  `protected Rebuild()`), or code outside an override body (a closure, self slot, or
  post-construction setup) needs a forwarding member for a protected `Cell` method such as
  `Rebuild()` or `Animate(...)`. An object expression cannot declare a member of its own
  (FS0767), thus those forwarding members need the named type.

## Who rebuilds after an owned delegate

Goo rebuilds one cell after an owned UI delegate runs: the cell that owns the delegate.
Goo records ownership when a cell builds the Blob that carries the delegate, not when the
function is written. A plain F# function is the delegate. Owned UI delegates include
`OnClick`, `OnClickAsync`, `OnChange`, `OnSubmit`, `OnPointer*`, `OnWheel`, `OnFocus`,
`OnKeyDown`/`OnKeyUp`, gestures, and `DropTarget`; `Cell.After`, `Cell.Every`, and
`Cell.Post` also rebuild the cell. A `View` has no instance state to mutate.

| The delegate is ... | Goo rebuilds | Your cell calls `Rebuild()` |
| --- | --- | --- |
| on a Blob that your `Build` creates (`Button`, `Container`) | your cell | no |
| on a Blob that a different cell creates: a render function that you pass to a library cell and that the cell calls inside its `Build`; a Blob of a typed cell of yours | that cell | yes, unless it invokes your callback through `Dispatch` |
| a timer of your cell (`Cell.After`, `Cell.Every`) or `Cell.Post` | your cell | no |
| an upward `Props` callback invoked by a `Cell<'TProps>` child through `this.Dispatch` or `this.DispatchAsync` | the mounting owner, usually the parent | no |
| absent: the composition root or a service handler wrote state | no cell | yes, unless `State<'T>` or an observed model rebuilds the readers |

A state change with no rebuild is a stale screen. When the row is not clear, call `Rebuild()`
on your cell: the call does nothing when the owner rule already marked the cell dirty. The
second row causes most defects, because the delegate is written in the host and owned by
the cell that builds the Blob. Two rules remove the cause.

A typed cell of yours that receives a host handler invokes it through `this.Dispatch` for
`Action` and `Action<'T>` callbacks, or `this.DispatchAsync` for `Func<Task>` and
`Func<'T, Task>` callbacks. `Dispatch` runs the callback under the mounting owner's callback
scope, so plain host fields auto-rebuild and async faults reach the host's `OnError`. It is
`protected`: a cell that accepts a host function exposes a member that calls it, as Metro
control cells do:

```fsharp
type PivotCell() =
    inherit Cell<PivotInput>()

    // `callback` is an F# function; Dispatch accepts Action/Action<'T>.
    member this.Raise(callback: string -> unit, value: string) =
        this.Dispatch(callback, value)
```

`Dispatch` also accepts a `Props` callback field in the typed-props pattern:
`this.Dispatch(this.Props.OnSelect, value)`. A direct call to the host function skips the
mounting owner's rebuild scope. By default, a
delegate that you write in a render function is owned by the cell that builds its Blob for
the life of that cell. When it changes the state of your cell, rebuild your cell through the
self slot (next section) or give the owning cell a `Dispatch` member.

## The cell inside its own callbacks

`this` exists only in a member of the object expression. Three needs reach the cell from
outside `Build`; each has a form that keeps the object expression.

**A plain function needs the cell.** Give the function the cell as a parameter. Because
`Cell.Rebuild()` is `protected` in Goo 0.34, the abstract cell type exposes a forwarding
member (`member this.RebuildCell() = this.Rebuild()`). The function stays plain, and the
object expression stays non-recursive:

```fsharp
let reload (cell: LandingCell, state: LandingState, items: Project array) =
    loaded (state, items)
    cell.RebuildCell()
// Inside the object expression. `this` is the self identifier of Build.
override this.Build() : Blob =
    let onEvent = function
        | Refresh -> reload (this, state, env.Projects.List())
        | NewProject -> Navigation.go(env.Navigator, "/projects/new")

    page(palette, state, onEvent)
```

**A callback made before the cell exists needs the cell.** Some callbacks are made before
the object expression exists. Keep a slot for the cell, expose `RebuildCell()` on an
abstract cell type (since `Rebuild()` is `protected`), and fill the slot after the object
expression. `Build` runs after `create` returns, thus the slot is set in time:

```fsharp
[<AbstractClass>]
type ZoomCell() =
    inherit Cell()
    member this.RebuildCell() = this.Rebuild()

let create (state: ZoomState) : ZoomCell =
    let mutable self: ZoomCell voption = ValueNone

    // Created once, before the object expression exists.
    let onEvent (event: ZoomEvent) =
        applyEvent (state, event)
        self |> ValueOption.iter(fun cell -> cell.RebuildCell())

    let cell =
        { new ZoomCell() with
            override _.Build() : Blob = zoomPage (state, onEvent) }

    self <- ValueSome cell
    cell
```

Do not bind an object expression with `let rec`: it compiles with warning FS0040. When the
cell has a start member that the composition root calls, install the rebuild function there
instead, as the `Landing` view of the Migrondi UI does.

**An animation value needs the cell.** `Animate` is a protected member of the cell. Goo
ties the animation to that cell, and one `AnimatedStyle` on the element carries the
animated values. Create the value after the object expression exists, through a
forwarding member of the abstract cell type:

```fsharp
[<AbstractClass>]
type FadeCell() =
    inherit Cell()

    member this.AnimateOpacity(initial: float) : Anim<float> =
        this.Animate(initial, ignore, floatConverter)

let create () : FadeCell =
    let mutable opacity = Unchecked.defaultof<Anim<float>>

    let cell =
        { new FadeCell() with
            override _.Build() : Blob =
                Container(Animated = AnimatedStyle(Opacity = opacity))
                    .Children(Text(Content = "Fade")) }

    // The cell exists now: Goo ties the animation to it.
    opacity <- cell.AnimateOpacity(1.0)
    cell
```

`floatConverter` is a `MotionConverter<float>`; each Metro cell family defines its
own, as in `FunGoo.Metro/MetroOverlays.fs`.

## Data in records, behavior in parameters

The central rule. Props, input, and shared-state records carry data only — never functions.
A function field poisons record equality: two closures are never equal, so a typed-input
Cell with a callback field rebuilds on every parent build.

| Placement           | Shape                                                               | Why                                                                          |
| ------------------- | ------------------------------------------------------------------- | ---------------------------------------------------------------------------- |
| Inline build helper | `let inline clickable (id, child, [<InlineIfLambda>] onClick)`      | Erases into the caller. No closure, no delegate.                             |
| View function       | `let commitCard (p: CardProps, onEvent: CardEvent -> unit) : Blob`  | Tupled, two parameters. The callback value comes from the closure of `create`. |
| `create` parameter  | `let create (onEvent: CardEvent -> unit) : Cell = ...`              | One value for the life of the cell: stable delegate identity for free.       |

Events travel as one DU over one callback. One channel beats a delegate zoo: extensible,
no arity churn, pattern-matched handlers.

```fsharp
type CardEvent = Opened of Commit | ReplyToggled of Commit | MenuOpened of Commit

[<Struct; NoComparison>]
type CardProps = { Commit: Commit; ViewerId: string; Busy: bool }
```

- Arguments are tupled by default: `let f (a: A, b: B) = ...`. Curry only when a call site
  partially applies the function (`lines |> List.map (pad 5)`). Three parameters or fewer,
  `env` counted. Past three, move all data parameters into one record that carries the name
  of the operation (`ship` takes `ShipArgs`); `env` stays outside the record, first.
- Callbacks are F# functions and parameters, not record fields and not explicit delegate wrappers.
  An `inline` helper takes each callback as one `[<InlineIfLambda>]` parameter, so the
  compiler splices the body of the caller into it.
- Do not fix a data-only record by adding a callback field, even when a style guide defaults
  callbacks into record fields.
- Small short-lived props go `[<Struct; NoComparison>]`. Keep generated equality on props
  records; drop it (`NoEquality`) only on records that are never compared.

## State ladder

| Tier | State kind                        | Lives in                                        | Refresh                                   |
| ---- | --------------------------------- | ----------------------------------------------- | ----------------------------------------- |
| 1    | Ephemeral UI (open, hover, draft) | `let mutable` in the closure of `create`        | Owner rule. Write nothing.                |
| 2    | Page state, one owner             | A state record in the closure of `create`       | Owner rule.                               |
| 3    | Shared domain state               | `State<'T>` or an observed model at the root    | Reads subscribe; writes rebuild readers.  |
| 4    | Configuration                     | Validated settings capability in `env`          | Read-only.                                |

- Local mutable state is fine: a cell holds state by design, and an object expression holds
  it in the closure. State never lives in the Blob tree, which is discarded after each diff.
- Use `State<'T>`, `Cell.Observe`, or `Cell.ObserveCollection` for state shared across cells.
  A read during `Build` subscribes that `Cell`, `View`, or `Cell.Scope`; a change rebuilds
  only the readers. `State<'T>.Post` and observed model notifications marshal to the UI
  thread. Writes to state during `Build` throw.
- A plain store record has no subscription. The writer must rebuild every _other_ cell that
  reads the changed slice. The owner rule covers the handler's own cell (see "Who rebuilds
  after an owned delegate").
- Cross-cell refresh flows through callback parameters injected at the composition root:
  `let bottomBar = BottomBar.create (env, player, fun () -> playlist.RebuildCell())`.
  `Rebuild()` is protected in Goo 0.34, so outside code calls a forwarding member of the
  abstract cell type. Cells never hold sibling references. Rebuild the smallest subtree:
  one mounted Cell per refresh region.

## Shared state

Use `State<'T>` for a standalone reactive value:

```fsharp
let playlist = State<Playlist>({ Songs = [||]; Selected = ValueNone })
// In Build: let current = playlist.Value    (subscribes this cell)
// In a handler: playlist.Value <- { playlist.Value with Songs = loaded }
```

- `State<'T>` has `Value`, `Set`, `Update`, `Notify`, and `Post`. Write on the UI thread;
  call `Post(fun () -> ...)` from a background thread.
- Bind an existing model with `Cell.Observe(vm)` (`INotifyPropertyChanged`) and an existing
  collection with `Cell.ObserveCollection(items)` (`INotifyCollectionChanged`). Read them in
  `Build`.
- A plain store record still works: one immutable value per concern, in one mutable field
  per concern, data only. Write by replacing, never by mutating inside the value. It has no
  subscription, so the writer rebuilds each reader cell.
- All background wiring lives in the composition root subscription block, in one order:
  marshal, write, rebuild. With `State<'T>`, the write rebuilds the readers:
  `env.PostUI.Post(fun () -> playlist.Value <- ...)`. With a plain store, add the target
  `RebuildCell()` after the write.

## Services: env capabilities plus PostUI

Dependencies travel as capabilities, so that a function names what it uses and a test builds
only that:

- One **worker interface** holds the operations. One **accessor interface** named
  `IProvideX` exposes the worker as one property. Each function takes `env` first. A
  function that uses one capability annotates it
  (`env: #IProvideSearch`). A function that uses several leaves `env` unannotated, and
  inference collects the union of the capabilities that its callees name. A test env is an
  object expression with only the capabilities that the call tree names. Validated settings
  are one more capability.
- The production env is one object expression over one **bundle interface**. An object
  expression has the type of its first interface, thus a value that implements several
  capabilities one by one fails a constraint on two of them.

```fsharp
type ISearch =
    abstract Find: query: string -> SearchResult array
type IProvideSearch =
    abstract Search: ISearch
type IPostUI =
    abstract Post: (unit -> unit) -> unit
type IProvidePostUI =
    abstract PostUI: IPostUI
type IAppEnv =
    inherit IProvideSearch
    inherit IProvidePostUI
```

One Goo addition. The Window is not a service; the marshaller is. It is an interface and a
`create` function, like each other service. Goo 0.34 removed the public `Window.Current`:
read `Host` on a `Cell`, or pass the `Window` explicitly. `Application.Post` queues on the UI
thread and needs no window slot:

```fsharp
type IUiMarshaller =
    inherit IPostUI

module UiMarshaller =
    let create () : IUiMarshaller =
        let post(action: unit -> unit) =
            Application.Post(fun () -> action()) |> ignore

        { new IUiMarshaller with
            member _.Post(action: unit -> unit) = post action }
```

- Every service event and every background task returns through `env.PostUI.Post`.
  `Application.Post` is the app's single UI-thread seam. No capability exposes a `Window`, a
  `Cell`, or a `Blob`.
- A factory returns one interface. A tuple of `worker * looseFunction` leaks half the
  service's surface out of its contract: fold the function in as a member.
- A service that raises events on foreign threads takes the marshaller at creation and
  delivers its handlers on the UI thread. `Subscribe(handlers)` is a member of the worker
  interface; the handlers record is an argument carrier wired once at the composition root.

## Composition root

Every app reads the same, in this order:

1. `Application.Configure(name, version, identifier)`.
2. Build the services and the marshaller (`UiMarshaller.create ()`).
3. Parse settings; stop the app on error. Build `env` (capabilities, including `IPostUI`).
4. Build the shared state.
5. Create the cells: `create (env, state, callbacks)` — `env` first.
6. Build the root view Cell; mount children with stable keys.
7. Create `Window(Title = ..., Root = root)`.
8. Subscribe to service events: handler → `PostUI.Post` → shared-state write. A `State<'T>`
   write rebuilds its readers; a plain store write needs the target `RebuildCell()`.
9. `Application.Run(window)`.

The window is built last because `Root` is init-only. `Application.Post` needs no window
slot.

## Mounting and keys

- Mount a child Cell by factory and key, in that order:
  `Cell.Mount<Cell>(factory = playlistFactory, key = "playlist")`. For a typed cell the
  props come first: `Cell.Mount<LogPageInput, Cell<LogPageInput>>(input, factory = logCell, key = "page-log")`.
- Identity is the declared type plus the sibling key. A changed key unmounts and remounts.
- Dynamic lists need stable keys: `Key = $"song-{song.Id}"`. Index keys break on reorder.
- Create the factory once, beside the cell it builds: `let playlistFactory = fun () -> playlist` at
  the composition root, then the mount above inside the parent `Build`. A factory written
  inside the parent `Build` allocates a fresh closure every rebuild.

## The interop boundary

F# friction families and their FunGoo answers:

| Friction | Rule |
| --- | --- |
| Child collections | Use the `.Children(...)` ParamArray extension (`FunGoo.Children`); it assigns a fresh `Children` array. Never hand-convert an F# list to `IList<Blob>`. |
| Callbacks and factories | Write the F# function. F# converts it to `Action`, `Action<'T>`, `Func<Task>`, or `Func<'T, bool>` at the typed Goo parameter. Use `Action(...)` or `Func<...>(...)` only when inference cannot convert: an untyped lambda parameter, a conditional with `null`, or a delegate in a record field. Event properties take the function directly. |
| `op_Implicit` (int → `Length`, `Length` → `Edges`, string → `Color`) | F# applies no implicit conversions in every position. Use named factories `Length.Px`, `Length.Percent`, `Color.Rgb`, and `Color.Hex`; Goo 0.34 adds `Edges(12.0, 16.0)` and other double pixel constructors. |
| Nullable value fields and arguments | Pass by name: `Padding = Nullable 20.`. In fluent form, the generated `FunGoo.Setters` members take struct-optional parameters: call with a value to set the property, or with no argument to clear it. |
| `TryParse` helpers | Use the F# tuple form: `let ok, value = Color.TryParse(text)` (also `Length.TryParse` and `VectorPath.TryParse`). `FunGoo.Interop.tryParseColor`, `tryParseColorSpan`, `tryParseLength`, `tryParseLengthSpan`, `tryParseVectorPath`, `tryParseVectorPathSpan`, and `tryParseVectorPathWithSize` return `'T voption`. `Interop.tryParse` is the Color string alias. |
| Durations and transitions | Use `TimeSpan`: `Cell.After`, `Cell.Every`, `Style.TransitionDuration`, `Style.TransitionDelay`, `Anim<'T>.Seek`, `Motion.Tween`, `Motion.Delay`, `Window.After`, `Window.Every`. `TransitionMs` and `TransitionDelayMs` are gone. |
| Reusable styles | Set `Element.Style` to a `Style` value. Derive with `Style(BasedOn = baseStyle)` or `Theme.BasedOn`; `Style.BasedOn` is order-independent. Goo also exposes control-specific style properties on the owning elements. |
| Shaders | Use `Shader` and `ShaderData`; `Element.Shader` and `Style.Shader` take a `Shader`. Goo embeds project `.slang` files. |
| Virtual lists | Use `FunGoo.VirtualList.list` (fixed extent) or `listVariable` (variable extent); `listWithAxis` and `listVariableWithAxis` set another axis. Each accepts F# functions and returns a `Blob`. |
| Window events | Explicit accessors: `window.add_FocusChanged handler`, `window.remove_FocusChanged handler`. |
| Mutable class setters | Fluent `FunGoo.Setters` extensions. |

Pass-through, no wrapper needed: constructors with named properties, CLR enums, `Color`
factories, `Cell`, `Application.Run`. In the FunGoo repo, extend the generator `codegen/Generate.fsx`,
never the generated files.

## Domain modeling and performance

- Domain types import nothing from Goo. Model routes and transitions as pure functions:
  a `Route` DU plus a total `guard` function, unit-tested with no window. Props records
  translate domain to view: keep them small, `[<Struct>]` when they are short-lived carriers.
- `voption` on the F# side. `Nullable` only at the Goo boundary.
- Bulk data: arrays with stable string keys. No `seq` materialized per build.
- Per-row builders: one pass, `inline` + `[<InlineIfLambda>]`, cached delegates, no
  formatting pipeline when the domain already holds the string.
- Budget is the measurement: `GC.GetAllocatedBytesForCurrentThread()` around one `Build`,
  asserted under a byte ceiling. Hold app cells to that discipline.
- `Build()` runs without a window for plain Blobs, so views test headless. A downcast
  (`:?>`) to read children of a returned Blob belongs in tests only, and a failed check
  fails with a message, not with a printed flag. To exercise mounted cell lifecycle,
  virtual scrolling, or owned delegates headless, mount the cell in an
  `EmbeddedWindowHost`.
- A check reads the state of a cell through the members of its abstract cell type, or
  through a state record that the check holds. Do not read the retained tree through
  reflection.

## Checklist for review

List each of these in the diff:

- A named class that holds logic or state (`let`, `as this`, a constructor with
  parameters), or an abstract cell type with no member that outside code drives and no
  forwarding member. A record and an interface are correct forms.
- A callback that changes the state of a cell and does not rebuild it: a callback of a
  render function that you pass to a library cell, or a delegate on a Blob of a typed cell
  of yours, that does not go through `Dispatch` or the self slot.
- A typed cell that invokes a host callback without `Dispatch` or `DispatchAsync`.
- A `Rebuild()` in an owned UI delegate or after a `State<'T>` write. The owner rule or
  the subscription already rebuilds.
- A function field in a data-only props, input, or shared-state record.
- A curried function with no partial-application call site, or an `Action` or `Func`
  wrapper that the compiler does not require.
- A handler created inside `Build` when it can sit in the closure of `create`.
- I/O inside `Build`, or a tree read, write, or `Rebuild()` on a background thread without
  `Application.Post`, `Cell.Post`, or `State<'T>.Post`.
- Keyed and unkeyed children mixed under one parent, or an F# list hand-converted for
  `Children`.
- A formatting pipeline per row in a builder.
- A cell holding a sibling cell instead of an injected callback.

Each item: fix it, or state why it stays.

## Verify

In the target project:

1. `dotnet build` — the shapes above must compile as written.
2. Call each `Build()` headless and assert on the returned Blob tree, or mount it in a
   headless `EmbeddedWindowHost` as in `tests/FunGoo.Metro.Tests`.
3. Measure one `Build()` per cell with `GC.GetAllocatedBytesForCurrentThread()` in a Release
   build, and record the number next to the cell.
4. Check the form: `grep -rn "as this" <src> <samples>` returns no hit, and each
   `inherit Cell` is an abstract cell type: abstract members and forwarding members only.
