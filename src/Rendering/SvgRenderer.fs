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
    /// 始终使用节点自身的填充/描边色；选中态由外层的包围盒指示，不覆盖原色。
    let renderShape (n: Node) =
        match n.shape with
        | Rectangle ->
            Svg.rect [
                svg.x n.position.x
                svg.y n.position.y
                svg.width n.size.x
                svg.height n.size.y
                svg.fill n.style.fill
                svg.stroke n.style.stroke
                svg.strokeWidth n.style.strokeWidth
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
                svg.stroke n.style.stroke
                svg.strokeWidth n.style.strokeWidth
            ]
        | Ellipse ->
            let c = Rect.center n.Bounds
            Svg.ellipse [
                svg.cx c.x
                svg.cy c.y
                svg.rx (n.size.x / 2.0)
                svg.ry (n.size.y / 2.0)
                svg.fill n.style.fill
                svg.stroke n.style.stroke
                svg.strokeWidth n.style.strokeWidth
            ]
        | Diamond ->
            Svg.polygon [
                svg.points (diamondPoints n)
                svg.fill n.style.fill
                svg.stroke n.style.stroke
                svg.strokeWidth n.style.strokeWidth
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

/// 形状缩略图（用于工具栏「添加节点」选择面板等 UI 图标）。
/// 在以 (cx, cy) 为中心、w × h 的包围盒内绘制形状轮廓，
/// 描边/填充用 currentColor / none，跟随当前文字主题色。
let shapeIcon (cx: float) (cy: float) (w: float) (h: float) (shape: NodeShape) =
    let x = cx - w / 2.0
    let y = cy - h / 2.0
    let common =
        [ svg.fill "none"
          svg.stroke "currentColor"
          svg.strokeWidth 1.5 ]
    match shape with
    | Rectangle -> Svg.rect (common @ [ svg.x x; svg.y y; svg.width w; svg.height h ])
    | RoundedRectangle r ->
        Svg.rect (common @ [ svg.x x; svg.y y; svg.width w; svg.height h; svg.rx r; svg.ry r ])
    | Ellipse ->
        Svg.ellipse (common @ [ svg.cx cx; svg.cy cy; svg.rx (w / 2.0); svg.ry (h / 2.0) ])
    | Diamond ->
        let pts =
            [ (cx, y); (x + w, cy); (cx, y + h); (x, cy) ]
        Svg.polygon (common @ [ svg.points pts ])

/// 节点调整大小柄：4 个角（双向）+ 4 条边中点（仅改宽或仅改高）。
type ResizeHandle =
    | TopLeft
    | TopRight
    | BottomRight
    | BottomLeft
    | Top
    | Right
    | Bottom
    | Left

/// 调整柄在选中虚线框（外扩 pad）上的锚点（世界坐标）。
/// 角柄位于虚线框四个角、边柄位于四条边中点，共同构成完整缩放框。
let resizeHandlePosition (n: Node) (h: ResizeHandle) : Vec2 =
    let pad = 10.0
    let left = n.position.x
    let right = n.position.x + n.size.x
    let top = n.position.y
    let bottom = n.position.y + n.size.y
    let cx = n.position.x + n.size.x / 2.0
    let cy = n.position.y + n.size.y / 2.0
    match h with
    | TopLeft -> { x = left - pad; y = top - pad }
    | TopRight -> { x = right + pad; y = top - pad }
    | BottomRight -> { x = right + pad; y = bottom + pad }
    | BottomLeft -> { x = left - pad; y = bottom + pad }
    | Top -> { x = cx; y = top - pad }
    | Right -> { x = right + pad; y = cy }
    | Bottom -> { x = cx; y = bottom + pad }
    | Left -> { x = left - pad; y = cy }

/// 调整柄对应的鼠标光标（CSS）。
let resizeHandleCursor (h: ResizeHandle) : string =
    match h with
    | TopLeft | BottomRight -> "nwse-resize"
    | TopRight | BottomLeft -> "nesw-resize"
    | Top | Bottom -> "ns-resize"
    | Left | Right -> "ew-resize"

/// 从节点中心沿给定方向发射射线，返回射线与形状轮廓的交点（世界坐标）。
/// 相比直接取包围盒角/边点，这样锚点始终贴合真实形状边缘：矩形结果与
/// 包围盒一致，椭圆/菱形的对角锚点会落在轮廓上而非悬浮在包围盒角外。
let shapeBoundary (n: Node) (dir: Vec2) : Vec2 =
    let c = Rect.center n.Bounds
    let hw = n.size.x / 2.0   // 半宽
    let hh = n.size.y / 2.0   // 半高
    let dx = dir.x
    let dy = dir.y
    // 射线参数 t：交点 = center + dir * t。
    let t =
        match n.shape with
        | Rectangle -> min (hw / abs dx) (hh / abs dy)
        | RoundedRectangle radius ->
            // 夹取圆角半径，避免超过半宽/半高。
            let r = min radius (min hw hh)
            let sx = if dx >= 0.0 then 1.0 else -1.0
            let sy = if dy >= 0.0 then 1.0 else -1.0
            // 先按直边矩形求交；若直边交点同时越过 x、y 的圆角带（落在角区），
            // 说明射线从圆角圆弧穿出，改求与该角圆角圆的交点。
            let tRect = min (hw / abs dx) (hh / abs dy)
            let xr = dx * tRect         // 直边交点（相对节点中心）
            let yr = dy * tRect
            if abs xr > hw - r && abs yr > hh - r then
                // 求射线 dir*t 与该角圆角圆（圆心 o、半径 r）的交点：
                // |dir|²·t² - 2(dir·o)·t + (|o|² - r²) = 0，取穿出的较大根。
                // dir 不一定是单位向量（角端口方向为 (±hw,±hh)），故用完整二次式。
                let ox = sx * (hw - r)   // 该角圆角圆心（相对节点中心）
                let oy = sy * (hh - r)
                let a = dx * dx + dy * dy
                let b = dx * ox + dy * oy
                let c = ox * ox + oy * oy - r * r
                (b + sqrt (b * b - a * c)) / a
            else
                tRect
        | Ellipse ->
            // 椭圆 (x/a)^2 + (y/b)^2 = 1：t = 1 / sqrt((dx/a)^2 + (dy/b)^2)。
            1.0 / sqrt ((dx / hw) ** 2.0 + (dy / hh) ** 2.0)
        | Diamond ->
            // 菱形 |x|/hw + |y|/hh = 1：t = 1 / (|dx|/hw + |dy|/hh)。
            1.0 / (abs dx / hw + abs dy / hh)
    { x = c.x + dx * t; y = c.y + dy * t }

/// 节点某一端口的世界坐标：沿该端口方向射线与形状轮廓的交点。
/// 边端口沿轴向外方向；角端口沿「中心 → 包围盒角」(±hw, ±hh) 方向，
/// 使宽高不等时角锚点仍落在形状角部（矩形角、菱形边中点、椭圆弧角），
/// 而非按固定 45° 集中到较长一侧。方向无需归一化，求交公式按比例缩放，
/// 宽高相等时与固定 45° 完全一致。
let portPosition (n: Node) (port: PortSide) : Vec2 =
    let hw = n.size.x / 2.0
    let hh = n.size.y / 2.0
    let dir =
        match port with
        | PortSide.Left -> Vec2.create -1.0 0.0
        | PortSide.Right -> Vec2.create 1.0 0.0
        | PortSide.Top -> Vec2.create 0.0 -1.0
        | PortSide.Bottom -> Vec2.create 0.0 1.0
        | PortSide.TopLeft -> Vec2.create (-hw) (-hh)
        | PortSide.TopRight -> Vec2.create hw (-hh)
        | PortSide.BottomLeft -> Vec2.create (-hw) hh
        | PortSide.BottomRight -> Vec2.create hw hh
    shapeBoundary n dir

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

/// 箭头标记定义。填充用 context-stroke：箭头自动继承所属线段的描边色，
/// 这样用户自定义线色时箭头跟随，选中态也无需单独的蓝色箭头。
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
                        svg.custom ("fill", "context-stroke")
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
                // 选中指示：线下方叠一条半透明蓝色粗线作为光晕，不覆盖线自身颜色。
                if selected then
                    Svg.path [
                        svg.d d
                        svg.fill "none"
                        svg.stroke "#2563eb"
                        svg.strokeWidth (e.style.strokeWidth + 6.0)
                        svg.custom ("vectorEffect", "non-scaling-stroke")
                        svg.custom ("opacity", 0.25)
                        svg.custom ("strokeLinecap", "round")
                        svg.custom ("pointerEvents", "none")
                    ]
                // 可见线段（始终使用边自身颜色；箭头经 context-stroke 跟随）。
                Svg.path [
                    svg.d d
                    svg.fill "none"
                    svg.stroke e.style.stroke
                    svg.strokeWidth e.style.strokeWidth
                    svg.custom ("vectorEffect", "non-scaling-stroke")
                    svg.custom ("markerEnd", "url(#fabdraw-arrow)")
                    svg.custom ("pointerEvents", "none")
                ]
                // 标签：曲线中点居中，白色描边 halo 保证在线段上可读；
                // 不拦截指针事件，双击落到线段上。颜色用边自身文字色。
                if not hideLabel && e.label.Trim().Length > 0 then
                    let anchor = edgeLabelAnchor s t e
                    Svg.text [
                        svg.x anchor.x
                        svg.y anchor.y
                        svg.fill e.style.textColor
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

/// 边的端点角色：源端或目标端（拖动改接时区分改哪一头）。
type EdgeEnd =
    | EdgeSource
    | EdgeTarget

/// 选中边两端的拖拽手柄：按住可把该端点改接到其它节点的任意锚点。
/// 返回 None 表示边的某一端节点缺失（数据异常）。
let renderEdgeEndpoints
    (onEndMouseDown: EdgeId -> EdgeEnd -> Browser.Types.MouseEvent -> unit)
    (nodes: Map<NodeId, Node>)
    (e: Edge)
    =
    match nodes.TryFind e.source.nodeId, nodes.TryFind e.target.nodeId with
    | Some s, Some t ->
        let ends =
            [ EdgeSource, portPosition s e.source.port
              EdgeTarget, portPosition t e.target.port ]
        ends
        |> List.map (fun (endRole, p) ->
            Svg.g [
                svg.custom ("cursor", "crosshair")
                svg.onMouseDown (fun ev -> onEndMouseDown e.id endRole ev)
                svg.children [
                    // 透明扩大命中区。
                    Svg.circle [
                        svg.cx p.x; svg.cy p.y; svg.r 10.0
                        svg.fill "transparent"
                    ]
                    // 可见手柄：蓝色实心圆带白边，压在端点上方。
                    Svg.circle [
                        svg.cx p.x; svg.cy p.y; svg.r 5.0
                        svg.fill "#2563eb"
                        svg.stroke "#ffffff"
                        svg.strokeWidth 2.0
                        svg.custom ("vectorEffect", "non-scaling-stroke")
                        svg.custom ("pointerEvents", "none")
                    ]
                ]
            ])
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
    // 命中区仅朝斜外侧（远离形状角）延伸，与边柄「向外细条」同理：
    // 角连接锚点命中圆（r=9，中心在形状角）与角柄中心相距 pad*√2≈14.1，
    // 命中区若向内扩就会吞掉角锚点，故仅覆盖可见方块及更外侧区域。
    let renderResize h =
        let p = resizeHandlePosition n h
        // 各角柄的外侧方向（命中区只朝该方向延伸）。
        let ox, oy =
            match h with
            | TopLeft -> -1.0, -1.0
            | TopRight -> 1.0, -1.0
            | BottomLeft -> -1.0, 1.0
            | _ -> 1.0, 1.0
        // 命中方块：从柄中心沿外侧方向取 12，覆盖可见方块（半宽 4）及其外侧。
        let hitX = if ox < 0.0 then p.x - 12.0 else p.x
        let hitY = if oy < 0.0 then p.y - 12.0 else p.y
        Svg.g [
            svg.custom ("cursor", resizeHandleCursor h)
            svg.onMouseDown (fun ev -> onResizeMouseDown n.id h ev)
            svg.children [
                Svg.rect [
                    svg.x hitX; svg.y hitY
                    svg.width 12.0; svg.height 12.0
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
    // 选中包围盒：外扩的蓝色虚线矩形，独立于形状本身（不覆盖其填充/描边色），
    // 让用户修改样式时能即时看到形状真实颜色。pad 也决定边缩放柄与连线端口的间距。
    let pad = 10.0
    let selectionOutline =
        Svg.rect [
            svg.x (n.position.x - pad)
            svg.y (n.position.y - pad)
            svg.width (n.size.x + pad * 2.0)
            svg.height (n.size.y + pad * 2.0)
            svg.rx 3.0
            svg.fill "none"
            svg.stroke "#2563eb"
            svg.strokeWidth 1.5
            svg.custom ("strokeDasharray", "6 4")
            svg.custom ("vectorEffect", "non-scaling-stroke")
            svg.custom ("pointerEvents", "none")
        ]
    // 边调整柄：贴在虚线框四条边中点，拖拽可只改宽（左/右）或只改高（上/下）。
    // 位置在虚线框（外扩 pad）上，远离形状边缘中点的连线端口；命中区做成
    // 「向外延伸的细条」，不向内伸入锚点命中圆，两者沿中心线上首尾相接不重叠。
    let renderEdgeResize (h: ResizeHandle) =
        let cx = n.position.x + n.size.x / 2.0
        let cy = n.position.y + n.size.y / 2.0
        let left = n.position.x - pad
        let right = n.position.x + n.size.x + pad
        let top = n.position.y - pad
        let bottom = n.position.y + n.size.y + pad
        let horizontal = h = Top || h = Bottom
        // 柄条中心。
        let px, py =
            match h with
            | Top -> cx, top
            | Bottom -> cx, bottom
            | Left -> left, cy
            | _ -> right, cy
        // 可见小条：横向柄为水平条（改高），纵向柄为竖直条（改宽）。
        let bar =
            if horizontal then
                Svg.rect [
                    svg.x (px - 6.0); svg.y (py - 1.5)
                    svg.width 12.0; svg.height 3.0
                    svg.rx 1.5; svg.fill "#ffffff"; svg.stroke "#2563eb"; svg.strokeWidth 1.5
                    svg.custom ("vectorEffect", "non-scaling-stroke"); svg.custom ("pointerEvents", "none")
                ]
            else
                Svg.rect [
                    svg.x (px - 1.5); svg.y (py - 6.0)
                    svg.width 3.0; svg.height 12.0
                    svg.rx 1.5; svg.fill "#ffffff"; svg.stroke "#2563eb"; svg.strokeWidth 1.5
                    svg.custom ("vectorEffect", "non-scaling-stroke"); svg.custom ("pointerEvents", "none")
                ]
        // 命中区：沿柄条方向宽 16（好抓），垂直方向仅「向外」延伸 8、向内 1，
        // 避免盖住内侧的连线端口（端口命中圆半径 9，与此处内界恰好相接）。
        let hit =
            match h with
            | Top ->
                Svg.rect [ svg.x (px - 8.0); svg.y (py - 8.0); svg.width 16.0; svg.height 9.0; svg.fill "transparent" ]
            | Bottom ->
                Svg.rect [ svg.x (px - 8.0); svg.y (py - 1.0); svg.width 16.0; svg.height 9.0; svg.fill "transparent" ]
            | Left ->
                Svg.rect [ svg.x (px - 8.0); svg.y (py - 8.0); svg.width 9.0; svg.height 16.0; svg.fill "transparent" ]
            | _ ->
                Svg.rect [ svg.x (px - 1.0); svg.y (py - 8.0); svg.width 9.0; svg.height 16.0; svg.fill "transparent" ]
        Svg.g [
            svg.custom ("cursor", resizeHandleCursor h)
            svg.onMouseDown (fun ev -> onResizeMouseDown n.id h ev)
            svg.children [ hit; bar ]
        ]
    Svg.g [
        svg.key n.id
        svg.custom ("data-node-id", n.id)
        svg.custom ("cursor", "move")
        svg.onMouseEnter (fun _ -> onMouseEnter n.id)
        svg.onMouseLeave (fun _ -> onMouseLeave n.id)
        svg.onMouseDown (fun ev -> onMouseDown n.id ev)
        svg.children [
            Shapes.renderShape n
            if selected then selectionOutline
            if not hideLabel then Shapes.renderLabel n
            // 连接端口：悬停时显示（选中节点也保留，便于连续连线）。
            if showPorts then
                yield! PortSide.all |> List.map renderPort
            // 调整柄置于最上层；仅选中节点显示。角柄双向缩放，边柄单轴缩放。
            if selected then
                yield!
                    [ TopLeft; TopRight; BottomRight; BottomLeft ]
                    |> List.map renderResize
                yield!
                    [ Top; Right; Bottom; Left ]
                    |> List.map renderEdgeResize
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
                // 颜色通过 CSS class 跟随 UI 主题变量（CSS 中的 fill 支持 var()，
                // 且优先级高于 presentation 属性）。
                svg.custom ("className", "fabdraw-grid-dot")
            ]
        ]
    ]
