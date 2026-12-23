module FabFlow.App

open Elmish
open Elmish.React
open FabFlow.Interaction

Program.mkProgram State.init State.update State.view
|> Program.withReactSynchronous "root"
|> Program.run
