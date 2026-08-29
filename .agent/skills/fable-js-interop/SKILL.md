---
name: fable-js-interop
description: Guide for Fable JavaScript interop and .NET compatibility - JS bindings, type mapping, emit, imports, POJOs, and compatibility patterns. Use when working with JS library bindings, Fable-Core features, or .NET to JS type compatibility.
---

# Fable JavaScript Interop & .NET Compatibility

## Overview

Fable compiles F# to JavaScript, but not all .NET APIs work in JS. This skill covers:
1. **JavaScript Interop** - How to call JS from F# and vice versa
2. **.NET Compatibility** - Which .NET types work in Fable
3. **Binding Creation** - How to write type-safe bindings for JS libraries
4. **Compatibility Patterns** - Real-world examples and workarounds

---

## Part 1: JavaScript Interop Features

### 1.1 Importing JavaScript Modules

Fable provides two families of imports: **Attribute-based** (recommended) and **Function-based**.

#### Attribute-Based Imports (Recommended)

**`[<Import>]` - Import named export**
```fsharp
open Fable.Core

[<Import("hello", "./hello.js")>]
let hello : unit -> unit = jsNative
// Generates: import { hello } from "./hello.js";
```

**`[<ImportAll>]` - Import all exports as namespace**
```fsharp
[<ImportAll("./utils.js")>]
let utils : unit -> unit = jsNative
// Generates: import * as utils from "./utils.js";
```

**`[<ImportMember>]` - Import by F# value name**
```fsharp
[<ImportMember("./hello.js")>]
let hello : unit -> unit = jsNative
// Generates: import { hello } from "./hello.js";
```

**`[<ImportDefault>]` - Import default export**
```fsharp
[<ImportDefault("./hello.js")>]
let hello : unit -> unit = jsNative
// Generates: import hello from "./hello.js";

[<ImportDefault("antd")>]
let antd : unit -> unit = jsNative
// Generates: import antd from "antd";
```

**`[<Global>]` - Access global variables**
```fsharp
[<Global>]
let console: JS.Console = jsNative

[<Global("window")>]
let browserWindow: obj = jsNative
```

#### Function-Based Imports

```fsharp
open Fable.Core

// import function
let hello : unit -> unit = import "hello" "./hello.js"

// importAll
let utils = importAll "./utils.js"

// importDefault
let antd = importDefault "antd"

// importMember
let hello2 = importMember "./hello.js"

// importSideEffects (CSS, polyfills)
importSideEffects "./style.css"
importSideEffects "whatwg-fetch"
```

> **Recommendation**: Use attribute-based imports for cleaner generated code without intermediate variables.

### 1.2 Emit - Inline JavaScript

When F# is not enough, use `Emit` to write JavaScript directly.

#### `[<Emit>]` Attribute

```fsharp
open Fable.Core

[<Emit("$0 + $1")>]
let add (x: int) (y: string): string = jsNative

let result = add 1 "2"
// Generates: const result = 1 + "2";
```

**Using `$0` for current instance in classes:**
```fsharp
type Test() =
    [<Emit("$0.Function($1...)")>]
    member __.Invoke([<ParamArray>] args: int[]): obj = jsNative

let test = Test()
test.Invoke(1, 2, 3)
// Generates: test.Function(1, 2, 3);
```

**Conditional syntax with optional parameters:**
```fsharp
open System.Text.RegularExpressions

[<Erase>]
type API =
    [<Emit("new RegExp($0,'g{{$1?i:}}')")>]
    static member ParseRegex(pattern: string, ?ignoreCase: bool): Regex = jsNative

let regex1 = API.ParseRegex("abc")        // new RegExp("abc",'g')
let regex2 = API.ParseRegex("abc", true)  // new RegExp("abc",'gi')
```

#### `emitJsExpr` and `emitJsStatement`

**`emitJsExpr` - Returns a value (expression)**
```fsharp
open Fable.Core.JsInterop

let two : int = emitJsExpr (1, 1) "$0 + $1"
// Generates: export const two = 1 + 1;

let now : JS.Date = emitJsExpr () "new Date()"
// Generates: export const now = new Date();
```

