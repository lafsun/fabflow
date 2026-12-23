module FabFlow.Interaction.State

open Fable.Core
open Feliz
open Elmish
open Elmish.React
open Browser
open FabFlow.Core.Geometry
open FabFlow.Core.Diagram
open FabFlow.Rendering.SvgRenderer

/// 视口：世界坐标 → 屏幕坐标的变换。
/// screen = world * zoom + offset
type Viewport =
    { zoom: float
      offset: Vec2 }

    static member Default =
        { zoom = 1.0; offset = Vec2.create 60.0 60.0 }

/// UI 主题（对应 <html data-theme="...">）。
type Theme =
    | Light
    | Dark
    | Metro

    static member fromString (s: string) =
        match s with
        | "dark" -> Dark
        | "metro" -> Metro
        | _ -> Light

    member this.id =
        match this with
        | Light -> "light"
        | Dark -> "dark"
        | Metro -> "metro"

    member this.label =
        match this with
        | Light -> "浅色"
        | Dark -> "深色"
        | Metro -> "Metro"

    static member all = [ Light; Dark; Metro ]

/// 顶部菜单栏当前展开的下拉菜单。
type OpenMenu =
    | MenuView
    | MenuTheme
    | MenuHelp
    | MenuShapes

/// 多节点拖拽会话数据。
type DragNodesState =
    { primaryId: NodeId
      nodeIds: Set<NodeId>
      grabOffset: Vec2
      diagramBefore: Diagram
      /// 拖拽开始时，被拖节点集合的整体包围盒（用于对齐辅助线计算）。
      boundsBefore: Rect
      /// 粘滞锁定：x / y 轴当前对齐目标 (目标坐标, 被拖候选索引, 目标节点)。
      lockX: (float * int * Node) option
      lockY: (float * int * Node) option }

/// 拖拽会话（同时服务于「拖动画布」「框选」和「拖动节点」）。
type DragSession =
    | Idle
    /// 按下但未越过阈值：记录起点、按下的主节点 id（背景为 None）、是否加选。
    | PendingDrag of
        start: Vec2 *
        primaryNodeId: NodeId option *
        additive: bool
    /// 拖动画布：last 为上一次屏幕坐标；didMove 标记是否发生过实际平移。
    | Panning of last: Vec2 * didMove: bool
    /// 框选：起点、当前点、是否加选（Shift）。
    | MarqueeSelecting of
        start: Vec2 *
        current: Vec2 *
        additive: bool
    /// 拖动节点。
    | DraggingNodes of DragNodesState
    /// 拖拽调整大小柄改变单个节点尺寸。
    | ResizingNode of
        nodeId: NodeId *
        handle: ResizeHandle *
        diagramBefore: Diagram
    /// 从节点连接端口拖出连线：源节点、源端口、当前鼠标世界坐标、悬停目标节点。
    | Connecting of
        sourceId: NodeId *
        sourcePort: PortSide *
        current: Vec2 *
        targetId: NodeId option
    /// 拖动已有边的端点改接：边 id、被拖的是哪一端、当前鼠标世界坐标、悬停目标节点。
    | Reconnecting of
        edgeId: EdgeId *
        endRole: EdgeEnd *
        current: Vec2 *
        targetId: NodeId option

/// 对齐辅助线（世界坐标系）。
type Guide =
    /// 垂直参考线 x，以及起止 y。
    | Vertical of x: float * y1: float * y2: float
    /// 水平参考线 y，以及起止 x。
    | Horizontal of y: float * x1: float * x2: float

/// 右键上下文菜单状态。
type ContextMenu =
    { screenX: float
      screenY: float
      /// 右键命中的节点（用于决定菜单项）。
      nodeId: NodeId option }

type SelectionState =
    { nodeIds: Set<NodeId>
      edgeIds: Set<EdgeId> }

    static member Empty =
        { nodeIds = Set.empty; edgeIds = Set.empty }

/// 正在内联编辑的文本目标：节点标题或边标签。
type EditTarget =
    | EditingNode of NodeId
    | EditingEdge of EdgeId

/// 撤销/重做历史。past 为更早的状态，future 为被撤销的状态。
type History =
    { past: Diagram list
      future: Diagram list }

    static member Empty =
        { past = []; future = [] }

    static member Limit = 100

/// 剪贴板内容（深拷贝的节点与边，边端点引用的节点也在其中）。
type Clipboard =
    { nodes: Node list
      edges: Edge list }

type Model =
    { diagram: Diagram
      viewport: Viewport
      selection: SelectionState
      drag: DragSession
      history: History
      clipboard: Clipboard option
      /// 画布 SVG 容器的像素尺寸（由 ResizeObserver 测量）。
      canvasSize: Vec2
      /// 是否正在播放视图过渡动画（按钮缩放/适应时为 true，交互时关闭）。
      animating: bool
      /// 空格键是否按住。按住时空格+左键拖拽平移画布。
      spaceDown: bool
      /// 是否显示网格。
      showGrid: bool
      /// 是否启用网格吸附。
      snapToGrid: bool
      /// 是否显示并启用对齐辅助线（独立于网格吸附，任何时候都可用）。
      showGuides: bool
      /// 网格间距（世界单位）。
      gridSize: float
      /// 拖拽节点时的对齐辅助线（世界坐标），无对齐时为空。
      guides: Guide list
      /// 右键上下文菜单；None 表示隐藏。
      contextMenu: ContextMenu option
      /// 当前内联编辑的文本目标；None 表示未编辑。
      editing: EditTarget option
      /// 鼠标悬停的节点 id；用于只在悬停节点上显示连接端口。
      hoveredNodeId: NodeId option
      /// 当前 UI 主题。
      theme: Theme
      /// 菜单栏当前展开的下拉；None 表示收起。
      openMenu: OpenMenu option
      /// 展开下拉的锚点屏幕坐标（触发按钮位置），用于定位弹层。
      menuAnchor: Vec2
      /// 是否显示快捷键帮助面板。
      showShortcuts: bool
      /// 是否显示右侧样式面板。
      showStylePanel: bool }

type Msg =
    | NodeMouseDown of NodeId * screenX: float * screenY: float * additive: bool
    /// 在节点连接端口上按下：开始拖出一条连线。port 为源端口方位。
    | PortMouseDown of NodeId * PortSide * screenX: float * screenY: float
    /// 鼠标进入/离开节点（控制连接端口显隐）。
    | NodeHover of NodeId option
    /// 在节点调整大小柄上按下：开始拖拽改变节点尺寸。
    | ResizeMouseDown of NodeId * ResizeHandle * screenX: float * screenY: float
    /// 点击边（线段）：选中该边；additive 为 Shift/Ctrl 时切换选择。
    | EdgeMouseDown of EdgeId * additive: bool
    /// 在选中边的端点手柄上按下：开始拖动该端点改接到其它锚点。
    | EdgeEndMouseDown of EdgeId * EdgeEnd * screenX: float * screenY: float
    | BackgroundMouseDown of screenX: float * screenY: float * additive: bool
    /// 中键按下，开始平移画布。
    | StartPanning of screenX: float * screenY: float
    /// 右键呼出上下文菜单（屏幕坐标 + 命中节点 id）。
    | OpenContextMenu of screenX: float * screenY: float * nodeId: NodeId option
    | CloseContextMenu
    | MouseMove of screenX: float * screenY: float
    /// 拖拽节点到视口边缘时，按屏幕增量持续平移视口（并带动被拖节点）。
    | AutoPan of deltaScreen: Vec2
    | MouseUp
    | Wheel of screenX: float * screenY: float * deltaY: float
    | ZoomIn
    | ZoomOut
    | ZoomToActual
    /// 缩放到指定比例（zoom select 选择）。
    | SetZoom of zoom: float
    | ResetView
    | FitToView
    /// 切换 UI 主题。
    | SetTheme of Theme
    /// 菜单栏 / 工具栏：展开某个下拉（携带锚点屏幕坐标；再次点击同一菜单收起）。
    | ToggleMenu of OpenMenu * Vec2
    /// 关闭菜单栏下拉（不影响快捷键面板等 modal）。
    | CloseMenu
    /// 关闭所有展开的菜单 / 弹层（点击遮罩、Esc）。
    | CloseOverlays
    /// 打开/关闭快捷键帮助面板。
    | ToggleShortcuts
    /// 显示/隐藏右侧样式面板。
    | ToggleStylePanel
    /// 开始一次样式编辑（控件聚焦/按下时）：把编辑前快照压入历史栈一次。
    | BeginStyleEdit
    /// 实时更新所有选中节点的样式（连续拖动时不重复记历史）。
    | UpdateSelectedStyle of (NodeStyle -> NodeStyle)
    /// 实时更新所有选中边的样式（连续拖动时不重复记历史）。
    | UpdateSelectedEdgeStyle of (EdgeStyle -> EdgeStyle)
    /// 画布容器尺寸变化（ResizeObserver）。
    | CanvasResized of width: float * height: float
    /// 添加一个指定形状的节点（形状选择面板）。
    | AddNode of NodeShape
    | ClearSelection
    | DeleteSelected
    // 编辑操作
    | Undo
    | Redo
    | Copy
    | Cut
    | Paste
    | NudgeSelection of dx: float * dy: float
    | SelectAll
    | ToggleGrid
    | ToggleSnap
    | ToggleGuides
    | KeyDown of key: string * ctrlKey: bool * shiftKey: bool * targetTag: string
    | KeyUp of key: string
    // 内联文本编辑
    /// 双击进入编辑：双击命中的节点/边（二选一）。
    | StartEdit of nodeId: NodeId option * edgeId: EdgeId option
    /// 提交编辑文本（Enter / 失焦）。
    | CommitEdit of text: string
    /// 取消编辑（Escape）。
    | CancelEdit

/// 屏幕坐标 → 世界坐标（用于把鼠标事件换算到图元坐标系）。
let screenToWorld (vp: Viewport) (screen: Vec2) : Vec2 =
    { x = (screen.x - vp.offset.x) / vp.zoom
      y = (screen.y - vp.offset.y) / vp.zoom }

let private clamp (lo: float) (hi: float) (v: float) =
    max lo (min hi v)

/// 判定点击与拖拽的位移阈值（屏幕像素），用于区分「点击选择」与「拖拽」。
let private DragThreshold = 4.0

/// 节点尺寸下限（世界单位），防止调整到不可见。
let private MinNodeWidth = 48.0
let private MinNodeHeight = 32.0

/// 由两个屏幕角点构造世界坐标系下的矩形（规范化方向）。
let private worldRect (vp: Viewport) (a: Vec2) (b: Vec2) : Rect =
    let wa = screenToWorld vp a
    let wb = screenToWorld vp b
    let x = min wa.x wb.x
    let y = min wa.y wb.y
    { x = x
      y = y
      width = abs (wb.x - wa.x)
      height = abs (wb.y - wa.y) }

/// 矩形相交判定（有重叠面积即视为命中）。
let private rectsIntersect (a: Rect) (b: Rect) =
    a.x < b.x + b.width
    && a.x + a.width > b.x
    && a.y < b.y + b.height
    && a.y + a.height > b.y

/// 返回框选矩形命中的节点 id 集合。
let private nodesInRect (diagram: Diagram) (r: Rect) : Set<NodeId> =
    diagram.nodes
    |> Map.filter (fun _ n -> rectsIntersect r n.Bounds)
    |> Map.toSeq
    |> Seq.map fst
    |> Set.ofSeq

/// 世界坐标点命中的节点 id（点在包围盒内），排除指定节点。
/// 后加入 Map 的节点后绘制（在上层），故逆序优先返回上层节点。
let private nodeAtPoint (diagram: Diagram) (except: NodeId option) (p: Vec2) : NodeId option =
    // 命中包围盒向外膨胀约一个锚点半径：边锚点骑在包围盒边界上，
    // 其命中圆点有约一半（~8px）伸到包围盒外；不膨胀时鼠标停在
    // 锚点外半圈会识别不到目标节点而连不上线。
    let pad = 8.0
    diagram.nodes
    |> Map.toSeq
    |> Seq.tryFindBack (fun (id, n) ->
        (match except with
         | Some e -> id <> e
         | None -> true)
        && p.x >= n.position.x - pad
        && p.x <= n.position.x + n.size.x + pad
        && p.y >= n.position.y - pad
        && p.y <= n.position.y + n.size.y + pad)
    |> Option.map fst

/// 目标节点上离光标最近的连接端口（连线释放时吸附用）。
let private nearestPort (n: Node) (p: Vec2) : PortSide =
    PortSide.all
    |> List.minBy (fun port ->
        let q = portPosition n port
        (q.x - p.x) ** 2.0 + (q.y - p.y) ** 2.0)

/// 以光标为锚点进行缩放：保持光标处的世界点在屏幕上不动。
let zoomAt (vp: Viewport) (screen: Vec2) (factor: float) : Viewport =
    let newZoom = clamp 0.2 3.0 (vp.zoom * factor)
    let worldBefore = screenToWorld vp screen
    // 仅改 zoom（offset 不变）后，光标此刻对准的新世界点。
    let worldAfter = screenToWorld { vp with zoom = newZoom } screen
    // 把视口平移 (worldAfter - worldBefore) 使 worldBefore 重新落回光标处。
    // 该世界位移在屏幕上需乘 newZoom。
    let offset =
        vp.offset + (worldAfter - worldBefore) * newZoom
    { zoom = newZoom; offset = offset }

/// 直接缩放到精确比例（以指定屏幕点为锚点）。与 zoomAt 不同：zoom 直接取目标
/// 值本身，而不是用「当前值 × 因子」回推，避免浮点乘除把 0.5 变成
/// 0.49999999999999994——那会让缩放下拉框受控值与选项字符串（"0.5"）不匹配、
/// 回落到第一项。用于下拉选档、实际大小等「跳到精确档位」的场景。
let zoomToExact (vp: Viewport) (screen: Vec2) (target: float) : Viewport =
    let newZoom = clamp 0.2 3.0 target
    let worldBefore = screenToWorld vp screen
    let worldAfter = screenToWorld { vp with zoom = newZoom } screen
    let offset =
        vp.offset + (worldAfter - worldBefore) * newZoom
    { zoom = newZoom; offset = offset }

