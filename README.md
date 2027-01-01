# OniMods · Token Not Included

<!-- readmeter:views -->
![README](https://github.com/LIghtJUNction/gh-readmeter/releases/download/portfolio-readmeters/repo-1247271738.gif)![README views (estimated)](https://img.shields.io/github/downloads/LIghtJUNction/gh-readmeter/portfolio-readmeters/repo-1247271738.gif.svg?label=README+%E6%9F%A5%E7%9C%8B%E6%AC%A1%E6%95%B0%EF%BC%88%E4%BC%B0%E7%AE%97%EF%BC%89&style=flat-square&labelColor=24292f&color=087f70&displayAssetName=false)
<!-- /readmeter:views -->

[简体中文](README_ZH.md) · [For AI agents and developers](README.ai.md) · [Build a mod](README-onim.md)

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/colony.gif" width="100%" alt="OniMcp scans a colony for low oxygen. Click to subscribe."></a>

**Where are my Duplicants running out of oxygen?** With [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922), your AI client can inspect a live *Oxygen Not Included* colony and tell you where to look first.

## Get Jlib, then pick a mod

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/library.gif" width="100%" alt="One Jlib installation serves all three mods. Click to subscribe."></a>

Subscribe to [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839) on Steam Workshop. Pick what you want to do and follow the matching Workshop link.

| I want to… | Subscribe to |
| --- | --- |
| Ask AI about my base and plan construction | [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922) |
| Chat with a friend while playing separate saves | [OniOnline](https://steamcommunity.com/sharedfiles/filedetails/?id=3835145552) |
| Try mixing gases in a single cell, **on a disposable save only** | [CycleTrim](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166689) |

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/order-Jlib.gif" width="100%" alt="Move Jlib above your mod, enable both and restart the game."></a>

Open **Mods**, move **Jlib above your chosen mod**, enable both and restart. Enable only one copy of Jlib. Steam handles the installation. You can skip the source code and GIF downloads.

## OniMcp · Ask about your colony

<a href="mods/OniMcp/README_EN.md"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/connect.gif" width="100%" alt="Connect a local MCP client to the game at http://localhost:8788/mcp/"></a>

Load a save and pause. Add a Streamable HTTP server at `http://localhost:8788/mcp/` in an MCP client on the same computer. If it uses `mcpServers`, merge this entry into its configuration.

```json
{"mcpServers":{"oni":{"url":"http://localhost:8788/mcp/"}}}
```

> Leave the game paused and issue no orders. Check the oxygen near my Duplicants. Which two places should I inspect first, and why?

Having trouble connecting? Open `http://localhost:8788/` in a browser to check the service. To change ports, choose **Open config folder** in OniMcp options. For example, set `"Port"` to `8790` in `OniMcpConfig.json`, restart the service and update the client URL to `http://localhost:8790/mcp/`.

[Connection guide](mods/OniMcp/README_EN.md#quick-start) · [Third-party test & reference videos](mods/OniMcp/README_EN.md#third-party-gameplay--reference-videos-bilibili) · [Colony engineering guides](https://github.com/LIghtJUNction/oni-skills)

<details>
<summary>Bilibili gameplay & test videos (third-party runs; not necessarily using OniMcp)</summary>

These videos are recorded by other players and **do not necessarily use OniMcp** (some may use other mods, custom bridges, or independent setups); listed for reference only:

- [Handing Oxygen Not Included to GPT](https://www.bilibili.com/video/BV1StHe6qESd/) (lifatsas)
- [GPT-6.3 Astra zero-guide ONI run — ONI LLM Leaderboard 03](https://www.bilibili.com/video/BV1mJ2TzvEdb/) (王郁的小站)
- [Doubao plays ONI — ONI LLM Leaderboard EP05](https://www.bilibili.com/video/BV17t2yzRE6a/) (王郁的小站)
- [Qwen plays ONI — ONI LLM Leaderboard EP06](https://www.bilibili.com/video/BV1ML2tzfEhT/) (王郁的小站)
- [Astra 6.3 first ONI run Ep. 1](https://www.bilibili.com/video/BV191UKz1EJg/) (我是很厉害厉害的哦)
- [Playing ONI with an AI](https://www.bilibili.com/video/BV1mbNb6CEHw/) (我就叫小瑞)
- [Claude plays ONI Ep. 01](https://www.bilibili.com/video/BV1caS5zHEPC/) (洛普说)
- [Letting AI learn and play ONI solo for 9 hours](https://www.bilibili.com/video/BV1sx2DznEqw/) (仁公智能)

</details>

## OniOnline · Two colonies, one conversation

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3835145552"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/chat.gif" width="100%" alt="Two colonies exchange messages. Press Ctrl + T to chat. Click to subscribe to OniOnline."></a>

Browse lobbies from the main menu, create a room and send a friend the lobby code. Once connected, load a save and press **Ctrl + T** to chat or **Esc** to close. By default each player runs a separate colony. [Lobby and version limits](mods/OniOnline/README.md)

## CycleTrim · Can two gases share a cell?

**High-risk experiment. Back up your original and use a disposable save.** Mixed saves may be unreadable after removal or downgrade.

<a href="mods/CycleTrim/README.md"><img src="https://github.com/LIghtJUNction/OniMods/releases/download/visuals-v1.0.0/mixture.gif" width="100%" alt="One cell contains oxygen in teal and carbon dioxide in orange."></a>

CycleTrim tracks oxygen and carbon dioxide separately to study how they flow and mix. The animation illustrates the idea. See the [in-game test](docs/cycletrim-u60-multicomponent-live-20261120.json) and [save compatibility notes](mods/CycleTrim/OniSim/docs/save-format.md).

[Report a problem](https://github.com/LIghtJUNction/OniMods/issues) · [Support testing](https://donate.lmm.best/?project=onimcp) · [Licensing](LICENSING.md) · [Contributing](README.ai.md)
