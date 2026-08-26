module FabDraw.App

open Elmish
open Elmish.React
open FabDraw.Interaction

Program.mkProgram State.init State.update State.view
|> Program.withReactSynchronous "root"
|> Program.run
