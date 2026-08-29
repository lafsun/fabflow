---
name: fable-development
description: Guide for Fable compiler - F# to JavaScript/TypeScript/Python/Rust compilation. Use when working with Fable project setup, compilation, JSX integration, JS interop, or bundler configuration.
---

# Fable Compiler Development

## Overview

Fable is an F# to JavaScript/TypeScript/Python/Rust compiler powered by FCS (F# Compiler Service). It allows you to write F# code that compiles to other languages while maintaining type safety and leveraging the .NET ecosystem.

## Prerequisites

- [.NET Core SDK](https://dotnet.microsoft.com/)
- [Node.js](https://nodejs.org/)
- JS package manager: npm, yarn, or pnpm
- Editor: VS Code with Ionide, JetBrains Rider, or Visual Studio

## Project Setup

### 1. Initialize F# Project
```bash
mkdir my-fable-project
cd my-fable-project
dotnet new console -lang F#
```

Creates:
- `Program.fs` - entry point
- `my-fable-project.fsproj` - project file

### 2. Install Fable
```bash
dotnet new tool-manifest
dotnet tool install fable
dotnet add package Fable.Core
```

### 3. Compile to Target
```bash
# JavaScript (default)
dotnet fable

# TypeScript
dotnet fable --lang typescript

# Python
dotnet fable --lang python

# Rust
dotnet fable --lang rust
```

**Note**: Delete `fable_modules` folder when switching target languages.

## Fable CLI

### Commands

#### `fable`
Run Fable in release mode. `RELEASE` compiler directive will be set.

```bash
dotnet fable
```

#### `fable watch`
Run Fable in watch mode. `DEBUG` compiler directive will be set.

```bash
dotnet fable watch
```

**Conditional Compilation Example:**
```fsharp
let host =
    #if DEBUG
    "http://localhost:8080"
    #else
    "https://myapp.com"
    #endif
```

#### `fable clean`
Remove `fable_modules` folders and files with specified extensions (default `.fs.js`).

```bash
dotnet fable clean
# Auto-confirm
dotnet fable clean --yes
```

### Options

| Option | Description |
|--------|-------------|
| `--cwd` | Working directory |
| `-o\|--outDir` | Redirect compilation output to a directory |
| `-e\|--extension` | Extension for generated JS files (default: `.fs.js`) |
| `-s\|--sourceMaps` | Enable source maps |
| `--sourceMapsRoot` | Set the value of the sourceRoot property in generated source maps |
| `--define` | Defines a symbol for use in conditional compilation |
| `-c\|--configuration` | The configuration to use when parsing `.fsproj` with MSBuild. Default is 'Debug' in watch mode, or 'Release' otherwise |
| `--verbose` | Print more info during compilation |
| `--silent` | Don't print any log during compilation |
| `--typedArrays` | Compile numeric arrays as JS typed arrays (default: true for JS, false for TS) |
| `--watch` | Alias of watch command |
| `--watchDelay` | Delay in ms before recompiling after a file changes (default: 200) |
| `--run` | The command after the argument will be executed AFTER compilation |
| `--runFast` | The command after the argument will be executed BEFORE compilation |
| `--runWatch` | Like `--run`, but will execute after each watch compilation |
| `--runScript` | Runs the generated script for last file with node (Requires `"type": "module"` in package.json and Node.js 12.20+, 14.14+, or 16.0+) |
| `--yes` | Automatically reply 'yes' (e.g. with clean command) |
| `--noRestore` | Skip dotnet restore |
| `--noCache` | Recompile all files, including sources from packages |
| `--exclude` | Don't merge sources of referenced projects with specified pattern (Intended for plugin development) |
| `--optimize` | Compile with optimized F# AST (experimental) |
| `--lang\|--language` | Choose which language to compile to |

**Language Options:**
- `javascript` (alias `js`) - stable
- `typescript` (alias `ts`) - stable
- `python` (alias `py`) - beta
- `rust` (alias `rs`) - beta
- `dart` - beta
- `php` - experimental
- Default: `javascript`

### Environment Variables

#### `DOTNET_USE_POLLING_FILE_WATCHER`
When set to '1' or 'true', Fable watch will poll the file system for changes. This is required for some file systems, such as:
- Network shares
- Docker mounted volumes
- Other virtual file systems

```bash
# Enable polling file watcher
export DOTNET_USE_POLLING_FILE_WATCHER=1  # Linux/Mac
set DOTNET_USE_POLLING_FILE_WATCHER=1     # Windows
```

### Common CLI Usage Examples

```bash
# Basic compilation
dotnet fable

# Watch mode with auto-recompile
dotnet fable watch

# Output to specific directory
dotnet fable --outDir ./dist

# Enable source maps
dotnet fable --sourceMaps

# Compile to TypeScript
dotnet fable --lang typescript

# Watch and run dev server after each compilation
dotnet fable watch --run "pnpm vite"

# Custom file extension
dotnet fable -e .jsx

# Define custom symbols
dotnet fable --define FEATURE_X,DEBUG

# Verbose output
dotnet fable --verbose

# Clean and rebuild
dotnet fable clean --yes && dotnet fable

# Skip restore for faster rebuilds
dotnet fable --noRestore

# Recompile everything (including packages)
dotnet fable --noCache
```

## Use a Fable Library

### Introduction

Fable libraries are usually published on [NuGet](https://www.nuget.org/), the default .NET package manager. Fable proposes a great variety of libraries ready for you to use:

**Core Libraries:**
- [Fable.Core](https://www.nuget.org/packages/Fable.Core/) - Required for every Fable project
- [Fable.Browser.Dom](https://www.nuget.org/packages/Fable.Browser.Dom/) - DOM API bindings (window, document)
- [Fable.Elmish.React](https://www.nuget.org/packages/Fable.Elmish.React/) - Elm architecture + React
- [Thoth.Json](https://www.nuget.org/packages/Thoth.Json/) - JSON serialization

> **Important**: Not all NuGet libraries will work with Fable. Refer to the library documentation to check if it's Fable-compatible.

### Install a Fable Library

There are 2 ways to reference Fable libraries:

#### Method 1: NuGet CLI (Recommended)

```bash
# Using dotnet CLI
dotnet add package <package-name>

# Examples
dotnet add package Fable.Core
dotnet add package Fable.Elmish
dotnet add package Fable.Elmish.React
dotnet add package Feliz
dotnet add package Fable.Browser.Dom
```

#### Method 2: Paket

```bash
# Using Paket
dotnet paket add <package-name>
```

### Native Dependencies

Depending on the type of library, you may also need to install native dependencies from npm/PyPI/etc.

**Example: React Projects**
```bash
# F# packages (NuGet)
dotnet add package Fable.Elmish.React
dotnet add package Feliz

# Native dependencies (npm)
pnpm add react react-dom
```

> Always refer to your library documentation to know if you need to install native dependencies.

### Femto - Automatic Native Dependency Management

[Femto](https://github.com/Zaid-Ajaj/Femto) is a tool that can help you install native dependencies if the library contains Femto metadata.

#### Check Dependencies

```bash
# Check if your Fable dependencies requirements are met
dotnet femto yourProject.fsproj
```

#### Auto-Resolve Dependencies

```bash
# Let Femto try to install the native dependencies for you
dotnet femto --resolve yourProject.fsproj
```

#### Supported Package Managers

**JavaScript/TypeScript:**
- `npm` (default)
- `yarn` when `yarn.lock` is found
- `pnpm` when `pnpm-lock.yaml` is detected

**Python:**
- `poetry` when `pyproject.toml` is detected

### Common Fable Libraries

#### Core Libraries
```bash
# Essential for all Fable projects
dotnet add package Fable.Core

# Browser APIs
dotnet add package Fable.Browser.Dom
dotnet add package Fable.Browser.Event
dotnet add package Fable.Browser.WebStorage
```

#### Elmish Ecosystem
```bash
# MVU architecture
dotnet add package Fable.Elmish

# React integration
dotnet add package Fable.Elmish.React
dotnet add package Feliz

# Browser routing
dotnet add package Fable.Elmish.Browser
dotnet add package Fable.Elmish.UrlParser

# Developer tools
dotnet add package Fable.Elmish.Debugger
dotnet add package Fable.Elmish.HMR
```

#### JSON & Data
```bash
# JSON serialization
dotnet add package Thoth.Json

# HTTP client
dotnet add package Fable.Fetch
```

#### UI Libraries
```bash
# React component libraries (via JSX)
pnpm add antd @ant-design/icons
pnpm add @mui/material @emotion/react @emotion/styled
```

## JSX Integration (Fable 4+)

### Overview

Fable 4+ supports JSX syntax, allowing you to write React components directly in F# using JSX template strings. This is particularly useful for integrating third-party React components like Ant Design.

### Setup Requirements

1. **Fable Version**: 4.0.0-theta-011 or higher
2. **Fable.Core**: 4.0.0-theta-005 or higher
3. **JS Bundler**: Must support JSX compilation (e.g., Vite with `@vitejs/plugin-react`)
4. **File Extension**: Use `.jsx` extension (pass `-e .jsx` to Fable)

### Installation

```bash
# Install third-party React components (e.g., Ant Design)
pnpm add antd @ant-design/icons
```

### Basic JSX Usage

```fsharp
open Fable.Core

// Helper functions for conversion
let inline toJsx (el: ReactElement) : JSX.Element = unbox el
let inline toReact (el: JSX.Element) : ReactElement = unbox el

let app model =
    JSX.jsx $"""
        import {{ Button }} from 'antd'
        
        <Button type="primary" onClick={fun _ -> JS.console.log("Clicked")}>
            Click Me
        </Button>
    """
    |> toReact
```

### Compilation

```bash
# Compile to .jsx files
dotnet fable -e .jsx

# Watch mode
dotnet fable watch -e .jsx

# package.json scripts
{
  "scripts": {
    "start": "dotnet fable watch -e .jsx --run pnpm vite",
    "build": "dotnet fable -e .jsx && pnpm vite build",
    "fable": "dotnet fable -e .jsx"
  }
}
```

### JSX Syntax Rules

#### ⚠️ CRITICAL: Brace Escaping Rules in F# String Interpolation

In F# `$"""` string interpolation, braces must be escaped. Understanding the hierarchy is crucial:

```fsharp
// 1 layer {} = F# expression will be COMPILED to JavaScript
// 2 layers {{}} = content is output AS-IS (use JavaScript syntax)
// 4 layers {{{{}}}} = generates JSX style object {{}}

// ✅ F# variables - use 1 layer (F# compiles to JS)
value={model.Count}
level={2}

// ✅ F# expressions (lambdas, simple expressions) - use 1 layer (F# compiles to JS)
onClick={fun _ -> dispatch(Increment)}
onChange={fun value -> dispatch(ChangeStep(value))}

// ✅ JavaScript expressions with JSX elements - use 2 layers (output as-is, MUST use JS syntax)
prefix={{model.Count >= 0 ? <ArrowUpOutlined /> : <ArrowDownOutlined />}}
condition={{isVisible ? <Component /> : null}}

// ✅ JavaScript objects (like style) - use 4 layers (generates {{}})
style={{{{ fontSize: '20px', height: '50px' }}}}
valueStyle={{{{ color: model.Count >= 0 ? "#52c41a" : "#ff4d4f" }}}}

// ❌ WRONG: 2 layers with F# syntax (F# code outputs as-is, causes JS syntax error)
onClick={{fun _ -> dispatch Increment}}  // Wrong! F# lambda in JS
prefix={{if model.Count >= 0 then <ArrowUpOutlined /> else <ArrowDownOutlined />}}  // Wrong! F# if-then-else in JS

// ❌ WRONG: 2 layers for style object (generates single layer, JSX syntax error)
style={{ fontSize: '20px' }}  // Wrong!

// ❌ WRONG: 4 layers for regular expression (generates double layer, JavaScript syntax error)
onClick={{{{fun _ -> dispatch Increment}}}}  // Wrong!
```

**Quick Reference**: 
- **F# code (will be compiled)**: `{ content }` → F# compiles to JS
- **JS code with JSX elements**: `{{ content }}` → outputs `{ content }` (use JS syntax!)
- **Style objects**: `{{{{ content }}}}` → outputs `{{ content }}`

---

#### 1. Event Handlers: Use F# Lambda with 1 Layer

```fsharp
// ✅ CORRECT: F# lambda with 1 layer (will be compiled to JS)
onClick={fun _ -> dispatch(Increment)}
onChange={fun value -> dispatch(ChangeStep(value))}

// ❌ WRONG: JavaScript arrow function with 1 layer (not valid F#)
onClick={() => dispatch(Increment)}

// ❌ WRONG: F# lambda with 2 layers (outputs F# code as-is, JS syntax error)
onClick={{fun _ -> dispatch(Increment)}}
```

#### 2. JSX Elements in Expressions: Use 2 Layers with JS Syntax

When your expression contains JSX elements (like `<Component />`), use 2 layers and write in JavaScript syntax:

```fsharp
// ✅ CORRECT: 2 layers + JavaScript ternary operator
prefix={{model.Count >= 0 ? <ArrowUpOutlined /> : <ArrowDownOutlined />}}
children={{showModal ? <Modal /> : null}}

// ❌ WRONG: 2 layers + F# if-then-else (JS syntax error)
prefix={{if model.Count >= 0 then <ArrowUpOutlined /> else <ArrowDownOutlined />}}
```

#### 3. CSS Percentage: Escape with %%

```fsharp
// ✅ CORRECT: Double %% for CSS percentages
background: 'linear-gradient(135deg, #667eea 0%%, #764ba2 100%%)'
width: '100%%'

// ❌ WRONG: Single % will be parsed as format specifier
background: 'linear-gradient(135deg, #667eea 0%, #764ba2 100%)'
```

#### 4. String Interpolation: Use String Concatenation

```fsharp
// ✅ CORRECT: String concatenation with 1 layer
description={"Count: " + string model.Count}

// ❌ WRONG: Format specifiers not supported
description="Count: %d{model.Count}"
```

#### 4. JSX Comments: Remove Them

```fsharp
// ✅ CORRECT: No comments
<Button>Click</Button>

// ❌ WRONG: F# parses {/* */} as operators
{/* This is a comment */}
<Button>Click</Button>
```

#### 5. Style Objects: Quadruple Braces with JS Syntax

```fsharp
// ✅ CORRECT: Four braces + JavaScript object syntax
style={{{{ 
    padding: '20px', 
    background: '#fafafa' 
}}}}
valueStyle={{{{ color: model.Count >= 0 ? "#52c41a" : "#ff4d4f" }}}}

// ❌ WRONG: Double braces insufficient (generates single layer)
style={{ padding: '20px' }}

// ❌ WRONG: Four braces with F# syntax (outputs F# code as-is)
style={{{{ 
    padding = '20px'
    background = '#fafafa' 
}}}}
```

#### 6. String Template: Use Triple Quotes

```fsharp
// ✅ CORRECT: Triple-quoted string
JSX.jsx $"""
    <div>Content</div>
"""

// ❌ WRONG: Single-quoted string
JSX.jsx $"
    <div>Content</div>
"
```

### Third-Party Component Integration

#### Ant Design Example

```fsharp

let view model =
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
                            onClick={fun _ -> JS.console.log("Clicked")}
                        >
                            Increment
                        </Button>
                    </Space>
                </Space>
            </Card>
        </ConfigProvider>
    """
    |> toReact
```

### JSX vs Feliz: When to Use Each

| Scenario | Recommended | Reason |
|----------|-------------|--------|
| Simple components (Button, Input) | Feliz | Type-safe, compile-time checking |
| Complex components (Modal, DatePicker, Table) | JSX | Full component features, built-in state |
| Type safety required | Feliz | Complete type checking |
| Quick prototyping | JSX | Copy-paste from docs |
| Team collaboration | Feliz | Better IDE support |
| Third-party integration | JSX | Direct import support |

**Best Practice**: Use 80% Feliz + 20% JSX for complex components.

### Hybrid Approach (Recommended)

```fsharp
let view model dispatch =
    // Main layout with Feliz (type-safe)
    Feliz.Html.div [
        prop.className "app-container"
        prop.children [
            Feliz.Html.header [
                prop.text "My App"
            ]
            
            // Complex component with JSX
            toReact (JSX.jsx $"""
                <Modal open={model.ShowModal}>
                    <p>Complex modal content</p>
                </Modal>
            """)
        ]
    ]
```

### JSX Common Pitfalls

- **Missing `-e .jsx`**: Must specify `.jsx` extension during compilation
- **Format specifiers**: Cannot use `%d`, `%s` in JSX strings (use string concatenation)
- **JSX in ternary**: Avoid JSX elements in conditional expressions
- **Insufficient braces**: Style objects need quadruple braces `{{{{ }}}}``
- **JSX comments**: Remove `{/* */}` comments from JSX templates (F# parses them)
- **Arrow functions**: Use F# `fun` instead of JavaScript `=>`
- **CSS percentage**: Escape `%` as `%%` in CSS values

## JavaScript Interop

### Basic Interop

```fsharp
open Fable.Core
open Fable.Core.JsInterop

// Import JavaScript modules
let lodash = importAll<obj> "lodash"

// Import specific functions
let setTimeout: (unit -> unit) -> int -> unit = importDefault "setTimeout"

// Import with custom name
[<Import("default", "my-module")>]
let myFunction: unit -> unit = jsNative

// Import from npm package
let antd = importAll<obj> "antd"
```

### Calling JavaScript from F#

```fsharp
// Access global JS objects
open Browser.Types

let window = Globals.window
let document = Globals.document

// Use JS APIs
JS.console.log("Hello from F#")
let result = JS.JSON.parse("{\"key\": \"value\"}")
```

### Exporting F# to JavaScript

```fsharp
// Export function
[<Export("myFunction")>]
let myFunction (x: int) = x * 2

// Export module
[<ExportModule>]
module MyModule =
    let add x y = x + y
```

## Build and Run Workflow

### Basic Workflow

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

### Advanced Workflow with CLI Options

```bash
# Watch mode with custom delay
dotnet fable watch --watchDelay 300

# Compile with source maps for debugging
dotnet fable --sourceMaps

# Output to specific directory
dotnet fable --outDir ./build

# Compile and run dev server
dotnet fable --run "pnpm vite"

# Watch and run after each compilation
dotnet fable watch --runWatch "pnpm vite"

# Run command BEFORE compilation
dotnet fable --runFast "echo Starting build..."

# Verbose output for troubleshooting
dotnet fable --verbose

# Silent mode for CI/CD
dotnet fable --silent

# Skip restore for faster rebuilds
dotnet fable --noRestore

# Force recompile of all files
dotnet fable --noCache

# Compile with custom defines
dotnet fable --define FEATURE_X,BETA
```

### JSX Compilation

```bash
# Compile to .jsx files (for JSX template usage)
dotnet fable -e .jsx

# Watch mode with JSX
dotnet fable watch -e .jsx

# One-liner with JSX
pnpm start:jsx  # if configured in package.json
```

### package.json Example

```json
{
  "scripts": {
    "start": "dotnet fable watch --run pnpm vite",
    "start:jsx": "dotnet fable watch -e .jsx --run pnpm vite",
    "build": "dotnet fable && pnpm vite build",
    "build:jsx": "dotnet fable -e .jsx && pnpm vite build",
    "dev": "pnpm vite",
    "fable": "dotnet fable",
    "fable:jsx": "dotnet fable -e .jsx"
  },
  "devDependencies": {
    "vite": "^5.0.0",
    "@vitejs/plugin-react": "^4.0.0"
  },
  "dependencies": {
    "antd": "^5.0.0",
    "@ant-design/icons": "^5.0.0"
  }
}
```

### vite.config.js Example

```javascript
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],  // Required for JSX support
  root: '.',
  build: {
    outDir: 'dist'
  },
  server: {
    port: 3000,
    open: true
  }
})
```

## Essential Fable Packages

### Core Packages

| Package | Purpose |
|---------|---------|
| `Fable.Core` | Core Fable types and JS interop, includes JSX support |
| `Fable.Browser.Dom` | Browser DOM API bindings (window, document) |
| `Fable.Browser.Event` | Browser event API bindings |
| `Fable.Promise` | Promise helpers |
| `Fable.SimpleJson` | JSON serialization/deserialization |

### Popular Fable Libraries

#### Browser APIs
```bash
dotnet add package Fable.Browser.Dom          # DOM APIs
dotnet add package Fable.Browser.Event        # Events
dotnet add package Fable.Browser.WebStorage   # LocalStorage/SessionStorage
dotnet add package Fable.Browser.Fetch        # Fetch API
dotnet add package Fable.Browser.XMLHttpRequest  # XHR
```

#### Data & Serialization
```bash
dotnet add package Thoth.Json                 # JSON serialization
dotnet add package Thoth.Json.Decode          # JSON decoders
dotnet add package Thoth.Json.Encode          # JSON encoders
dotnet add package Fable.SimpleJson           # Simple JSON
dotnet add package Fable.HttpClient           # HTTP client
```

#### Developer Tools
```bash
dotnet add package Fable.Elmish.Debugger      # Time-travel debugging
dotnet add package Fable.Elmish.HMR           # Hot Module Replacement
dotnet femto                                   # Check native dependencies
dotnet femto --resolve                        # Auto-install dependencies
```

> **Tip**: Use `dotnet femto yourProject.fsproj` to check if all native dependencies are installed.

### Third-Party React Packages

| Package | Purpose |
|---------|---------|
| `antd` | Ant Design UI component library |
| `@ant-design/icons` | Ant Design icon library |
| Other React packages | Can be imported via JSX templates |

### Installing Libraries

```bash
# Using NuGet CLI (recommended)
dotnet add package <package-name>

# Using Paket
dotnet paket add <package-name>

# Check and resolve native dependencies
dotnet femto yourProject.fsproj
dotnet femto --resolve yourProject.fsproj
```

## Fable Configuration

### fable.json

```json
{
  "outDir": "./dist",
  "extension": ".jsx",
  "lang": "javascript",
  "symbols": ["DEBUG"],
  "define": ["FEATURE_X"]
}
```

### Command Line Options

```bash
# Output directory
dotnet fable --outDir ./dist

# File extension
dotnet fable -e .jsx

# Target language
dotnet fable --lang typescript

# Watch mode
dotnet fable watch

# No cache
dotnet fable --noCache

# Define symbols
dotnet fable --define DEBUG,FEATURE_X
```

## Common Pitfalls

### General Fable Issues

- **Forgetting fable_modules cleanup**: Delete when switching target languages
- **Missing type annotations**: Fable needs explicit types for JS interop
- **Using unsupported .NET APIs**: Not all .NET libraries work with Fable
- **Ignoring compilation warnings**: Warnings often indicate runtime issues

### JSX-Specific Issues

- **Missing `-e .jsx`**: Must specify `.jsx` extension during compilation
- **Format specifiers**: Cannot use `%d`, `%s` in JSX strings
- **JSX in ternary**: Avoid JSX elements in conditional expressions
- **Insufficient braces**: Style objects need quadruple braces `{{{{ }}}}``
- **JSX comments**: Remove `{/* */}` comments from JSX templates
- **Arrow functions**: Use F# `fun` instead of JavaScript `=>`
- **CSS percentage**: Escape `%` as `%%` in CSS values

### ES Module Issues

- **Missing `type="module"`**: HTML script tag must have `type="module"` for ES modules
- **Incorrect import paths**: Ensure paths match generated file structure

## Best Practices

1. **Use Fable-compatible libraries**: Check [Fable Packages](https://fable.io/packages/)
2. **Leverage JS interop carefully**: Type your imports properly
3. **Keep fable_modules clean**: Delete when switching languages
4. **Use watch mode during development**: Faster iteration
5. **Configure source maps**: Better debugging experience
6. **Test in target environment**: Verify compiled code works correctly

## Debugging

### Source Maps

```bash
# Source maps are enabled by default
dotnet fable watch

# Configure in vite.config.js for better debugging
export default defineConfig({
  build: {
    sourcemap: true
  }
})
```

### Console Debugging

```fsharp
open Fable.Core

// Log to console
JS.console.log("Value:", someValue)
JS.console.error("Error:", errorMessage)

// Use browser debugger
debugger()  // Breaks in browser DevTools
```

## Resources

### Official Documentation
- [Fable Documentation](https://fable.io/docs)
- [Fable Packages](https://fable.io/packages/)
- [Fable REPL](https://fable.io/repl/)
- [Fable Blog](https://fable.io/blog/index.html)
- [Fable Community](https://fable.io/community.html)
- [Fable Resources](https://fable.io/resources.html)

### Getting Started
- [Setup Guide](https://fable.io/docs/getting-started/setup.html)
- [Start a New Project](https://fable.io/docs/getting-started/your-first-fable-project.html)
- [JavaScript Target](https://fable.io/docs/getting-started/javascript.html)
- [TypeScript Target](https://fable.io/docs/getting-started/typescript.html)
- [Python Target](https://fable.io/docs/getting-started/python.html)
- [Rust Target](https://fable.io/docs/getting-started/rust.html)
- [Fable CLI](https://fable.io/docs/getting-started/cli.html)

### Fable Libraries
- [Use a Fable Library](https://fable.io/docs/your-fable-project/use-a-fable-library.html)
- [Author a Fable Package](https://fable.io/docs/your-fable-project/author-a-fable-library.html)
- [Femto - Dependency Manager](https://github.com/Zaid-Ajaj/Femto)

### JSX & React
- [Fable JSX Blog Post](https://fable.io/blog/2022-2022-10-12-react-jsx.html)
- [F# Template Highlighting VS Code Extension](https://marketplace.visualstudio.com/items?itemName=alfonsogarciacaro.vscode-template-fsharp-highlight)

### JavaScript & Compatibility
- [JavaScript Features](https://fable.io/docs/javascript/features.html)
- [.NET and F# Compatibility](https://fable.io/docs/javascript/compatibility.html)
- [Build and Run](https://fable.io/docs/javascript/build-and-run.html)

### Community & Support
- [GitHub](https://github.com/fable-compiler/fable)
- [Twitter](https://twitter.com/FableCompiler)
- [Gitter](https://gitter.im/fable-compiler/Fable)
- [YouTube](https://www.youtube.com/channel/UC6m70Jyr65ogDySbK7aMmzg/videos)

### UI Libraries
- [Ant Design](https://ant.design/)
- [Material-UI](https://mui.com/)