/// 将世界坐标吸附到网格。
let private snapValue (grid: float) (v: float) =
    if grid <= 0.0 then v else round (v / grid) * grid

/// 根据调整柄与鼠标世界坐标，计算新的节点包围盒。
/// 被拖拽的边跟随鼠标，对边保持固定；结果满足最小尺寸约束。
/// 若启用网格吸附，先对「会移动的边」吸附到网格。
let private resizedBounds
    (snap: bool)
    (grid: float)
    (start: Rect)
    (handle: ResizeHandle)
    (p: Vec2)
    : Rect =
    let snapV v =
        if snap then snapValue grid v else v
    // 各柄决定哪些边可移动。
    let movesLeft =
        handle = TopLeft || handle = BottomLeft || handle = Left
    let movesRight =
        handle = TopRight || handle = BottomRight || handle = Right
    let movesTop =
        handle = TopLeft || handle = TopRight || handle = Top
    let movesBottom =
        handle = BottomLeft || handle = BottomRight || handle = Bottom
    // 先吸附「会移动的边」（中点柄仅移动一个方向）。
    let rawLeft =
        if movesLeft then snapV p.x else start.x
    let rawRight =
        if movesRight then snapV p.x else start.x + start.width
    let rawTop =
        if movesTop then snapV p.y else start.y
    let rawBottom =
        if movesBottom then snapV p.y else start.y + start.height
    // 固定边（拖动左/上边时右/下边为锚点），据此夹住最小尺寸。
    let left, right =
        if movesLeft && not movesRight then
            min rawLeft (start.x + start.width - MinNodeWidth),
            start.x + start.width
        elif movesRight && not movesLeft then
            start.x,
            max rawRight (start.x + MinNodeWidth)
        else
            // 角柄：两边都动，以右/上边为锚夹住。
            min rawLeft (rawRight - MinNodeWidth),
            max rawRight (rawLeft + MinNodeWidth)
    let top, bottom =
        if movesTop && not movesBottom then
            min rawTop (start.y + start.height - MinNodeHeight),
            start.y + start.height
        elif movesBottom && not movesTop then
            start.y,
            max rawBottom (start.y + MinNodeHeight)
        else
            min rawTop (rawBottom - MinNodeHeight),
            max rawBottom (rawTop + MinNodeHeight)
    { x = left
      y = top
      width = right - left
      height = bottom - top }

/// 给定被拖集合的目标包围盒 `moved`（跟随鼠标的自由位置）与其它（未拖）节点，
/// 计算对齐参考线以及吸附位移。参考线出现即表示图形已实时贴到对齐位置（所见即所得）。
/// 使用粘滞（hysteresis）避免在阈值边界反复跳动：
///   enter 阈值（半个网格）才会吸附；release 阈值（一个网格）内保持已吸附状态。
/// 每轴独立；lockX/lockY 为当前锁定 (目标坐标, 被拖候选索引, 目标节点)。
/// 返回：参考线、dx、dy、新 lockX、新 lockY。
let private computeGuides
    (gridSize: float)
    (diagram: Diagram)
    (draggedIds: Set<NodeId>)
    (moved: Rect)
    (lockX: (float * int * Node) option)
    (lockY: (float * int * Node) option)
    : Guide list * float * float * (float * int * Node) option * (float * int * Node) option =
    let enter = if gridSize > 0.0 then gridSize * 0.2 else 1.0
    let release = if gridSize > 0.0 then gridSize * 0.35 else 2.0
    // 中心对齐的优先半径：中心-中心距离在此范围内时优先于边缘对齐，
    // 避免宽度相近的图形边缘先锁定而中心对齐线出不来。取 enter 的一半。
    let centerEnter = enter * 0.5
    let others =
        diagram.nodes
        |> Map.filter (fun id _ -> not (Set.contains id draggedIds))
        |> Map.toSeq |> Seq.map snd |> Seq.toList

    let candsMovedX = [ (Rect.center moved).x; moved.x; moved.x + moved.width ]
    let candsMovedY = [ (Rect.center moved).y; moved.y; moved.y + moved.height ]
    let candsTargetX (b: Rect) = [ (Rect.center b).x; b.x; b.x + b.width ]
    let candsTargetY (b: Rect) = [ (Rect.center b).y; b.y; b.y + b.height ]

    // 在某条轴上解析本帧锁定目标。
    // 1) 上一帧已锁定且仍在 release 范围内 → 保持（粘滞）；
    // 2) 否则在 enter 范围内按 (垂直间隔, 沿轴距离, 候选类型) 选最近候选。
    // 返回：(目标坐标, 被拖候选索引, 目标节点)。
    let resolveAxis
        (candsMoved: float list)
        (candsTarget: Rect -> float list)
        (perpDist: Rect -> float)
        lock =
        let distTo (target: float, mi: int) =
            abs (target - candsMoved.[mi])

        // 在阈值内收集候选，按 (垂直间隔, 沿轴距离, 候选类型) 排序。
        let collect threshold onlyCenter =
            [ for n in others do
                  let b = n.Bounds
                  for ti, target in List.indexed (candsTarget b) do
                      for mi, mv in List.indexed candsMoved do
                          let isCenter = (ti = 0 && mi = 0)
                          if (not onlyCenter || isCenter) then
                              let d = abs (target - mv)
                              if d <= threshold then
                                  yield (perpDist b, d, mi, target, n) ]
            |> List.sortBy (fun (perp, d, mi, _, _) -> (perp, d, mi))
            |> List.tryPick (fun (_, _, mi, target, n) -> Some(target, mi, n))

        // 1) 中心-中心若已在小半径 centerEnter 内 → 优先用中心（可抢占已锁定的边缘）。
        match collect centerEnter true with
        | Some _ as centerHit -> centerHit
        | None ->
            // 2) 否则保持粘滞：上一帧锁定且仍在 release 范围内 → 沿用。
            match lock with
            | Some (target, mi, node) when distTo (target, mi) <= release ->
                Some(target, mi, node)
            | _ ->
                // 3) 否则在完整 enter 阈值内选最近的任意候选（含边缘）。
                collect enter false

    // 竖直参考线（x 轴对齐）：垂直方向取 y 方向两矩形的间隔距离。
    let vSnap =
        resolveAxis candsMovedX candsTargetX (fun b ->
            let a1, a2 = moved.y, moved.y + moved.height
            let b1, b2 = b.y, b.y + b.height
            if b2 < a1 then a1 - b2
            elif a2 < b1 then b1 - a2
            else 0.0) lockX
    // 水平参考线（y 轴对齐）：垂直方向取 x 方向两矩形的间隔距离。
    let hSnap =
        resolveAxis candsMovedY candsTargetY (fun b ->
            let a1, a2 = moved.x, moved.x + moved.width
            let b1, b2 = b.x, b.x + b.width
            if b2 < a1 then a1 - b2
            elif a2 < b1 then b1 - a2
            else 0.0) lockY

    // 吸附位移：把被拖候选线平移到目标坐标。
    let dx =
        match vSnap with
        | Some (target, mi, _) -> target - candsMovedX.[mi]
        | None -> 0.0
    let dy =
        match hSnap with
        | Some (target, mi, _) -> target - candsMovedY.[mi]
        | None -> 0.0

    // 参考线画在「吸附后」的位置。
    let aligned =
        { x = moved.x + dx; y = moved.y + dy
          width = moved.width; height = moved.height }
    let vGuides =
        match vSnap with
        | Some (target, _, n) ->
            let b = n.Bounds
            let y1 = min aligned.y b.y
            let y2 = max (aligned.y + aligned.height) (b.y + b.height)
            [ Vertical(target, y1 - 8.0, y2 + 8.0) ]
        | None -> []
    let hGuides =
        match hSnap with
        | Some (target, _, n) ->
            let b = n.Bounds
            let x1 = min aligned.x b.x
            let x2 = max (aligned.x + aligned.width) (b.x + b.width)
            [ Horizontal(target, x1 - 8.0, x2 + 8.0) ]
        | None -> []

    vGuides @ hGuides, dx, dy, vSnap, hSnap

let private sampleDiagram () : Diagram =
    let n1 =
        { id = "start"
          position = Vec2.create 0.0 0.0
          size = Vec2.create 160.0 64.0
          shape = RoundedRectangle 12.0
          title = "开始"
          style = NodeStyle.Default }
    let n2 =
        { id = "process"
          position = Vec2.create 280.0 0.0
          size = Vec2.create 160.0 64.0
          shape = Rectangle
          title = "处理数据"
          style =
            { NodeStyle.Default with
                fill = "#eff6ff"
                stroke = "#3b82f6" } }
    let n3 =
        { id = "decision"
          position = Vec2.create 560.0 0.0
          size = Vec2.create 140.0 90.0
          shape = Diamond
          title = "是否通过?"
          style =
            { NodeStyle.Default with
                fill = "#fefce8"
                stroke = "#eab308" } }
    let n4 =
        { id = "end"
          position = Vec2.create 820.0 0.0
          size = Vec2.create 160.0 64.0
          shape = Ellipse
          title = "结束"
          style =
            { NodeStyle.Default with
                fill = "#f0fdf4"
                stroke = "#22c55e" } }

    let e a b =
        { id = a + "->" + b
          source = { nodeId = a; port = PortSide.Right }
          target = { nodeId = b; port = PortSide.Left }
          label = ""
          style = EdgeStyle.Default }

    Diagram.Empty
    |> Diagram.addNode n1
    |> Diagram.addNode n2
    |> Diagram.addNode n3
    |> Diagram.addNode n4
    |> Diagram.addEdge (e "start" "process")
    |> Diagram.addEdge (e "process" "decision")
    |> Diagram.addEdge (e "decision" "end")

[<Emit("localStorage.getItem($0)")>]
let private storageGet (key: string) : string = jsNative

[<Emit("try { localStorage.setItem($0, $1); } catch (e) {}")>]
let private storageSet (key: string) (value: string) : unit = jsNative

[<Emit("try { localStorage.setItem($0, $1 ? '1' : '0'); } catch (e) {}")>]
let private storageSetBool (key: string) (value: bool) : unit = jsNative

/// 读取持久化的布尔开关；未存储（null/空）时回退到默认值。
let private initialBool (key: string) (defaultVal: bool) : bool =
    let v = storageGet key
    if isNull v || v.Length = 0 then defaultVal else v = "1"

[<Emit("document.documentElement.setAttribute('data-theme', $0)")>]
let private applyTheme (themeId: string) : unit = jsNative

/// 读取上次保存的主题（index.html 引导脚本已据此设置 data-theme，这里保持一致）。
let private initialTheme () : Theme =
    Theme.fromString (storageGet "fabflow-theme")

let init () : Model * Cmd<Msg> =
    { diagram = sampleDiagram ()
      viewport = Viewport.Default
      selection = SelectionState.Empty
      drag = Idle
      history = History.Empty
      clipboard = None
      canvasSize = Vec2.zero
      animating = false
      spaceDown = false
      showGrid = initialBool "fabflow-show-grid" true
      snapToGrid = initialBool "fabflow-snap-grid" false
      showGuides = initialBool "fabflow-show-guides" true
      gridSize = 24.0
      guides = []
      contextMenu = None
      editing = None
      hoveredNodeId = None
      theme = initialTheme ()
      openMenu = None
      menuAnchor = Vec2.zero
      showShortcuts = false
      showStylePanel = initialBool "fabflow-show-stylepanel" true },
    Cmd.none

/// 把当前 diagram 推入历史栈（执行一次「可撤销操作」前调用）。
/// 清空 future；past 超过上限时丢弃最旧的记录。视口/选择不入历史。
let private commit (m: Model) : History =
    let past =
        (m.diagram :: m.history.past)
        |> List.truncate History.Limit
    { past = past; future = [] }

/// 用新 diagram 替换并自动提交历史。
let private replaceDiagram (newDiagram: Diagram) (m: Model) : Model =
    { m with diagram = newDiagram; history = commit m }

/// 生成新的短 id（节点/边）。
let private newId () =
    System.Guid.NewGuid().ToString("N").Substring(0, 8)

