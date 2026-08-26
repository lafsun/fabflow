module FabDraw.Rendering.SvgRenderer

open FabDraw.Core.Geometry
open FabDraw.Core.Diagram
open Feliz

/// 把语义形状编译成 SVG 图元（DSL → SVG 的映射层）。
module private Shapes =

    /// 菱形 4 个顶点（中点在包围盒中心）。
    let diamondPoints (n: Node) =
        let cx = n.position.x + n.size.x / 2.0
        let cy = n.position.y + n.size.y / 2.0
        let hw = n.size.x / 2.0
        let hh = n.size.y / 2.0
        [ (cx, n.position.y)
          (n.position.x + n.size.x, cy)
          (cx, n.position.y + n.size.y)
          (n.position.x, cy) ]

    /// 渲染单个节点的形状主体（不含文本）。
    let renderShape (n: Node) (selected: bool) =
        let stroke =
            if selected then "#2563eb" else n.style.stroke
        let strokeWidth =
            if selected then n.style.strokeWidth + 1.0 else n.style.strokeWidth

        match n.shape with
        | Rectangle ->
            Svg.rect [
                svg.x n.position.x
                svg.y n.position.y
                svg.width n.size.x
                svg.height n.size.y
                svg.fill n.style.fill
                svg.stroke stroke
                svg.strokeWidth strokeWidth
            ]
        | RoundedRectangle r ->
            Svg.rect [
                svg.x n.position.x
                svg.y n.position.y
                svg.width n.size.x
                svg.height n.size.y
                svg.rx r
                svg.ry r
                svg.fill n.style.fill
                svg.stroke stroke
                svg.strokeWidth strokeWidth
            ]
        | Ellipse ->
            let c = Rect.center n.Bounds
            Svg.ellipse [
                svg.cx c.x
                svg.cy c.y
                svg.rx (n.size.x / 2.0)
                svg.ry (n.size.y / 2.0)
                svg.fill n.style.fill
                svg.stroke stroke
                svg.strokeWidth strokeWidth
            ]
        | Diamond ->
            Svg.polygon [
                svg.points (diamondPoints n)
                svg.fill n.style.fill
                svg.stroke stroke
                svg.strokeWidth strokeWidth
            ]

    /// 居中文本。
    let renderLabel (n: Node) =
        let c = Rect.center n.Bounds
        Svg.text [
            svg.x c.x
            svg.y c.y
            svg.fill n.style.textColor
            svg.fontSize 14
            svg.custom ("textAnchor", "middle")
            svg.custom ("dominantBaseline", "central")
            svg.custom ("pointerEvents", "none")
            svg.text n.title
        ]

/// 连接柄所在的一侧：Input = 左侧（终点），Output = 右侧（起点）。
type HandleSide =
    | Input
    | Output

/// 节点某一侧连接柄的世界坐标（左/右边缘中点）。
let handlePosition (n: Node) (side: HandleSide) : Vec2 =
    let cy = (Rect.center n.Bounds).y
    match side with
    | Output -> { x = n.position.x + n.size.x; y = cy }
    | Input -> { x = n.position.x; y = cy }

/// 两点之间的三次贝塞尔路径（水平切线），供边与拖拽中的临时连线共用。
let curvePath (s: Vec2) (t: Vec2) =
    let dx = abs (t.x - s.x)
    let offset = max 40.0 (dx * 0.5)
    sprintf "M %f,%f C %f,%f %f,%f %f,%f"
        s.x s.y (s.x + offset) s.y (t.x - offset) t.y t.x t.y

/// 边的三次贝塞尔路径：从源节点右侧中点 → 目标节点左侧中点。
let edgePath (source: Node) (target: Node) =
    curvePath (handlePosition source Output) (handlePosition target Input)

/// 箭头标记定义（普通 + 选中两套）。
let arrowDefs () =
    Svg.defs [
        svg.children [
            Svg.marker [
                svg.id "fabdraw-arrow"
                svg.viewBox (0, 0, 10, 10)
                svg.markerWidth 8
                svg.markerHeight 8
                svg.custom ("refX", 9)
                svg.custom ("refY", 5)
                svg.custom ("orient", "auto-start-reverse")
                svg.custom ("markerUnits", "strokeWidth")
                svg.children [
                    Svg.path [
                        svg.d "M 0 0 L 10 5 L 0 10 z"
                        svg.fill "#6b7280"
                    ]
                ]
            ]
            Svg.marker [
                svg.id "fabdraw-arrow-selected"
                svg.viewBox (0, 0, 10, 10)
                svg.markerWidth 8
                svg.markerHeight 8
                svg.custom ("refX", 9)
                svg.custom ("refY", 5)
                svg.custom ("orient", "auto-start-reverse")
                svg.custom ("markerUnits", "strokeWidth")
                svg.children [
                    Svg.path [
                        svg.d "M 0 0 L 10 5 L 0 10 z"
                        svg.fill "#2563eb"
                    ]
                ]
            ]
        ]
    ]

