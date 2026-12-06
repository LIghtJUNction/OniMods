# Token Not Included

# OniMods

Mods and developer tools for **Oxygen Not Included**.
Create, build and publish mods with `onim`; connect a colony to an MCP client with OniMcp.

[简体中文](README_ZH.md) · [OniMcp guide](mods/OniMcp/README_EN.md) · [onim CLI](README-onim.md) · [Development & testing](docs/mod-testing.md)

## Projects

| Component | Purpose | Documentation |
| --- | --- | --- |
| **onim** | Create, build, install and publish ONI mods | [CLI guide](README-onim.md) |
| **OniMcp** | Read colony state, run game operations and await events through MCP | [English](mods/OniMcp/README_EN.md) · [中文](mods/OniMcp/README.md) |
| **CycleTrim / OniSim** | Experimental Rust simulation replacement with GPU operators | [Compatibility & save format](mods/CycleTrim/README.md#onisim-原生仿真内核) · [GPU progress](mods/CycleTrim/OniSim/gpu/README.md) |
| **OniOnline** | Multiplayer framework with a lobby, chat and extension interfaces | [Framework guide](mods/OniOnline/README.md) |
| **Jlib** | Shared PLib-compatible prerequisite for dependent mods | [Installation & source](https://github.com/LIghtJUNction/Jlib/blob/main/README.md) |
| **OniHarness** | Host tests and real-game validation for ONI mods | [Test harness](https://github.com/LIghtJUNction/OniHarness) · [Workspace notes](docs/oniharness.md) |
| **OniModTemplate** | Starter project used by `onim init` | [Template](mods/OniModTemplate/README.md) |
| **oni-skills** · optional | Colony engineering guides for cooling, oxygen, ranching and power | [Guides](oni-skills/) · [Repository](https://github.com/LIghtJUNction/oni-skills) |

CycleTrim remains experimental. Its runtime checks, supported GPU regions and mixture save-format requirements are documented in the linked compatibility and progress guides.

## Use OniMcp

1. Subscribe to [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839) and [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922) on Steam Workshop.
2. Enable both in the game's Mods menu, place Jlib above OniMcp, and restart the game.
3. Connect your MCP client to `http://localhost:8788/mcp/`. Load a colony before reading its map or issuing game operations.

The [OniMcp guide](mods/OniMcp/README_EN.md#quick-start) covers client configuration, protocol negotiation and authentication. The [Rust client guide](docs/oni-mcp-cli.md) covers terminal access.

## Develop a mod

Requirements: Rust, .NET SDK 10, a local ONI installation, `unzip` and `tar`.

```bash
git clone --recurse-submodules https://github.com/LIghtJUNction/OniMods.git
cd OniMods
cargo install --path .
onim setup
onim doctor
onim init MyMod --author YourName --desc "My ONI mod"
onim dev -m MyMod
```

`onim setup` detects the game and generates local build configuration. `onim dev` builds the selected mod and installs its development copy. See the [CLI guide](README-onim.md) for installation, recovery and publishing options.

Jlib and OniHarness are separate repositories included as submodules. Their documentation links above open the owning repositories directly.

## MCP tools

OniMcp exposes two public tools by default:

| Tool | Purpose |
| --- | --- |
| `search` | Discover available operations and their schemas |
| `code_mode` | Combine virtual-file reads, typed actions and event waits in JavaScript |

To inspect an operation without changing game state, run this in `code_mode`:

```js
return oni.tools("game_control");
```

`oni.tools(name?, options?)` supports `query`, `group`, `mode`, `risk` and `limit` filters. Lists default to 30 results and accept at most 100. An exact name returns its standard `inputSchema`, including nested array `items` and typed `enum` values. `mode` describes declared capability; it does not grant permission to execute an operation.

Use the live `tools/list`, `search` and `oni.tools()` results when building a client. OniMcp is pre-1.0, so integrations should pin a version. [Primitives and events](mods/OniMcp/README_EN.md#oni-primitives-and-events) documents the available scripting interface.

## Demonstration

> **Test attribution: The screenshot below is from a video of someone else's OniMcp test, not a test by the project author.**

[![A recorded OniMcp colony demonstration](docs/images/gpt-oni-demo/colony-overview.jpg)](https://www.bilibili.com/video/BV1StHe6qESd/)

The [gameplay recording](https://www.bilibili.com/video/BV1StHe6qESd/) follows an MCP client reading state and issuing construction and farming operations, including the failures encountered during that run. It is a historical demonstration; current validation is recorded in the [OniMcp guide](mods/OniMcp/README_EN.md#validation-scope).

## Development and documentation

Run the workspace checks with Python 3 and .NET SDK 10:

```bash
onim doctor
python3 scripts/check_mods.py
```

[Mod testing](docs/mod-testing.md) separates host regressions, reference builds and tests that require an installed game. Keep changes focused, update the affected changelog, and open an issue first when a proposal changes module boundaries or public MCP behavior.

| Topic | Guide |
| --- | --- |
| Architecture | [Architecture and principles](docs/architecture-and-principles.md) |
| MCP integration | [Client developer guide](docs/api-developer-guide.md) |
| Steam publishing | [Publishing workflow](docs/steam-publishing.md) |
| Releases | [onim](CHANGELOG-onim.md) · [OniMcp](mods/OniMcp/CHANGELOG.md) · [CycleTrim](mods/CycleTrim/CHANGELOG.md) · [Template](mods/OniModTemplate/CHANGELOG.md) |
| Project background | [Open-source letter](docs/open-source-letter-en.md) |

> Publish ONI Workshop items as single-file Legacy ZIPs. Do not use SteamCMD `workshop_build_item` or `SteamUGC.SetItemContent`: directory-mode uploads irreversibly break ONI item installation.

## Support

[Donate to OniMcp](https://donate.lmm.best/?project=onimcp) to support development and model API credits used in testing.

An OpenAI-compatible endpoint is optional. [api.lmm.best](https://api.lmm.best) and its [source repository](https://github.com/TokenNotIncluded/lmm-api) are available separately; OniMods does not require a specific model provider.

## License

Original material that LIghtJUNction has the right to license is offered under [Agent Upstream License 1.0-draft.1](LICENSE). This custom draft is **not** an OSI-approved license.

Historical MIT releases retain their original permissions in [LICENSE.MIT](LICENSE.MIT). Third-party and adapted upstream material keeps its own terms; see [LICENSING.md](LICENSING.md). Agent contributors must also read [AGENTS.md](AGENTS.md) and [UPSTREAM.toml](UPSTREAM.toml).

<details>
<summary>Project philosophy and pull request policy</summary>

> This project is developed by AI through a fully automated, end-to-end closed-loop workflow.
>
> **Typing code by hand is human abuse! Protect humans!**

## Pull requests
Low-quality human-written PRs will not be accepted. This includes, but is not limited to:

- Commits written entirely by humans.
- Code that is insufficiently defensive, fails to consider enough scenarios, or is excessively terse, showing obvious signs of human laziness.
- Any form of code typed entirely by hand.

</details>
