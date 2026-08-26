module FabDraw.Interaction.State

open Fable.Core
open Feliz
open Elmish
open Browser
open FabDraw.Core.Geometry
open FabDraw.Core.Diagram
open FabDraw.Rendering.SvgRenderer

/// 视口：世界坐标 → 屏幕坐标的变换。
/// screen = world * zoom + offset
type Viewport =
    { zoom: float
      offset: Vec2 }

    static member Default =
        { zoom = 1.0; offset = Vec2.create 60.0 60.0 }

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
    /// 从节点连接柄拖出连线：源节点、起始柄侧、当前鼠标世界坐标、悬停目标节点。
    | Connecting of
        sourceId: NodeId *
        side: HandleSide *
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
      contextMenu: ContextMenu option }

type Msg =
    | NodeMouseDown of NodeId * screenX: float * screenY: float * additive: bool
    /// 在节点连接柄上按下：开始拖出一条连线。side 为起始柄侧。
    | HandleMouseDown of NodeId * HandleSide * screenX: float * screenY: float
    /// 点击边（线段）：选中该边；additive 为 Shift/Ctrl 时切换选择。
    | EdgeMouseDown of EdgeId * additive: bool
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
    | ResetView
    | FitToView
    /// 画布容器尺寸变化（ResizeObserver）。
    | CanvasResized of width: float * height: float
    | AddSampleNode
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

/// 屏幕坐标 → 世界坐标（用于把鼠标事件换算到图元坐标系）。
let screenToWorld (vp: Viewport) (screen: Vec2) : Vec2 =
    { x = (screen.x - vp.offset.x) / vp.zoom
      y = (screen.y - vp.offset.y) / vp.zoom }

let private clamp (lo: float) (hi: float) (v: float) =
    max lo (min hi v)

/// 判定点击与拖拽的位移阈值（屏幕像素），用于区分「点击选择」与「拖拽」。
let private DragThreshold = 4.0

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
    diagram.nodes
    |> Map.toSeq
    |> Seq.tryFindBack (fun (id, n) ->
        (match except with
         | Some e -> id <> e
         | None -> true)
        && p.x >= n.position.x
        && p.x <= n.position.x + n.size.x
        && p.y >= n.position.y
        && p.y <= n.position.y + n.size.y)
    |> Option.map fst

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

