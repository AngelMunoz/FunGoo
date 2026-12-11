module GooRes.Widgets.BottomBar

open System
open Goo
open Goo.Widgets
open FunGoo.Children
open GooRes
open GooRes.Types
open GooRes.Player

/// The bottom bar cell. The composition root rebuilds it after playback
/// events that happen outside its own controls.
[<AbstractClass>]
type BottomBarCell() =
  inherit Cell()

  member this.RebuildCell() = this.Rebuild()

// The bottom bar is one mounted cell: it rebuilds on position and playback
// state events, and only then. The transport delegates are cached once
// here and wrapped in Callback inside Build, so Callback.Owner captures
// this cell while Callback.Equals stays stable across rebuilds.
let create
  (env: #IProvidePlayback, player: PlayerState, onTrackChanged: unit -> unit)
  : BottomBarCell =
  let mutable scrubbing: float voption = ValueNone

  let onPlayPause = Action(fun () -> playPause(env, player))

  let onNext =
    Action(fun () ->
      scrubbing <- ValueNone
      skipNext(env, player)
      onTrackChanged())

  let onPrevious =
    Action(fun () ->
      scrubbing <- ValueNone
      skipPrevious(env, player)
      onTrackChanged())

  let onSeekChanged =
    Action<float>(fun seconds -> scrubbing <- ValueSome seconds)

  let onSeekCommitted =
    Action<float>(fun seconds ->
      scrubbing <- ValueNone
      seek(env, seconds))

  let onVolumeChanged = Action<float>(fun value -> setVolume(env, value))

  {
    new BottomBarCell() with
      override _.Build() : Blob =
        let nowPlaying =
          player.Selected
          |> ValueOption.bind(fun index ->
            Array.tryItem index player.Songs |> ValueOption.ofOption)
          |> ValueOption.map(fun song -> $"Playing: {song.Name}")
          |> ValueOption.defaultValue "Nothing loaded"

        let duration = max (float player.Length) 1.0

        let position =
          scrubbing
          |> ValueOption.defaultValue(float player.Position)
          |> fun v -> Math.Clamp(v, 0.0, duration)

        Container(
          FlexDirection = FlexDirection.Column,
          Gap = 8,
          Padding = 12,
          BackgroundColor = Color.Rgb(16, 21, 31),
          BorderRadius = 8,
          BorderWidth = Edges.Only(top = Length.Px 1.0),
          BorderColor = Color.Rgb(35, 44, 62)
        )
          .Children(
            Text(
              Key = "now-playing",
              Content = nowPlaying,
              FontSize = 15,
              Color = Color.White
            ),
            Container(
              Key = "media-transport",
              FlexDirection = FlexDirection.Row,
              AlignItems = AlignItems.Center,
              Gap = 8
            )
              .Children(
                IconButton(
                  Key = "previous",
                  Icon = Icons.previous,
                  OnClick = Callback(onPrevious)
                )
                  .Build(),
                IconButton(
                  Key = "play-pause",
                  Icon = (if player.Playing then Icons.pause else Icons.play),
                  OnClick = Callback(onPlayPause)
                )
                  .Build(),
                IconButton(
                  Key = "next",
                  Icon = Icons.next,
                  OnClick = Callback(onNext)
                )
                  .Build(),
                Slider(
                  Key = "position",
                  Value = position,
                  Minimum = 0.0,
                  Maximum = duration,
                  Style = Style(FlexGrow = 1.0),
                  OnChange = Callback<float>(onSeekChanged),
                  OnCommit = Callback<float>(onSeekCommitted)
                )
                  .Build(),
                Slider(
                  Key = "volume",
                  Value = env.Playback.Volume(),
                  Minimum = 0.0,
                  Maximum = 1.0,
                  Style = Style(Width = Length.Px 96.0),
                  OnChange = Callback<float>(onVolumeChanged)
                )
                  .Build()
              )
          )
  }