**`emitJsStatement` - Executes code (statement)**
```fsharp
let add (a : int) (b : int) =
    emitJsStatement (a, b) "return $0 + $1;"

let repeatHello (count : int) =
    emitJsStatement count """
        let cond = $0;
        while(cond) {
            console.log("Hello!");
            cond = cond - 1;
        }"""
```

> **Key Difference**: `emitJsExpr` auto-adds `return`, `emitJsStatement` does not.

### 1.3 Erased Types and Unions

#### `[<Erase>]` - Remove Type from Generated Code

```fsharp
[<Erase>]
type User() =
    [<Import("Avatar", "./user.jsx")>]
    static member inline Avatar (userId : string) : obj = jsNative

let x = User.Avatar "123"
// Generates ONLY: export const x = Avatar("123");
// No User class generated!
```

> **Use Case**: Minimize bundle size, used by Feliz ecosystem.

#### Erased Unions for Multiple Types

```fsharp
[<Erase>]
type ValueType =
    | Number of int
    | String of string
    | Object of obj

[<Global>]
let prettyPrint (value : ValueType) = jsNative

prettyPrint (Number 1)           // prettyPrint(1);
prettyPrint (String "Hello")     // prettyPrint("Hello");
prettyPrint (Object {|Name="F"|}) // prettyPrint({Name:"F"});
```

**Built-in `U2` to `U9` types:**
```fsharp
open Fable.Core

[<ImportDefault("./myFunction.js")>]
let myFunction(arg: U2<string, int>): unit = jsNative

myFunction(U2.Case1 "testValue")

// Syntax sugar with !^
open Fable.Core.JsInterop
myFunction !^"testValue"  // Equivalent to U2.Case1
myFunction !^5            // Equivalent to U2.Case2
```

> **Warning**: Pattern matching on erased unions uses weak type testing. Only use with easily distinguishable types (string, number, array).

### 1.4 String Enums

JavaScript string literal types are common:
```javascript
// JavaScript
function on(event, callback) { /* ... */ }
on("click", callback);
on("mouseover", callback);
```

**F# binding with `[<StringEnum>]`:**
```fsharp
open Fable.Core

[<StringEnum>]
type EventType =
    | Click
    | MouseOver

[<ImportDefault("./event.js")>]
let on (event : EventType) (callback : unit -> unit) = jsNative

on Click ignore
// Generates: event("click", () => {});
```

**Case Rules (naming conventions):**
```fsharp
[<StringEnum(CaseRules.LowerFirst)>]     // MouseOver → mouseOver (default)
type Event1 = | MouseOver

[<StringEnum(CaseRules.SnakeCase)>]      // MouseOver → mouse_over
type Event2 = | MouseOver

[<StringEnum(CaseRules.KebabCase)>]      // MouseOver → mouse-over
type Event3 = | MouseOver

[<StringEnum(CaseRules.SnakeCaseAllCaps)>] // MouseOver → MOUSE_OVER
type Event4 = | MouseOver

[<StringEnum(CaseRules.None)>]           // MouseOver → MouseOver
type Event5 = | MouseOver
```

**Custom names with `[<CompiledName>]`:**
```fsharp
[<StringEnum>]
type EventType =
    | [<CompiledName("Abracadabra")>] MouseOver

let eventType = EventType.MouseOver
// Generates: export const eventType = "Abracadabra";
```

---

## Part 2: Plain Old JavaScript Objects (POJOs)

POJOs are the most common object type in JavaScript. Fable provides multiple ways to work with them.

### 2.1 Anonymous Records (Simplest)

```fsharp
let user =
    {|
        Name = "Kaladin"
        Age = 20
    |}
// Generates: const user = { Name: "Kaladin", Age: 20 };
```

### 2.2 `createObj` Function

```fsharp
open Fable.Core.JsInterop

let user =
    createObj [
        "Name" ==> "Kaladin"
        "Age" ==> 20
    ]
// Generates: const user = { Name: "Kaladin", Age: 20 };
```

### 2.3 `createEmpty` Function

