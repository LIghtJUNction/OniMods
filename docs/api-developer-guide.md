# ONI MCP API 开发者指南

本文档面向开发者和高级用户，说明如何通过 HTTP JSON-RPC 2.0 与 Oxygen Not Included MCP 服务器交互。

**API 稳定性警告:** 在 `OniMcp` 发布 `1.0.0` 之前，HTTP 行为、工具名称、参数结构、资源路径和返回字段都可能发生不兼容变更。第三方客户端应锁定目标版本，运行时读取 `tools/list`、公开 `search` 或 `code_mode` 中的 `oni.tools()`，并为字段缺失、重命名和语义调整预留兼容逻辑。

## 快速开始

### 1. 启动服务器

1. 将 `OniMcp` Mod 安装到缺氧游戏的 `mods/` 目录。
2. 启动游戏并启用 **ONI MCP Server**。
3. 加载存档。
4. MCP 服务器默认在 `http://localhost:8788/mcp/` 启动。

如需局域网访问，创建或编辑 `OniMcpConfig.json`:

```json
{
  "Host": "0.0.0.0",
  "Port": 8788,
  "AuthEnabled": true,
  "AuthToken": "replace-with-a-strong-token"
}
```

启用认证时，客户端应发送:

```text
Authorization: Bearer <token>
```

也兼容:

```text
X-Oni-Mcp-Token: <token>
```

### 2. 配置 MCP 客户端

Claude Desktop / Cursor 的示例配置:

```json
{
  "mcpServers": {
    "oni": {
      "url": "http://localhost:8788/mcp/"
    }
  }
}
```

### 3. 协议协商

OniMcp 支持 MCP `2025-06-18` 和 `2025-11-25` 的工具和资源访问。客户端先发送 `initialize`，保存服务端签发的 `Mcp-Session-Id` 和协商版本。客户端提议的版本受支持时，服务端返回该版本，否则返回 `2025-11-25`。Tasks 仅对 `2025-11-25` 会话开放。

`2026-07-28` 无会话协议及 `server/discover` 已停用。旧记录见 [协议回归与历史来源](mcp-protocol-retirement.md)。

初始化示例会打印响应头，便于读取会话 ID：

```bash
curl -i -sS -X POST http://localhost:8788/mcp/ \
  -H 'Content-Type: application/json' \
  -H 'Accept: application/json, text/event-stream' \
  -H 'Mcp-Protocol-Version: 2025-11-25' \
  -d '{
    "jsonrpc": "2.0",
    "id": 1,
    "method": "initialize",
    "params": {
      "protocolVersion": "2025-11-25",
      "capabilities": {},
      "clientInfo": { "name": "cli", "version": "1.0" }
    }
  }'
```

服务端响应头会包含 `Mcp-Session-Id`。之后的会话请求携带：

```text
Mcp-Session-Id: <session id>
Mcp-Protocol-Version: 2025-11-25
```

## 推荐工具面

Authoritative `world_editor` model:

- Saves are directories; `latest/` is the fixed alias for the current/latest save.
- `cd latest` enters a save; `cd` or `cd ~` exits to `/`.
- The world is represented as structured files, not action endpoints.
- World changes use SEARCH/REPLACE edits against one file. Prefer one block; multiple blocks require outer `allowPartial=true` and cannot be transactionally rolled back.
- Do not add `*.patch` action files; route edits by the file being edited.

Default public surface: search + code_mode:

| Tool | Purpose |
| --- | --- |
| `search` | Read-only discovery of virtual files, events, primitives and operation schemas. |
| `code_mode` | JavaScript reads, game operations and event waits through the `oni` API. |

The following registered controls are hidden by default and remain available through
`oni.call(name, args)` inside `code_mode`. Set `ONIMCP_LEGACY_TOOLS=1` only when a
client explicitly needs the compatible multi-tool catalog.