let rec update (msg: Msg) (model: Model) : Model * Cmd<Msg> =
    match msg with
    | PortMouseDown (id, port, sx, sy) ->
        if model.spaceDown then
            // 空格按住时让出给画布平移。
            model, Cmd.none
        else
            // 从连接端口按下：立即进入连线态（不需要阈值），并阻止冒泡触发节点拖拽。
            let world = screenToWorld model.viewport (Vec2.create sx sy)
            { model with
                drag = Connecting(id, port, world, None)
                animating = false
                contextMenu = None },
            Cmd.none

    | EdgeEndMouseDown (edgeId, endRole, sx, sy) ->
        if model.spaceDown then
            model, Cmd.none
        else
            // 在边端点手柄按下：进入改接态；阻止冒泡由渲染层处理。
            let world = screenToWorld model.viewport (Vec2.create sx sy)
            { model with
                drag = Reconnecting(edgeId, endRole, world, None)
                animating = false
                contextMenu = None },
            Cmd.none

    | NodeHover idOpt ->
        // 仅在值变化时更新，避免重复渲染。
        if model.hoveredNodeId = idOpt then
            model, Cmd.none
        else
            { model with hoveredNodeId = idOpt }, Cmd.none

    | ResizeMouseDown (id, handle, _sx, _sy) ->
        if model.spaceDown then
            // 空格按住时让出给画布平移。
            model, Cmd.none
        else
            // 从调整柄按下：立即进入调整大小态（无需阈值），选中该节点；
            // 渲染层已 stopPropagation，不会触发节点拖拽。
            { model with
                drag = ResizingNode(id, handle, model.diagram)
                selection = { nodeIds = Set.singleton id; edgeIds = Set.empty }
                animating = false
                contextMenu = None },
            Cmd.none

    | NodeMouseDown (id, sx, sy, additive) ->
        let screen = Vec2.create sx sy
        if model.spaceDown then
            // 空格按住：左键拖拽平移画布（无论点在节点还是背景）。
            { model with drag = Panning(screen, false); animating = false; contextMenu = None },
            Cmd.none
        elif additive then
            // Shift/Ctrl 点击：仅在已有选择上切换该节点，不进入拖拽。
            let nodeIds =
                if Set.contains id model.selection.nodeIds then
                    Set.remove id model.selection.nodeIds
                else
                    Set.add id model.selection.nodeIds
            { model with
                selection = { model.selection with nodeIds = nodeIds }
                drag = Idle },
            Cmd.none
        else
            // 普通点击：选中该节点，进入待定状态（越过阈值才真正拖拽，
            // 这样可保留「点击选择」语义）。
            { model with
                selection = { nodeIds = Set.singleton id; edgeIds = Set.empty }
                drag = PendingDrag(screen, Some id, false)
                animating = false },
            Cmd.none

    | EdgeMouseDown (id, additive) ->
        if model.spaceDown then
            // 空格按住时不处理边选择（交由画布平移）。
            model, Cmd.none
        elif additive then
            // Shift/Ctrl 点击：切换该边的选中状态，不影响节点选择。
            let edgeIds =
                if Set.contains id model.selection.edgeIds then
                    Set.remove id model.selection.edgeIds
                else
                    Set.add id model.selection.edgeIds
            { model with
                selection = { model.selection with edgeIds = edgeIds }
                drag = Idle },
            Cmd.none
        else
            // 普通点击：清空节点选择，仅选中该边。
            { model with
                selection = { nodeIds = Set.empty; edgeIds = Set.singleton id }
                drag = Idle
                animating = false },
            Cmd.none

    | BackgroundMouseDown (sx, sy, additive) ->
        if model.spaceDown then
            // 空格按住：左键拖拽平移画布。
            { model with
                drag = Panning(Vec2.create sx sy, false)
                animating = false
                contextMenu = None },
            Cmd.none
        else
            // 普通背景拖拽 = 框选；Shift 背景拖拽 = 加选框选。
            // 按下时不立即清空选择，待判定为纯点击（未拖拽）再清空。
            { model with
                drag = PendingDrag(Vec2.create sx sy, None, additive)
                animating = false
                contextMenu = None },
            Cmd.none

    | StartPanning (sx, sy) ->
        { model with
            drag = Panning(Vec2.create sx sy, false)
            animating = false
            contextMenu = None },
        Cmd.none

    | OpenContextMenu (sx, sy, nodeId) ->
        // 右键未选中的节点时，把它作为当前选中目标，便于菜单作用于它。
        let selection =
            match nodeId with
            | Some id when not (Set.contains id model.selection.nodeIds) ->
                { nodeIds = Set.singleton id; edgeIds = Set.empty }
            | _ -> model.selection
        { model with
            selection = selection
            drag = Idle
            contextMenu =
                Some { screenX = sx; screenY = sy; nodeId = nodeId } },
        Cmd.none

    | CloseContextMenu ->
        { model with contextMenu = None }, Cmd.none

    | MouseMove (sx, sy) ->
        let cur = Vec2.create sx sy
        match model.drag with
        | Idle -> model, Cmd.none

        | PendingDrag (start, primaryId, additive) ->
            let dist =
                ((cur.x - start.x) ** 2.0 + (cur.y - start.y) ** 2.0) ** 0.5
            if dist < DragThreshold then
                model, Cmd.none // 仍在点击阈值内，保持待定。
            else
                match primaryId with
                | Some id ->
                    // 越过阈值 → 开始拖动当前选中节点集合，id 为主锚点。
                    let draggedIds = model.selection.nodeIds
                    let primary = model.diagram.nodes.[id]
                    let world = screenToWorld model.viewport cur
                    let grab = world - primary.position
                    // 被拖集合的初始整体包围盒（用于辅助线）。
                    let boundsBefore =
                        draggedIds
                        |> Seq.choose (fun nid -> Map.tryFind nid model.diagram.nodes)
                        |> Seq.map (fun n -> n.Bounds)
                        |> Seq.reduce Rect.union
                    { model with
                        drag =
                            DraggingNodes
                                { primaryId = id
                                  nodeIds = draggedIds
                                  grabOffset = grab
                                  diagramBefore = model.diagram
                                  boundsBefore = boundsBefore
                                  lockX = None
                                  lockY = None } },
                    Cmd.none
                | None ->
                    // 背景越过阈值 → 开始框选；additive 表示 Shift 加选框选。
                    { model with
                        drag = MarqueeSelecting(start, cur, additive) },
                    Cmd.none

        | Panning (last, _) ->
            let delta = cur - last
            let didMove =
                abs delta.x > 0.0 || abs delta.y > 0.0
            { model with
                viewport = { model.viewport with offset = model.viewport.offset + delta }
                drag = Panning(cur, didMove) },
            Cmd.none

        | MarqueeSelecting (start, _, additive) ->
            { model with drag = MarqueeSelecting(start, cur, additive) },
            Cmd.none

        | DraggingNodes state ->
            // 关键：每帧都从「拖拽起始状态」出发计算绝对位置，不在上一帧结果上叠加，
            // 避免吸附位移累积导致跳动。
            let startPrimary = state.diagramBefore.nodes.[state.primaryId]
            let world = screenToWorld model.viewport cur
            let freePrimaryPos = world - state.grabOffset
            let freeDx = freePrimaryPos.x - startPrimary.position.x
            let freeDy = freePrimaryPos.y - startPrimary.position.y

            // 1) 对齐参考线（独立开关）：用「跟随鼠标的自由位置」检测对齐，
            //    不受网格吸附量化影响；命中的轴用对齐位移（对齐优先于网格）。
            //    粘滞锁定避免边界跳动。
            let freeMoved =
                { x = state.boundsBefore.x + freeDx
                  y = state.boundsBefore.y + freeDy
                  width = state.boundsBefore.width
                  height = state.boundsBefore.height }
            let guides, alignDx, alignDy, newLockX, newLockY =
                if model.showGuides then
                    computeGuides model.gridSize state.diagramBefore state.nodeIds
                        freeMoved state.lockX state.lockY
                else [], 0.0, 0.0, None, None

            // 2) 网格吸附（独立开关）：仅对未命中对齐的轴生效。
            let gridDx =
                if model.snapToGrid then
                    snapValue model.gridSize freePrimaryPos.x - startPrimary.position.x
                else freeDx
            let gridDy =
                if model.snapToGrid then
                    snapValue model.gridSize freePrimaryPos.y - startPrimary.position.y
                else freeDy

            // 3) 各轴最终位移：命中对齐 → 对齐位移；否则 → 网格/自由位移。
            let dx = if alignDx <> 0.0 then freeDx + alignDx else gridDx
            let dy = if alignDy <> 0.0 then freeDy + alignDy else gridDy

            // 4) 从起始状态一次性平移到本帧绝对位置。
            let d =
                state.nodeIds
                |> Seq.choose (fun id ->
                    Map.tryFind id state.diagramBefore.nodes
                    |> Option.map (fun n ->
                        id, { n with position = n.position + Vec2.create dx dy }))
                |> Seq.fold (fun diag (id, n) -> Diagram.addNode n diag) state.diagramBefore

            { model with
                diagram = d
                guides = guides
                drag =
                    DraggingNodes
                        { state with lockX = newLockX; lockY = newLockY } },
            Cmd.none

        | Connecting (sourceId, sourcePort, _, _) ->
            let world = screenToWorld model.viewport cur
            // 允许落到任意节点（含源节点自身，用于自环）；同端口退化边在提交时拦截。
            let targetId = nodeAtPoint model.diagram None world
            { model with drag = Connecting(sourceId, sourcePort, world, targetId) },
            Cmd.none

        | Reconnecting (edgeId, endRole, _, _) ->
            let world = screenToWorld model.viewport cur
            // 允许落到任意节点（含本端与另一端节点），支持自环与同节点换锚点；
            // 同节点同端口的退化边在提交时拦截。
            let targetId = nodeAtPoint model.diagram None world
            { model with drag = Reconnecting(edgeId, endRole, world, targetId) },
            Cmd.none

        | ResizingNode (nodeId, handle, diagramBefore) ->
            // 每帧从起始状态出发计算绝对包围盒，不在上一帧结果上叠加。
            let start = diagramBefore.nodes.[nodeId].Bounds
            let world = screenToWorld model.viewport cur
            let b =
                resizedBounds
                    model.snapToGrid model.gridSize start handle world
            let d =
                Diagram.resizeNode
                    nodeId
                    (Vec2.create b.x b.y)
                    (Vec2.create b.width b.height)
                    diagramBefore
            { model with diagram = d }, Cmd.none

    | AutoPan delta ->
        // 视口按屏幕增量平移（offset 增加时，世界内容在屏幕上反向移动）。
        // 为保持被拖节点始终跟随光标，被拖节点需按相同的世界增量反向移动，
        // 其它节点保持不动，从而实现视口跟随目标节点滚动。
        match model.drag with
        | DraggingNodes state ->
            let vp =
                { model.viewport with
                    offset = model.viewport.offset + delta }
            let worldDelta = delta * (1.0 / vp.zoom)
            let d =
                state.nodeIds
                |> Seq.choose (fun id ->
                    Map.tryFind id model.diagram.nodes
                    |> Option.map (fun n ->
                        id, { n with position = n.position - worldDelta }))
                |> Seq.fold (fun diag (id, n) -> Diagram.addNode n diag) model.diagram
            { model with viewport = vp; diagram = d },
            Cmd.none
        | _ -> model, Cmd.none

    | MouseUp ->
        let cleared = { model with guides = [] }
        match cleared.drag with
        | PendingDrag (_, primaryId, additive) ->
            // 未越过阈值 = 一次点击。
            match primaryId with
            | None when not additive ->
                // 背景普通点击：清空选择与右键菜单。
                { cleared with
                    drag = Idle
                    selection = SelectionState.Empty
                    contextMenu = None },
                Cmd.none
            | _ -> { cleared with drag = Idle; contextMenu = None }, Cmd.none

        | MarqueeSelecting (start, curEnd, additive) ->
            let hit =
                nodesInRect cleared.diagram (worldRect cleared.viewport start curEnd)
            let nodeIds =
                if additive then
                    Set.union cleared.selection.nodeIds hit
                else
                    hit
            { cleared with
                drag = Idle
                selection = { nodeIds = nodeIds; edgeIds = Set.empty } },
            Cmd.none

        | DraggingNodes state ->
            // 拖拽中已实时应用网格/对齐吸附，释放时位置即为最终位置，无需额外校准。
            if state.diagramBefore <> cleared.diagram then
                { cleared with
                    drag = Idle
                    history =
                        { past =
                              state.diagramBefore
                              :: cleared.history.past
                              |> List.truncate History.Limit
                          future = [] } },
                Cmd.none
            else
                { cleared with drag = Idle }, Cmd.none

        | ResizingNode (_, _, diagramBefore) ->
            // 调整大小结束：尺寸有变化才入撤销栈。
            if diagramBefore <> cleared.diagram then
                { cleared with
                    drag = Idle
                    history =
                        { past =
                              diagramBefore
                              :: cleared.history.past
                              |> List.truncate History.Limit
                          future = [] } },
                Cmd.none
            else
                { cleared with drag = Idle }, Cmd.none

        | Panning (_, didMove) ->
            // 平移结束；didMove 仅用于区分右键点击，这里统一复位。
            { cleared with drag = Idle }, Cmd.none

        | Connecting (sourceId, sourcePort, current, targetId) ->
            match targetId with
            | None ->
                // 未落在节点上：取消连线。
                { cleared with drag = Idle }, Cmd.none
            | Some targetId ->
                // 目标端口取目标节点上离释放点最近的端口。
                let targetPort =
                    nearestPort cleared.diagram.nodes.[targetId] current
                // 允许自环（源、目标同节点），但不能是同一个锚点（零长度退化边）。
                if sourceId = targetId && sourcePort = targetPort then
                    { cleared with drag = Idle }, Cmd.none
                else
                    // 若同源端口→目标端口的边已存在，则直接选中它，不重复创建。
                    let existing =
                        cleared.diagram.edges
                        |> Map.tryPick (fun _ e ->
                            if
                                e.source.nodeId = sourceId
                                && e.source.port = sourcePort
                                && e.target.nodeId = targetId
                                && e.target.port = targetPort
                            then
                                Some e
                            else None)
                    match existing with
                    | Some e ->
                        { cleared with
                            drag = Idle
                            selection =
                                { nodeIds = Set.empty
                                  edgeIds = Set.singleton e.id } },
                        Cmd.none
                    | None ->
                        let edge =
                            { id = newId ()
                              source = { nodeId = sourceId; port = sourcePort }
                              target = { nodeId = targetId; port = targetPort }
                              label = ""
                              style = EdgeStyle.Default }
                        { cleared with
                            drag = Idle
                            diagram = Diagram.addEdge edge cleared.diagram
                            history = commit cleared
                            selection =
                                { nodeIds = Set.empty
                                  edgeIds = Set.singleton edge.id } },
                        Cmd.none

        | Reconnecting (edgeId, endRole, current, targetId) ->
            match targetId, cleared.diagram.edges.TryFind edgeId with
            | Some tid, Some edge ->
                // 吸附到目标节点上离释放点最近的锚点。
                let newPort = nearestPort cleared.diagram.nodes.[tid] current
                // 计算改接后的端点，并保证方向合法：被拖的是源端则 source 指向新节点。
                let newSource, newTarget =
                    match endRole with
                    | EdgeSource ->
                        { edge.source with nodeId = tid; port = newPort }, edge.target
                    | EdgeTarget ->
                        edge.source, { edge.target with nodeId = tid; port = newPort }
                // 若改接后与另一条已有边完全重复，则不做改动。
                let duplicate =
                    cleared.diagram.edges
                    |> Map.exists (fun _ other ->
                        other.id <> edgeId
                        && other.source = newSource
                        && other.target = newTarget)
                // 自环允许（源、目标同节点），但不能是同一锚点（零长度退化边）。
                let degenerate =
                    newSource.nodeId = newTarget.nodeId
                    && newSource.port = newTarget.port
                if degenerate || duplicate || newSource = edge.source && newTarget = edge.target then
                    { cleared with drag = Idle }, Cmd.none
                else
                    let updated = { edge with source = newSource; target = newTarget }
                    { cleared with
                        drag = Idle
                        diagram = Diagram.addEdge updated cleared.diagram
                        history = commit cleared },
                    Cmd.none
            | _ ->
                // 未落在有效节点上：取消改接，边保持原样。
                { cleared with drag = Idle }, Cmd.none

        | _ -> { cleared with drag = Idle }, Cmd.none

    | Wheel (sx, sy, delta) ->
        // deltaY 上滚为负（放大），下滚为正（缩小）。
        let factor =
            if delta < 0.0 then 1.1
            elif delta > 0.0 then 1.0 / 1.1
            else 1.0
        { model with
            viewport =
                zoomAt
                    model.viewport
                    (Vec2.create sx sy)
                    factor
            animating = false },
        Cmd.none

    | ZoomIn ->
        { model with
            viewport = zoomAt model.viewport (model.canvasSize * 0.5) 1.2
            animating = true }, Cmd.none

    | ZoomOut ->
        { model with
            viewport = zoomAt model.viewport (model.canvasSize * 0.5) (1.0 / 1.2)
            animating = true }, Cmd.none

    | ZoomToActual ->
        // 缩放到 100%，以画布中心为锚点。
        let center = model.canvasSize * 0.5
        let vp = zoomToExact model.viewport center 1.0
        { model with viewport = vp; animating = true }, Cmd.none

    | SetZoom zoom ->
        // 缩放到指定比例（精确档位），以画布中心为锚点。
        let center = model.canvasSize * 0.5
        let vp = zoomToExact model.viewport center zoom
        { model with viewport = vp; animating = true }, Cmd.none

    | SetTheme theme ->
        applyTheme theme.id
        storageSet "fabflow-theme" theme.id
        { model with theme = theme; openMenu = None }, Cmd.none

    | ToggleMenu (menu, anchor) ->
        // 再次点击已展开的菜单则收起，否则切换为该菜单并记录锚点。
        let next =
            match model.openMenu with
            | Some m when m = menu -> None
            | _ -> Some menu
        { model with
            openMenu = next
            menuAnchor = anchor
            contextMenu = None },
        Cmd.none

    | CloseMenu ->
        // 仅收起菜单栏下拉；菜单项若本身是打开 modal 的动作（如快捷键面板），
        // 不能再用 CloseOverlays，否则会把刚打开的 modal 一并关掉。
        { model with openMenu = None }, Cmd.none

    | CloseOverlays ->
        { model with openMenu = None; showShortcuts = false; contextMenu = None },
        Cmd.none

    | ToggleShortcuts ->
        { model with
            showShortcuts = not model.showShortcuts
            openMenu = None },
        Cmd.none

    | ToggleStylePanel ->
        let v = not model.showStylePanel
        storageSetBool "fabflow-show-stylepanel" v
        { model with showStylePanel = v }, Cmd.none

    | BeginStyleEdit ->
        // 样式手势开始：压入编辑前快照一次（后续连续 onChange 不再记历史）。
        if Set.isEmpty model.selection.nodeIds && Set.isEmpty model.selection.edgeIds then
            model, Cmd.none
        else
            { model with history = commit model }, Cmd.none

    | UpdateSelectedStyle f ->
        if Set.isEmpty model.selection.nodeIds then
            model, Cmd.none
        else
            // 对所有选中节点应用样式变换；不提交历史（撤销以 BeginStyleEdit 的快照为界）。
            let nodes =
                model.selection.nodeIds
                |> Set.fold
                    (fun (ns: Map<NodeId, Node>) id ->
                        match Map.tryFind id ns with
                        | Some n -> Map.add id { n with style = f n.style } ns
                        | None -> ns)
                    model.diagram.nodes
            { model with diagram = { model.diagram with nodes = nodes } },
            Cmd.none

    | UpdateSelectedEdgeStyle f ->
        if Set.isEmpty model.selection.edgeIds then
            model, Cmd.none
        else
            // 对所有选中边应用样式变换（边只有描边色/粗细，无填充）。
            let edges =
                model.selection.edgeIds
                |> Set.fold
                    (fun (es: Map<EdgeId, Edge>) id ->
                        match Map.tryFind id es with
                        | Some e -> Map.add id { e with style = f e.style } es
                        | None -> es)
                    model.diagram.edges
            { model with diagram = { model.diagram with edges = edges } },
            Cmd.none

    | ResetView ->
        { model with viewport = Viewport.Default; animating = true }, Cmd.none

    | FitToView ->
        match Map.toList model.diagram.nodes with
        | [] -> model, Cmd.none
        | (_, first) :: rest ->
            let bounds =
                rest
                |> List.fold (fun acc (_, n) -> Rect.union acc n.Bounds) first.Bounds
            // 使用真实画布尺寸；首次测量前用 1200x800 兜底。
            let vw = if model.canvasSize.x > 0.0 then model.canvasSize.x else 1200.0
            let vh = if model.canvasSize.y > 0.0 then model.canvasSize.y else 800.0
            let t = Rect.fitTransform bounds vw vh 60.0 0.2 3.0
            { model with
                viewport = { zoom = t.zoom; offset = t.offset }
                animating = true },
            Cmd.none

    | CanvasResized (w, h) ->
        { model with canvasSize = Vec2.create w h }, Cmd.none

    | AddNode shape ->
        // 新节点放在当前视口中心附近（屏幕坐标 → 世界坐标），避免放在固定位置。
        let center =
            Vec2.create (model.canvasSize.x / 2.0) (model.canvasSize.y / 2.0)
        let node =
            { id = newId ()
              position =
                  screenToWorld
                      model.viewport
                      (center + Vec2.create -75.0 -30.0)
              size = Vec2.create 150.0 60.0
              shape = shape
              title = "新节点"
              style = NodeStyle.Default }
        { model with
            diagram = Diagram.addNode node model.diagram
            history = commit model
            selection = { nodeIds = Set.singleton node.id; edgeIds = Set.empty } },
        Cmd.none

    | ClearSelection ->
        { model with selection = SelectionState.Empty }, Cmd.none

    | DeleteSelected ->
        let noNodes = Set.isEmpty model.selection.nodeIds
        let noEdges = Set.isEmpty model.selection.edgeIds
        if noNodes && noEdges then
            model, Cmd.none
        else
            let d =
                model.selection.nodeIds
                |> Set.fold (fun diag id -> Diagram.removeNode id diag) model.diagram
            let d =
                model.selection.edgeIds
                |> Set.fold (fun diag id -> Diagram.removeEdge id diag) d
            { model with
                diagram = d
                history = commit model
                selection = SelectionState.Empty },
            Cmd.none

    | Undo ->
        match model.history.past with
        | prev :: restPast ->
            { model with
                diagram = prev
                selection = SelectionState.Empty
                history =
                    { past = restPast
                      future = model.diagram :: model.history.future } },
            Cmd.none
        | [] -> model, Cmd.none

    | Redo ->
        match model.history.future with
        | next :: restFuture ->
            { model with
                diagram = next
                selection = SelectionState.Empty
                history =
                    { past = model.diagram :: model.history.past
                      future = restFuture } },
            Cmd.none
        | [] -> model, Cmd.none

    | Copy ->
        if Set.isEmpty model.selection.nodeIds then
            model, Cmd.none
        else
            let nodes =
                model.diagram.nodes
                |> Map.filter (fun id _ -> Set.contains id model.selection.nodeIds)
                |> Map.toList
                |> List.map snd
            // 只复制两端都在选中集合内的边（避免悬空引用）。
            let edges =
                model.diagram.edges
                |> Map.filter (fun _ e ->
                    Set.contains e.source.nodeId model.selection.nodeIds
                    && Set.contains e.target.nodeId model.selection.nodeIds)
                |> Map.toList
                |> List.map snd
            { model with clipboard = Some { nodes = nodes; edges = edges } },
            Cmd.none

    | Cut ->
        if Set.isEmpty model.selection.nodeIds then
            model, Cmd.none
        else
            let clipboard =
                { nodes =
                      model.selection.nodeIds
                      |> Seq.choose (fun id -> Map.tryFind id model.diagram.nodes)
                      |> Seq.toList
                  edges =
                      model.diagram.edges
                      |> Map.filter (fun _ e ->
                          Set.contains e.source.nodeId model.selection.nodeIds
                          && Set.contains e.target.nodeId model.selection.nodeIds)
                      |> Map.toList |> List.map snd }
            let d =
                model.selection.nodeIds
                |> Set.fold (fun diag id -> Diagram.removeNode id diag) model.diagram
            { model with
                diagram = d
                history = commit model
                selection = SelectionState.Empty
                clipboard = Some clipboard },
            Cmd.none

    | Paste ->
        match model.clipboard with
        | None -> model, Cmd.none
        | Some cb when cb.nodes.IsEmpty -> model, Cmd.none
        | Some cb ->
            // 旧 id -> 新 id 的重映射。
            let idMap =
                cb.nodes
                |> List.map (fun n -> n.id, newId ())
                |> Map.ofList
            let pasteOffset = Vec2.create 24.0 24.0
            let newNodes =
                cb.nodes
                |> List.map (fun n ->
                    { n with
                        id = Map.find n.id idMap
                        position = n.position + pasteOffset })
            let newEdges =
                cb.edges
                |> List.map (fun e ->
                    { e with
                        id = newId ()
                        source =
                            { nodeId = Map.find e.source.nodeId idMap
                              port = e.source.port }
                        target =
                            { nodeId = Map.find e.target.nodeId idMap
                              port = e.target.port } })
            let d =
                (model.diagram, newNodes) ||> List.fold (fun diag n -> Diagram.addNode n diag)
                |> fun diag -> (diag, newEdges) ||> List.fold (fun diag e -> Diagram.addEdge e diag)
            let selectedIds =
                newNodes |> List.map (fun n -> n.id) |> Set.ofList
            { model with
                diagram = d
                history = commit model
                selection = { nodeIds = selectedIds; edgeIds = Set.empty } },
            Cmd.none

    | NudgeSelection (dx, dy) ->
        if Set.isEmpty model.selection.nodeIds then
            model, Cmd.none
        else
            let d =
                model.selection.nodeIds
                |> Seq.choose (fun id ->
                    Map.tryFind id model.diagram.nodes
                    |> Option.map (fun n -> id, { n with position = n.position + Vec2.create dx dy }))
                |> Seq.fold (fun diag (id, n) -> Diagram.addNode n diag) model.diagram
            { model with diagram = d },
            Cmd.none

    | SelectAll ->
        { model with
            selection =
                { nodeIds = model.diagram.nodes |> Map.toSeq |> Seq.map fst |> Set.ofSeq
                  edgeIds = Set.empty } },
        Cmd.none

    | ToggleGrid ->
        let v = not model.showGrid
        storageSetBool "fabflow-show-grid" v
        { model with showGrid = v }, Cmd.none

    | ToggleSnap ->
        let v = not model.snapToGrid
        storageSetBool "fabflow-snap-grid" v
        { model with snapToGrid = v }, Cmd.none

    | ToggleGuides ->
        let v = not model.showGuides
        storageSetBool "fabflow-show-guides" v
        { model with showGuides = v; guides = [] },
        Cmd.none

    | KeyDown (key, ctrl, _shift, targetTag) ->
        // 空格按下：进入「平移」临时模式（空格+左键拖拽）。
        if key = " " || key = "Spacebar" then
            { model with spaceDown = true }, Cmd.none
        // 在输入控件中不劫持快捷键。
        elif
            targetTag = "INPUT" || targetTag = "TEXTAREA"
        then
            model, Cmd.none
        elif ctrl && (key = "a" || key = "A") then
            update SelectAll model
        elif ctrl && (key = "z" || key = "Z") then
            update Undo model
        elif ctrl && (key = "y" || key = "Y") then
            update Redo model
        elif ctrl && (key = "c" || key = "C") then
            update Copy model
        elif ctrl && (key = "x" || key = "X") then
            update Cut model
        elif ctrl && (key = "v" || key = "V") then
            update Paste model
        elif key = "Delete" || key = "Backspace" then
            update DeleteSelected model
        elif key = "F2" then
            // 选中单个节点或单条边时，进入其文本内联编辑。
            if
                Set.count model.selection.nodeIds = 1
                && Set.isEmpty model.selection.edgeIds
            then
                update (StartEdit(Some(Seq.head model.selection.nodeIds), None)) model
            elif
                Set.count model.selection.edgeIds = 1
                && Set.isEmpty model.selection.nodeIds
            then
                update (StartEdit(None, Some(Seq.head model.selection.edgeIds))) model
            else
                model, Cmd.none
        elif key = "Escape" then
            // 优先关闭浮层；已有浮层时本帧仅关闭浮层，不清选择。
            if
                model.contextMenu.IsSome
                || model.openMenu.IsSome
                || model.showShortcuts
            then
                { model with
                    contextMenu = None
                    openMenu = None
                    showShortcuts = false },
                Cmd.none
            else
                { model with
                    selection = SelectionState.Empty
                    drag = Idle
                    contextMenu = None },
                Cmd.none
        elif key = "ArrowLeft" then
            update (NudgeSelection(-1.0, 0.0)) model
        elif key = "ArrowRight" then
            update (NudgeSelection(1.0, 0.0)) model
        elif key = "ArrowUp" then
            update (NudgeSelection(0.0, -1.0)) model
        elif key = "ArrowDown" then
            update (NudgeSelection(0.0, 1.0)) model
        else
            model, Cmd.none

    | KeyUp key ->
        if key = " " || key = "Spacebar" then
            { model with spaceDown = false }, Cmd.none
        else
            model, Cmd.none

    // 进入内联文本编辑：双击命中节点优先于边；选中目标并退出其它临时状态。
    | StartEdit (nodeId, edgeId) ->
        let target =
            match nodeId with
            | Some id -> Some(EditingNode id)
            | None ->
                match edgeId with
                | Some id -> Some(EditingEdge id)
                | None -> None
        match target with
        | None -> model, Cmd.none
        | Some t ->
            let selection =
                match t with
                | EditingNode id ->
                    { nodeIds = Set.singleton id; edgeIds = Set.empty }
                | EditingEdge id ->
                    { nodeIds = Set.empty; edgeIds = Set.singleton id }
            { model with
                editing = Some t
                selection = selection
                drag = Idle
                guides = []
                contextMenu = None },
            Cmd.none

    // 提交文本：仅当内容变化才修改并入撤销栈。
    | CommitEdit text ->
        match model.editing with
        | None -> model, Cmd.none
        | Some target ->
            let value = text.Trim()
            let newDiagram =
                match target with
                | EditingNode id -> Diagram.setNodeTitle id value model.diagram
                | EditingEdge id -> Diagram.setEdgeLabel id value model.diagram
            let committed =
                if newDiagram <> model.diagram then
                    { model with diagram = newDiagram; history = commit model }
                else
                    model
            { committed with editing = None }, Cmd.none

    // Escape：放弃编辑，不修改图表。
    | CancelEdit ->
        { model with editing = None }, Cmd.none