```fsharp
open Fable.Core.JsInterop

type IUser =
    abstract Name : string with get, set
    abstract Age : int with get, set

let user = createEmpty<IUser>
user.Name <- "Kaladin"
user.Age <- 20
// Generates: 
// const user = {};
// user.Name = "Kaladin";
// user.Age = 20;
```

### 2.4 `jsOptions` Function

```fsharp
open Fable.Core.JsInterop

type IUser =
    abstract Name : string with get, set
    abstract Age : int with get, set

let user = jsOptions<IUser>(fun o ->
    o.Name <- "Kaladin"
    o.Age <- 20
)
// Generates: const user = { Name: "Kaladin", Age: 20 };
```

### 2.5 `[<ParamObject>]` (Recommended for Libraries)

Added in v3.4.0, this provides the most native F# experience.

**Basic Usage:**
```fsharp
[<AllowNullLiteral>]
[<Global>]
type Options
    [<ParamObject; Emit("$0")>]
    (
        searchTerm: string,
        ?isCaseSensitive: bool
    ) =
    member val searchTerm: string = jsNative with get, set
    member val isCaseSensitive: bool option = jsNative with get, set

let options1 = new Options("foo")
// Generates: { searchTerm: "foo" }

let options2 = new Options("foo", isCaseSensitive = true)
// Generates: { searchTerm: "foo", isCaseSensitive: true }
```

**Constructor Overloads:**
```fsharp
open System.Text.RegularExpressions

[<AllowNullLiteral>]
[<Global>]
type Options [<ParamObject; Emit("$0")>] private (query: U2<string, Regex>) =

    [<ParamObject; Emit("$0")>]
    new(query: string) = Options(U2.Case1 query)

    [<ParamObject; Emit("$0")>]
    new(query: Regex) = Options(U2.Case2 query)

    member val query: U2<string, Regex> = jsNative with get, set

let options1 = new Options("foo")
let options2 = new Options(Regex("foo"))
```

**Methods with Positional + POJO Arguments:**
```fsharp
[<Global>]
type MyLib =
    [<Import("search", "my-lib")>]
    [<ParamObject(1)>]  // Options start at index 1
    static member search(term : string, isCaseSensitive : bool) = jsNative

MyLib.search("foo", isCaseSensitive = true)
// Generates: search("foo", { isCaseSensitive: true });
```

**Backwards Compatibility:**
```fsharp
// Consumers can still use jsOptions or createEmpty
let jsOptions =
    jsOptions<Options>(fun o ->
        o.searchTerm <- "test"
        o.isCaseSensitive <- Some true
    )
```

---

## Part 3: .NET and F# Compatibility

### 3.1 Common Type Mappings

Fable maps F#/.NET types to native JavaScript types for performance and smaller bundle size.

| F#/.NET Type | JavaScript Type | Notes |
|--------------|-----------------|-------|
| `string` | `string` | Same behavior |
| `bool` | `boolean` | Same behavior |
| `char` | `string` (length 1) | JS strings are length 1 |
| `int`, `float`, etc. | `number` | 64-bit float, except `int64`, `decimal`, `bigint` |
| `int64`, `uint64` | `BigInt` | Native JS BigInt (Fable 4.0.5+) |
| `'T[]`, `ResizeArray<'T>` | `Array` | Mutable arrays |
| Numeric arrays | `TypedArray` | Optimized for numeric data |
| `IDictionary<'K,'V>` (mutable) | `Map` | ES2015 Map |
| `ISet<'T>` (mutable) | `Set` | ES2015 Set |
| `IEnumerable<'T>` / `seq` | `Iterable` | Can use JS iteration |

**Example - Type Compatibility:**
```fsharp
type MyRecord =
    { Value: int
      Add: int -> int -> int }
    member this.FiveTimes() = this.Value * 5

type IMyInterface =
    abstract Square: unit -> float

type MyClass(value: float) =
    member __.Value = value
    interface IMyInterface with
        member __.Square() = value * value
```

