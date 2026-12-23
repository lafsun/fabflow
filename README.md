# FabFlow

> 一个用 F# 编写、运行在浏览器中的矢量流程图 / 示意图编辑器。

FabFlow 采用 Elmish（Model–Update–View）单向数据流与不可变图表模型，将语义图元与 SVG 渲染解耦，提供节点绘制、端口连线、对齐吸附、样式编辑、撤销重做与多主题等交互式绘图能力。

## 功能特性

- **节点绘制**：矩形、圆角矩形、椭圆、菱形；支持拖动、8 个方向调整柄缩放、双击或 `F2` 内联编辑标题。
- **端口连线**：每个节点提供 8 个连接端口（四边中点 + 四角），从端口拖出连线，可拖动已有边的端点改接，并支持箭头与边标签编辑。
- **样式面板**：为选中节点/边设置填充色、描边色、文字颜色与线宽。
- **画布操作**：以光标为锚点滚轮缩放（20%–300%）、空格/中键平移、适应窗口、实际大小、重置视图；支持点阵网格显示与吸附、中心/边缘对齐参考线（带粘滞吸附）。
- **编辑能力**：框选、Shift/Ctrl 加选、复制 / 剪切 / 粘贴、100 步撤销重做、方向键微移、右键上下文菜单。
- **主题切换**：浅色、深色、Metro 三套主题，界面偏好自动保存在 `localStorage`。

## 技术栈

| 层次 | 技术 |
| --- | --- |
| 语言与编译 | F# (.NET 10) → [Fable](https://fable.io/) 5（F# 转 JavaScript） |
| 状态管理 | [Elmish](https://elmish.github.io/elmish/)（MVU 架构） |
| UI 构建 | [Feliz](https://zaid-ajaj.github.io/Feliz/)（F# React DSL）+ React 19 |
| 图形渲染 | 原生 SVG |
| 构建工具 | Vite 8 + pnpm |

## 目录结构

```text
.
├── index.html                 # 页面入口、主题变量与全部 CSS 样式
├── FabFlow.fsproj             # F# 项目文件（Fable 编译入口）
├── package.json               # npm/pnpm 脚本与前端依赖
├── vite.config.js             # Vite 配置（开发端口 5173）
└── src/
    ├── App.fs                 # Elmish 程序入口，挂载到 #root
    ├── Core/
    │   ├── Geometry.fs        # Vec2、Rect、端口方位与视口几何计算
    │   └── Diagram.fs         # 不可变 Diagram（节点、边、样式）模型
    ├── Rendering/
    │   └── SvgRenderer.fs     # 语义模型 → SVG 图元映射、形状图标与缩放柄
    └── Interaction/
        └── State.fs           # Model / Msg / update / view、交互与快捷键
```

## 快速开始

### 前置要求

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 与 [pnpm](https://pnpm.io/)
- Fable 本地工具（通过 `.config/dotnet-tools.json` 固定为 5.15.0）

### 安装与运行

```bash
# 恢复 .NET / Fable 工具与前端依赖
dotnet tool restore
pnpm install

# 开发模式：fable watch + vite 热更新（默认 http://localhost:5173）
pnpm dev

# 生产构建：Fable 编译后由 Vite 打包到 dist/
pnpm build

# 预览构建产物
pnpm preview
```

> 单独运行 `dotnet fable FabFlow.fsproj --noGitignore` 可只编译 F# 到 JavaScript。

## 快捷键

| 按键 / 操作 | 功能 |
| --- | --- |
| 双击 / `F2` | 编辑节点标题或边标签（`Enter` 提交，`Esc` 取消） |
| `Delete` / `Backspace` | 删除选中 |
| `Ctrl + A` | 全选 |
| `Ctrl + Z` / `Ctrl + Y` | 撤销 / 重做 |
| `Ctrl + C` / `X` / `V` | 复制 / 剪切 / 粘贴 |
| 方向键 | 微移选中（1 单位） |
| 拖拽空白处 | 框选 |
| `Shift` / `Ctrl` + 点击 | 加选 / 减选 |
| `空格` + 左键拖拽 / 中键拖拽 | 平移画布 |
| 滚轮 | 以光标为锚点缩放 |
| 选中后拖调整柄 | 调整节点大小 |
| 右键 | 上下文菜单 |
| `Esc` | 取消选择 / 关闭弹层 |

## 设计说明

`Diagram` 是完全不可变的语义模型（`nodes: Map<NodeId, Node>`、`edges: Map<EdgeId, Edge>`），所有修改都返回新实例；`SvgRenderer` 只负责把节点形状与连线编译为 SVG，不关心交互状态；`Interaction.State` 承载视口变换、拖拽会话、对齐参考线、历史栈与 UI 弹层。这种分层使绘图逻辑与渲染、交互彼此独立，便于后续扩展导出格式或新的渲染后端。