| Tool | Purpose |
|------|---------|
| `agent_control` | Compact coordinate-based entry for autonomous agents: dashboard (reachable food, alerts, vitals), text map, guarded dig/build/wire, area orders, Printing Pod and bounded `watch`. Delegates to the controls below. |
| `benchmark` | Read-only protocol benchmark. |
| `building_control` | Building planning, materials, configuration, storage, filters, production, side screens, and rockets. |
| `game_control` | Pause, speed, saves, sandbox, and UI operations. |
| `navigation_control` | Camera movement, world switching, overlays, focus, and screenshots. |
| `orders_control` | Area orders, priorities, designation changes, and conduit/wire cuts. |
| `server_control` | Server diagnostics and operations; discover the current arguments with `oni.tools("server_control")`. |
| `world_editor` | Filesystem-style world editor. Supports read/search and SEARCH/REPLACE edits over virtual save/world files, including typed operation files under `/active/ops/`. |

Internal virtual-file operations are not direct MCP tools:

- `colony_control`, `coordinate_control`, `dupes_control`, `read_control`, and `search_control` are internal operations available through `oni.call` or validated `world_editor` virtual-file routing.
- Do not send those names as `tools/call params.name`. Use `code_mode` with `oni.call`, virtual world files, or structured resources.
- Exact orders read `/active/ops/tools.md` and edit the matching typed operation file. Raw-coordinate compatibility entries remain internal and are not a public client surface.

New integrations should discover the two public entrypoints from `tools/list`, then query `search` or `oni.tools(name?, options?)` for the required operation.

## 参数设计约定

新工具面采用搜索/动作优先:

- Use `oni.call("world_editor", {command: "search", query: "wire"})` for world/building discovery and public `search` for operation discovery. Internal `search_control` is a virtual-file implementation detail, not a direct client tool.
- 优先传 `query`、`target`、`search`、`name`、`id`、`areaId`。
- Public tools do not accept raw `x/y`, `x1/y1/x2/y2`, `dx/dy`, `points`, or `anchors`. Exact orders read `/active/ops/tools.md` and edit `/active/ops/orders.md`; select only current public typed files/tools and ignore hidden `coordinate_control` and `/active/ops/coordinate.md` compatibility entries.
- 写入和执行动作应支持 `dryRun` 或 `confirm`。
- 危险或大范围精确操作必须保持 pause -> read/plan -> dry-run -> confirm -> verify。
- 面向任务的结果应返回 `reachable`、`executable`、失败原因、缺失条件和建议下一步。
- 建造相关结果应返回材料可行性，至少说明需要材料、可用材料和缺口。

当前公开工具的 `tools/call` 都要求 `arguments.task` 是非空字符串，用来描述这次调用的用户任务；缺失或空值会在工具分派前被拒绝。

## 调用示例

### 列出工具

```bash
curl -sS -X POST http://localhost:8788/mcp/ \
  -H 'Content-Type: application/json' \
  -H "Mcp-Session-Id: $SID" \
  -H 'Mcp-Protocol-Version: 2025-11-25' \
  -d '{
    "jsonrpc": "2.0",
    "id": 2,
    "method": "tools/list",
    "params": {}
  }'
```

后续请求沿用初始化返回的 `Mcp-Session-Id` 和协商版本。工具清单以当前会话的 `tools/list` 结果为准。

### 搜索工具

```json
{
  "jsonrpc": "2.0",
  "id": 3,
  "method": "tools/call",
  "params": {
    "name": "search",
    "arguments": {
      "task": "Find the public tool for wiring and build materials",
      "query": "wire"
    }
  }
}
```

### 读取殖民地状态

```json
{
  "jsonrpc": "2.0",
  "id": 4,
  "method": "resources/read",
  "params": {
    "uri": "oni://colony/status"
  }
}
```

### 查看可用的 typed operations

```json
{
  "jsonrpc": "2.0",
  "id": 5,
  "method": "tools/call",
  "params": {
    "name": "code_mode",
    "arguments": {
      "task": "Inspect the typed operation files before planning an exact order",
      "code": "return await oni.call(\"world_editor\", {\"command\": \"read\", \"path\": \"/active/ops/tools.md\"});"
    }
  }
}
```