// 渲染层 ----------------------------------------------------------------

/// 从 MouseEvent 中取出相对 SVG 容器的坐标。
/// 注意：currentTarget 可能是 <g>/<rect> 等节点，其包围盒不是画布基准，
/// 必须统一回溯到 <svg> 根元素取 rect，否则拖拽节点会瞬间错位。
let private localPoint (ev: Browser.Types.MouseEvent) : Vec2 =
    let target =
        (ev.currentTarget :?> Browser.Types.Element)
    let rect =
        match target.closest "svg" with
        | Some svgEl -> svgEl.getBoundingClientRect ()
        | None -> target.getBoundingClientRect ()
    Vec2.create (ev.clientX - rect.left) (ev.clientY - rect.top)

let private worldTransform (vp: Viewport) =
    sprintf "translate(%f,%f) scale(%f)" vp.offset.x vp.offset.y vp.zoom

// ===== 记忆化渲染（lazyView / React.memo）=====
// 每个节点/边是一个被 memo 包裹的组件：只有当它自己的 model 部分发生变化时
// 才重建元素树并交给 React 协调；否则整个子树直接跳过（既不重算 F# 视图，也不
// 进入 DOM diff）。事件回调全部在组件内部构造，不作为 props 传入，因此不会因
// 「每次渲染都新建闭包」而破坏记忆化。

