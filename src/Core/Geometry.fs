module FabDraw.Core.Geometry

/// 二维向量/点。不可变，所有变换返回新值。
type Vec2 =
    { x: float
      y: float }

    static member (+)(a: Vec2, b: Vec2) = { x = a.x + b.x; y = a.y + b.y }
    static member (-)(a: Vec2, b: Vec2) = { x = a.x - b.x; y = a.y - b.y }
    static member (*)(a: Vec2, s: float) = { x = a.x * s; y = a.y * s }
    static member (*)(s: float, a: Vec2) = a * s
    static member (~-)(a: Vec2) = { x = -a.x; y = -a.y }

module Vec2 =
    let zero = { x = 0.0; y = 0.0 }
    let create x y = { x = x; y = y }

/// 轴对齐矩形（左上角 + 尺寸）。
type Rect =
    { x: float
      y: float
      width: float
      height: float }

module Rect =
    let center (r: Rect) =
        { x = r.x + r.width / 2.0; y = r.y + r.height / 2.0 }

    /// 两个矩形的最小外接矩形。
    let union (a: Rect) (b: Rect) =
        let x = min a.x b.x
        let y = min a.y b.y
        let r = max (a.x + a.width) (b.x + b.width)
        let bt = max (a.y + a.height) (b.y + b.height)
        { x = x; y = y; width = r - x; height = bt - y }

    /// 把内容包围盒居中缩放进视口所需的 zoom 与 offset。
    /// padding 为视口四周留白（屏幕像素），clamp 限定缩放范围。
    let fitTransform
        (content: Rect)
        (viewWidth: float)
        (viewHeight: float)
        (padding: float)
        (minZoom: float)
        (maxZoom: float)
        : {| zoom: float; offset: Vec2 |} =
        if content.width <= 0.0 || content.height <= 0.0 then
            {| zoom = 1.0; offset = Vec2.create padding padding |}
        else
            let availW = max 1.0 (viewWidth - padding * 2.0)
            let availH = max 1.0 (viewHeight - padding * 2.0)
            let zoom =
                min (availW / content.width) (availH / content.height)
                |> max minZoom
                |> min maxZoom
            let cx = content.x + content.width / 2.0
            let cy = content.y + content.height / 2.0
            {| zoom = zoom
               offset =
                   { x = viewWidth / 2.0 - cx * zoom
                     y = viewHeight / 2.0 - cy * zoom } |}

/// 节点上的连接端口方位：左/右/上/下边缘中点。
type PortSide =
    | Left
    | Right
    | Top
    | Bottom

module PortSide =
    /// 全部四个端口。
    let all = [ Left; Right; Top; Bottom ]

    /// 端口在节点包围盒上的世界坐标（边缘中点）。
    let positionOn (bounds: Rect) (port: PortSide) : Vec2 =
        let c = Rect.center bounds
        match port with
        | Left -> { x = bounds.x; y = c.y }
        | Right -> { x = bounds.x + bounds.width; y = c.y }
        | Top -> { x = c.x; y = bounds.y }
        | Bottom -> { x = c.x; y = bounds.y + bounds.height }

    /// 端口朝节点外侧的方向向量（单位向量）。
    let outward (port: PortSide) : Vec2 =
        match port with
        | Left -> Vec2.create -1.0 0.0
        | Right -> Vec2.create 1.0 0.0
        | Top -> Vec2.create 0.0 -1.0
        | Bottom -> Vec2.create 0.0 1.0
