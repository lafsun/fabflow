module FabDraw.Core.Diagram

open FabDraw.Core.Geometry

/// 节点形状。DSL 只描述「画什么」，具体 SVG path 由渲染器决定。
type NodeShape =
    | Rectangle
    | RoundedRectangle of radius: float
    | Ellipse
    | Diamond

/// 填充与描边样式。
type NodeStyle =
    { fill: string
      stroke: string
      strokeWidth: float
      textColor: string }

    static member Default =
        { fill = "#ffffff"
          stroke = "#3b82f6"
          strokeWidth = 2.0
          textColor = "#111827" }

type NodeId = string
type EdgeId = string

/// 节点：语义图元，与渲染后端无关。
type Node =
    { id: NodeId
      position: Vec2
      size: Vec2
      shape: NodeShape
      title: string
      style: NodeStyle }

    /// 节点在世界坐标系下的包围盒。
    member this.Bounds : Rect =
        { x = this.position.x
          y = this.position.y
          width = this.size.x
          height = this.size.y }

/// 边的端点：节点 id + 连接所用端口方位。
type Endpoint =
    { nodeId: NodeId
      port: PortSide }

/// 边样式。
type EdgeStyle =
    { stroke: string
      strokeWidth: float
      arrow: bool
      /// 边标签文字颜色（无标签时忽略）。
      textColor: string }

    static member Default =
        { stroke = "#6b7280"
          strokeWidth = 2.0
          arrow = true
          textColor = "#374151" }

type Edge =
    { id: EdgeId
      source: Endpoint
      target: Endpoint
      /// 边上的文本标签（空字符串表示无标签）。
      label: string
      style: EdgeStyle }

/// 图表文档：不可变模型。所有修改通过模块内函数返回新实例。
type Diagram =
    { nodes: Map<NodeId, Node>
      edges: Map<EdgeId, Edge> }

    static member Empty =
        { nodes = Map.empty
          edges = Map.empty }

module Diagram =
    let addNode (n: Node) (d: Diagram) =
        { d with nodes = d.nodes.Add(n.id, n) }

    let addEdge (e: Edge) (d: Diagram) =
        { d with edges = d.edges.Add(e.id, e) }

    let removeEdge (id: EdgeId) (d: Diagram) =
        { d with edges = d.edges.Remove id }

    let moveNode (id: NodeId) (pos: Vec2) (d: Diagram) =
        match d.nodes.TryFind id with
        | None -> d
        | Some n ->
            { d with
                nodes = d.nodes.Add(id, { n with position = pos }) }

    /// 用新的左上角与尺寸替换节点（调整大小用）。
    let resizeNode (id: NodeId) (pos: Vec2) (size: Vec2) (d: Diagram) =
        match d.nodes.TryFind id with
        | None -> d
        | Some n ->
            { d with
                nodes = d.nodes.Add(id, { n with position = pos; size = size }) }

    let setNodeTitle (id: NodeId) (title: string) (d: Diagram) =
        match d.nodes.TryFind id with
        | None -> d
        | Some n ->
            { d with nodes = d.nodes.Add(id, { n with title = title }) }

    let setEdgeLabel (id: EdgeId) (label: string) (d: Diagram) =
        match d.edges.TryFind id with
        | None -> d
        | Some e ->
            { d with edges = d.edges.Add(id, { e with label = label }) }

    let removeNode (id: NodeId) (d: Diagram) =
        let nodes = d.nodes.Remove id
        let edges =
            d.edges
            |> Map.filter (fun _ e -> e.source.nodeId <> id && e.target.nodeId <> id)
        { nodes = nodes; edges = edges }