**JavaScript Interop:**
```javascript
import { createRecord, createClass } from "./Tests.fs.js"

const record = createRecord(2);
record.Add(record.Value, 2); // ✅ Works - record field
record.FiveTimes();          // ❌ Fails - member not attached

const myClass = createClass(5);
myClass.Value;               // ❌ Fails - member not attached
myClass.Square();            // ✅ Works - interface member
```

> **Key Rule**: Only **record fields** and **interface members** are attached to objects without name mangling.

### 3.2 .NET Base Class Library Support

**Supported Types:**

| .NET Type | JavaScript Equivalent |
|-----------|----------------------|
| `System.Boolean` | `boolean` |
| `System.String` | `string` |
| `System.Guid` | `string` |
| `System.DateTime` | `Date` |
| `System.DateTimeOffset` | `Date` |
| `System.TimeSpan` | `number` |
| `System.Collections.Generic.List` | `Array` |
| `System.Collections.Generic.Dictionary` | `Map` |
| `System.Collections.Generic.HashSet` | `Set` |
| `System.Text.RegularExpressions.Regex` | `RegExp` |
| `System.Math` | Native JS Math functions |

**Supported Static Methods:**
```fsharp
System.Console.WriteLine("Hello")
System.Diagnostics.Debug.WriteLine("Debug")
System.Diagnostics.Debug.Assert(condition)
System.Diagnostics.Debugger.Break()
System.Activator.CreateInstance<'T>()
```

### 3.3 FSharp.Core Support

| F# Type | JavaScript Implementation |
|---------|--------------------------|
| Tuples | Array |
| `Option<'T>` | **Erased** (`Some 5` → `5`, `None` → `null`) |
| `Choice<'T,'U>` | fable-core/Choice |
| `Result<'T,'E>` | fable-core/Result |
| `List<'T>` | fable-core/List |
| `Map<'K,'V>` | fable-core/Map |
| `Set<'T>` | fable-core/Set |
| `Async<'T>` | fable-core/Async |
| `MailboxProcessor<'T>` | fable-core/MailboxProcessor (limited) |

**Caveats:**
```fsharp
// ✅ Supported
let x = Some 5        // becomes just 5
let y = None          // becomes null

// ❌ NOT supported
Async.RunSynchronously // Not supported in JS

// ⚠️ Limited support
MailboxProcessor.Start
MailboxProcessor.Receive
MailboxProcessor.Post
MailboxProcessor.PostAndAsyncReply
// No cancellationToken or timeout support
```

### 3.4 Numeric Types - Important Caveats

**JavaScript Numbers are 64-bit floats**, which causes precision issues:

**Problem Example:**
```fsharp
// Linear congruence random number generator
let rng (s:int32) = 10001*s + 12345

let rec randLst n s =
    match n with
    | 0 -> [s]
    | n -> s :: randLst (n-1) (rng s)

// After 4th number, precision is lost when s > 2^53
List.iter (printfn "%x") (randLst 7 1)
```

**Results:**
| Iteration | Fable | .NET |
|-----------|-------|------|
| 1 | 1 | 1 |
| 5 | 15bd0684 | 15bd0685 |
| 6 | 3d8b8000 | 3d8be20e |
| 7 | 50000000 | 65ba5527 |

**Workarounds:**

**Option 1: Use `int64` for precise arithmetic**
```fsharp
let rng (s:int64) = 10001L*s + 12345L  // Exact 64-bit semantics
```

**Option 2: Truncate with `>>> 0`**
```fsharp
let rng (s:int32) = (10001*s + 12345) >>> 0  // Force 32-bit truncation
```

### 3.5 Object-Oriented Programming

**Supported:**
- ✅ Interfaces and abstract classes
- ✅ Structs
- ✅ Inheritance
- ✅ Overloading
- ✅ Type extensions

**Limitations:**
- ❌ Cannot type test against interfaces or generic types
- ⚠️ Instance members not attached to prototype (except interface/abstract members)
- ⚠️ Uses prototype chain instead of ES2015 classes

### 3.6 Reflection and Generics

