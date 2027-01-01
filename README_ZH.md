# OniMods · Token Not Included

<!-- readmeter:views -->
![README](https://github.com/LIghtJUNction/gh-readmeter/releases/download/portfolio-readmeters/repo-1247271738.gif)![README views (estimated)](https://img.shields.io/github/downloads/LIghtJUNction/gh-readmeter/portfolio-readmeters/repo-1247271738.gif.svg?label=README+%E6%9F%A5%E7%9C%8B%E6%AC%A1%E6%95%B0%EF%BC%88%E4%BC%B0%E7%AE%97%EF%BC%89&style=flat-square&labelColor=24292f&color=087f70&displayAssetName=false)
<!-- /readmeter:views -->

[English](README.md) · [给 AI 和开发者的文档](README.ai.md) · [做自己的 Mod](README-onim.md)

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/colony.gif" width="100%" alt="OniMcp 扫过基地，读出氧气分布。点图订阅"></a>

**《缺氧》里，哪两处最缺氧？** 装上 [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922)，就能让你的 AI 客户端读存档里的基地，帮你找原因。

## 先订阅 Jlib，再挑想玩的 Mod

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/library.gif" width="100%" alt="Jlib 是三个 Mod 共用的前置库。点图订阅"></a>

从 Steam 创意工坊订阅 [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839)，再按需要选。**点名字就能打开订阅页。**

| 想做什么 | 订阅哪个 |
| --- | --- |
| 让 AI 检查基地、规划建造 | [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922) |
| 和朋友开房聊天，各玩各的存档 | [OniOnline](https://steamcommunity.com/sharedfiles/filedetails/?id=3835145552) |
| 试试一格里混合两种气体，**只用测试档** | [CycleTrim](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166689) |

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/order-Jlib.gif" width="100%" alt="在模组菜单中把 Jlib 放在上方，勾选两项，重启游戏"></a>

打开「模组」，把 **Jlib 拖到所选 Mod 上方**，勾选两者，重启游戏。Jlib 只启用一份。玩家无需下载源码或 GIF。

## OniMcp · 让 AI 看一眼基地

<a href="mods/OniMcp/README.md"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/connect.gif" width="100%" alt="同一台电脑上的 MCP 客户端通过 http://localhost:8788/mcp/ 连接游戏"></a>

载入存档并暂停。在同一台电脑的 MCP 客户端中添加 Streamable HTTP 服务，地址填 `http://localhost:8788/mcp/`。支持 `mcpServers` 的客户端可合并这段配置。

```json
{"mcpServers":{"oni":{"url":"http://localhost:8788/mcp/"}}}
```

> 先保持暂停，别下任务。看看复制人附近的氧气，告诉我最该先检查哪两个位置，为什么？

连不上时，先在浏览器打开 `http://localhost:8788/` 看状态。需要改端口时，在 OniMcp 选项点 **Open config folder**，把 `OniMcpConfig.json` 里的 `"Port"` 改为例如 `8790`。重启服务，客户端地址也换成 `http://localhost:8790/mcp/`。

[接入指南](mods/OniMcp/README.md#快速开始) · [玩家测试与参考视频](mods/OniMcp/README.md#其他玩家测试与参考视频bilibili) · [基地工程指南](https://github.com/LIghtJUNction/oni-skills)

<details>
<summary>Bilibili 相关测试视频参考（其他玩家录制，不一定使用本项目）</summary>

以下视频均来自其他玩家的游玩测试，**不一定使用了 OniMcp**（部分可能使用其他 Mod、自制接口或独立方案），仅作 AI 玩《缺氧》参考：

- [我把《缺氧》交给 GPT，这三个小人能活下来吗？](https://www.bilibili.com/video/BV1StHe6qESd/)（lifatsas）
- [GPT-6.3 Astra 零攻略挑战缺氧【缺氧大模型排行榜 03】](https://www.bilibili.com/video/BV1mJ2TzvEdb/)（王郁的小站）
- [豆包玩缺氧【缺氧大模型排行榜 EP05】](https://www.bilibili.com/video/BV17t2yzRE6a/)（王郁的小站）
- [千问玩缺氧【缺氧大模型排行榜 EP06】](https://www.bilibili.com/video/BV1ML2tzfEhT/)（王郁的小站）
- [Astra 6.3 初见《缺氧》｜第 1 集](https://www.bilibili.com/video/BV191UKz1EJg/)（我是很厉害厉害的哦）
- [【缺氧】和 AI 一起玩缺氧是种什么体验](https://www.bilibili.com/video/BV1mbNb6CEHw/)（我就叫小瑞）
- [AI 自己玩《缺氧》｜Claude 玩缺氧 01](https://www.bilibili.com/video/BV1caS5zHEPC/)（洛普说）
- [让 AI 自己学着玩《缺氧》，独自玩了 9 小时](https://www.bilibili.com/video/BV1sx2DznEqw/)（仁公智能）

</details>

## OniOnline · 各玩各的，一起聊天

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3835145552"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/chat.gif" width="100%" alt="两座基地之间互发消息，Ctrl + T 打开聊天。点图订阅 OniOnline"></a>

主菜单打开「浏览大厅」→「创建大厅」，把大厅码发给朋友。连上后进入存档，按 **Ctrl + T** 聊天，按 **Esc** 关闭。默认只共享聊天，双方的基地独立运行。[大厅与版本限制](mods/OniOnline/README.md)

## CycleTrim · 一格里能有两种气体吗？

**高风险实验。先备份，另开测试档。** 混合存档可能无法在卸载或降级后读取。

<a href="mods/CycleTrim/README.md"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/mixture.gif" width="100%" alt="放大一个格子，青色氧气与橙色二氧化碳共存"></a>

CycleTrim 分别记录氧气和二氧化碳的质量，实验它们怎样流动和混合。动图是示意，实际效果见[实验记录](docs/cycletrim-u60-multicomponent-live-20261120.json)和[存档说明](mods/CycleTrim/OniSim/docs/save-format.md)。

[反馈问题](https://github.com/LIghtJUNction/OniMods/issues) · [支持测试](https://donate.lmm.best/?project=onimcp) · [许可](LICENSING.md) · [开发与贡献](README.ai.md)