/// 节点渲染所需的非节点数据（随选择/悬停/编辑/空格平移态变化）。
/// 所有字段均为可结构比较的基本类型，未变化的节点整体跳过。
type NodeRenderFlags =
    { selected: bool
      hideLabel: bool
      showPorts: bool
      spaceDown: bool }

/// 单个节点的记忆化视图：参数为 (节点, 标志) 元组与 dispatch；
/// lazyView3 用 F# 结构相等比较该元组，dispatch 不参与比较。
let private nodeView (n: Node) (flags: NodeRenderFlags) (dispatch: Msg -> unit) =
    renderNode
        flags.selected
        flags.hideLabel
        flags.showPorts
        (fun id -> dispatch (NodeHover(Some id)))
        (fun id -> dispatch (NodeHover None))
        (fun id ev ->
            if ev.button = 0.0 && not flags.spaceDown then
                ev.preventDefault ()
                ev.stopPropagation ()
                let p = localPoint ev
                let additive = ev.shiftKey || ev.ctrlKey || ev.metaKey
                dispatch (NodeMouseDown(id, p.x, p.y, additive)))
        (fun id port ev ->
            if ev.button = 0.0 && not flags.spaceDown then
                ev.preventDefault ()
                ev.stopPropagation ()
                let p = localPoint ev
                dispatch (PortMouseDown(id, port, p.x, p.y)))
        (fun id handle ev ->
            if ev.button = 0.0 && not flags.spaceDown then
                ev.preventDefault ()
                ev.stopPropagation ()
                let p = localPoint ev
                dispatch (ResizeMouseDown(id, handle, p.x, p.y)))
        n

let private lazyNodeView = lazyView3 nodeView

/// 单条边的记忆化视图：参数为 (边, 端点节点+标志) 元组与 dispatch。
/// 边的几何只依赖源/目标两个端点节点，故仅这两个节点或边自身/标志变化时才重绘，
/// 与其它节点无关。
type EdgeRenderData =
    { edge: Edge
      source: Node
      target: Node
      selected: bool
      hideLabel: bool
      spaceDown: bool }

let private edgeView (data: EdgeRenderData) (dispatch: Msg -> unit) =
    renderEdge
        data.selected
        data.hideLabel
        (fun id ev ->
            if ev.button = 0.0 && not data.spaceDown then
                ev.preventDefault ()
                ev.stopPropagation ()
                let additive = ev.shiftKey || ev.ctrlKey || ev.metaKey
                dispatch (EdgeMouseDown(id, additive)))
        data.source
        data.target
        data.edge

let private lazyEdgeView = lazyView2 edgeView

/// ResizeObserver 在 Fable.Browser.Dom 中没有绑定类型，通过 Emit 动态构造。
[<Emit("new ResizeObserver($0)")>]
let private newResizeObserver (callback: Browser.Types.Element -> unit) : obj = jsNative

[<Emit("$0.observe($1)")>]
let private roObserve (ro: obj) (el: Browser.Types.Element) : unit = jsNative

[<Emit("$0.disconnect()")>]
let private roDisconnect (ro: obj) : unit = jsNative

[<Emit("$0.addEventListener('wheel', $1, { passive: false })")>]
let private addWheelListener (el: Browser.Types.EventTarget) (handler: Browser.Types.Event -> unit) : unit = jsNative

[<Emit("$0.removeEventListener('wheel', $1)")>]
let private removeWheelListener (el: Browser.Types.EventTarget) (handler: Browser.Types.Event -> unit) : unit = jsNative

// 拖拽期间的 window 鼠标监听用 passive:false，以便 preventDefault 生效。
// add/remove 共用同一 options 引用，确保监听器能被正确移除。
let private mouseListenerOpts =
    {| passive = false
       capture = false |}

[<Emit("$0.addEventListener($1, $2, $3)")>]
let private addMouseListener (el: Browser.Types.EventTarget) (name: string) (handler: Browser.Types.Event -> unit) (opts: obj) : unit = jsNative

[<Emit("$0.removeEventListener($1, $2, $3)")>]
let private removeMouseListener (el: Browser.Types.EventTarget) (name: string) (handler: Browser.Types.Event -> unit) (opts: obj) : unit = jsNative

[<Emit("requestAnimationFrame($0)")>]
let private raf (cb: float -> unit) : float = jsNative

[<Emit("cancelAnimationFrame($0)")>]
let private cancelRaf (id: float) : unit = jsNative

/// 从事件目标向上查找带 data-node-id 的元素，返回命中的节点 id。
[<Emit("(() => { const t = $0.target; const e = t && t.closest && t.closest('[data-node-id]'); return e ? e.getAttribute('data-node-id') : null; })()")>]
let private closestNodeId (ev: Browser.Types.Event) : string = jsNative

/// 同上，查找带 data-edge-id 的元素（双击边时使用）。
[<Emit("(() => { const t = $0.target; const e = t && t.closest && t.closest('[data-edge-id]'); return e ? e.getAttribute('data-edge-id') : null; })()")>]
let private closestEdgeId (ev: Browser.Types.Event) : string = jsNative

/// 事件目标是否落在元素 el 之外（内联编辑时判断点击是否发生在输入框外）。
[<Emit("(() => { const t = $0.target; const el = $1; return !(el && t && (t === el || (el.contains && el.contains(t)))); })()")>]
let private isOutside (ev: Browser.Types.Event) (el: Browser.Types.HTMLElement) : bool = jsNative

/// 让输入框聚焦（Fable 绑定的类型不保证 focus 可见，用 Emit 直调）。
[<Emit("$0.focus()")>]
let private elFocus (el: Browser.Types.HTMLElement) : unit = jsNative

/// 让输入框全选文本（进入编辑时便于整体替换）。
[<Emit("$0.select()")>]
let private elSelect (el: Browser.Types.HTMLInputElement) : unit = jsNative