**Generics are erased by default:**
```fsharp
// ❌ Does NOT compile in Fable
let doesNotCompile(x: 'T) =
    typeof<'T>.FullName |> printfn "%s"

// ✅ Works with inline
let inline doesWork(x: 'T) =
    typeof<'T>.FullName |> printfn "%s"

doesWork 5  // Prints type name at runtime
```

---

## Part 4: Writing JavaScript Library Bindings

### 4.1 Basic Binding Pattern

**JavaScript Library (`math.js`):**
```javascript
export function add(a, b) { return a + b; }
export const PI = 3.14159;
export default class Calculator { /* ... */ }
```

**F# Binding (`Math.fs`):**
```fsharp
namespace MyBindings

open Fable.Core

type ICalculator =
    abstract add: a: float * b: float -> float
    abstract subtract: a: float * b: float -> float

[<ImportMember("./math.js")>]
let add (a: float) (b: float): float = jsNative

[<Import("PI", "./math.js")>]
let PI: float = jsNative

[<ImportDefault("./math.js")>]
let Calculator: ICalculator = jsNative
```

### 4.2 Binding React Component Libraries

**Example: Ant Design Button**

**JavaScript Usage:**
```javascript
import { Button } from 'antd';

<Button type="primary" onClick={() => console.log('clicked')}>
    Click Me
</Button>
```

**F# Binding:**
```fsharp
namespace AntDesign

open Fable.Core
open Fable.Core.JSX

module Button =
    [<StringEnum>]
    type ButtonType =
        | Primary
        | Default
        | Dashed
        | Link
    
    [<Import("Button", "antd")>]
    let button (props: obj): JSX.Element = jsNative
    
    // Type-safe helper
    let create (btnType: ButtonType) (onClick: Event -> unit) (children: string) =
        JSX.jsx $"""
            import {{ Button }} from 'antd'
            <Button type="{btnType.ToString().ToLower()}" onClick={onClick}>
                {children}
            </Button>
        """
```

### 4.3 Binding Complex APIs

**Example: Chart.js**

**JavaScript:**
```javascript
const chart = new Chart(ctx, {
    type: 'bar',
    data: { labels: ['A', 'B'], datasets: [...] },
    options: { responsive: true }
});

chart.width(768).height(480);
```

**F# Binding:**
```fsharp
namespace ChartJs

open Fable.Core
open Fable.Core.JsInterop

[<StringEnum>]
type ChartType = | Bar | Line | Pie

[<ParamObject; Emit("$0")>]
type ChartData
    (labels: string[], datasets: obj[]) =
    member val labels: string[] = jsNative with get, set
    member val datasets: obj[] = jsNative with get, set

[<ParamObject; Emit("$0")>]
type ChartConfig
    (chartType: ChartType, data: ChartData, ?options: obj) =
    member val ``type``: ChartType = jsNative with get, set
    member val data: ChartData = jsNative with get, set
    member val options: obj option = jsNative with get, set

type Chart(ctx: obj, config: ChartConfig) =
    [<Import("Chart", "chart.js")>]
    static member Create(ctx: obj, config: ChartConfig): Chart = jsNative
    
    member this.Width(w: float): Chart =
        emitJsExpr (this, w) "$0.width($1)"
    
    member this.Height(h: float): Chart =
        emitJsExpr (this, h) "$0.height($1)"
    
    member this.On(eventName: string, callback: obj): Chart =
        emitJsExpr (this, eventName, callback) "$0.on($1, $2)"
```

**Usage:**
```fsharp
let data = ChartData([|"A"; "B"|], [||])
let config = ChartConfig(ChartType.Bar, data)
let chart = Chart.Create(ctx, config)

chart
    .Width(768.)
    .Height(480.)
    .On("renderlet", fun _ -> JS.console.log("rendered!"))
```

### 4.4 Handling Unsupported .NET Types

When using types/attributes not supported by Fable:

**Problem:**
```fsharp
open System.Runtime.Serialization

[<DataContract>]  // ❌ Fable error: type not defined
type Person = {
    [<DataMember(IsRequired = true)>] FullName: string
}
```

**Solution - Redefine as empty types:**
```fsharp
#if FABLE_COMPILER
namespace System.Runtime.Serialization
open System

type DataContract() = inherit Attribute()
type DataMember(IsRequired: bool) = inherit Attribute()
#endif
```

