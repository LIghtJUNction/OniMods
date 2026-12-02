# OniMods

缺氧（**Oxygen Not Included**）的 Mod 与开发工具集合。
用 `onim` 创建、构建和发布 Mod，用 OniMcp 将殖民地接入 MCP 客户端。

[English](README.md) · [OniMcp 使用指南](mods/OniMcp/README.md) · [onim CLI](README-onim.md) · [开发与测试](docs/mod-testing.md)

## 项目

| 组件 | 用途 | 文档 |
| --- | --- | --- |
| **onim** | 创建、构建、安装和发布缺氧 Mod | [CLI 指南](README-onim.md) |
| **OniMcp** | 通过 MCP 读取殖民地状态、执行操作和等待游戏事件 | [中文](mods/OniMcp/README.md) · [English](mods/OniMcp/README_EN.md) |
| **CycleTrim / OniSim** | 使用 Rust 仿真内核与 GPU 算子的实验性模组 | [兼容性与存档格式](mods/CycleTrim/README.md#onisim-原生仿真内核) · [GPU 进展](mods/CycleTrim/OniSim/gpu/README.md) |
| **OniOnline** | 提供大厅、聊天与扩展接口的联机框架 | [框架文档](mods/OniOnline/README.md) |
| **Jlib** | 多个 Mod 共用的 PLib 兼容前置库 | [安装与源码](https://github.com/LIghtJUNction/Jlib/blob/main/README.md) |
| **OniHarness** | 缺氧 Mod 的宿主测试与实机验证工具 | [测试工具](https://github.com/LIghtJUNction/OniHarness) · [工作区说明](docs/oniharness.md) |
| **OniModTemplate** | `onim init` 使用的新 Mod 模板 | [模板](mods/OniModTemplate/README.md) |
| **oni-skills** · 可选 | 冷却、供氧、养殖和电力等殖民地工程指南 | [攻略](oni-skills/) · [独立仓库](https://github.com/LIghtJUNction/oni-skills) |

CycleTrim 处于实验阶段。启用前请阅读上面的兼容性与进度文档，核对运行时检查、GPU 支持范围以及多组分存档格式要求。

## 使用 OniMcp

1. 在 Steam 创意工坊订阅 [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839) 和 [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922)。
2. 在游戏的 Mods 菜单启用两者，将 Jlib 排在 OniMcp 前面，然后重启游戏。
3. 将 MCP 客户端连接到 `http://localhost:8788/mcp/`。读取地图或执行游戏操作前，先载入殖民地。

[OniMcp 使用指南](mods/OniMcp/README.md#快速开始)介绍客户端配置、协议协商与认证；命令行接入见 [Rust 客户端指南](docs/oni-mcp-cli.md)。

## 开发 Mod

准备 Rust、.NET SDK 10、本机缺氧游戏，以及 `unzip` 和 `tar`。

```bash
git clone --recurse-submodules https://github.com/LIghtJUNction/OniMods.git
cd OniMods
cargo install --path .
onim setup
onim doctor
onim init MyMod --author YourName --desc "我的缺氧 Mod"
onim dev -m MyMod
```

`onim setup` 检测游戏路径并生成本机构建配置；`onim dev` 构建选定 Mod 并安装开发副本。安装、恢复和发布选项统一见 [CLI 指南](README-onim.md)。

Jlib 与 OniHarness 通过子模块加入工作区。上面的文档入口直接指向各自所属仓库。

## MCP 工具

OniMcp 默认公开两个工具：

| 工具 | 用途 |
| --- | --- |
| `search` | 发现可用操作及其参数 schema |
| `code_mode` | 用 JavaScript 组合虚拟文件读取、类型化操作和事件等待 |

在 `code_mode` 中运行下面的只读示例，查看操作定义：

```js
return oni.tools("game_control");
```

`oni.tools(name?, options?)` 支持 `query`、`group`、`mode`、`risk` 和 `limit` 筛选。列表默认返回 30 项，最多 100 项；精确名称返回标准 `inputSchema`，保留嵌套数组的 `items` 与枚举值类型。`mode` 描述声明能力，不授予执行权限。

开发客户端时，以实时的 `tools/list`、`search` 和 `oni.tools()` 返回为准。OniMcp 尚未达到 1.0，集成方应固定版本；脚本接口见[原语与事件速查](mods/OniMcp/README.md#oni-原语与事件速查)。

## 实际演示

> **测试来源：以下截图取自其他人测试 OniMcp 的视频，并非本项目作者本人测试。**

[![视频中的 OniMcp 殖民地操作演示](docs/images/gpt-oni-demo/colony-overview.jpg)](https://www.bilibili.com/video/BV1StHe6qESd/)

[观看完整视频](https://www.bilibili.com/video/BV1StHe6qESd/)，了解 MCP 客户端如何读取状态、安排建造和种植，以及当时遇到的问题。这是历史演示；当前版本的验证记录见 [OniMcp 使用指南](mods/OniMcp/README.md#验证范围)。

## 开发与文档

安装 Python 3 与 .NET SDK 10 后，可运行工作区检查：

```bash
onim doctor
python3 scripts/check_mods.py
```

[Mod 测试说明](docs/mod-testing.md)分别介绍宿主回归、参考程序集构建和需要安装游戏的实机测试。提交应聚焦具体问题，并更新对应变更记录；涉及模块边界或公开 MCP 行为的提案，请先开 issue 说明。

| 主题 | 文档 |
| --- | --- |
| 架构 | [架构与核心原理](docs/architecture-and-principles.md) |
| MCP 接入 | [客户端开发指南](docs/api-developer-guide.md) |
| Steam 发布 | [发布流程](docs/steam-publishing.md) |
| 版本记录 | [onim](CHANGELOG-onim.md) · [OniMcp](mods/OniMcp/CHANGELOG.md) · [CycleTrim](mods/CycleTrim/CHANGELOG.md) · [模板](mods/OniModTemplate/CHANGELOG.md) |
| 项目缘起 | [写给对项目感兴趣的人](docs/open-source-letter-zh.md) |

> 缺氧创意工坊使用单文件 Legacy ZIP 发布。禁止使用 SteamCMD `workshop_build_item` 或 `SteamUGC.SetItemContent` 目录上传；转换不可逆，会导致游戏无法安装条目。

## 支持项目

[捐助 OniMcp](https://donate.lmm.best/?project=onimcp)，支持开发和测试使用的模型 API 额度。

可选的 OpenAI 兼容服务：[api.lmm.best](https://api.lmm.best)，[项目源码](https://github.com/TokenNotIncluded/lmm-api)由 TokenNotIncluded 组织维护。你也可以参与开源贡献；OniMods 不要求使用特定模型供应商。

## 许可证

本仓库中 LIghtJUNction 有权授权的原创材料采用 [Agent Upstream License（AUL）1.0-draft.1](LICENSE)。AUL 是自定义草案，不是 OSI 已批准的开源许可证。

旧版 MIT 授权仍有效，原文见 [LICENSE.MIT](LICENSE.MIT)。第三方材料及来自其他贡献者的改动保持各自授权，具体见 [LICENSING.md](LICENSING.md)。Agent 需阅读 [AGENTS.md](AGENTS.md) 与 [UPSTREAM.toml](UPSTREAM.toml)。