/// 画布组件：承载 SVG、指针事件，并通过 ResizeObserver 上报真实尺寸。
[<Feliz.ReactComponent>]
let Canvas (model: Model) (dispatch: Msg -> unit) =
    let vp = model.viewport
    let svgRef = React.useRef<Browser.Types.Element option> (None)
    // 保存最新的 dispatch，供原生 wheel 监听器回调使用（dispatch 稳定，但保险起见用 ref）。
    let dispatchRef = React.useRef<Msg -> unit> dispatch
    // 记录最新鼠标屏幕坐标与画布尺寸，供边缘自动平移的 rAF 循环读取。
    let mouseRef = React.useRef<Vec2 option> None
    let sizeRef = React.useRef<Vec2> (Vec2.create 0.0 0.0)
    React.useEffect ((fun () -> dispatchRef.current <- dispatch), [| box dispatch |])

    // 挂载后建立 ResizeObserver 与非 passive 的 wheel 监听，卸载时清理。
    React.useEffect (
        (fun () ->
            match svgRef.current with
            | None -> fun () -> ()
            | Some el ->
                let measure () =
                    let r = el.getBoundingClientRect ()
                    dispatchRef.current (CanvasResized(r.width, r.height))
                // 挂载、拿到真实尺寸后适应一次（加载默认视图，带平滑过渡）。
                // 注意：只在挂载时派发一次，不能放进 measure()——否则后续
                // ResizeObserver 因窗口缩放回调时会反复打断用户的缩放/平移。
                measure ()
                dispatchRef.current FitToView
                let report _ = measure ()
                let ro = newResizeObserver report
                roObserve ro el
                // 非 passive 的 wheel 监听器，才能 preventDefault 阻止页面滚动。
                let onWheel =
                    fun (ev: Browser.Types.Event) ->
                        let wev = ev :?> Browser.Types.WheelEvent
                        let rect = el.getBoundingClientRect ()
                        let p =
                            Vec2.create
                                (wev.clientX - rect.left)
                                (wev.clientY - rect.top)
                        ev.preventDefault ()
                        dispatchRef.current (Wheel(p.x, p.y, wev.deltaY))
                addWheelListener el onWheel
                fun () ->
                    roDisconnect ro
                    removeWheelListener el onWheel),
        [||]
    )

    // 拖拽期间在 window 上监听 mousemove/mouseup，
    // 这样鼠标移出画布（到工具栏、窗口外）仍能继续拖动并正确收尾，避免状态卡死。
    let dragging =
        match model.drag with
        | Idle -> false
        | _ -> true
    React.useEffect (
        (fun () ->
            if not dragging then fun () -> ()
            else
                let pointFromClient (clientX: float) (clientY: float) =
                    match svgRef.current with
                    | Some el ->
                        let rect = el.getBoundingClientRect ()
                        Vec2.create (clientX - rect.left) (clientY - rect.top)
                    | None -> Vec2.create clientX clientY
                let onMove (ev: Browser.Types.Event) =
                    let mev = ev :?> Browser.Types.MouseEvent
                    // 阻止拖拽期间的浏览器默认行为（文本选择、SVG/图片原生拖拽虚影等），
                    // 否则原生 drag 可能抢走后续 mousemove/mouseup，导致拖拽状态无法收尾。
                    ev.preventDefault ()
                    let p = pointFromClient mev.clientX mev.clientY
                    mouseRef.current <- Some p
                    dispatchRef.current (MouseMove(p.x, p.y))
                let onUp (ev: Browser.Types.Event) =
                    ev.preventDefault ()
                    dispatchRef.current MouseUp
                // passive:false，确保 preventDefault 生效。
                addMouseListener window "mousemove" onMove (box mouseListenerOpts)
                addMouseListener window "mouseup" onUp (box mouseListenerOpts)
                fun () ->
                    removeMouseListener window "mousemove" onMove (box mouseListenerOpts)
                    removeMouseListener window "mouseup" onUp (box mouseListenerOpts)),
        [| box dragging |]
    )

    // 键盘事件挂在 window 上：不依赖画布容器获得焦点。
    // （画布 mousedown 调用了 preventDefault 会阻止默认聚焦，挂容器会导致
    //  空格平移、撤销等快捷键失效；挂 window 可彻底规避焦点问题。）
    React.useEffect (
        (fun () ->
            let tagOf (ev: Browser.Types.KeyboardEvent) =
                match ev.target :?> Browser.Types.HTMLElement with
                | null -> ""
                | el -> el.tagName
            let onKeyDown (ev: Browser.Types.Event) =
                let ke = ev :?> Browser.Types.KeyboardEvent
                let key = ke.key
                // 空格用于「平移」临时模式，阻止默认（页面滚动/按钮激活）。
                if key = " " || key = "Spacebar" then ev.preventDefault ()
                // 拦截方向键，避免页面滚动。
                if
                    key = "ArrowLeft" || key = "ArrowRight"
                    || key = "ArrowUp" || key = "ArrowDown"
                then
                    ev.preventDefault ()
                // 拦截我们接管的 Ctrl 快捷键（尤其 Ctrl+A），避免浏览器默认全选页面文本。
                let ctrl = ke.ctrlKey || ke.metaKey
                if
                    ctrl
                    && (key = "a" || key = "A" || key = "z" || key = "Z"
                        || key = "y" || key = "Y" || key = "c" || key = "C"
                        || key = "x" || key = "X" || key = "v" || key = "V")
                then
                    ev.preventDefault ()
                dispatchRef.current (KeyDown(key, ke.ctrlKey, ke.shiftKey, tagOf ke))
            let onKeyUp (ev: Browser.Types.Event) =
                let ke = ev :?> Browser.Types.KeyboardEvent
                dispatchRef.current (KeyUp ke.key)
            window.addEventListener ("keydown", onKeyDown)
            window.addEventListener ("keyup", onKeyUp)
            fun () ->
                window.removeEventListener ("keydown", onKeyDown)
                window.removeEventListener ("keyup", onKeyUp)),
        [||]
    )

    // 让 rAF 循环始终读到最新画布尺寸。
    React.useEffect (
        (fun () -> sizeRef.current <- model.canvasSize),
        [| box model.canvasSize |]
    )

    // 拖拽节点时的边缘自动平移：鼠标停在边缘区域内即持续向该方向平移视口。
    let draggingNodes =
        match model.drag with
        | DraggingNodes _ -> true
        | _ -> false
    React.useEffect (
        (fun () ->
            if not draggingNodes then fun () -> ()
            else
                // 边缘触发带宽度（屏幕像素）。
                let edge = 60.0
                // 每秒最大平移速度（屏幕像素）。
                let maxSpeed = 700.0
                let mutable rafId = 0.0
                let mutable last = -1.0
                let rec tick (t: float) =
                    rafId <- raf tick
                    if last < 0.0 then last <- t
                    let dt = (t - last) / 1000.0
                    last <- t
                    match mouseRef.current with
                    | None -> ()
                    | Some m ->
                        let size = sizeRef.current
                        if size.x > 0.0 && size.y > 0.0 then
                            // 越靠近边缘速度越大。
                            // 注意：offset 增大时世界内容在屏幕上向右/下移动（相机向左/上），
                            // 因此右/下边缘要让相机向右/下（offset 减小）取负号；左/上边缘取正号。
                            let edgeAmount (v: float) (maxv: float) =
                                if v < edge then (edge - v) / edge * maxSpeed
                                elif v > maxv - edge then -((v - (maxv - edge)) / edge * maxSpeed)
                                else 0.0
                            let sx = edgeAmount m.x size.x
                            let sy = edgeAmount m.y size.y
                            if sx <> 0.0 || sy <> 0.0 then
                                dispatchRef.current (AutoPan(Vec2.create (sx * dt) (sy * dt)))
                rafId <- raf tick
                fun () -> cancelRaf rafId),
        [| box draggingNodes |]
    )

    Svg.svg [
        svg.custom (
            "className",
            let dragging =
                match model.drag with
                | DraggingNodes _ | Panning _ | Connecting _ | Reconnecting _ -> true
                | _ -> false
            [ "fabflow-canvas"
              if model.spaceDown then "fabflow-canvas-panning"
              if dragging then "fabflow-canvas-dragging" ]
            |> String.concat " "
        )
        svg.custom ("data-diagram", "fabflow")
        svg.custom ("ref", svgRef)

        // 全局指针事件：中键平移 / 左键框选或交由节点处理；右键呼出上下文菜单。
        svg.onMouseDown (fun ev ->
            let p = localPoint ev
            // 中键 → 平移画布；右键 → 不在这里处理，由 contextmenu 呼出菜单。
            if ev.button = 1.0 then
                ev.preventDefault ()
                dispatch (StartPanning(p.x, p.y))
            elif ev.button = 2.0 then
                // 阻止后续可能的拖拽状态，菜单已接管。
                ev.preventDefault ()
            elif model.spaceDown then
                // 空格+左键：任意位置（含节点）都平移画布。
                ev.preventDefault ()
                dispatch (StartPanning(p.x, p.y))
            else
                // 左键背景：框选也是按住拖动，阻止默认行为避免文本选择/原生拖拽。
                ev.preventDefault ()
                let additive =
                    ev.shiftKey || ev.ctrlKey || ev.metaKey
                dispatch (BackgroundMouseDown(p.x, p.y, additive)))
        // 右键菜单：根据命中节点决定菜单项。
        svg.onContextMenu (fun ev ->
            ev.preventDefault ()
            let hit = closestNodeId ev
            let nodeId =
                if isNull hit then None else Some hit
            dispatch (OpenContextMenu(ev.clientX, ev.clientY, nodeId)))
        // 双击节点/边进入内联文本编辑。节点在上层，命中节点优先；
        // 否则查边（边标签 pointer-events:none，双击直接落到线段组）。
        svg.custom (
            "onDoubleClick",
            fun (ev: Browser.Types.MouseEvent) ->
            ev.preventDefault ()
            let nHit = closestNodeId ev
            let nodeId =
                if isNull nHit then None else Some nHit
            let eHit = closestEdgeId ev
            let edgeId =
                if isNull eHit then None else Some eHit
            if nodeId.IsSome || edgeId.IsSome then
                dispatch (StartEdit(nodeId, edgeId)))

        svg.children [
            // 定义：箭头；网格仅在开启时输出。
            Svg.defs [
                arrowDefs ()
                if model.showGrid then
                    gridDefs (int model.gridSize) {| zoom = vp.zoom; offset = vp.offset |}
            ]

            // 网格填充层
            if model.showGrid then
                Svg.rect [
                    svg.x -100000
                    svg.y -100000
                    svg.width 200000
                    svg.height 200000
                    svg.fill "url(#fabflow-grid)"
                    svg.custom ("pointerEvents", "none")
                ]

            // 世界坐标系内容
            Svg.g [
                svg.custom ("transform", worldTransform vp)
                // 按钮触发的视图变化启用平滑过渡；拖拽/滚轮时关闭以保证跟手。
                if model.animating then
                    svg.custom ("className", "fabflow-world-animating")
                svg.children [
                    // 边（先画，置于节点下层）。每条边是记忆化组件：仅当其源/目标
                    // 端点节点、边自身或选择/编辑标志变化时才重绘。
                    yield!
                        model.diagram.edges.Values
                        |> Seq.choose (fun e ->
                            match model.diagram.nodes.TryFind e.source.nodeId,
                                  model.diagram.nodes.TryFind e.target.nodeId with
                            | Some s, Some t ->
                                let data =
                                    { edge = e
                                      source = s
                                      target = t
                                      selected = Set.contains e.id model.selection.edgeIds
                                      hideLabel = model.editing = Some(EditingEdge e.id)
                                      spaceDown = model.spaceDown }
                                lazyEdgeView data dispatch |> withKey e.id |> Some
                            | _ -> None)

                    // 节点：仅处理左键；中键/右键/空格+左键冒泡到 SVG 走平移/菜单。
                    // 每个节点是记忆化组件：节点记录或标志未变则整体跳过重建。
                    yield!
                        model.diagram.nodes.Values
                        |> Seq.map (fun n ->
                            let hideTitle =
                                model.editing = Some(EditingNode n.id)
                            let selected =
                                Set.contains n.id model.selection.nodeIds
                            // 连接端口：悬停节点、选中节点，或连线拖拽中悬停的目标节点显示。
                            let showPorts =
                                model.hoveredNodeId = Some n.id
                                || selected
                                || (match model.drag with
                                    | Connecting (_, _, _, Some tid) -> tid = n.id
                                    | Reconnecting (_, _, _, Some tid) -> tid = n.id
                                    | _ -> false)
                            let flags =
                                { selected = selected
                                  hideLabel = hideTitle
                                  showPorts = showPorts
                                  spaceDown = model.spaceDown }
                            lazyNodeView n flags dispatch |> withKey n.id)

                    // 选中边的端点拖拽手柄（改接）：置于节点层之上，避免被节点填充遮挡。
                    // 正在改接的那条边不画手柄（改由橡皮筋预览接管）。
                    yield!
                        model.diagram.edges.Values
                        |> Seq.choose (fun e ->
                            if Set.contains e.id model.selection.edgeIds
                               && not (match model.drag with
                                       | Reconnecting (rid, _, _, _) -> rid = e.id
                                       | _ -> false) then
                                renderEdgeEndpoints
                                    (fun id endRole ev ->
                                        if ev.button = 0.0 && not model.spaceDown then
                                            ev.preventDefault ()
                                            ev.stopPropagation ()
                                            let p = localPoint ev
                                            dispatch (EdgeEndMouseDown(id, endRole, p.x, p.y)))
                                    model.diagram.nodes
                                    e
                            else
                                None)
                        |> Seq.collect id

                    // 对齐辅助线（世界坐标；non-scaling-stroke 保持屏幕恒定宽度）。
                    for g in model.guides do
                        match g with
                        | Vertical (x, y1, y2) ->
                            Svg.line [
                                svg.x1 x
                                svg.x2 x
                                svg.y1 y1
                                svg.y2 y2
                                svg.stroke "#2563eb"
                                svg.strokeWidth 1
                                svg.custom ("vectorEffect", "non-scaling-stroke")
                                svg.custom ("pointerEvents", "none")
                            ]
                        | Horizontal (y, x1, x2) ->
                            Svg.line [
                                svg.x1 x1
                                svg.x2 x2
                                svg.y1 y
                                svg.y2 y
                                svg.stroke "#2563eb"
                                svg.strokeWidth 1
                                svg.custom ("vectorEffect", "non-scaling-stroke")
                                svg.custom ("pointerEvents", "none")
                            ]

                    // 连线进行中：橡皮筋临时线 + 目标节点高亮。
                    match model.drag with
                    | Connecting (sourceId, sourcePort, current, targetId) ->
                        match Map.tryFind sourceId model.diagram.nodes with
                        | Some source ->
                            let anchor = portPosition source sourcePort
                            // 命中目标时，终点贴到离光标最近的目标端口；否则跟随鼠标。
                            let endPoint, targetPort =
                                match targetId with
                                | Some tid ->
                                    model.diagram.nodes.TryFind tid
                                    |> Option.map (fun t ->
                                        let tp = nearestPort t current
                                        portPosition t tp, tp)
                                    |> Option.defaultValue (current, sourcePort)
                                | None -> current, sourcePort
                            let valid = targetId.IsSome
                            Svg.path [
                                svg.d (curvePath anchor endPoint sourcePort targetPort)
                                svg.fill "none"
                                svg.stroke (if valid then "#2563eb" else "#9ca3af")
                                svg.strokeWidth 2
                                svg.custom ("vectorEffect", "non-scaling-stroke")
                                svg.custom ("strokeDasharray", "6 4")
                                svg.custom ("pointerEvents", "none")
                            ]
                            // 目标节点高亮描边。
                            match targetId with
                            | Some tid ->
                                match Map.tryFind tid model.diagram.nodes with
                                | Some t ->
                                    Svg.rect [
                                        svg.x t.position.x
                                        svg.y t.position.y
                                        svg.width t.size.x
                                        svg.height t.size.y
                                        svg.fill "none"
                                        svg.stroke "#2563eb"
                                        svg.strokeWidth 2
                                        svg.custom ("vectorEffect", "non-scaling-stroke")
                                        svg.custom ("pointerEvents", "none")
                                    ]
                                | None -> ()
                            | None -> ()
                        | None -> ()

                    // 改接中：从固定端到拖动端的橡皮筋临时线 + 目标节点高亮。
                    | Reconnecting (edgeId, endRole, current, targetId) ->
                        match model.diagram.edges.TryFind edgeId with
                        | Some edge ->
                            let srcNode = model.diagram.nodes.TryFind edge.source.nodeId
                            let tgtNode = model.diagram.nodes.TryFind edge.target.nodeId
                            match srcNode, tgtNode with
                            | Some fixedSrc, Some fixedTgt ->
                                // 固定端（非拖动端）的锚点与端口；移动端跟随鼠标/吸附目标。
                                let movingPoint, movingPort, fixedPoint, fixedPort =
                                    match endRole with
                                    | EdgeTarget ->
                                        let mp, mport =
                                            match targetId with
                                            | Some tid ->
                                                model.diagram.nodes.TryFind tid
                                                |> Option.map (fun tn ->
                                                    let tp = nearestPort tn current
                                                    portPosition tn tp, tp)
                                                |> Option.defaultValue (current, edge.source.port)
                                            | None -> current, edge.source.port
                                        mp, mport,
                                        portPosition fixedSrc edge.source.port, edge.source.port
                                    | EdgeSource ->
                                        let mp, mport =
                                            match targetId with
                                            | Some tid ->
                                                model.diagram.nodes.TryFind tid
                                                |> Option.map (fun sn ->
                                                    let sp = nearestPort sn current
                                                    portPosition sn sp, sp)
                                                |> Option.defaultValue (current, edge.target.port)
                                            | None -> current, edge.target.port
                                        mp, mport,
                                        portPosition fixedTgt edge.target.port, edge.target.port
                                let valid = targetId.IsSome
                                Svg.path [
                                    svg.d (curvePath fixedPoint movingPoint fixedPort movingPort)
                                    svg.fill "none"
                                    svg.stroke (if valid then "#2563eb" else "#9ca3af")
                                    svg.strokeWidth 2
                                    svg.custom ("vectorEffect", "non-scaling-stroke")
                                    svg.custom ("strokeDasharray", "6 4")
                                    svg.custom ("pointerEvents", "none")
                                ]
                                match targetId with
                                | Some tid ->
                                    match Map.tryFind tid model.diagram.nodes with
                                    | Some n ->
                                        Svg.rect [
                                            svg.x n.position.x
                                            svg.y n.position.y
                                            svg.width n.size.x
                                            svg.height n.size.y
                                            svg.fill "none"
                                            svg.stroke "#2563eb"
                                            svg.strokeWidth 2
                                            svg.custom ("vectorEffect", "non-scaling-stroke")
                                            svg.custom ("pointerEvents", "none")
                                        ]
                                    | None -> ()
                                | None -> ()
                            | _ -> ()
                        | None -> ()

                    // 调整尺寸中：在节点上方实时显示「宽 × 高」。
                    | ResizingNode (nodeId, _, _) ->
                        match Map.tryFind nodeId model.diagram.nodes with
                        | Some n ->
                            let label =
                                sprintf "%d × %d"
                                    (int (round n.size.x))
                                    (int (round n.size.y))
                            Svg.text [
                                svg.x (n.position.x + n.size.x / 2.0)
                                svg.y (n.position.y - 10.0)
                                svg.fill "#2563eb"
                                svg.fontSize 12
                                svg.custom ("textAnchor", "middle")
                                svg.custom ("paintOrder", "stroke")
                                svg.custom ("stroke", "#ffffff")
                                svg.custom ("strokeWidth", 3)
                                svg.custom ("vectorEffect", "non-scaling-stroke")
                                svg.custom ("pointerEvents", "none")
                                svg.text label
                            ]
                        | None -> ()

                    // 拖动节点中：在主节点上方实时显示其坐标「x, y」。
                    | DraggingNodes state ->
                        match Map.tryFind state.primaryId model.diagram.nodes with
                        | Some n ->
                            let label =
                                sprintf "%d, %d"
                                    (int (round n.position.x))
                                    (int (round n.position.y))
                            Svg.text [
                                svg.x (n.position.x + n.size.x / 2.0)
                                svg.y (n.position.y - 10.0)
                                svg.fill "#2563eb"
                                svg.fontSize 12
                                svg.custom ("textAnchor", "middle")
                                svg.custom ("paintOrder", "stroke")
                                svg.custom ("stroke", "#ffffff")
                                svg.custom ("strokeWidth", 3)
                                svg.custom ("vectorEffect", "non-scaling-stroke")
                                svg.custom ("pointerEvents", "none")
                                svg.text label
                            ]
                        | None -> ()
                    | _ -> ()
                ]
            ]

            // 框选矩形（屏幕空间，不跟随世界变换）
            match model.drag with
            | MarqueeSelecting (start, cur, _) ->
                let x = min start.x cur.x
                let y = min start.y cur.y
                let w = abs (cur.x - start.x)
                let h = abs (cur.y - start.y)
                Svg.rect [
                    svg.x x
                    svg.y y
                    svg.width w
                    svg.height h
                    svg.fill "rgba(37, 99, 235, 0.10)"
                    svg.stroke "#2563eb"
                    svg.strokeWidth 1
                    svg.custom ("strokeDasharray", "4 3")
                    svg.custom ("pointerEvents", "none")
                ]
            | _ -> ()
        ]
    ]

