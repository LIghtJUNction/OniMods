[img]https://media.githubusercontent.com/media/LIghtJUNction/OniMods/main/.agents/skills/oni-workshop-description/assets/ai-generated-congratulations.png[/img]
[h1]恭喜！[/h1]
[b]这个 Mod 完全由 AI 生成！[/b]
该声明指本项目的 AI 开发方式。第三方库、协议规范和游戏素材各有原作者，继续适用各自署名与许可。

[h1]基地里，哪里最缺氧？[/h1]
[img]https://images.steamusercontent.com/ugc/9805529587412651096/25A00EFAA0AA689478595EE8403943D6AC912E01/[/img]
载入存档，暂停游戏，试着这样问你的 AI 客户端。
[quote]先别下任务。看看复制人附近的氧气，给我两个最值得检查的位置，说说你看到了什么。[/quote]
OniMcp 把殖民地数据交给你选择的 MCP 客户端。你可以追问某一格有哪些气体，也可以让它规划建筑。上图是读图过程的示意。

[h2]怎样安装[/h2]
[img]https://images.steamusercontent.com/ugc/18194108629089850002/BEFE285104DA230FF8D45461B1D0FD088AB10BA0/[/img]
[url=https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839]订阅 Jlib[/url]（0.3.10 或兼容的新版本），再订阅本页。在「模组」里把 Jlib 排在 OniMcp 上方，启用两者后重启游戏。

[h2]把客户端接到游戏[/h2]
[img]https://images.steamusercontent.com/ugc/18321533322952014019/CDEDA2164325758377478909D0C44D9DAE25618F/[/img]
在同一台电脑上添加 Streamable HTTP 服务，保留地址末尾的斜杠。
[code]http://localhost:8788/mcp/[/code]
浏览器打开 http://localhost:8788/ 可检查服务。读地图还要等存档载入。改了 OniMcpConfig.json 里的端口，请重启服务并同步修改客户端地址。

[b]连上却找不到工具？[/b] 请刷新客户端的工具列表，按本次连接实际提供的工具操作。0.2.14 默认提供 search 和 code_mode。默认只在本机使用。让 AI 建造、招募或读档前，先核对范围。

[h2]玩家测试与参考视频[/h2]
以下截图与 Bilibili 视频均来自其他玩家的游玩测试，[b]不一定使用了本项目（OniMcp）[/b]——部分可能使用了其他 Mod、自制接口或独立方案，仅作 AI 玩《缺氧》的玩法与效果参考，界面和工具名也可能与当前版本不同。反馈时请附游戏版本、Mod 版本和去掉私人信息的错误提示。

[list]
[*][url=https://www.bilibili.com/video/BV1StHe6qESd/]我把《缺氧》交给 GPT，这三个小人能活下来吗？（lifatsas）[/url]
[*][url=https://www.bilibili.com/video/BV1mJ2TzvEdb/]GPT-6.3 Astra 零攻略挑战缺氧【缺氧大模型排行榜 03】（王郁的小站）[/url]
[*][url=https://www.bilibili.com/video/BV17t2yzRE6a/]豆包玩缺氧【缺氧大模型排行榜 EP05】（王郁的小站）[/url]
[*][url=https://www.bilibili.com/video/BV1ML2tzfEhT/]千问玩缺氧【缺氧大模型排行榜 EP06】（王郁的小站）[/url]
[*][url=https://www.bilibili.com/video/BV191UKz1EJg/]Astra 6.3 初见《缺氧》第 1 集（我是很厉害厉害的哦）[/url]
[*][url=https://www.bilibili.com/video/BV1mbNb6CEHw/]【缺氧】和 AI 一起玩缺氧是种什么体验（我就叫小瑞）[/url]
[*][url=https://www.bilibili.com/video/BV1caS5zHEPC/]AI 自己玩《缺氧》Claude 玩缺氧 01（洛普说）[/url]
[*][url=https://www.bilibili.com/video/BV1sx2DznEqw/]让 AI 自己学着玩《缺氧》，独自玩了 9 小时（仁公智能）[/url]
[/list]

[url=https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/mcp-workflow.jpg]接入实拍[/url] · [url=https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-building.jpg]建造[/url] · [url=https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-overview.jpg]基地[/url] · [url=https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/.agents/skills/oni-workshop-description/assets/onim-illustrated-onimcp.gif]手绘流程[/url]

[url=https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/README.md]详细说明[/url] · [url=https://github.com/LIghtJUNction/OniMods/issues]反馈问题[/url] · [url=https://donate.lmm.best/?project=onimcp]支持测试[/url]