> **Pattern**: Use `#if FABLE_COMPILER` to provide F#-only types for Fable compilation.

---

## Part 5: Name Mangling and Member Attachment

### 5.1 Name Mangling Rules

Fable mangles names to avoid clashes (no overloading in JS):

**NOT Mangled:**
- ✅ Record fields
- ✅ Interface and abstract members
- ✅ Functions in **root module**

**Mangled:**
- ❌ Nested module functions
- ❌ Overloaded methods
- ❌ Class members (except interface implementations)

**Example:**
```fsharp
module A.Long.Namespace.RootModule

let add x y = x + y  // ✅ add(x, y)

module Nested =
    let add x y = x * y  // ❌ Nested_add(x, y)
```

**Generated JavaScript:**
```javascript
export function add(x, y) { return x + y; }
export function Nested_add(x, y) { return x * y; }
```

### 5.2 `[<AttachMembers>]` - Standard JS Classes

```fsharp
[<AttachMembers>]
type MinStack() =
    member _.push(a) = failwith "Not implemented"
    member _.pop() = failwith "Not implemented"
```

**Generates:**
```javascript
export class MinStack {
    push(a) { throw new Error("Not implemented"); }
    pop() { throw new Error("Not implemented"); }
}
```

> **Warning**: Overloads won't work with `[<AttachMembers>]`.

### 5.3 `[<Mangle>]` - Interface Overloading

```fsharp
[<Mangle>]
type IRenderer =
    abstract Render: unit -> string
    abstract Render: indentation: int -> string

type Renderer() =
    interface IRenderer with
        member this.Render() = "output"
        member this.Render(indent) = String.replicate indent "  " + "output"
```

**Generates:**
```javascript
export class Renderer {
    "Program.IRenderer.Render"() { return "output"; }
    "Program.IRenderer.RenderZ524259A4"(indent) { /* ... */ }
}
```

---

## Part 6: Dynamic Typing (Use with Caution)

### 6.1 Property Access with `?`

```fsharp
open Fable.Core.JsInterop

// Direct access
jsObject?myProperty
// Generates: jsObject.myProperty

// Dynamic property name
let pname = "myProperty"
jsObject?(pname)
// Generates: jsObject[pname]

// Assignment
jsObject?myProperty <- 5
// Generates: jsObject.myProperty = 5;
```

### 6.2 Function Application and Chaining

```fsharp
open Fable.Core.JsInterop

// Function call
jsObject?myMethod(1, 2)
// Generates: jsObject.myMethod(1, 2)

// Method chaining
chart
    ?width(768.)
    ?height(480.)
    ?on("renderlet", fun chart ->
        chart?selectAll("rect")?on("click", fun _ args ->
            JS.console.log("click!", args)))
```

### 6.3 Dynamic Casting

```fsharp
open Fable.Core.JsInterop

// unbox or !! operator
let typedObj: MyType = unbox jsObject
let typedObj2: MyType = !!jsObject
```

> **Warning**: No runtime type checking! Use only for prototyping.

---

## Part 7: Automatic Uncurrying

### 7.1 How It Works

Fable automatically uncurries functions in most cases:

```fsharp
let execute (f: int->int->int) x y = f x y
```

**Generated JavaScript:**
```javascript
export function execute(f, x, y) { return f(x, y); }

const add = (x, y) => x + y;
execute(add, 3, 5)  // 8 ✅
```

### 7.2 Disambiguation with Delegates

**Problem - Function returning function:**
```fsharp
let myEffect() =
    printfn "Effect!"
    fun () -> printfn "Cleaning up"  // unit -> unit -> unit ?

// JS expects: unit -> (unit -> unit)
let useEffect (effect: unit -> (unit -> unit)): unit =
    importMember "my-js-module"

useEffect myEffect  // ❌ Fable thinks it's 2-arity function
```

**Solution - Use delegates:**
```fsharp
open System

let useEffect (effect: Func<unit, (unit -> unit)>): unit =
    importMember "my-js-module"

useEffect(Func<_,_> myEffect)  // ✅ Works!
```

