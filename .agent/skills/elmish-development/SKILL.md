---
name: elmish-development
description: Guide for Elmish architecture - Model-View-Update pattern for F# applications. Use when working with Elmish MVU, parent-child composition, subscriptions, commands, or Elmish.React integration.
---

# Elmish Architecture Development

## Overview

Elmish implements the Model-View-Update (MVU) architecture based on Elm for F# applications. It provides a predictable state management pattern that's particularly well-suited for UI development.

## Core Concepts

| Concept | Description |
|---------|-------------|
| **Model** | Immutable state snapshot (F# record) |
| **Message** | Change event (discriminated union) |
| **Command** | Instruction carrier that produces messages |
| **Init** | Pure function: `unit -> Model * Cmd<Msg>` |
| **Update** | Pure function: `Msg -> Model -> Model * Cmd<Msg>` |
| **View** | Pure function: `Model -> (Msg -> unit) -> View` |
| **Program** | Combines all above + setState function |

## Basic MVU Pattern

```fsharp
open Elmish

type Model = { Count: int }

type Msg = 
    | Increment
    | Decrement

let init () = 
    { Count = 0 }, Cmd.none

let update msg model =
    match msg with
    | Increment -> { model with Count = model.Count + 1 }, Cmd.none
    | Decrement -> { model with Count = model.Count - 1 }, Cmd.none

let view model dispatch =
    // Render UI using React/Feliz or other renderer
    ()

Program.mkProgram init update view
|> Program.run
```

## Parent-Child Composition

### Pattern for Nested Components

```fsharp
module Counter =
    type Model = { Count: int }
    type Msg = Increment | Decrement
    let init () = { Count = 0 }, Cmd.none
    let update msg model = // ...

type Model = {
    Top: Counter.Model
    Bottom: Counter.Model
}

type Msg =
    | Reset
    | TopMsg of Counter.Msg
    | BottomMsg of Counter.Msg

let init () =
    let top, topCmd = Counter.init ()
    let bottom, bottomCmd = Counter.init ()
    { Top = top; Bottom = bottom },
    Cmd.batch [
        Cmd.map TopMsg topCmd
        Cmd.map BottomMsg bottomCmd
    ]

let update msg model =
    match msg with
    | Reset ->
        // Re-initialize both counters
        init ()
    | TopMsg msg' ->
        let res, cmd = Counter.update msg' model.Top
        { model with Top = res }, Cmd.map TopMsg cmd
    | BottomMsg msg' ->
        let res, cmd = Counter.update msg' model.Bottom
        { model with Bottom = res }, Cmd.map BottomMsg cmd
```

**Key points**:
- Use `Cmd.map` to elevate child commands to parent type
- Use `Cmd.batch` to combine multiple commands
- Pattern match on wrapper message cases to delegate to children

## Subscriptions (v4)

### External Event Sources

```fsharp
open Fable.Core

let timerSubscription intervalMs onTick =
    let start dispatch =
        let intervalId = JS.setInterval
            (fun _ -> dispatch (onTick System.DateTime.Now))
            intervalMs
        { new System.IDisposable with
            member _.Dispose() = JS.clearInterval intervalId }
    start

let subscribe model =
    [ ["timer"], timerSubscription 1000 Tick ]

Program.mkProgram init update view
|> Program.withSubscription subscribe
|> Program.run
```

### Conditional Subscriptions

```fsharp
let subscribe model =
    [ if model.Enabled then
        ["timer"], timerSubscription 1000 Tick ]
```

### Subscription with Dependencies

Include dynamic values in ID to auto-restart when they change:

```fsharp
let subscribe model =
    let subId = ["timer"; string model.IntervalMs]
    [ subId, timerSubscription model.IntervalMs Tick ]
```

### Multiple Subscriptions

```fsharp
let subscribe model =
    Sub.batch [
        Sub.map "timer1" Timer1Msg (Timer1.subscribe model.Timer1)
        Sub.map "timer2" Timer2Msg (Timer2.subscribe model.Timer2)
    ]
```

## Commands

### Common Command Patterns

```fsharp
// No command
Cmd.none

// Single message
Cmd.ofMsg Increment

// From async/promise operation
Cmd.ofPromise performApiCall () ApiSuccess ApiFailure

// From effect (side effect)
Cmd.ofEffect (fun dispatch -> dispatch (Tick DateTime.Now))

// Batch multiple commands
Cmd.batch [cmd1; cmd2; cmd3]

// Map command to parent type
Cmd.map ParentMsg childCmd
```

## Routing and Navigation (Elmish.Browser + UrlParser)

### Installation

```bash
dotnet add package Fable.Elmish.Browser
```

This package builds on `Elmish.UrlParser` to handle browser address changes and manipulate browser history directly.

### URL Parsing with UrlParser

The library defines building blocks for processing URLs in a type-safe way using combinators:

**Route Combinators:**
- `s` - static string expected in URL
- `</>` - capture a slash
- `str` - extract a string
- `i32` - parse an int
- `top` - takes nothing
- `remaining` - get remaining URL parts

**Query Parameter Combinators:**
- `<?>` - query parameters
- `stringParam` - extract string from query
- `intParam` - parse int from query

### Basic Route Parsing

```fsharp
open Elmish.UrlParser

// Simple parsing examples
parse (s "blog" </> i32) "blog/42"        // Some 42
parse (s "blog" </> i32) "blog/hello"     // None
parse (s "search" </> str) "search/dogs"  // Some "dogs"
parse (s "search" </> remaining) "search/cats/dogs"  // Some "cats/dogs"
```

### Defining Routes

```fsharp
open Elmish.UrlParser

type Route =
    | Blog of int
    | Search of string

let route =
    oneOf
        [ map Blog (s "blog" </> i32)
          map Search (s "search" </> str) ]

// Usage
parse route "blog/58"        // Some (Blog 58)
parse route "search/cat"     // Some (Search "cat")
parse route "blog/cat"       // None
```

### Handling Multi-Parameter Routes

```fsharp
type Route2 = BlogDouble of int * string  // needs tupled form

let curry f x y = f (x,y)  // convert to curried form

let route2 =
    map (curry BlogDouble) (s "blog" </> i32 </> str)
```

### Query Parameters

```fsharp
open Elmish.UrlParser

type PersonQuery =
    { name: string
      age: int }

type Route =
    | Blog of int
    | Search of string option
    | Query of PersonQuery option
    
    with static member FromParams name age =
        match name, age with
        | Some name, Some age -> Query (Some { name = name; age = age })
        | _ -> Query None

let route : Parser<Route->Route, _> =
    oneOf
        [ map Search (s "blog" <?> stringParam "search")
          map Blog (s "blog" </> i32)
          map (Route.FromParams) (top <?> stringParam "name" <?> intParam "age") ]

// Resolution examples:
// blog/              ==>  Some (Search None)
// blog?search=cats   ==>  Some (Search (Some "cats"))
// blog/42            ==>  Some (Blog 42)
// ?name=tom&age=42   ==>  Some (Query {name="tom"; age=42})
```

### Handling URL Updates

```fsharp
type Model =
    {
        route : Route
        query : string
    }

open Elmish.Navigation

let urlUpdate (result: Option<Route>) model =
    match result with
    | Some (Search query) ->
        { model with
            route = result.Value
            query = query
        }, Cmd.none
    
    | Some page ->
        { model with
            route = page
            query = ""
        }, Cmd.none
    
    | None ->
        model, Navigation.modifyUrl "#"  // no matching route - go home
```

### Integrating with Program

```fsharp
open Elmish

// Note: init function now receives initial URL!
Program.mkProgram init update view
|> Program.toNavigable (parseHash route) urlUpdate
|> Program.run
```

### Hash vs Path URLs

**Hash URLs (`parseHash`)**:
- Works with "hashbang" URLs (everything after '#')
- Query never leaves browser
- Can appear in traditional `<a>` tags
- Safer for SPAs

**Path URLs (`parsePath`)**:
- Works with entire location
- Must be careful about server requests
- Use `Navigation` module for all URL transitions
- Requires server configuration

### Navigation Commands

```fsharp
open Elmish.Navigation

// In update function
let update model msg =
    match msg with
    | NavigateTo page ->
        model, Navigation.newUrl "/some/location"
    
    | GoBack ->
        model, Navigation.back
```

## Hot Module Replacement (Elmish.HMR)

### Overview

HMR allows you to modify the application while it's running, without a full reload. The application maintains its state between changes.

### Installation

```bash
dotnet add package Fable.Elmish.HMR
```

### Vite/Parcel Support

Vite and Parcel are supported since version 4.2.0. They don't require any specific configuration.

### Usage

**Important**: `open Elmish.HMR` must be the **last** open statement to shadow the supported APIs.

```fsharp
open Elmish
open Elmish.React
open Elmish.HMR  // Must be the last open statement!

Program.mkProgram init update view
|> Program.withReactBatched "app"
|> Program.run
```

### With Custom Arguments

```fsharp
open Elmish
open Elmish.React
open Elmish.HMR

Program.mkProgram init update view
|> Program.withReactBatched "app"
|> Program.runWith ("custom argument", 42)
```

### Limitations

- Currently only works with a **single** Elmish instance with HMR enabled
- Fable adds `DEBUG` symbol by default in watch mode
- HMR support only included when `DEBUG` is set

## Advanced Debugging (Elmish.Debugger)

### Overview

Elmish applications can benefit from sophisticated time-traveling debugger with deep state and message inspection capabilities and import/export functionality.

### Installation

```bash
# For local debugging with Redux DevTools browser extension
yarn add jsan@^3.1.14 -D

# For remote debugger
yarn add remotedev@^0.2.4 -D

# Fable package
dotnet add package Fable.Elmish.Debugger
```

### Browser Extension

For Chrome, install [Redux DevTools Chrome extension](https://chrome.google.com/webstore/detail/redux-devtools/lmhkpmbekcpmknklioeibfkpmmfibljd) - the fastest and most seamless monitoring option.

### Basic Usage

```fsharp
open Elmish.Debug

Program.mkProgram init update view
|> Program.withDebugger  // Connect to devtools via browser extension
|> Program.run
```

### With Custom Options

```fsharp
open Elmish.Debug
open Fable.Import.RemoteDev

Program.mkProgram init update view
|> Program.withDebuggerOptions (new ExtensionOptions(name = "Elmish Debugger"))
|> Program.run
```

### Remote Debugger

```fsharp
open Elmish.Debug

Program.mkProgram init update view
|> Program.withDebuggerAt (Debugger.Remote("localhost", 8000))
|> Program.run
```

### Custom Connection

```fsharp
open Elmish.Debug

let connection = Debugger.connect (Debugger.Remote("localhost", 8080))

Program.mkProgram init update view
|> Program.withDebuggerConnection connection
|> Program.run
```

### Conditional Compilation

Don't include debugger in production builds:

```fsharp
#if DEBUG
open Elmish.Debug
#endif

let program =
    Program.mkProgram init update view
#if DEBUG
    |> Program.withDebugger
#endif
    |> Program.run
```

## React Integration (Elmish.React + Feliz)

### Installation

```bash
# Install Elmish.React
dotnet add package Fable.Elmish.React

# Install Feliz (type-safe React DSL)
dotnet add package Feliz
```

**Note**: Use Feliz 2.x with Fable 4.x (Feliz 3.x may have compatibility issues)

### Basic React View with Feliz

```fsharp
open Elmish
open Elmish.React
open Feliz

type Model = { Count: int }

type Msg = Increment | Decrement

let init () = { Count = 0 }, Cmd.none

let update msg model =
    match msg with
    | Increment -> { model with Count = model.Count + 1 }, Cmd.none
    | Decrement -> { model with Count = model.Count - 1 }, Cmd.none

// React view using Feliz DSL
let view model (dispatch: Msg -> unit) =
    Feliz.Html.div [
        prop.children [
            Feliz.Html.button [
                prop.text "-"
                prop.onClick (fun _ -> dispatch Decrement)
            ]
            Feliz.Html.div [
                prop.text (string model.Count)
            ]
            Feliz.Html.button [
                prop.text "+"
                prop.onClick (fun _ -> dispatch Increment)
            ]
        ]
    ]

// Create and run program with React
Program.mkProgram init update view
|> Program.withReactBatched "app"  // Renders to <div id="app">
|> Program.run
```
#### React View using JSX

```
let view model dispatch =
    JSX.jsx $"""
        import {{ Button, Space, Modal, Card, Statistic, ConfigProvider }} from 'antd'
        import {{ ArrowUpOutlined, ArrowDownOutlined }} from '@ant-design/icons'
        
        <ConfigProvider
            theme={{{{
                token: {{
                    colorPrimary: '#1890ff',
                    borderRadius: 8
                }}
            }}}}
        >
            <Card title="My App">
                <Space direction="vertical" size="large">
                    <Statistic
                        title="Count"
                        value={model.Count}
                        valueStyle={{{{ 
                            color: model.Count >= 0 ? '#52c41a' : '#ff4d4f'
                        }}}}
                    />
                    
                    <Space>
                        <Button 
                            type="primary"
                            onClick={fun _ -> dispatch(Increment)}
                        >
                            Increment
                        </Button>
                        <Button 
                            danger
                            onClick={fun _ -> dispatch(Decrement)}
                        >
                            Decrement
                        </Button>
                    </Space>
                    
                    <Modal
                        title="Confirm"
                        open={model.ShowModal}
                        onOk={fun _ -> dispatch(Confirm)}
                        onCancel={fun _ -> dispatch(HideModal)}
                    >
                        <p>Are you sure?</p>
                    </Modal>
                </Space>
            </Card>
        </ConfigProvider>
    """
    |> toReact
```

### HTML Setup

```html
<!DOCTYPE html>
<html>
<head>
    <meta charset="UTF-8">
    <title>Fable + Elmish + React</title>
</head>
<body>
    <div id="app"></div>
    <!-- CRITICAL: Must use type="module" for ES modules -->
    <script type="module" src="/Program.fs.js"></script>
</body>
</html>
```

**Important**: The `type="module"` attribute is required because Fable generates ES module code with `import/export` statements.

### Feliz Common Patterns

**Creating Elements:**
```fsharp
Feliz.Html.div [ properties ]
Feliz.Html.button [ properties ]
Feliz.Html.input [ properties ]
```

**Common Properties:**
```fsharp
prop.text "Hello"                    // Text content
prop.children [ ... ]                // Child elements
prop.onClick (fun _ -> ...)          // Click event
prop.onChange (fun value -> ...)     // Change event (returns typed value)
prop.value model.Count               // Value binding
prop.type'.range                     // Input type
prop.min 1                           // Minimum value
prop.max 10                          // Maximum value
```

**Styling:**
```fsharp
prop.style [
    style.backgroundColor "white"
    style.padding (length.px 30)
    style.fontSize (length.px 18)
    style.margin (length.px 10, length.px 20)
    style.borderStyle.none
    style.cursor.pointer
    style.boxShadow (0, 2, 10, "rgba(0,0,0,0.1)")
]
```

### Program Extensions

```fsharp
// Batched updates (recommended for performance)
Program.mkProgram init update view
|> Program.withReactBatched "app"
|> Program.run

// With lazy view optimization (for equatable models)
open Elmish.React

let view model dispatch =
    lazyView2 actualView model dispatch

// Where actualView is your real view function
let actualView model dispatch = ...
```

## Debugging

### Console Tracing

```fsharp
Program.mkProgram init update view
|> Program.withConsoleTrace  // Log all messages and state changes
|> Program.run
```

### Advanced Debugging

See the **Advanced Debugging (Elmish.Debugger)** section above for:
- Redux DevTools integration
- Time-travel debugging
- Remote debugging
- Conditional compilation for production

## Essential Elmish Packages

### Core Packages

| Package | Purpose |
|---------|---------|
| `Fable.Elmish` | Elmish architecture (MVU pattern) |
| `Fable.Elmish.React` | React renderer integration |
| `Feliz` | Type-safe React DSL for F# (use 2.x with Fable 4.x) |

### Routing & Navigation

| Package | Purpose |
|---------|---------|
| `Fable.Elmish.Browser` | Browser routing and navigation |
| `Fable.Elmish.UrlParser` | Type-safe URL parsing with combinators |

### Developer Tools

| Package | Purpose |
|---------|---------|
| `Fable.Elmish.Debugger` | Time-travel debugging with Redux DevTools |
| `Fable.Elmish.HMR` | Hot Module Replacement (state preservation) |
| `Fable.Elmish.Browser` | Browser history manipulation |

## Best Practices

1. **Immutability**: Model is always immutable; use `with` syntax for updates
2. **Pure Functions**: `init`, `update`, `view` should be pure (side effects via Cmd)
3. **Type Safety**: Leverage F#'s strong type system and pattern matching
4. **Composition**: Build complex apps from simple parent-child relationships
5. **Subscription IDs**: Make IDs unique and include dependencies for auto-restart
6. **Command Mapping**: Always map child commands to parent message type

## Common Pitfalls

- **Forgetting Cmd.map**: Child commands must be mapped to parent type
- **Non-unique subscription IDs**: Causes unexpected subscription behavior
- **Mutable state in Model**: Breaks Elmish architecture guarantees
- **Side effects in update**: Should return Cmd, not perform effects directly
- **Not disposing subscriptions**: Return IDisposable to prevent memory leaks
- **Missing `type="module"`**: HTML script tag must have `type="module"` for ES modules
- **Feliz version mismatch**: Use Feliz 2.x with Fable 4.x (3.x has compatibility issues)
- **Direct DOM manipulation**: Use React/Feliz instead of `document.getElementById`

## Build and Run Workflow

```bash
# Install dependencies
dotnet restore
pnpm install  # or npm install or yarn install

# Start Fable watcher (auto-recompile)
dotnet fable watch

# In another terminal, start dev server
pnpm dev  # or npm run dev

# Or one-liner (if configured in package.json)
pnpm start

# Or compile once
dotnet fable
pnpm build
```

## Resources

### Core Elmish
- [Elmish Documentation](https://elmish.github.io/elmish/)
- [Fable Documentation](https://fable.io/docs)
- [Fable Packages](https://fable.io/packages/)

### Routing & Navigation
- [Elmish.Browser](https://elmish.github.io/browser/)
- [Elmish.UrlParser](https://elmish.github.io/urlParser/)
- [Routing Tutorial](https://elmish.github.io/browser/tutorials/routing.html)
- [URL Parsing Docs](https://elmish.github.io/urlParser/docs/parsing.html)
- [Query Parameters Docs](https://elmish.github.io/urlParser/docs/queries.html)

### Debugging & HMR
- [Elmish.Debugger](https://elmish.github.io/debugger/)
- [Elmish.HMR](https://elmish.github.io/hmr/)
- [Redux DevTools Chrome Extension](https://chrome.google.com/webstore/detail/redux-devtools/lmhkpmbekcpmknklioeibfkpmmfibljd)
- [RemoteDev Tools](https://github.com/zalmoxisus/remotedev)

### UI Integration
- [Feliz Framework](https://feliz.sh/)
- [Fable.React](https://fable.io/packages/Fable.React/)