需要区域或精确位置时，以 `world_editor` 暴露的地图和 typed operation files 为准；不要直接调用内部 `read_control` / `coordinate_control`。

### 预览蓝图和材料

```json
{
  "jsonrpc": "2.0",
  "id": 6,
  "method": "tools/call",
  "params": {
    "name": "code_mode",
    "arguments": {
      "task": "Preview a Manual Generator near the Printing Pod",
      "code": "return await oni.call(\"building_control\", {\"domain\": \"planning\", \"action\": \"preview\", \"prefabId\": \"ManualGenerator\", \"material\": \"CopperOre\", \"query\": \"near printing pod\"});"
    }
  }
}
```

预期结果包含类似字段:

```json
{
  "reachable": true,
  "executable": true,
  "materials": {
    "requirementKnown": true,
    "requiredKg": 400.0,
    "selectedAvailableKg": 910.0,
    "satisfied": true,
    "shortageKg": 0.0,
    "availableMaterials": [
      { "tag": "CopperOre", "availableKg": 910.0 }
    ]
  }
}
```

先检查结果及 `materials.valid` 和 `reasonCode`；`valid=false` 时不要继续执行。`insufficient_material` 表示目标世界本地库存不足，`invalid_material_requirement` 表示无效或无法验证的原生配方，包括 NaN/Infinity；这些拒绝均返回 `materials.satisfied=false`。无效需求的 `requiredKg=null` 不是放行信号。随后检查 `materials.satisfied`：`false` 应展示需求、库存和已知缺口，`null` 表示材料可达性仍未知。

### 放置精确建造计划

精确建造先读 `/active/map/viewport.md`（需要时 zoom 或读 `symbols/glyphs.md`），再对可编辑地图 Markdown 执行 SEARCH/REPLACE，把目标空格 token 改为 `建筑名:优先级`，可选加 `#材料字`。该路由内部翻译为 `building_control build_area` anchors；`/active/ops/build.md` 只用于不带 raw coordinates 的语义 `plan`/`auto_connect` 等 typed calls。默认建议单 block；多 block 只在外层 `allowPartial=true` 时允许，且无法事务回滚。预览时外层 edit 用 `dryRun=true`、`confirm=false`（或省略）；执行必须新建独立 edit，外层用 `dryRun=false`、`confirm=true`，并确保内层命令标志不冲突。执行后重读地图/状态验证。

### 剪断线路

```json
{
  "jsonrpc": "2.0",
  "id": 8,
  "method": "tools/call",
  "params": {
    "name": "code_mode",
    "arguments": {
      "task": "Cut conduits in the starter-wire area",
      "code": "return await oni.call(\"orders_control\", {\"domain\": \"conduit\", \"action\": \"cut_conduits\", \"areaId\": \"starter-wire\", \"type\": \"auto\", \"confirm\": true});"
    }
  }
}
```

`type=auto` 默认包含气管、液管、固体轨道、电线和逻辑线。只剪电线可传 `type=wire`，只剪逻辑线可传 `type=logic`。

## 资源读取

常用资源:

| URI | 说明 |
|-----|------|
| `oni://colony/status` | 周期、复制人数、速度、暂停状态 |
| `oni://colony/diagnostics` | 缺氧、断粮、过热等诊断 |
| `oni://colony/summary` | 面向行动规划的殖民地摘要 |
| `oni://resources/inventory` | 资源库存 |
| `oni://resources/food` | 食物库存和保质信息 |
| `oni://dupes/status-check` | 复制人位置、差事、需求和疑似不可达 |
| `oni://power/summary` | 电网摘要和电池状态 |
| `oni://power/ports` | 电力接口格、锚点、接线点和端口是否已有电线 |
| `oni://world/text-map` | 文本地图 |
| `oni://buildings/defs` | 可建造建筑定义 |
| `oni://tools/manifest` | 工具清单 |
| `oni://tools/search?query=wire` | 按关键词发现操作 |

## code_mode 脚本

在 `code_mode` 的 `code` 字段中组合操作；`task` 描述这次用户任务。需要操作定义时先调用公开 `search`，或执行下面的只读脚本：