/// 将世界坐标吸附到网格。
let private snapValue (grid: float) (v: float) =
    if grid <= 0.0 then v else round (v / grid) * grid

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
          source = { nodeId = a }
          target = { nodeId = b }
          style = EdgeStyle.Default }

    Diagram.Empty
    |> Diagram.addNode n1
    |> Diagram.addNode n2
    |> Diagram.addNode n3
    |> Diagram.addNode n4
    |> Diagram.addEdge (e "start" "process")
    |> Diagram.addEdge (e "process" "decision")
    |> Diagram.addEdge (e "decision" "end")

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
      showGrid = true
      snapToGrid = false
      showGuides = true
      gridSize = 24.0
      guides = []
      contextMenu = None },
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
    | HandleMouseDown (id, side, sx, sy) ->
        if model.spaceDown then
            // 空格按住时让出给画布平移。
            model, Cmd.none
        else
            // 从连接柄按下：立即进入连线态（不需要阈值），并阻止冒泡触发节点拖拽。
            let world = screenToWorld model.viewport (Vec2.create sx sy)
            { model with
                drag = Connecting(id, side, world, None)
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

        | Connecting (sourceId, side, _, _) ->
            let world = screenToWorld model.viewport cur
            // 命中除源节点外的任意节点作为目标。
            let targetId = nodeAtPoint model.diagram (Some sourceId) world
            { model with drag = Connecting(sourceId, side, world, targetId) },
            Cmd.none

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

        | Panning (_, didMove) ->
            // 平移结束；didMove 仅用于区分右键点击，这里统一复位。
            { cleared with drag = Idle }, Cmd.none

        | Connecting (sourceId, _, _, targetId) ->
            match targetId with
            | None ->
                // 未落在节点上：取消连线。
                { cleared with drag = Idle }, Cmd.none
            | Some targetId ->
                // 若同源→目标的边已存在，则直接选中它，不重复创建。
                let existing =
                    cleared.diagram.edges
                    |> Map.tryPick (fun _ e ->
                        if e.source.nodeId = sourceId && e.target.nodeId = targetId then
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
                          source = { nodeId = sourceId }
                          target = { nodeId = targetId }
                          style = EdgeStyle.Default }
                    { cleared with
                        drag = Idle
                        diagram = Diagram.addEdge edge cleared.diagram
                        history = commit cleared
                        selection =
                            { nodeIds = Set.empty
                              edgeIds = Set.singleton edge.id } },
                    Cmd.none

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
        let vp = zoomAt model.viewport center (1.0 / model.viewport.zoom)
        { model with viewport = vp; animating = true }, Cmd.none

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

    | AddSampleNode ->
        let node =
            { id = newId ()
              position =
                  screenToWorld
                      model.viewport
                      (Vec2.create 300.0 200.0)
              size = Vec2.create 150.0 60.0
              shape = RoundedRectangle 8.0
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
                        source = { nodeId = Map.find e.source.nodeId idMap }
                        target = { nodeId = Map.find e.target.nodeId idMap } })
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
        { model with showGrid = not model.showGrid }, Cmd.none

    | ToggleSnap ->
        { model with snapToGrid = not model.snapToGrid }, Cmd.none

    | ToggleGuides ->
        { model with showGuides = not model.showGuides; guides = [] },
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
        elif key = "Escape" then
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

[<Emit("requestAnimationFrame($0)")>]
let private raf (cb: float -> unit) : float = jsNative

[<Emit("cancelAnimationFrame($0)")>]
let private cancelRaf (id: float) : unit = jsNative

