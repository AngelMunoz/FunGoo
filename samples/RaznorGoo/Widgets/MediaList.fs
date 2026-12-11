module GooRes.Widgets.MediaList

open Goo
open Goo.Widgets
open GooRes.Types
open GooRes.Player
open FunGoo.Children

/// The playlist cell. The composition root rebuilds it after store changes
/// that happen outside its own events.
[<AbstractClass>]
type PlaylistCell() =
  inherit Cell()

  member this.RebuildCell() = this.Rebuild()

let inline clickable
  (id: string, child: Blob, [<InlineIfLambda>] onClick: unit -> unit)
  : Blob =
  Container(Key = id, OnClick = Callback(fun () -> onClick())).Children child

let inline row
  (
    song: Song,
    index: int,
    isSelected: bool,
    [<InlineIfLambda>] onSelect: Song -> unit
  ) : Blob =
  let bg =
    if isSelected then
      Color.Rgb(40, 52, 74)
    else
      Color.Rgb(24, 31, 43)

  clickable(
    $"song-{index}",
    ListRow(
      Title = song.Name,
      Selected = isSelected,
      Style =
        Style(
          MinHeight = Length.Px 36.0,
          BackgroundColor = bg,
          Color = Color.Rgb(230, 235, 245)
        )
    )
      .Build(),
    fun () -> onSelect song
  )

// The playlist is one mounted cell: its build reads the player store, and a
// row click rebuilds it through the owner rule. Selecting a row only raises
// the event; the parent decides what it means.
let create(player: PlayerState, onSelect: Song -> unit) : PlaylistCell = {
  new PlaylistCell() with
    override _.Build() : Blob =
      let selected = player.Selected |> ValueOption.defaultValue -1

      Container(
        FlexDirection = FlexDirection.Column,
        FlexGrow = 1.0,
        FlexShrink = 1.0,
        MinHeight = 0,
        OverflowY = Overflow.Scroll,
        OverflowX = Overflow.Hidden,
        ScrollbarY =
          Scrollbar(
            Thickness = 10.0,
            TrackColor = Color.Rgb(24, 31, 43),
            ThumbColor = Color.Rgb(90, 105, 135)
          ),
        Gap = 2
      )
        .Children(
          player.Songs
          |> Array.mapi(fun i s -> row(s, i, i = selected, onSelect))
        )
}