```js
return oni.tools("game_control");
```

`oni.tools(name?, options?)` 的筛选选项是 `query`、`group`、`mode`、`risk` 和 `limit`。列表默认 30 项，最多 100 项；精确名称返回标准 `inputSchema`，保留嵌套 `items` 与枚举值类型。`mode` 只描述声明能力，不授予执行权限。事件等待和有界操作示例见 [OniMcp 使用指南](../mods/OniMcp/README.md)。

### 异步任务

在 `2025-11-25` 会话中，先确认 `initialize` 返回的能力包含 `tasks`。外层 `params.task` 启用协议异步任务；内层 `arguments.task` 是展示给玩家的任务说明：

```json
{
  "jsonrpc": "2.0",
  "id": 10,
  "method": "tools/call",
  "params": {
    "name": "code_mode",
    "arguments": {
      "task": "Verify asynchronous task result handling",
      "code": "return {ok: true};"
    },
    "task": {}
  }
}
```

保存创建回执中的 `result.task.taskId`，通过 `tasks/get` 读取状态。脚本或原生延迟操作完成前，任务保持 `working`；达到 `completed`、`failed` 或 `cancelled` 后，再读取 `tasks/result`：

```json
{
  "jsonrpc": "2.0",
  "id": 11,
  "method": "tasks/get",
  "params": {"taskId": "<task-id>"}
}
```

```json
{
  "jsonrpc": "2.0",
  "id": 12,
  "method": "tasks/result",
  "params": {"taskId": "<task-id>"}
}
```

`tasks/result` 的 JSON-RPC `result` 直接包含工具的 `content`、`isError` 和 `_meta`。任务关联位于 `_meta["io.modelcontextprotocol/related-task"].taskId`，工具原有元数据会保留；不要再读取旧的 `result.result` 包装。过早读取会得到未就绪的工具错误，应继续通过 `tasks/get` 判断状态。

取消请求不会撤销已经开始的游戏操作。取消后仍可能收到真实执行回执；同时检查任务状态、工具结果和游戏状态，避免重放已经执行的动作。

## 开发目录

```text
mods/OniMcp/
├── ModInfo.cs           # KMod 入口
├── Config/              # 选项
├── Core/                # MCP 协议类型
├── Localization/        # STRINGS
├── Patches/             # Harmony 补丁与游戏策略
├── UI/                  # 运行时 Overlay
├── Server/              # HTTP/MCP 服务
├── Support/             # 日志、路径、反射
└── Tools/
    ├── Core/            # 工具与资源注册
    ├── Entry/           # 公开脚本入口与各域操作入口
    ├── WorldEditor/     # 虚拟世界文件系统
    ├── Shared/          # 共享辅助
    └── Impl/            # 各域实现
```

开发建议:

1. 新公开能力优先扩展 `Tools/Entry/` 的聚合入口。
2. 域实现放在 `Tools/Impl/<Domain>/`。
3. Shared search, material, and reachability logic lives in `Tools/Shared/`; exact spatial operations are routed through typed files under `/active/ops/`.
4. Public tool descriptions are maintained with their factories in `Tools/Entry/CodeModeTools.cs` and `Tools/Core/CodeModeCatalog.cs`; keep them in English.
5. 使用 `tools/list`、公开 `search` 和 `oni.tools()` 核对注册结果，并运行工具目录与 schema 回归检查。

## 客户端兼容建议

- 客户端使用受支持的版本完成 `initialize`，保存服务端签发的 `Mcp-Session-Id`，并通过当前会话的 `tools/list` 发现可用工具。
- 不要硬编码旧版细粒度工具列表。
- Do not pass coordinates to ordinary tools. Exact orders use `/active/ops/orders.md`; exact construction edits map tokens in `/active/map/viewport.md`. Ignore hidden coordinate compatibility entries.
- 先读取 manifest，再按 `domain/action` 组织调用。
- 对缺失字段、未知 action 和 `executable=false` 做兼容处理。
- 对危险动作始终要求用户确认，并在执行后读取状态验证。