---

## Part 8: Compatibility Patterns & Best Practices

### 8.1 Pattern: Cross-Platform Code

```fsharp
module Platform

let host =
    #if FABLE_COMPILER
    "http://localhost:8080"
    #else
    "https://myapp.com"
    #endif

let log message =
    #if FABLE_COMPILER
    JS.console.log message
    #else
    System.Console.WriteLine message
    #endif
```

### 8.2 Pattern: Conditional Compilation for Attributes

```fsharp
#if FABLE_COMPILER
namespace System.Runtime.Serialization
open System
type DataContract() = inherit Attribute()
type DataMember(?IsRequired: bool) = inherit Attribute()
#endif

// Now use normally
[<DataContract>]
type Person = {
    [<DataMember(IsRequired = true)>] FullName: string
}
```

### 8.3 Pattern: Type-Safe JS Library Wrapper

```fsharp
module MyLibrary

open Fable.Core
open Fable.Core.JsInterop

// Step 1: Define types
[<StringEnum>]
type LogLevel = | Debug | Info | Warn | Error

// Step 2: Import JS functions
[<Import("log", "my-logger")>]
let private logNative (level: string) (message: string): unit = jsNative

// Step 3: Create type-safe wrapper
let log (level: LogLevel) (message: string): unit =
    logNative (string level) message

// Usage
log Info "Application started"  // Type-safe!
```

### 8.4 Pattern: POJO Options with Validation

```fsharp
[<AllowNullLiteral>]
[<Global>]
type SearchOptions
    [<ParamObject; Emit("$0")>]
    (
        query: string,
        ?pageSize: int,
        ?sortBy: string
    ) =
    do
        if query.Length = 0 then
            invalidArg "query" "Cannot be empty"
    
    member val query: string = jsNative with get, set
    member val pageSize: int option = jsNative with get, set
    member val sortBy: string option = jsNative with get, set

// Usage with validation
let options = SearchOptions("Fable", pageSize = 10)
```

### 8.5 Pattern: Numeric Precision Workaround

```fsharp
module SafeArithmetic

// For precise integer arithmetic, use int64
let safeMultiply (a: int32) (b: int32): int64 =
    int64 a * int64 b

// Or truncate explicitly
let truncate32 (value: int32): int32 =
    value >>> 0

// Use for random number generators, hash functions, etc.
let rng (s: int32): int32 =
    (10001 * s + 12345) >>> 0  // Safe 32-bit
```

---

## Part 9: Common Compatibility Issues

### 9.1 Issue: Type Testing Limitations

```fsharp
// ❌ Cannot test against interfaces
let isString (x: obj) =
    x :? string  // ✅ Works

let isList (x: obj) =
    x :? list<int>  // ❌ Fails - generic types

let isInterface (x: obj) =
    x :? IMyInterface  // ❌ Fails - interfaces
```

**Workaround:**
```fsharp
let isList (x: obj) =
    match x with
    | :? System.Collections.IEnumerable -> 
        // Check if it's an F# List
        x.GetType().Name.Contains("FSharpList")
    | _ -> false
```

### 9.2 Issue: Regex Limitations

```fsharp
open System.Text.RegularExpressions

// ⚠️ Always uses ECMAScript mode
let regex = Regex("pattern")
// No negative look-behind
// No named groups (limited support)
```

**Workaround - Use Emit for advanced patterns:**
```fsharp
[<Emit("new RegExp($0, 'g')")>]
let createRegex (pattern: string): Regex = jsNative

let advancedRegex = createRegex "(?<=foo)bar"  // Look-behind works!
```

### 9.3 Issue: ConditionalWeakTable String Keys

```fsharp
open System.Runtime.CompilerServices

// ❌ Fails with string keys
let table = ConditionalWeakTable()
table.Add("key", "value")  // Won't work!

// ✅ Workaround - Box strings manually
let inline boxString (str: string): obj =
    #if FABLE_COMPILER
    Fable.Core.JsInterop.emitJsExpr (str) "new String($0)"
    #else
    box str
    #endif

let table = ConditionalWeakTable()
let key = boxString "my-key"
table.Add(key, "value")  // Works!
```

