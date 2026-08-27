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

        // 选中指示：蓝色加粗虚线边框。
        let dashArray = "none"
            // if selected then "8 1" else "none"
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
                svg.custom ("strokeDasharray", dashArray)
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
                svg.custom ("strokeDasharray", dashArray)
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
                svg.custom ("strokeDasharray", dashArray)
            ]
        | Diamond ->
            Svg.polygon [
                svg.points (diamondPoints n)
                svg.fill n.style.fill
                svg.stroke stroke
                svg.strokeWidth strokeWidth
                svg.custom ("strokeDasharray", dashArray)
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

/// 节点调整大小柄：仅 4 个角（上/下/左/右边缘中点保留给连线端口）。
type ResizeHandle =
    | TopLeft
    | TopRight
    | BottomRight
    | BottomLeft

/// 调整柄在节点包围盒上的锚点（世界坐标）。
let resizeHandlePosition (n: Node) (h: ResizeHandle) : Vec2 =
    let left = n.position.x
    let right = n.position.x + n.size.x
    let top = n.position.y
    let bottom = n.position.y + n.size.y
    match h with
    | TopLeft -> { x = left; y = top }
    | TopRight -> { x = right; y = top }
    | BottomRight -> { x = right; y = bottom }
    | BottomLeft -> { x = left; y = bottom }

/// 调整柄对应的鼠标光标（CSS）。
let resizeHandleCursor (h: ResizeHandle) : string =
    match h with
    | TopLeft | BottomRight -> "nwse-resize"
    | TopRight | BottomLeft -> "nesw-resize"

/// 节点某一端口的世界坐标（边缘中点）。
let portPosition (n: Node) (port: PortSide) : Vec2 =
    PortSide.positionOn n.Bounds port

/// 两次贝塞尔之间沿各自端口外方向的控制点偏移量。
let private controlOffset (s: Vec2) (t: Vec2) (sp: PortSide) (tp: PortSide) =
    let dist =
        Vec2.create (abs (t.x - s.x)) (abs (t.y - s.y))
    // 沿出/入方向各取距离，保证垂直连线时切线竖直；取分量最大值避免过短。
    let d = max 40.0 (max dist.x dist.y * 0.5)
    // 两个控制点都沿各自端口的外方向（远离节点），曲线从外部接近目标：
    // 终点切线 t - c2 指向节点内，markerEnd 箭头自然朝向目标节点。
    let c1 = s + PortSide.outward sp * d
    let c2 = t + PortSide.outward tp * d
    c1, c2

/// 两点之间带端口切线的三次贝塞尔路径，供边与拖拽中的临时连线共用。
let curvePath (s: Vec2) (t: Vec2) (sp: PortSide) (tp: PortSide) =
    let c1, c2 = controlOffset s t sp tp
    sprintf "M %f,%f C %f,%f %f,%f %f,%f"
        s.x s.y c1.x c1.y c2.x c2.y t.x t.y

/// 边的三次贝塞尔路径：按源/目标端点记录的端口出入。
let edgePath (source: Node) (target: Node) (e: Edge) =
    let s = portPosition source e.source.port
    let t = portPosition target e.target.port
    curvePath s t e.source.port e.target.port

/// 边标签锚点：与 curvePath 相同的三次贝塞尔参数，取 t=0.5 的曲线中点。
let edgeLabelAnchor (source: Node) (target: Node) (e: Edge) : Vec2 =
    let s = portPosition source e.source.port
    let t = portPosition target e.target.port
    let c1, c2 = controlOffset s t e.source.port e.target.port
    (s + c1 * 3.0 + c2 * 3.0 + t) * 0.125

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

/// 渲染单条边。hideLabel 为 true 时不画标签（内联编辑中由输入框接管）。
let renderEdge
    (selected: bool)
    (hideLabel: bool)
    (onMouseDown: EdgeId -> Browser.Types.MouseEvent -> unit)
    (nodes: Map<NodeId, Node>)
    (e: Edge) =
    match nodes.TryFind e.source.nodeId, nodes.TryFind e.target.nodeId with
    | Some s, Some t ->
        let d = edgePath s t e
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
                // 标签：曲线中点居中，白色描边 halo 保证在线段上可读；
                // 不拦截指针事件，双击落到线段上。
                if not hideLabel && e.label.Trim().Length > 0 then
                    let anchor = edgeLabelAnchor s t e
                    Svg.text [
                        svg.x anchor.x
                        svg.y anchor.y
                        svg.fill (if selected then "#2563eb" else "#374151")
                        svg.fontSize 12
                        svg.custom ("textAnchor", "middle")
                        svg.custom ("dominantBaseline", "central")
                        svg.custom ("paintOrder", "stroke")
                        svg.custom ("stroke", "#ffffff")
                        svg.custom ("strokeWidth", 3)
                        svg.custom ("vectorEffect", "non-scaling-stroke")
                        svg.custom ("pointerEvents", "none")
                        svg.text e.label
                    ]
            ]
        ]
        |> Some
    | _ -> None

