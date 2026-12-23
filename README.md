# FabFlow

> A browser-based vector flowchart and diagram editor written in F#.

FabFlow follows the Elmish (Model–Update–View) unidirectional data flow with an immutable diagram model, decoupling semantic shapes from SVG rendering. It provides interactive node and edge editing, snapping guides, style controls, undo/redo, and multiple themes.

## Features

- **Nodes**: Rectangle, rounded rectangle, ellipse, and diamond; drag to move, resize with 8 handles, double-click or press `F2` to edit titles inline.
- **Connections**: 8 ports per node (4 edge midpoints + 4 corners); drag from a port to create an edge, drag an existing edge endpoint to reconnect, toggle arrowheads, and edit edge labels inline.
- **Style panel**: Configure fill color, stroke color, text color, and stroke width for selected nodes and edges.
- **Canvas**: Cursor-anchored scroll-wheel zoom (20%–300%), Space or middle-mouse panning, fit to view, actual size (100%), reset view; dot grid with optional snapping, plus center/edge alignment guides with sticky snapping.
- **Editing**: Marquee selection, Shift/Ctrl additive selection, copy / cut / paste, 100-step undo/redo, arrow-key nudging, and a right-click context menu.
- **Themes**: Light, Dark, and Metro themes, with UI preferences persisted in `localStorage`.

## Tech Stack

| Layer | Technology |
| --- | --- |
| Language & compiler | F# (.NET 10) → [Fable](https://fable.io/) 5 (F# to JavaScript) |
| State management | [Elmish](https://elmish.github.io/elmish/) (MVU architecture) |
| UI | [Feliz](https://zaid-ajaj.github.io/Feliz/) (F# React DSL) + React 19 |
| Graphics | Native SVG |
| Build tooling | Vite 8 + pnpm |

## Project Structure

```text
.
├── index.html                 # Entry HTML, theme variables, and all CSS styles
├── FabFlow.fsproj             # F# project file (Fable compilation entry)
├── package.json               # npm/pnpm scripts and frontend dependencies
├── vite.config.js             # Vite configuration (dev server on port 5173)
└── src/
    ├── App.fs                 # Elmish program entry, mounted on #root
    ├── Core/
    │   ├── Geometry.fs        # Vec2, Rect, port sides, and viewport geometry
    │   └── Diagram.fs         # Immutable Diagram model (nodes, edges, styles)
    ├── Rendering/
    │   └── SvgRenderer.fs     # Semantic model → SVG elements, shape icons, resize handles
    └── Interaction/
        └── State.fs           # Model / Msg / update / view, interactions, shortcuts
```

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) and [pnpm](https://pnpm.io/)
- Local Fable tool (pinned to 5.15.0 in `.config/dotnet-tools.json`)

### Install & Run

```bash
# Restore the .NET / Fable tool and frontend dependencies
dotnet tool restore
pnpm install

# Development: fable watch + Vite hot reload (http://localhost:5173 by default)
pnpm dev

# Production build: compile F#, then bundle to dist/ with Vite
pnpm build

# Preview the production build
pnpm preview
```

> To compile only the F# sources to JavaScript, run `dotnet fable FabFlow.fsproj --noGitignore`.

## Keyboard Shortcuts

| Key / Action | Description |
| --- | --- |
| Double-click / `F2` | Edit node title or edge label (`Enter` to commit, `Esc` to cancel) |
| `Delete` / `Backspace` | Delete selection |
| `Ctrl + A` | Select all |
| `Ctrl + Z` / `Ctrl + Y` | Undo / Redo |
| `Ctrl + C` / `X` / `V` | Copy / Cut / Paste |
| Arrow keys | Nudge selection by 1 unit |
| Drag on empty canvas | Marquee selection |
| `Shift` / `Ctrl` + click | Add to / remove from selection |
| `Space` + left drag / middle drag | Pan the canvas |
| Scroll wheel | Zoom anchored at the cursor |
| Drag resize handles | Resize the selected node |
| Right-click | Context menu |
| `Esc` | Clear selection / close overlays |

## Architecture

`Diagram` is a fully immutable semantic model (`nodes: Map<NodeId, Node>`, `edges: Map<EdgeId, Edge>`); every mutation returns a new instance. `SvgRenderer` only compiles node shapes and edges into SVG elements and knows nothing about interaction state. `Interaction.State` owns viewport transforms, drag sessions, alignment guides, the undo history stack, and UI overlays. This separation keeps the drawing model independent of rendering and interaction, making it straightforward to add export formats or alternative rendering backends later.