/// 从事件目标向上查找带 data-node-id 的元素，返回命中的节点 id。
[<Emit("(() => { const t = $0.target; const e = t && t.closest && t.closest('[data-node-id]'); return e ? e.getAttribute('data-node-id') : null; })()")>]
let private closestNodeId (ev: Browser.Types.Event) : string = jsNative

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
                measure ()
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
                    let p = pointFromClient mev.clientX mev.clientY
                    mouseRef.current <- Some p
                    dispatchRef.current (MouseMove(p.x, p.y))
                let onUp (_ev: Browser.Types.Event) =
                    dispatchRef.current MouseUp
                window.addEventListener ("mousemove", onMove)
                window.addEventListener ("mouseup", onUp)
                fun () ->
                    window.removeEventListener ("mousemove", onMove)
                    window.removeEventListener ("mouseup", onUp)),
        [| box dragging |]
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
                | DraggingNodes _ | Panning _ | Connecting _ -> true
                | _ -> false
            [ "fabdraw-canvas"
              if model.spaceDown then "fabdraw-canvas-panning"
              if dragging then "fabdraw-canvas-dragging" ]
            |> String.concat " "
        )
        svg.custom ("data-diagram", "fabdraw")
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
                    svg.fill "url(#fabdraw-grid)"
                    svg.custom ("pointerEvents", "none")
                ]

            // 世界坐标系内容
            Svg.g [
                svg.custom ("transform", worldTransform vp)
                // 按钮触发的视图变化启用平滑过渡；拖拽/滚轮时关闭以保证跟手。
                if model.animating then
                    svg.custom ("className", "fabdraw-world-animating")
                svg.children [
                    // 边（先画，置于节点下层）
                    yield!
                        model.diagram.edges.Values
                        |> Seq.choose (fun e ->
                            renderEdge
                                (Set.contains e.id model.selection.edgeIds)
                                (fun id ev ->
                                    if ev.button = 0.0 && not model.spaceDown then
                                        ev.stopPropagation ()
                                        let additive =
                                            ev.shiftKey
                                            || ev.ctrlKey
                                            || ev.metaKey
                                        dispatch (EdgeMouseDown(id, additive)))
                                model.diagram.nodes
                                e)

                    // 节点：仅处理左键；中键/右键/空格+左键冒泡到 SVG 走平移/菜单。
                    yield!
                        model.diagram.nodes.Values
                        |> Seq.map (fun n ->
                            renderNode
                                (Set.contains n.id model.selection.nodeIds)
                                (fun id ev ->
                                    if ev.button = 0.0 && not model.spaceDown then
                                        ev.stopPropagation ()
                                        let p = localPoint ev
                                        let additive =
                                            ev.shiftKey
                                            || ev.ctrlKey
                                            || ev.metaKey
                                        dispatch (NodeMouseDown(id, p.x, p.y, additive)))
                                (fun id side ev ->
                                    if ev.button = 0.0 && not model.spaceDown then
                                        ev.stopPropagation ()
                                        let p = localPoint ev
                                        dispatch (HandleMouseDown(id, side, p.x, p.y)))
                                n)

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
                    | Connecting (sourceId, side, current, targetId) ->
                        match Map.tryFind sourceId model.diagram.nodes with
                        | Some source ->
                            let anchor = handlePosition source side
                            // 命中目标时，终点贴到目标对应侧中点；否则跟随鼠标。
                            let endPoint =
                                match targetId with
                                | Some tid ->
                                    model.diagram.nodes.TryFind tid
                                    |> Option.map (fun t ->
                                        match side with
                                        | Output -> handlePosition t Input
                                        | Input -> handlePosition t Output)
                                    |> Option.defaultValue current
                                | None -> current
                            let valid = targetId.IsSome
                            Svg.path [
                                svg.d (curvePath anchor endPoint)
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
        // 使容器可聚焦以接收全局键盘事件。
        prop.tabIndex 0
        prop.onKeyDown (fun ev ->
            let key = ev.key
            // 空格用于「平移」临时模式，阻止默认（页面滚动/按钮激活）。
            if key = " " || key = "Spacebar" then
                ev.preventDefault ()
            // 拦截方向键，避免页面滚动。
            if
                key = "ArrowLeft"
                || key = "ArrowRight"
                || key = "ArrowUp"
                || key = "ArrowDown"
            then
                ev.preventDefault ()
            // 拦截我们接管的 Ctrl 快捷键（尤其 Ctrl+A），避免浏览器默认全选页面文本。
            let ctrl = ev.ctrlKey || ev.metaKey

            if
                ctrl
                && (key = "a" || key = "A" || key = "z" || key = "Z"
                    || key = "y" || key = "Y" || key = "c" || key = "C"
                    || key = "x" || key = "X" || key = "v" || key = "V")
            then
                ev.preventDefault ()
            dispatch (
                KeyDown(
                    key,
                    ev.ctrlKey,
                    ev.shiftKey,
                    (ev.target :?> Browser.Types.Element).tagName
                )
            ))
        prop.onKeyUp (fun ev -> dispatch (KeyUp ev.key))
        prop.children [
            // 顶部工具条
            Html.div [
                prop.style [
                    style.padding 10
                    style.display.flex
                    style.gap 8
                    style.borderBottom (1, borderStyle.solid, "#e5e7eb")
                    style.backgroundColor "#f9fafb"
                ]
                prop.children [
                    Html.button [
                        prop.text "+ 添加节点"
                        prop.onClick (fun _ -> dispatch AddSampleNode)
                    ]
                    Html.button [
                        prop.text "↶ 撤销"
                        prop.disabled model.history.past.IsEmpty
                        prop.onClick (fun _ -> dispatch Undo)
                    ]
                    Html.button [
                        prop.text "↷ 重做"
                        prop.disabled model.history.future.IsEmpty
                        prop.onClick (fun _ -> dispatch Redo)
                    ]
                    Html.button [
                        prop.text "适应"
                        prop.onClick (fun _ -> dispatch FitToView)
                    ]
                    Html.button [
                        prop.text "100%"
                        prop.onClick (fun _ -> dispatch ZoomToActual)
                    ]
                    Html.button [
                        prop.text "放大"
                        prop.onClick (fun _ -> dispatch ZoomIn)
                    ]
                    Html.button [
                        prop.text "缩小"
                        prop.onClick (fun _ -> dispatch ZoomOut)
                    ]
                    Html.button [
                        prop.text "重置视图"
                        prop.onClick (fun _ -> dispatch ResetView)
                    ]
                    Html.button [
                        prop.text "删除选中"
                        prop.disabled
                            (Set.isEmpty model.selection.nodeIds
                             && Set.isEmpty model.selection.edgeIds)
                        prop.onClick (fun _ -> dispatch DeleteSelected)
                    ]
                    Html.button [
                        prop.text (if model.showGrid then "网格:开" else "网格:关")
                        prop.onClick (fun _ -> dispatch ToggleGrid)
                    ]
                    Html.button [
                        prop.text (if model.snapToGrid then "吸附:开" else "吸附:关")
                        prop.onClick (fun _ -> dispatch ToggleSnap)
                    ]
                    Html.button [
                        prop.text (if model.showGuides then "参考线:开" else "参考线:关")
                        prop.onClick (fun _ -> dispatch ToggleGuides)
                    ]
                    Html.span [
                        prop.style [ style.marginLeft 10; style.color "#6b7280" ]
                        prop.text
                            (sprintf
                                "缩放: %.0f%% | 拖拽框选 · Shift加选 · 空格+左键/中键平移 · Ctrl+A 全选 · Ctrl+Z/Y 撤销重做"
                                (vp.zoom * 100.0))
                    ]
                ]
            ]

            // 画布
            Canvas model dispatch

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
                        prop.style [
                            style.display.block
                            style.width (length.percent 100)
                            style.padding (6, 12)
                            style.textAlign.left
                            style.borderWidth 0
                            style.backgroundColor.transparent
                            style.fontSize 13
                            style.color (if enabled then "#111827" else "#9ca3af")
                        ]
                        prop.onClick (fun _ ->
                            if enabled then
                                dispatch msg
                                dispatch CloseContextMenu)
                    ]
                Html.div [
                    // 透明背景捕获外部点击以关闭。
                    prop.style [
                        style.position.fixedRelativeToWindow
                        style.left 0
                        style.top 0
                        style.right 0
                        style.bottom 0
                        style.zIndex 50
                    ]
                    prop.onMouseDown (fun _ -> dispatch CloseContextMenu)
                    prop.onContextMenu (fun ev ->
                        ev.preventDefault ()
                        dispatch CloseContextMenu)
                    prop.children [
                        Html.div [
                            prop.style [
                                style.position.fixedRelativeToWindow
                                style.left (length.px menu.screenX)
                                style.top (length.px menu.screenY)
                                style.minWidth 160
                                style.backgroundColor "#ffffff"
                                style.border (1, borderStyle.solid, "#e5e7eb")
                                style.borderRadius 6
                                style.boxShadow (0, 4, 12, color.black)
                                style.padding (4, 0)
                                style.zIndex 51
                            ]
                            // 阻止点击菜单项时冒泡到背景导致立即关闭。
                            prop.onMouseDown (fun ev -> ev.stopPropagation ())
                            prop.onContextMenu (fun ev -> ev.stopPropagation ())
                            prop.children [
                                item "复制" hasSelection Copy
                                item "剪切" hasSelection Cut
                                item "粘贴" hasClipboard Paste
                                item "删除" hasSelection DeleteSelected
                                Html.div [
                                    prop.style [
                                        style.height 1
                                        style.backgroundColor "#e5e7eb"
                                        style.margin (4, 0)
                                    ]
                                ]
                                item "适应视图" true FitToView
                            ]
                        ]
                    ]
                ]
            | None -> ()
        ]
    ]

