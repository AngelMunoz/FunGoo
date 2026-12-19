namespace FunGoo.Mvu

open System
open Elmish
open Goo

type MvuCell<'init, 'model, 'msg>
  (
    [<InlineIfLambda>] post: (unit -> unit) -> bool,
    stop: 'msg,
    program: Program<'init, 'model, 'msg, Blob>,
    initArg: 'init
  ) as this =
  inherit Cell()

  let mutable session: ('model * Dispatch<'msg>) voption = ValueNone

  do
    program
    |> Program.withSetState(fun model dispatch ->
      session <- ValueSome(model, dispatch)
      this.RebuildCell())
    |> Program.runWithDispatch
      (fun dispatch msg -> post(fun () -> dispatch msg) |> ignore)
      initArg

  // Rebuild is protected in Goo 0.34.0 and the setState lambda escapes
  // into the Elmish loop, so the call goes through this private member.
  member private _.RebuildCell() = this.Rebuild()

  member private _.SkipRebuildCell() = this.SkipRebuild()

  member _.Current: 'model = session |> ValueOption.get |> fst

  member _.Dispatch: Dispatch<'msg> = session |> ValueOption.get |> snd

  override _.Build() : Blob =
    let model, dispatch = session |> ValueOption.get

    // A view dispatch runs inside Goo's owned callback scope, and Goo rebuilds
    // the owning cell when that scope ends. Dispatch only posts, so update has
    // not run yet and that automatic rebuild would render the stale model,
    // then setState rebuilds again with the fresh one. Skipping here keeps
    // the setState rebuild as the single trigger for every message source
    // (view handlers, commands, subscriptions): one rebuild per change.
    Program.view program model (fun msg ->
      this.SkipRebuildCell()
      dispatch msg)

  interface IDisposable with
    member _.Dispose() =
      session |> ValueOption.iter(fun (_, dispatch) -> dispatch stop)