/// 渲染单个节点（含文本、连接柄与调整大小柄）。事件由上层注入交互。
/// hideLabel 为 true 时不画标题（内联编辑中由输入框接管）。
/// showPorts：悬停（或连线拖拽悬停目标）时显示四个连接端口。
/// showResize：选中时显示四个角的调整大小柄。
let renderNode
    (selected: bool)
    (hideLabel: bool)
    (showPorts: bool)
    (onMouseEnter: NodeId -> unit)
    (onMouseLeave: NodeId -> unit)
    (onMouseDown: NodeId -> Browser.Types.MouseEvent -> unit)
    (onPortMouseDown: NodeId -> PortSide -> Browser.Types.MouseEvent -> unit)
    (onResizeMouseDown: NodeId -> ResizeHandle -> Browser.Types.MouseEvent -> unit)
    (n: Node)
    =
    // 连接端口：4 个边缘中点小圆点，带透明扩大命中区；从柄上拖拽即建立连线。
    let renderPort port =
        let p = portPosition n port
        Svg.g [
            svg.custom ("cursor", "crosshair")
            svg.onMouseDown (fun ev -> onPortMouseDown n.id port ev)
            svg.children [
                Svg.circle [
                    svg.cx p.x; svg.cy p.y; svg.r 9.0
                    svg.fill "transparent"
                ]
                Svg.circle [
                    svg.cx p.x; svg.cy p.y; svg.r 4.5
                    svg.fill "#ffffff"
                    svg.stroke "#2563eb"
                    svg.strokeWidth 1.5
                    svg.custom ("vectorEffect", "non-scaling-stroke")
                    svg.custom ("pointerEvents", "none")
                ]
            ]
        ]
    // 调整大小柄：仅选中时显示；白色小方块带蓝色描边，透明扩大命中区。
    let renderResize h =
        let p = resizeHandlePosition n h
        Svg.g [
            svg.custom ("cursor", resizeHandleCursor h)
            svg.onMouseDown (fun ev -> onResizeMouseDown n.id h ev)
            svg.children [
                Svg.rect [
                    svg.x (p.x - 8.0); svg.y (p.y - 8.0)
                    svg.width 16.0; svg.height 16.0
                    svg.fill "transparent"
                ]
                Svg.rect [
                    svg.x (p.x - 4.0); svg.y (p.y - 4.0)
                    svg.width 8.0; svg.height 8.0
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
        svg.onMouseEnter (fun _ -> onMouseEnter n.id)
        svg.onMouseLeave (fun _ -> onMouseLeave n.id)
        svg.onMouseDown (fun ev -> onMouseDown n.id ev)
        svg.children [
            Shapes.renderShape n selected
            if not hideLabel then Shapes.renderLabel n
            // 连接端口：悬停时显示（选中节点也保留，便于连续连线）。
            if showPorts then
                yield! PortSide.all |> List.map renderPort
            // 调整柄置于最上层；仅选中节点显示。
            if selected then
                yield!
                    [ TopLeft; TopRight; BottomRight; BottomLeft ]
                    |> List.map renderResize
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