### 9.4 Issue: MailboxProcessor Limitations

```fsharp
// ⚠️ Limited support
let agent = MailboxProcessor.Start(fun inbox ->
    async {
        let! msg = inbox.Receive()  // ✅ Supported
        // No cancellationToken support
        // No timeout support
        // Single-threaded in JS
    })
```

**Alternative - Use Async directly:**
```fsharp
let asyncWorkflow =
    async {
        let! result = someAsyncOperation
        return result
    }

Async.StartImmediate asyncworkflow  // Better for JS
```

---

## Part 10: Quick Reference

### 10.1 Import Quick Reference

| Scenario | Attribute/Function | Example |
|----------|-------------------|---------|
| Named export | `[<Import("name", "module")>]` | `[<Import("Button", "antd")>]` |
| Default export | `[<ImportDefault("module")>]` | `[<ImportDefault("react")>]` |
| All exports | `[<ImportAll("module")>]` | `[<ImportAll("./utils.js")>]` |
| By F# name | `[<ImportMember("module")>]` | `[<ImportMember("./api.js")>]` |
| Global variable | `[<Global>]` or `[<Global("name")>]` | `[<Global("window")>]` |
| Side effects | `importSideEffects` | `importSideEffects "./style.css"` |

### 10.2 Emit Quick Reference

| Scenario | Method | Example |
|----------|--------|---------|
| Expression | `[<Emit("code")>]` | `[<Emit("$0 + $1")>]` |
| Expression | `emitJsExpr` | `emitJsExpr (a,b) "$0 + $1"` |
| Statement | `emitJsStatement` | `emitJsStatement a "return $0;"` |
| Conditional | `[<Emit("{{$1?x:}}")>]` | Optional param syntax |

### 10.3 POJO Quick Reference

| Method | Complexity | Use Case |
|--------|-----------|----------|
| Anonymous record | Simplest | Quick one-offs |
| `createObj` | Simple | Dynamic keys |
| `jsOptions` | Medium | Configuration objects |
| `[<ParamObject>]` | Complex | Library APIs |

### 10.4 Type Compatibility Quick Reference

| F# Type | JS Type | Notes |
|---------|---------|-------|
| `int`, `float` | `number` | 64-bit float |
| `int64` | `BigInt` | Precise arithmetic |
| `string` | `string` | ✅ Same |
| `bool` | `boolean` | ✅ Same |
| `Option<'T>` | Erased | `None` → `null` |
| `List<'T>` | fable-core/List | Immutable |
| `Array<'T>` | JS Array | Mutable |

---

## Resources

- [Fable JavaScript Features](https://fable.io/docs/javascript/features.html)
- [.NET and F# Compatibility](https://fable.io/docs/javascript/compatibility.html)
- [Fable Packages](https://fable.io/packages/)
- [Feliz Ecosystem](https://github.com/Zaid-Ajaj/Feliz/)
- [Fable.Core Documentation](https://fable.io/docs/your-fable-project/use-a-fable-library.html)

---

## Summary

This skill covers the complete Fable JavaScript interop and .NET compatibility landscape:

✅ **Import/Export** - Type-safe JS module imports  
✅ **Emit** - Inline JavaScript when needed  
✅ **Erased Types** - Zero-cost abstractions  
✅ **String Enums** - Type-safe string literals  
✅ **POJOs** - 5 methods for JavaScript objects  
✅ **ParamObject** - Native F# experience for libraries  
✅ **Type Mappings** - .NET to JS type compatibility  
✅ **Numeric Precision** - Workarounds for JS limitations  
✅ **Name Mangling** - Understanding generated code  
✅ **Binding Patterns** - Real-world JS library bindings  
✅ **Compatibility Issues** - Common problems and solutions  

Use this skill when:
- Creating bindings for JavaScript libraries
- Debugging Fable-generated JavaScript
- Working with POJOs or configuration objects
- Handling .NET compatibility limitations
- Optimizing bundle size with erased types
