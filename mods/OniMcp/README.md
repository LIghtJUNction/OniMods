<div align="center">
  <img src="./assets/logo.svg" alt="OniMcp" width="320">
  <p><strong>用一段 JavaScript 控制《缺氧》殖民地。<code>search</code> + <code>code_mode</code> 双工具 · 虚拟世界文件 · 可 <code>await</code> 游戏事件。</strong></p>

  <p>
    <a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922"><img src="https://img.shields.io/badge/Steam%20Workshop-OniMcp-1b2838?style=flat-square&logo=steam&logoColor=white" alt="Steam Workshop"></a>
    <a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839"><img src="https://img.shields.io/badge/Requires-Jlib%20%E2%89%A5%200.3.10-c2410c?style=flat-square" alt="Requires Jlib"></a>
    <img src="https://img.shields.io/badge/Version-0.2.12-ea580c?style=flat-square" alt="Version">
    <img src="https://img.shields.io/badge/MCP-2025--11--25-1c1917?style=flat-square" alt="MCP">
    <img src="https://img.shields.io/badge/Tool%20Surface-search%20%2B%20code__mode-15803d?style=flat-square" alt="search + code_mode">
    <a href="../../LICENSE"><img src="https://img.shields.io/badge/License-AUL%201.0--draft.1-57534e?style=flat-square" alt="License"></a>
  </p>

  <p>
    <a href="#快速开始">快速开始</a> ·
    <a href="#code_mode-实战示例">实战示例</a> ·
    <a href="#oni-原语与事件速查">原语与事件</a> ·
    <a href="#多组分数据">多组分</a> ·
    <a href="#连接与安全边界">安全边界</a> ·
    <a href="#验证范围">验证范围</a> ·
    <a href="README_EN.md">English</a>
  </p>

  <a href="README_EN.md"><img src="preview.png" width="720" alt="OniMcp 预览图"></a>
</div>

---

OniMcp 将正在运行的《缺氧》暴露为本地 MCP（Model Context Protocol）服务，让任意 MCP 客户端读取殖民地状态、定位问题、下达安全受限的游戏操作。Mod 提供接口；模型与客户端由你选择。

本文介绍 **OniMcp 0.2.12**，需启用 **Jlib 0.3.10 或更新的兼容版本**（多个依赖 Mod 共用一份 Jlib）。

## 为什么是 `code_mode`？

传统 MCP 会塞给模型几十个零碎工具，既浪费上下文又只能反复轮询。OniMcp 默认只公开 **2 个工具**：只读发现工具 `search` 与代码执行工具 `code_mode`（内置 Jint ES2020 引擎）：

| 维度 | 做法 |
| --- | --- |
| **观测** | 像读代码仓库一样读取虚拟世界文件（`/active/map/viewport.md`、`/active/colony/status.oni`、`/active/dupes/index.oni`） |
| **操作** | 用 `SEARCH/REPLACE` 编辑虚拟文本，或调用带危险检查的类型化原语（`oni.dig`、`oni.build`、`oni.wire` 等） |
| **时间** | 在脚本里原生 `await oni.waitEvent(...)` / `oni.waitFor(...)`，阻塞脚本而不卡住游戏 |
| **自发现** | `oni.tools()` 列出全部底层操作与参数 schema，不再靠提示词背诵工具表 |

> 需要兼容旧版多工具列表？启动游戏前设置环境变量 `ONIMCP_LEGACY_TOOLS=1` 即可恢复。

### 公开工具

| 工具 | 用途 |
| --- | --- |
| `code_mode` | 执行 JavaScript，读取虚拟世界文件、等待游戏事件并调用受检原语 |
| `search` | 只读发现虚拟文件、事件、原语与底层操作 schema |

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
| **自发现与底层** | `oni.tools(name?)` · `oni.call(tool, args)` · `oni.agent(action, args)` | 查询并调用所有内部/隐藏原语（如 `world_editor`、`game_control`、`building_control` 等） |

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

按工程规范分开汇报不同层级的验证结果：

| 层级 | 当前状态 |
| --- | --- |
| **构建与宿主回归** | `0.2.12` 编译打包通过；协议校验、任务路由与 Jint 预置脚本在独立宿主测试通过 |
| **实机已验证** | 游戏加载 `0.2.12` 后 `tools/list` 暴露 `code_mode` 与 `search`；`oni.tools()` 返回完整原语目录；`oni.call('game_control', ...)` 成功触发存档加载 |
| **实机待复查** | 载入殖民地后的 `oni.dashboard()`、`oni.waitEvent` 与 `GameEventHub` 实时事件触发；事件中心轮询降频（基础 1 s、建筑/研究 5 s）后的帧率表现（降频版尚未在运行中的游戏里部署实测） |

详见 [更新记录](https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/CHANGELOG.md)、[协议兼容说明](https://github.com/LIghtJUNction/OniMods/blob/main/docs/mcp-protocol-retirement.md) 和 [接口核验脚本](https://github.com/LIghtJUNction/OniMods/blob/main/scripts/verify_onimcp_tool_surface.py)。

## 演示与反馈

以下为仓库保留的历史操作演示图（非本轮 0.2.12 验收截图）：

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
