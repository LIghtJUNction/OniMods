# OniMcp

<img src="./assets/logo.svg" alt="OniMcp" width="180">

用 JavaScript 读取并操作缺氧殖民地。
`search` 发现接口，`code_mode` 组合虚拟文件、游戏操作与事件等待。

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-OniMcp-1b2838?style=flat-square&logo=steam&logoColor=white)](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922)
[![需要 Jlib](https://img.shields.io/badge/Requires-Jlib%20%E2%89%A5%200.3.10-57534e?style=flat-square)](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839)

[English](README_EN.md) · [快速开始](#快速开始) · [原语与事件](#oni-原语与事件速查) · [验证范围](#验证范围)

OniMcp 将正在运行的《缺氧》暴露为本地 MCP（Model Context Protocol）服务，让任意 MCP 客户端读取殖民地状态、定位问题、下达安全受限的游戏操作。Mod 提供接口；模型与客户端由你选择。

本文介绍 **OniMcp 0.2.14**，需启用 **Jlib 0.3.10 或更新的兼容版本**（多个依赖 Mod 共用一份 Jlib）。

## 为什么是 `code_mode`？

OniMcp 默认公开 **2 个工具**：只读发现工具 `search` 与代码执行工具 `code_mode`（内置 Jint ES2020 引擎）：

| 工具 | 职责 |
| --- | --- |
| `search` | 只读发现虚拟文件、事件、原语与底层操作 schema |
| `code_mode` | 用 JavaScript 组合读取、游戏操作和事件等待 |

脚本接口围绕以下四个方面组织：

| 维度 | 做法 |
| --- | --- |
| **观测** | 像读代码仓库一样读取虚拟世界文件（`/active/map/viewport.md`、`/active/colony/status.oni`、`/active/dupes/index.oni`） |
| **操作** | 用 `SEARCH/REPLACE` 编辑虚拟文本，或调用带危险检查的类型化原语（`oni.dig`、`oni.build`、`oni.wire` 等） |
| **时间** | 在脚本里原生 `await oni.waitEvent(...)` / `oni.waitFor(...)`，阻塞脚本而不卡住游戏 |
| **自发现** | `search` 与 `oni.tools(name?, options?)` 按需发现操作，精确名称返回标准参数 schema |

> 需要兼容旧版多工具列表？启动游戏前设置环境变量 `ONIMCP_LEGACY_TOOLS=1` 即可恢复。

## `code_mode` 实战示例

```js
// 停、看、干、等事件、再复查 —— 一次工具调用完成完整闭环
await oni.pause();

const status = await oni.read('/active/colony/status.oni');
const water = oni.element('Water');
print('Water SHC:', water.specificHeatCapacity, 'kDTU for 1t +10C:', oni.calc.heatKDTU(1000, water.specificHeatCapacity, 10));

await oni.dig(112, 205, 118, 208);

// waitEvent 会自动恢复游戏并在事件触发或超时后重新暂停
const hit = await oni.waitEvent(['building_complete', 'dupe_suffocating', 'cycle_start'], {
  maxGameSeconds: 120,
  speed: 3
});

return { status, hit };
```

## 快速开始

1. 在 Steam 创意工坊订阅并启用 [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839) 和 [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922)，确保 Jlib 排在前面，重启游戏。
2. 将 MCP 客户端连接到 `http://localhost:8788/mcp/`（浏览器状态页：`http://localhost:8788/`）。
3. 发起 `initialize`，后续请求携带服务端返回的 `Mcp-Session-Id` 与协商的 `Mcp-Protocol-Version`。支持 MCP `2025-11-25`（含 Tasks）与 `2025-06-18`。

```json
{
  "mcpServers": {
    "oni": {
      "url": "http://localhost:8788/mcp/"
    }
  }
}
```

> 详细接入与协议说明见 [客户端接入指南](https://github.com/LIghtJUNction/OniMods/blob/main/docs/api-developer-guide.md)。殖民地数据需要已载入存档；主菜单响应不代表地图就绪。每次工具调用都需填写 `task` 字段，以便在游戏鼠标旁提示当前动作。

## `oni` 原语与事件速查

| 分类 | 常用接口 | 说明 |
| --- | --- | --- |
| **虚拟文件** | `oni.read(path)` · `oni.ls(path)` · `oni.grep(pat, path)` · `oni.search(q)` · `oni.edit(path, patch, opts)` | 读取地图/殖民地/复制人虚拟文档；`edit` 使用 `SEARCH/REPLACE` 块，`{confirm:false}` 仅预览 |
| **时间与等待** | `oni.pause()` · `oni.resume(speed)` · `oni.time()` · `oni.waitFor(until, opts)` · `oni.sleep(sec)` · `oni.until(fn, opts)` | 推进模拟并在条件满足、出现新危险或超时后自动暂停 |
| **事件中心** | `oni.waitEvent(types, opts)` · `oni.events.since(seq, types)` · `oni.events.seq()` | 监听 `cycle_start`、`day_start`、`night_start`、`red_alert_on/off`、`dupe_arrived/died/suffocating/low_health/starving`、`building_complete`、`research_complete`、`notification`、`game_loaded` 或 `*` |
| **带检查操作** | `oni.dashboard()` · `oni.map(x1,y1,x2,y2)` · `oni.ports(x,y,prefab)` · `oni.dig` · `oni.build` · `oni.wire` · `oni.mop/sweep/harvest/cancel` · `oni.deconstruct` · `oni.enable` · `oni.priority` · `oni.research` · `oni.moveDupe` · `oni.pod.list()/claim()` | 挖掘前查相邻液体与落沙、自动取消无人可达任务；建造默认缺料拒绝；打印舱液体/气体包附泄出提示 |
| **物理与计算** | `oni.element(name)` · `oni.calc.cToK/kToC/heatKDTU/perCycle/perSecond/clamp` | 直接查游戏元素比热容、导热率与相变点，辅助热平衡和产能计算 |
| **自发现与底层** | `oni.tools(name?, options?)` · `oni.call(tool, args)` · `oni.agent(action, args)` | 按条件发现操作与参数；通过 `oni.call` 调用底层原语（如 `world_editor`、`game_control`、`building_control` 等） |

### 按需发现操作

`oni.tools(name?, options?)` 接受可选的精确名称和筛选选项。指定名称时返回该操作的标准 `inputSchema`，保留嵌套数组的 `items` 和 `enum` 值原有类型；不指定名称时返回筛选后的目录。

| 选项 | 用途 |
| --- | --- |
| `query` | 按查询文本匹配操作 |
| `group` | 按操作分组筛选 |
| `mode` | 按声明的操作能力筛选 |
| `risk` | 按声明的风险级别筛选 |
| `limit` | 最多返回多少项；默认 30，最大 100 |

`mode` 是目录中的能力声明，不是权限授予。实际调用仍由原操作的校验与执行规则处理。

```js
return oni.tools("game_control");
```

<details>
<summary>常用虚拟路径与 MCP 资源 URI</summary>

- 完整当前状态：`oni.read('/active/colony/current.oni')`
- 殖民地摘要与复制人索引：`oni.read('/active/colony/status.oni')`、`oni.read('/active/dupes/index.oni')`
- 区域地图与单格文档：`oni.read('/active/map/viewport.md')`、`oni.read('/active/map/cell_81_111.md')`
- MCP Resources：`oni://world/cell/{x}/{y}`、`oni://tools/manifest`、`oni://tools/guide`、`oni://colony/status`、`oni://resources/inventory`

</details>

## 多组分数据

启用提供多组分库存的 Mod（如 CycleTrim / OniSim）后，格子资源中的 `multicomponent` 会报告提供者可用性及各组分的质量与温度；无快照时返回 `available=false` 与原因。

压力与液体占格比例分别带有 `pressureAvailable`、`liquidVolumeFractionAvailable` 标记。当前 OniSim 尚未计算校准后的气液压力与分压，接口会明确报告不可用，解释字段前请先核对可用性标记。

## 连接与安全边界

- **本地优先**：默认仅监听回环地址（`AuthEnabled=false`）。若绑定非回环地址，必须开启认证，否则服务拒绝启动。
- **传输加密**：Bearer token 仅用于鉴权，不加密传输；跨机访问请通过 VPN 或 TLS 反向代理，后端保持回环监听。
- **配置文件**：`OniMcpConfig.json`（加载逻辑见 [`ModInfo.cs`](https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/ModInfo.cs)），修改后在选项中重启服务或重启游戏。
- **高风险操作**：读档、重启游戏、大规模挖改或招募复制人前，客户端应先说明范围并征得用户同意。

## 验证范围

下面保留 0.2.12 单工具检查点的构建与实机记录，并单独列出当前工具面的验收状态：

| 层级 | 当前状态 |
| --- | --- |
| **历史构建与宿主回归（0.2.12）** | `0.2.12` 编译打包通过；协议校验、任务路由与 Jint 预置脚本在独立宿主测试通过 |
| **历史实机记录（0.2.12 单工具版）** | 当时的 `tools/list` 仅暴露 `code_mode`；`oni.tools()` 返回原语目录；`oni.call('game_control', ...)` 成功触发存档加载 |
| **当前构建与宿主回归** | Release 编译与打包通过（0 警告、0 错误）；27 组 Core 回归与 23 项 Server 回归通过，覆盖目录 schema、等待收尾和存档上下文隔离 |
| **当前工具面实机验收** | `search` + `code_mode`、筛选目录与标准 schema 待复查；本轮开发机未运行 ONI |
| **殖民地行为待复查** | 载入殖民地后的 `oni.dashboard()`、`oni.waitEvent` 与 `GameEventHub` 实时事件触发；事件中心轮询降频（基础 1 s、建筑/研究 5 s）后的帧率表现（降频版尚未在运行中的游戏里部署实测） |

详见 [更新记录](https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/CHANGELOG.md)、[协议兼容说明](https://github.com/LIghtJUNction/OniMods/blob/main/docs/mcp-protocol-retirement.md) 和 [接口核验脚本](https://github.com/LIghtJUNction/OniMods/blob/main/scripts/verify_onimcp_tool_surface.py)。

## 演示与反馈

<details>
<summary>Mod 预览</summary>

<img src="preview.png" width="720" alt="OniMcp 预览图">

</details>

### 其他玩家测试与参考视频（Bilibili）

> 说明：以下均为其他玩家发布的 AI 游玩《缺氧》测试视频，**不一定使用了本项目（OniMcp）**，部分可能使用了其他 Mod、自制接口或独立方案，仅作 AI 玩《缺氧》的玩法与效果参考。

- [我把《缺氧》交给 GPT，这三个小人能活下来吗？](https://www.bilibili.com/video/BV1StHe6qESd/)（UP：lifatsas）
- [顶级意识拉满！GPT-6.3 Astra 零攻略挑战缺氧【缺氧大模型排行榜 03】](https://www.bilibili.com/video/BV1mJ2TzvEdb/)（UP：王郁的小站）
- [豆包玩缺氧【缺氧大模型排行榜 EP05】](https://www.bilibili.com/video/BV17t2yzRE6a/)（UP：王郁的小站）
- [千问玩缺氧【缺氧大模型排行榜 EP06】](https://www.bilibili.com/video/BV1ML2tzfEhT/)（UP：王郁的小站）
- [Astra 6.3 初见《缺氧》｜第 1 集](https://www.bilibili.com/video/BV191UKz1EJg/)（UP：我是很厉害厉害的哦）
- [【缺氧】和 AI 一起玩缺氧是种什么体验](https://www.bilibili.com/video/BV1mbNb6CEHw/)（UP：我就叫小瑞）
- [AI 自己玩《缺氧》，第 8 天我读档了｜Claude 玩缺氧 01](https://www.bilibili.com/video/BV1caS5zHEPC/)（UP：洛普说）
- [让 AI 自己学着玩《缺氧》，我睡了一觉，AI 独自玩了 9 小时](https://www.bilibili.com/video/BV1sx2DznEqw/)（UP：仁公智能）

以下为仓库保留的历史操作演示图（非本轮 0.2.14 验收截图）：

| 读取状态与下达操作 | 殖民地建造 | 殖民地总览 |
| --- | --- | --- |
| ![MCP 工作流历史演示](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/mcp-workflow.jpg) | ![殖民地建造历史演示](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-building.jpg) | ![殖民地总览历史演示](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-overview.jpg) |

反馈请附游戏版本、Mod 版本、调用参数、错误返回和最小复现步骤，并移除日志中的令牌与隐私信息：[提交问题](https://github.com/LIghtJUNction/OniMods/issues)。

<div align="center">
  <p>支持开发与测试：<a href="https://donate.lmm.best/?project=onimcp">捐助 OniMcp</a></p>
  <a href="https://donate.lmm.best/?project=onimcp"><img src="https://donate.lmm.best/badge.svg?project=onimcp&currency=CNY&lang=zh-CN&period=all&layout=compact&theme=dark&width=360&title=OniMCP" alt="OniMcp 捐助进度"></a>
</div>

## 来源

OniMcp 属于 [OniMods](https://github.com/LIghtJUNction/OniMods)，其 `code_mode` + 虚拟文件 + 可 `await` 事件方法论已沉淀为通用技能项目 [cae](https://github.com/LIghtJUNction/cae)。第三方组件（[MCP](https://github.com/modelcontextprotocol)、[Jint](https://github.com/sebastienros/jint)、[Harmony](https://github.com/pardeike/Harmony)、[PLib](https://github.com/peterhaneve/ONIMods) 等）保留各自作者与许可。