/// 世界坐标 → 屏幕坐标（输入框覆盖层定位用）。
let private worldToScreen (vp: Viewport) (world: Vec2) : Vec2 =
    { x = world.x * vp.zoom + vp.offset.x
      y = world.y * vp.zoom + vp.offset.y }

/// 右侧样式面板：
/// - 选中节点：填充 / 边框 / 文字颜色 + 描边粗细；
/// - 选中边：边框颜色 + 描边粗细 + 标签文字色（边无填充，填充控件禁用）。
/// 多选时以第一个选中目标为当前值，改动批量应用。
/// 控件 onFocus/onMouseDown 先发 BeginStyleEdit（记一次历史快照），
/// 连续 onChange 发 UpdateSelectedStyle / UpdateSelectedEdgeStyle（不重复记历史），
/// 实现一次手势一步撤销。
[<Feliz.ReactComponent>]
let StylePanel (model: Model) (dispatch: Msg -> unit) =
    // 选中目标：优先节点；若无节点选中则看边。
    let firstNode =
        model.selection.nodeIds
        |> Set.toList
        |> List.tryPick (fun id -> Map.tryFind id model.diagram.nodes)
    let firstEdge =
        model.selection.edgeIds
        |> Set.toList
        |> List.tryPick (fun id -> Map.tryFind id model.diagram.edges)

    // 三种状态：节点 / 边 / 无选中。
    let isNode = firstNode.IsSome
    let isEdge = isNode = false && firstEdge.IsSome
    let enabled = isNode || isEdge

    // 当前描边色 / 粗细（节点与边共有）。
    let strokeColor, strokeWidthVal =
        match firstNode with
        | Some n -> n.style.stroke, n.style.strokeWidth
        | None ->
            match firstEdge with
            | Some e -> e.style.stroke, e.style.strokeWidth
            | None -> NodeStyle.Default.stroke, NodeStyle.Default.strokeWidth
    // 填充色仅节点有；文字色节点与边（标签）都有。
    let fillColor =
        match firstNode with
        | Some n -> n.style.fill
        | None -> NodeStyle.Default.fill
    let textColor =
        match firstNode with
        | Some n -> n.style.textColor
        | None ->
            match firstEdge with
            | Some e -> e.style.textColor
            | None -> NodeStyle.Default.textColor

    // 手势开始时提交一次快照（传入该控件是否可用）。
    let beginEdit (on: bool) _ =
        if on then dispatch BeginStyleEdit

    // 一行：标签 + 颜色选择器。onMsg 携带该颜色值对应的样式消息；on=false 时禁用。
    let colorRow (label: string) (value: string) (on: bool) (onMsg: string -> Msg) =
        Html.div [
            prop.className "fabflow-style-row"
            prop.children [
                Html.label [ prop.text label ]
                Html.input [
                    prop.type' "color"
                    prop.value value
                    prop.disabled (not on)
                    prop.onMouseDown (beginEdit on)
                    prop.onFocus (beginEdit on)
                    prop.onChange (fun (v: string) -> if on then dispatch (onMsg v))
                ]
            ]
        ]

    // 描边粗细行：range 1–8 + 数值。onMsg 携带粗细值对应的样式消息。
    let widthRow (value: float) (on: bool) (onMsg: float -> Msg) =
        Html.div [
            prop.className "fabflow-style-row"
            prop.children [
                Html.label [ prop.text "粗细" ]
                Html.input [
                    prop.type' "range"
                    prop.min 1.0
                    prop.max 8.0
                    prop.step 1.0
                    prop.value value
                    prop.disabled (not on)
                    prop.onMouseDown (beginEdit on)
                    prop.onChange (fun (v: float) -> if on then dispatch (onMsg v))
                ]
                Html.span [
                    prop.className "fabflow-style-num"
                    prop.text (string (int value))
                ]
            ]
        ]

    Html.aside [
        prop.className "fabflow-style-panel"
        prop.children [
            Html.h3 [ prop.text "样式" ]
            Html.div [
                prop.className (if enabled then "" else "fabflow-style-disabled")
                prop.children [
                    // 填充仅节点有；边框 / 文字色节点与边（标签）共有。
                    colorRow "填充" fillColor isNode
                        (fun v -> UpdateSelectedStyle(fun s -> { s with fill = v }))
                    colorRow "边框" strokeColor enabled
                        (fun v ->
                            if isNode then UpdateSelectedStyle(fun s -> { s with stroke = v })
                            else UpdateSelectedEdgeStyle(fun s -> { s with stroke = v }))
                    colorRow "文字" textColor enabled
                        (fun v ->
                            if isNode then UpdateSelectedStyle(fun s -> { s with textColor = v })
                            else UpdateSelectedEdgeStyle(fun s -> { s with textColor = v }))
                    widthRow strokeWidthVal enabled
                        (fun v ->
                            if isNode then UpdateSelectedStyle(fun s -> { s with strokeWidth = v })
                            else UpdateSelectedEdgeStyle(fun s -> { s with strokeWidth = v }))
                ]
            ]
        ]
    ]

/// 内联文本编辑输入框：覆盖在被编辑目标上的 HTML input（屏幕空间）。
/// Enter / 失焦提交，Escape 取消；挂载时自动聚焦并全选。
[<Feliz.ReactComponent>]
let TextEditor (initial: string) (screenPos: Vec2) (onCommit: string -> unit) (onCancel: unit -> unit) =
    let text, setText = React.useState initial
    let inputRef = React.useRef<Browser.Types.HTMLInputElement option> (None)
    // Escape 已触发取消时，阻止随后 blur 误提交。
    let doneRef = React.useRef false
    let textRef = React.useRef text
    let setTextBoth v = textRef.current <- v; setText v
    let commit () =
        if not doneRef.current then
            doneRef.current <- true
            onCommit textRef.current
    let cancel () =
        if not doneRef.current then
            doneRef.current <- true
            onCancel ()
    React.useEffect (
        (fun () ->
            match inputRef.current with
            | Some el ->
                elFocus el
                elSelect el
            | None -> ()
            // 画布各处 mousedown 都 preventDefault（压制原生拖拽），会阻止 input 自然失焦，
            // onBlur 因此不触发。这里在 window 捕获阶段监听：按下点不在输入框内即提交。
            // 用捕获阶段是因为节点/边等 mousedown 会 stopPropagation（冒泡到不了 window），
            // 捕获阶段先于它们执行，可保证点击图形也能正常提交。
            let opts = box {| passive = false; capture = true |}
            let onDown (ev: Browser.Types.Event) =
                match inputRef.current with
                | Some el when isOutside ev el -> commit ()
                | _ -> ()
            addMouseListener window "mousedown" onDown opts
            // 编辑器卸载时若未通过按钮结束（如失焦前组件被移除），按提交处理。
            fun () ->
                removeMouseListener window "mousedown" onDown opts
                if not doneRef.current then onCommit textRef.current),
        [||]
    )
    // 双保险：切换编辑目标时若实例被复用，用新目标自身文本重置。
    React.useEffect ((fun () -> setTextBoth initial), [| box initial |])
    Html.input [
        prop.custom ("ref", inputRef)
        prop.type' "text"
        prop.value text
        prop.onChange setTextBoth
        prop.onBlur (fun _ -> commit ())
        prop.onKeyDown (fun ev ->
            match ev.key with
            | "Enter" ->
                ev.preventDefault ()
                commit ()
            | "Escape" ->
                ev.preventDefault ()
                cancel ()
            | _ ->
                // 阻止冒泡到画布容器，避免空格/方向键等全局快捷键干扰输入。
                ev.stopPropagation ())
        prop.style [
            style.position.absolute
            style.left (length.px screenPos.x)
            style.top (length.px screenPos.y)
            style.custom ("transform", "translate(-50%, -50%)")
            style.zIndex 40
            style.padding (4, 8)
            style.fontSize 14
            style.textAlign.center
            style.border (1, borderStyle.solid, "#2563eb")
            style.borderRadius 4
            style.custom ("outline", "none")
            style.boxShadow (0, 2, 8, color.black)
            style.backgroundColor "#ffffff"
            // 宽度随文本增长，最小 90px。
            style.width (length.ch (max 8 (text.Length + 2)))
            style.minWidth (length.px 90)
            style.maxWidth (length.px 320)
        ]
    ]

