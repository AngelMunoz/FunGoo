module FunGoo.Metro.Tests.TestHost

open System
open Xunit
open Goo
open Goo.Embedding

[<assembly: CollectionBehavior(DisableTestParallelization = true)>]
do ()

/// A window host for the headless tests. It has no presentation surface.
type HeadlessWindowHost() =
  inherit EmbeddedWindowHost()

  override _.RequestFrame() = ()

[<RequireQualifiedAccess>]
module HeadlessWindowHost =

  let create() : HeadlessWindowHost = new HeadlessWindowHost()

/// A host of <c>width</c> by <c>height</c> logical pixels.
let createHost(width: int, height: int) : HeadlessWindowHost =
  let host = HeadlessWindowHost.create()
  host.Resize(width, height, width, height)
  host

let pumpFrames(host: EmbeddedWindowHost, count: int) : unit =
  for _ = 1 to count do
    host.RenderFrame(TimeSpan.FromSeconds 0.016)
