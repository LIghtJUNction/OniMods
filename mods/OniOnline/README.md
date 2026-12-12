# OniOnline — 大厅、聊天与联机开发框架

![OniOnline 预览图](preview.png)

OniOnline 的默认玩法是 **ChatOnly**：提供大厅、连接会话和文字聊天。世界观察、原生行星入驻等服务需要另一个玩法 Mod 主动注册、选择并声明能力；单独安装本包不会开启完整多人殖民地模拟。

本文描述 **main 分支源码**，网络协议为 **11**，配套使用仓库固定的 Jlib 0.3.11。已发布的 **0.5.4** 尚未包含下文的 U60 世界适配和玩法切换入口。

## 先把大厅用起来

先订阅并启用 [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839) 与 [OniOnline](https://steamcommunity.com/sharedfiles/filedetails/?id=3835145552)，重启游戏。基础会话不要求安装 CycleTrim，也不以拥有 DLC 为前提。

当前源码接通了以下操作路径；**本轮新增入口的 U60 实机与双端验收尚待完成**：

1. 主菜单点击 **浏览大厅**。可筛选 Steam / 局域网，或输入大厅码。
2. 选择 **创建大厅**，进入连接表单。填写昵称和大厅名称；在 **网络设置** 中选择传输方式、局域网端口和可选密码，再点 **创建大厅**。
3. 房间中复制大厅码给参与者。对方使用浏览页或大厅码加入，聊天玩法成功连接后进入同一个房间界面。
4. 已连接并载入殖民地后，通过管理栏气泡 **通讯** 或默认 **Ctrl+T** 打开聊天；**Esc** 关闭。快捷键可在游戏中重绑定。未连接时不显示聊天 HUD。

新入口复用原有创建与握手逻辑。连接状态会区分正在尝试、等待下次重连和最终失败，并保留原因。聊天发送失败会保留输入，便于重试。SDK 发送成功的语义是传输层接受了消息。远端处理与逐个参与者的送达确认，需要调用者自己的协议。

## 使用世界玩法

联机双方从同一份源码构建框架和[独立示例 Planet Signals](../../examples/OniOnline.PlanetSignals/README.md)，按 Jlib、OniOnline、Planet Signals 的顺序启用。示例采用每位玩家一颗行星的规则。它提供共享计数器的接口，没有额外的游戏按钮。

1. 在浏览大厅或网络设置中点击当前玩法，切换到 `example.planet-signals`。只有注册多个玩法时才显示切换入口。已选择世界玩法并载入殖民地后，也可以从打印舱打开 **大厅设置**。
2. 房主创建大厅。客机选择相同玩法后加入，等待双方核对模组，收到星系预览后选择落点并确认。房主确认预留位置后，客机才可登记行星。
3. 断开连接后，客机重新核对清单和行星身份，重新订阅状态。修改启用列表只影响之后创建或加入的房间。

## U60 的能力边界

| 流程 | main 源码在 U60（763796）上的条件 |
| --- | --- |
| 大厅、聊天、成员列表和断线重连 | 默认开启聊天玩法，无需 DLC 或 CycleTrim |
| 模组核验、SDK 消息与状态 | 客机收到房主确认的完整准入名单后，已注册的通道可用 |
| 行星登记与世界观察 | 玩法声明世界服务，双方都支持行星与观察能力。观察还需获得授权 |
| 原生星图目录 | 房主和订阅方都需启用 Spaced Out!，只同步已发现的星图条目 |
| 远程挖掘、建造和复制人指令 | 普通构建关闭原生执行 |
| 整座殖民地迁移、火箭运输和离线追赶 | 尚未提供完整玩法流程 |

[适配表](Network/SessionCompatibility.cs)仅登记构建 744825 和 763796。其他构建仍可进行基础聊天，进入需要原生适配的玩法时会返回 `native_adapter_unavailable`。仅启用聊天时不会读取或同步对方世界。

## Mod 一致性与传输

连接时核验所需 Mod 的来源、版本、内容哈希和加载状态；重连后重新确认。未声明策略的 Mod 按必需处理。不一致时使用原生界面提示；来自公开工坊的内容可以走相应下载流程，下载后仍需玩家确认启用，并在需要时重启加载。

本地开发 Mod 不会被自动上传给别人。状态同步只覆盖注册的通道，不复制任意 Mod 内存，游戏物资、复制人和存档转移需要另行实现相应流程。

局域网默认 TCP 端口为 `27140`，发现端口为 UDP `27141`：

- 局域网直连：`oni://IP:27140`。
- Steam 大厅：`oni://steam/<lobby id>`。
- 局域网链路面向可信网络；大厅密码不加密 TCP 数据。跨公网使用应另行配置受信网络通道。

语音默认 **Ctrl+V** 按住说话仍属开发能力，麦克风、焦点切换和双端体验未完成验收，目前保留为开发能力。

## 给玩法 Mod 作者

在 `OnLoad` 注册 `GameplayFramework.Register`，并在连接前选择玩法。默认只注册 `onionline.chat`。需要世界服务的玩法声明 `onionline.worlds.v1` 并满足原生能力协商；声明能力不能绕过本机适配门禁。

`OnePlanetPerPlayer` 是可复用 SDK 规则，不是默认注册的完整多人玩法。`OniOnline.Framework` 是 `netstandard2.0` 的独立程序集，不依赖 Unity、ONI 或 PLib。

- [SDK](docs/SDK.md)
- [兼容性契约](docs/FRAMEWORK-COMPATIBILITY.md)
- [Mod 同步 SDK](docs/SDK-MOD-SYNC.md)
- [Mod 内容同步](docs/MOD-CONTENT-SYNC.md)
- [构建、安装与测试](docs/build-install-test-zh.md)

## 已验证与未验证

三端测试使用实际会话、模组核验、星系协调器和 Planet Signals 代码，模拟时钟和原生世界。覆盖首条查询丢失、房主回复丢失、订阅过期、断线重连及恢复后的计数。另有独立的真实回环 TCP 测试，覆盖三个客户端进程、每方向 2,048 B/s、每个代理数据块 160 ms ± 70 ms 延迟与 2,000 格地图。

已使用 U60 本机游戏程序集编译框架适配层和示例。**尚未完成两个真实游戏客户端的联机验收**。实际图形界面、Steam 下载和语音仍需单独验证。

源码构建需要合法安装的游戏引用；从仓库按构建文档运行。纯 SDK/宿主回归可使用：

```sh
dotnet run --project tests/OniOnline.Tests/OniOnline.Tests.csproj -c Release -p:ImportDirectoryBuildProps=false
```

该命令从 OniMods 仓库根执行。探针构建仅用于开发，不进入普通发行包。测试未知玩法前保留存档副本。

## 图示、来源与反馈

手绘图说明框架与工具链，具体玩法状态见上方能力表：

![OniOnline 开发流程手绘示意](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/.agents/skills/oni-workshop-description/assets/onim-illustrated-onionline.gif)

<p align="center"><img src="assets/onionline-logo-v1.png" alt="OniOnline 标志" width="240"></p>

项目采用 AI 生成开发与迭代。第三方库和原版游戏素材保留原作者及许可，见[第三方声明](THIRD_PARTY_NOTICES.txt)。[反馈问题](https://github.com/LIghtJUNction/OniMods/issues)时请提供双方版本、所选玩法、传输方式与错误码；移除大厅密码、私人地址和账号信息。