let view (model: Model) (dispatch: Msg -> unit) =
    let vp = model.viewport

    Html.div [
        prop.style [
            style.width (length.percent 100)
            style.height (length.vh 100)
            style.display.flex
            style.flexDirection.column
            style.fontFamily "system-ui, -apple-system, sans-serif"
        ]
        // 键盘事件改由 window 监听（见上方 useEffect），不依赖容器聚焦。
        prop.tabIndex 0
        prop.children [
            // ============ 菜单栏 ============
            // 从点击事件取触发元素相对视口的左下角，作为弹层定位锚点。
            let anchorOf (ev: Browser.Types.MouseEvent) =
                let r = (ev.target :?> Browser.Types.Element).getBoundingClientRect ()
                Vec2.create r.left (r.bottom + 2.0)
            let menuBtn (menu: OpenMenu) (label: string) =
                Html.button [
                    prop.className "fabflow-menu-btn"
                    prop.text label
                    // 菜单展开时遮罩覆盖全屏；按钮上的按下需阻止冒泡到遮罩，
                    // 否则先触发 CloseOverlays 再触发点击，toggle 会失效。
                    prop.onMouseDown (fun ev -> ev.stopPropagation ())
                    prop.onClick (fun ev -> dispatch (ToggleMenu(menu, anchorOf ev)))
                ]
            // 下拉菜单项；点击后派发消息并关闭菜单。
            let menuItem (label: string) (msg: Msg) (enabled: bool) =
                Html.button [ prop.text label; prop.disabled (not enabled); prop.onClick (fun _ ->
                                  if enabled then
                                      dispatch msg
                                      // 只收起菜单；msg 可能本身是打开 modal（快捷键面板），
                                      // 用 CloseOverlays 会把刚打开的 modal 又关掉。
                                      dispatch CloseMenu) ]
            // 带勾选态的开关项（点击后保持菜单展开，便于连续切换）。
            let toggleItem (label: string) (on: bool) (msg: Msg) =
                Html.button [
                    prop.onClick (fun _ -> dispatch msg)
                    prop.children [
                        Html.span [ prop.text label ]
                        Html.span [ prop.className "check"; prop.text (if on then "✓" else "") ]
                    ]
                ]
            let divider = Html.div [ prop.className "divider" ]
            // 下拉弹层：透明遮罩捕获外部点击关闭，内部 popup 阻止冒泡。
            let popupAt (x: float) (y: float) (items: ReactElement list) =
                Html.div [
                    prop.className "fabflow-overlay"
                    prop.onMouseDown (fun _ -> dispatch CloseOverlays)
                    prop.onContextMenu (fun ev -> ev.preventDefault ())
                    prop.children [
                        Html.div [
                            prop.className "fabflow-popup"
                            prop.style [ style.left (length.px x); style.top (length.px y) ]
                            prop.onMouseDown (fun ev -> ev.stopPropagation ())
                            prop.children items
                        ]
                    ]
                ]
            // 菜单下拉：定位在记录的锚点处。
            let dropdown (items: ReactElement list) =
                popupAt model.menuAnchor.x model.menuAnchor.y items

            Html.div [
                prop.className "fabflow-menubar"
                prop.children [
                    Html.span [ prop.className "app-title"; prop.text "FabFlow" ]
                    menuBtn MenuView "视图"
                    menuBtn MenuTheme "主题"
                    menuBtn MenuHelp "帮助"
                    // Html.span [ prop.className "spacer" ]
                    // Html.span [
                    //     prop.className "fabflow-status"
                    //     prop.text
                    //         (sprintf
                    //             "缩放 %.0f%% · 节点 %d"
                    //             (vp.zoom * 100.0)
                    //             model.diagram.nodes.Count)
                    // ]
                ]
            ]

            // ============ 工具栏 ============
            // 内联 SVG 图标（Feather/Lucide 风格、currentColor 描边，随主题变色）。
            // 仅约 10 个语义图标，用内联 SVG 即可，无需引入字体图标库。
            let stroke =
                [ svg.fill "none"
                  svg.stroke "currentColor"
                  svg.strokeWidth 2.0
                  svg.custom ("strokeLinecap", "round")
                  svg.custom ("strokeLinejoin", "round") ]
            let icon (paths: ReactElement list) =
                Svg.svg (
                    [ svg.width 16
                      svg.height 16
                      svg.custom ("viewBox", "0 0 24 24")
                      svg.children paths
                      // 图标与其文字基线对齐；不响应指针，避免影响按钮禁用态。
                      svg.custom ("aria-hidden", "true") ]
                )
            let icPlus =
                icon [ Svg.path (stroke @ [ svg.custom ("d", "M12 5v14M5 12h14") ]) ]
            let icUndo =
                icon [
                    Svg.path (stroke @ [ svg.custom ("d", "M9 14L4 9l5-5") ])
                    Svg.path (stroke @ [ svg.custom ("d", "M4 9h11a5 5 0 0 1 5 5v0a5 5 0 0 1-5 5H9") ])
                ]
            let icRedo =
                icon [
                    Svg.path (stroke @ [ svg.custom ("d", "M15 14l5-5-5-5") ])
                    Svg.path (stroke @ [ svg.custom ("d", "M20 9H9a5 5 0 0 0-5 5v0a5 5 0 0 0 5 5h6") ])
                ]
            let icTrash =
                icon [
                    Svg.polyline (stroke @ [ svg.points [ (3., 6.); (21., 6.) ] ])
                    Svg.path (stroke @ [ svg.custom ("d", "M8 6V4a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2") ])
                    Svg.path (stroke @ [ svg.custom ("d", "M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6") ])
                ]
            let icFit =
                icon [
                    Svg.path (stroke @ [ svg.custom ("d", "M8 3H5a2 2 0 0 0-2 2v3") ])
                    Svg.path (stroke @ [ svg.custom ("d", "M21 8V5a2 2 0 0 0-2-2h-3") ])
                    Svg.path (stroke @ [ svg.custom ("d", "M3 16v3a2 2 0 0 0 2 2h3") ])
                    Svg.path (stroke @ [ svg.custom ("d", "M16 21h3a2 2 0 0 0 2-2v-3") ])
                ]
            let icZoomOut =
                icon [
                    Svg.circle (stroke @ [ svg.cx 11; svg.cy 11; svg.r 7 ])
                    Svg.line (stroke @ [ svg.x1 21; svg.y1 21; svg.x2 16.65; svg.y2 16.65 ])
                    Svg.line (stroke @ [ svg.x1 8; svg.y1 11; svg.x2 14; svg.y2 11 ])
                ]
            let icZoomIn =
                icon [
                    Svg.circle (stroke @ [ svg.cx 11; svg.cy 11; svg.r 7 ])
                    Svg.line (stroke @ [ svg.x1 21; svg.y1 21; svg.x2 16.65; svg.y2 16.65 ])
                    Svg.line (stroke @ [ svg.x1 11; svg.y1 8; svg.x2 11; svg.y2 14 ])
                    Svg.line (stroke @ [ svg.x1 8; svg.y1 11; svg.x2 14; svg.y2 11 ])
                ]
            let icHome =
                icon [
                    Svg.path (stroke @ [ svg.custom ("d", "M3 10.5L12 3l9 7.5") ])
                    Svg.path (stroke @ [ svg.custom ("d", "M5 9.5V21h14V9.5") ])
                ]
            // 工具按钮：纯图标，title 提供原生悬停提示。
            let toolBtn (ic: ReactElement) (tip: string) (msg: Msg) (enabled: bool) =
                Html.button [
                    prop.className "fabflow-tool-btn fabflow-icon-btn"
                    prop.disabled (not enabled)
                    prop.title tip
                    prop.onClick (fun _ -> dispatch msg)
                    prop.children [ ic ]
                ]
            let sep = Html.div [ prop.className "sep" ]
            let hasSelection =
                not (Set.isEmpty model.selection.nodeIds)
                || not (Set.isEmpty model.selection.edgeIds)
            // 缩放预设档位；当前为自定义比例时追加一档显示实际值。
            let zoomPresets = [ 0.25; 0.5; 0.75; 1.0; 1.5; 2.0; 3.0 ]
            let zoomOptions =
                if List.exists (fun z -> abs (z - vp.zoom) < 0.001) zoomPresets then
                    zoomPresets
                else
                    vp.zoom :: zoomPresets |> List.sort

            Html.div [
                prop.className "fabflow-toolbar"
                prop.children [
                    Html.div [
                        prop.className "group"
                        prop.children [
                            // 添加节点：打开形状选择面板（锚点取按钮左下角）。
                            Html.button [
                                prop.className "fabflow-tool-btn fabflow-icon-btn"
                                prop.title "添加节点"
                                prop.onMouseDown (fun ev -> ev.stopPropagation ())
                                prop.onClick (fun ev ->
                                    dispatch (ToggleMenu(MenuShapes, anchorOf ev)))
                                prop.children [ icPlus ]
                            ]
                            toolBtn icUndo "撤销 (Ctrl+Z)" Undo (not model.history.past.IsEmpty)
                            toolBtn icRedo "重做 (Ctrl+Y)" Redo (not model.history.future.IsEmpty)
                            toolBtn icTrash "删除选中 (Delete)" DeleteSelected hasSelection
                        ]
                    ]
                    sep
                    Html.div [
                        prop.className "group"
                        prop.children [
                            toolBtn icFit "适应窗口" FitToView true
                            toolBtn icZoomOut "缩小" ZoomOut true
                            // 缩放比例下拉：选择预设比例。
                            Html.select [
                                prop.title "缩放比例"
                                prop.value (string vp.zoom)
                                prop.onChange (fun (v: string) ->
                                    dispatch (SetZoom(float v)))
                                prop.children [
                                    for z in zoomOptions ->
                                        Html.option [
                                            prop.value (string z)
                                            prop.text (sprintf "%.0f%%" (z * 100.0))
                                        ]
                                ]
                            ]
                            toolBtn icZoomIn "放大" ZoomIn true
                            toolBtn icHome "重置视图" ResetView true
                        ]
                    ]
                    // sep
                    // Html.div [
                    //     prop.className "group"
                    //     prop.children [
                    //         toolBtn
                    //             (if model.showGrid then "网格:开" else "网格:关")
                    //             ToggleGrid
                    //             true
                    //         toolBtn
                    //             (if model.snapToGrid then "吸附:开" else "吸附:关")
                    //             ToggleSnap
                    //             true
                    //         toolBtn
                    //             (if model.showGuides then "参考线:开" else "参考线:关")
                    //             ToggleGuides
                    //             true
                    //     ]
                    // ]
                ]
            ]

            // 画布 + 右侧样式面板（横向 flex：画布占满剩余，面板固定宽）。
            Html.div [
                prop.style [
                    style.flexGrow 1
                    style.flexShrink 1
                    style.flexBasis 0
                    style.display.flex
                    style.minHeight 0
                ]
                prop.children [
                    // 画布 + 内联编辑覆盖层（共用一个相对定位容器，保证坐标对齐）。
                    Html.div [
                        prop.style [
                            style.flexGrow 1
                            style.flexShrink 1
                            style.flexBasis 0
                            style.position.relative
                            style.minHeight 0
                            // 作为 flex 容器，内部 svg 的 flex:1 1 auto 才能撑满高度。
                            style.display.flex
                        ]
                        prop.children [
                            Canvas model dispatch

                            // 内联文本编辑：按视口变换把目标锚点换算到屏幕坐标，
                            // 用 HTML input 覆盖（屏幕固定字号，不随缩放拉伸）。
                            yield!
                                model.editing
                                |> Option.map (fun target ->
                                    let initial, worldPos =
                                        match target with
                                        | EditingNode id ->
                                            let n = model.diagram.nodes.[id]
                                            n.title, Rect.center n.Bounds
                                        | EditingEdge id ->
                                            let e = model.diagram.edges.[id]
                                            let anchor =
                                                edgeLabelAnchor
                                                    model.diagram.nodes.[e.source.nodeId]
                                                    model.diagram.nodes.[e.target.nodeId]
                                                    e
                                            e.label, anchor
                                    TextEditor
                                        initial
                                        (worldToScreen vp worldPos)
                                        (fun text -> dispatch (CommitEdit text))
                                        (fun () -> dispatch CancelEdit))
                                |> Option.toList
                        ]
                    ]

                    // 右侧样式面板（可在「视图」菜单隐藏）。
                    if model.showStylePanel then StylePanel model dispatch
                ]
            ]

            // 菜单栏下拉（放在画布之后渲染：浮层为 position:fixed，
            // 位置不依赖文档流；置于 Canvas 之后可避免条件渲染导致 Canvas
            // 在子节点列表中位移、被 React 判定为重新挂载，从而重跑挂载
            // effect（measure + FitToView），把用户的缩放/平移重置掉）。
            match model.openMenu with
            | Some MenuView ->
                dropdown [
                    menuItem "适应窗口" FitToView true
                    menuItem "实际大小 (100%)" ZoomToActual true
                    menuItem "重置视图" ResetView true
                    divider
                    toggleItem "显示网格" model.showGrid ToggleGrid
                    toggleItem "网格吸附" model.snapToGrid ToggleSnap
                    toggleItem "对齐参考线" model.showGuides ToggleGuides
                    divider
                    toggleItem "样式面板" model.showStylePanel ToggleStylePanel
                ]
            | Some MenuTheme ->
                dropdown [
                    for t in Theme.all ->
                        let label =
                            t.label + (if t = model.theme then "  ✓" else "")
                        menuItem label (SetTheme t) true
                ]
            | Some MenuHelp ->
                dropdown [
                    menuItem "快捷键" ToggleShortcuts true
                ]
            | Some MenuShapes ->
                // 形状选择面板：缩略图网格，点击即添加对应形状节点。
                let shapes =
                    [ Rectangle, "矩形"
                      RoundedRectangle 8.0, "圆角矩形"
                      Ellipse, "椭圆"
                      Diamond, "菱形" ]
                let shapeCard (shape: NodeShape) (label: string) =
                    Html.button [
                        prop.className "fabflow-shape-card"
                        prop.title label
                        prop.onClick (fun _ ->
                            dispatch (AddNode shape)
                            dispatch CloseMenu)
                        prop.children [
                            Svg.svg [
                                svg.width 48
                                svg.height 36
                                svg.custom ("viewBox", "0 0 48 36")
                                svg.children [ shapeIcon 24.0 18.0 40.0 28.0 shape ]
                            ]
                        ]
                    ]
                popupAt model.menuAnchor.x model.menuAnchor.y [
                    Html.div [
                        prop.className "fabflow-shape-grid"
                        prop.children [
                            for shape, label in shapes -> shapeCard shape label
                        ]
                    ]
                ]
            | None -> ()

            // 快捷键帮助面板（同样置于画布之后，避免触发 Canvas 重挂载）。
            if model.showShortcuts then
                let shortcutRow (keys: string) (desc: string) =
                    Html.tr [
                        Html.td [ prop.className "keys"; prop.text keys ]
                        Html.td [ prop.text desc ]
                    ]
                Html.div [
                    prop.className "fabflow-overlay"
                    prop.onMouseDown (fun _ -> dispatch CloseOverlays)
                    prop.onContextMenu (fun ev -> ev.preventDefault ())
                    prop.children [
                        Html.div [
                            prop.className "fabflow-modal"
                            prop.onMouseDown (fun ev -> ev.stopPropagation ())
                            prop.children [
                                Html.h3 [ prop.text "快捷键" ]
                                Html.table [
                                    Html.tbody [
                                        prop.children [
                                            shortcutRow "双击 / F2" "编辑选中文本（Enter 提交、Esc 取消）"
                                            shortcutRow "Delete / Backspace" "删除选中"
                                            shortcutRow "Ctrl + A" "全选"
                                            shortcutRow "Ctrl + Z / Y" "撤销 / 重做"
                                            shortcutRow "Ctrl + C / X / V" "复制 / 剪切 / 粘贴"
                                            shortcutRow "方向键" "微移选中（1 单位）"
                                            shortcutRow "拖拽空白" "框选"
                                            shortcutRow "Shift / Ctrl + 点击" "加选 / 减选"
                                            shortcutRow "空格 + 左键拖拽 / 中键拖拽" "平移画布"
                                            shortcutRow "滚轮" "以光标为锚点缩放"
                                            shortcutRow "选中后拖四角方块" "调整节点大小"
                                            shortcutRow "右键" "上下文菜单"
                                            shortcutRow "Esc" "取消选择 / 关闭弹层"
                                        ]
                                    ]
                                ]
                                Html.div [
                                    prop.className "modal-actions"
                                    prop.children [
                                        Html.button [
                                            prop.text "关闭"
                                            prop.onClick (fun _ -> dispatch ToggleShortcuts)
                                        ]
                                    ]
                                ]
                            ]
                        ]
                    ]
                ]

            // 右键上下文菜单（屏幕覆盖层）。
            match model.contextMenu with
            | Some menu ->
                let hasSelection =
                    not (Set.isEmpty model.selection.nodeIds)
                    || not (Set.isEmpty model.selection.edgeIds)
                let hasClipboard =
                    model.clipboard
                    |> Option.map (fun cb -> not cb.nodes.IsEmpty)
                    |> Option.defaultValue false
                let item (label: string) enabled (msg: Msg) =
                    Html.button [
                        prop.text label
                        prop.disabled (not enabled)
                        prop.onClick (fun _ ->
                            if enabled then
                                dispatch msg
                                dispatch CloseContextMenu)
                    ]
                Html.div [
                    // 透明背景捕获外部点击以关闭。
                    prop.className "fabflow-overlay"
                    prop.onMouseDown (fun _ -> dispatch CloseContextMenu)
                    prop.onContextMenu (fun ev ->
                        ev.preventDefault ()
                        dispatch CloseContextMenu)
                    prop.children [
                        Html.div [
                            prop.className "fabflow-popup"
                            prop.style [
                                style.left (length.px menu.screenX)
                                style.top (length.px menu.screenY)
                            ]
                            // 阻止点击菜单项时冒泡到背景导致立即关闭。
                            prop.onMouseDown (fun ev -> ev.stopPropagation ())
                            prop.onContextMenu (fun ev -> ev.stopPropagation ())
                            // 恰好选中一个节点或一条边时可编辑其文本。
                            let canEditText =
                                (Set.count model.selection.nodeIds = 1
                                 && Set.isEmpty model.selection.edgeIds)
                                || (Set.count model.selection.edgeIds = 1
                                    && Set.isEmpty model.selection.nodeIds)
                            prop.children [
                                item "编辑文本" canEditText (
                                    let n =
                                        model.selection.nodeIds
                                        |> Set.toList
                                        |> List.tryHead
                                    let e =
                                        model.selection.edgeIds
                                        |> Set.toList
                                        |> List.tryHead
                                    StartEdit(n, e)
                                )
                                Html.div [ prop.className "divider" ]
                                item "复制" hasSelection Copy
                                item "剪切" hasSelection Cut
                                item "粘贴" hasClipboard Paste
                                item "删除" hasSelection DeleteSelected
                                Html.div [ prop.className "divider" ]
                                item "适应视图" true FitToView
                            ]
                        ]
                    ]
                ]
            | None -> ()
        ]
    ]