/// 渲染单条边。
let renderEdge
    (selected: bool)
    (onMouseDown: EdgeId -> Browser.Types.MouseEvent -> unit)
    (nodes: Map<NodeId, Node>)
    (e: Edge) =
    match nodes.TryFind e.source.nodeId, nodes.TryFind e.target.nodeId with
    | Some s, Some t ->
        let d = edgePath s t
        let stroke =
            if selected then "#2563eb" else e.style.stroke
        let marker =
            if selected then "url(#fabdraw-arrow-selected)"
            else "url(#fabdraw-arrow)"
        Svg.g [
            svg.custom ("data-edge-id", e.id)
            svg.onMouseDown (fun ev -> onMouseDown e.id ev)
            svg.children [
                // 透明粗路径：扩大点击命中区域，方便点中较细的线段。
                Svg.path [
                    svg.d d
                    svg.fill "none"
                    svg.stroke "transparent"
                    svg.strokeWidth 12.0
                    svg.custom ("vectorEffect", "non-scaling-stroke")
                    svg.custom ("cursor", "pointer")
                ]
                // 可见线段。
                Svg.path [
                    svg.d d
                    svg.fill "none"
                    svg.stroke stroke
                    svg.strokeWidth e.style.strokeWidth
                    svg.custom ("vectorEffect", "non-scaling-stroke")
                    svg.custom ("markerEnd", marker)
                    svg.custom ("pointerEvents", "none")
                ]
            ]
        ]
        |> Some
    | _ -> None

/// 渲染单个节点（含文本与连接柄）。nodeMouseDown 由上层注入交互。
let renderNode
    (selected: bool)
    (onMouseDown: NodeId -> Browser.Types.MouseEvent -> unit)
    (onHandleMouseDown: NodeId -> HandleSide -> Browser.Types.MouseEvent -> unit)
    (n: Node)
    =
    // 连接柄：左右各一个小圆点，带透明扩大命中区；从柄上拖拽即建立连线。
    let renderHandle side =
        let p = handlePosition n side
        Svg.g [
            svg.custom ("cursor", "crosshair")
            svg.onMouseDown (fun ev -> onHandleMouseDown n.id side ev)
            svg.children [
                Svg.circle [
                    svg.cx p.x; svg.cy p.y; svg.r 8.0
                    svg.fill "transparent"
                ]
                Svg.circle [
                    svg.cx p.x; svg.cy p.y; svg.r 4.0
                    svg.fill "#ffffff"
                    svg.stroke "#2563eb"
                    svg.strokeWidth 1.5
                    svg.custom ("vectorEffect", "non-scaling-stroke")
                    svg.custom ("pointerEvents", "none")
                ]
            ]
        ]
    Svg.g [
        svg.key n.id
        svg.custom ("data-node-id", n.id)
        svg.custom ("cursor", "move")
        svg.onMouseDown (fun ev -> onMouseDown n.id ev)
        svg.children [
            Shapes.renderShape n selected
            Shapes.renderLabel n
            renderHandle Output
            renderHandle Input
        ]
    ]

/// 背景网格（点阵）。
let gridDefs (spacing: int) (world: {| zoom: float; offset: Vec2 |}) =
    // 用 pattern 实现，平移时跟随世界坐标；zoom 由外层 <g> 统一处理。
    let size = float spacing
    Svg.pattern [
        svg.id "fabdraw-grid"
        svg.width size
        svg.height size
        svg.custom ("patternUnits", "userSpaceOnUse")
        svg.custom (
            "patternTransform",
            sprintf "translate(%f,%f)" world.offset.x world.offset.y
        )
        svg.children [
            Svg.circle [
                svg.cx 1
                svg.cy 1
                svg.r 1
                svg.fill "#d1d5db"
            ]
        ]
    ]
