module MvuSpike.App

open System
open Goo
open FunGoo.Children
open FunGoo.Mvu

// Composition root, in order: cells, composition, window.
// Application.Post queues actions on the UI thread and needs no window slot.
let run() =
  Application.Configure("MvuSpike", "0.1.0", "io.github.fungoo.mvuspike")

  let post(action: unit -> unit) = Application.Post(fun () -> action())

  let counter =
    new MvuCell<int, Counter.Model, Counter.Msg>(
      post,
      Counter.Stop,
      Counter.program,
      10
    )

  let clock =
    new MvuCell<unit, Clock.Model, Clock.Msg>(
      post,
      Clock.Stop,
      Clock.program,
      ()
    )

  // The composition cell owns no model. It mounts the MVU cells through
  // factories made once, beside the cells they return, so a child rebuild
  // never runs this cell build and one child never touches the other.
  let counterFactory: unit -> Cell = fun () -> counter
  let clockFactory: unit -> Cell = fun () -> clock

  let root = {
    new Cell() with
      override _.Build() : Blob =
        Container(Padding = 24, Gap = 12, FlexDirection = FlexDirection.Column)
          .Children(
            Text("Goo Plus MVU", AlignSelf = AlignSelf.Center),
            Cell.Mount<Cell>(counterFactory, "counter"),
            Cell.Mount<Cell>(clockFactory, "clock")
          )
  }

  let window =
    Window(Title = "MvuSpike", Size = LayoutSize(640, 480), Root = root)

  Application.Run window
