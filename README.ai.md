# OniMods for agents and developers

[Player guide](README.md) · [简体中文](README_ZH.md) · [OniMcp reference](mods/OniMcp/README_EN.md) · [接入指南](docs/api-developer-guide.md) · [Terminal client](docs/oni-mcp-cli.md)

## Discover the running game

**Start with `tools/list` on every new session.** The installed OniMcp 0.2.12 Workshop build exposes tools such as `world_editor` directly. The same version on `main` defaults to `search` and `code_mode`. Record the build and use the schemas the running game returns. Pin the build when integrating a client.

1. Enable one compatible [Jlib](https://github.com/LIghtJUNction/Jlib) installation (0.3.10 or newer) above OniMcp. Restart through Steam. Check `http://localhost:8788/` on the game machine. Load a save and pause before inspecting the colony.
2. Connect over Streamable HTTP to `http://localhost:8788/mcp/`. Send `initialize`, retain the returned `Mcp-Session-Id` and negotiated `Mcp-Protocol-Version`, then send `notifications/initialized`. Current source supports `2025-11-25` and `2025-06-18`. Use the negotiated version for subsequent requests.
3. Call `tools/list`. Send a short, nonempty `params.arguments.task` with each `tools/call` to explain the action to the player. The separate `params.task` requests asynchronous execution and requires advertised Tasks support on `2025-11-25`.

When available, use `search` for read-only discovery. These two examples are the **params** of separate `tools/call` requests.

```json
{
  "name": "search",
  "arguments": { "task": "Find colony status", "query": "colony" }
}
```

```json
{
  "name": "code_mode",
  "arguments": {
    "task": "Read the loaded colony summary",
    "code": "return await oni.read('/active/colony/status.oni');"
  }
}
```

If the live catalog exposes only the older interface, inspect the `world_editor` schema and use its read command for the same path. If no save is loaded, report that state before making any claims about the colony.

In `code_mode`, `return oni.tools("game_control");` inspects the exact operation schema without running it. Filter the catalog by `query`, `group`, `mode`, `risk` or `limit` (default 30, maximum 100). A capability label grants no permission. See [primitives and events](mods/OniMcp/README_EN.md#oni-primitives-and-events) and the [tool reference](docs/mcp-tools-reference.md).

## Act only within the player's request

Keep inspection read-only. For an authorized change, pause, inspect the affected cells and available materials, then preview the smallest edit. Check liquid exposure, falling solids and escape routes. After issuing the order, advance briefly if needed, pause again and verify the result. An accepted order can still be unreachable. Avoid debug spawning and automatic duplicant selection.

## Build and verify

Read [AGENTS.md](AGENTS.md), [UPSTREAM.toml](UPSTREAM.toml) and the [maintenance guide](docs/autonomous-iteration.md) first. Work on `main`. For a new checkout with Rust, .NET SDK 10, Python 3, `unzip`, `tar` and a local game installation, run the following commands. Linux fixtures also need `cc`.

```sh
git clone --recurse-submodules https://github.com/LIghtJUNction/OniMods.git
cd OniMods
cargo install --locked --path .
onim setup
onim doctor
python3 scripts/check_mods.py
```

`onim setup` detects the game and generates local build settings. To create a mod, run `onim init MyMod --author YourName --desc "My ONI mod"`. Use `onim build -m MyMod` for a package or `onim dev -m MyMod` to install a development copy. See the [CLI guide](README-onim.md) and [template](mods/OniModTemplate/README.md).

Report [host checks, reference builds and in-game tests](docs/mod-testing.md) separately. Keep changes focused and update the affected changelog. Discuss proposed changes to module boundaries or public MCP behavior in an issue first.

| Area | References |
| --- | --- |
| Architecture and validation | [Design](docs/architecture-and-principles.md) · [OniHarness](https://github.com/LIghtJUNction/OniHarness) · [Workspace notes](docs/oniharness.md) |
| CycleTrim and OniSim | [Experimental simulation and save compatibility](mods/CycleTrim/README.md#onisim-原生仿真内核) · [GPU coverage](mods/CycleTrim/OniSim/gpu/README.md) |
| OniOnline | [Lobby, chat and extension limits](mods/OniOnline/README.md) · [SDK](mods/OniOnline/docs/SDK.md) |
| Optional engineering guides | [oni-skills](oni-skills/) · [Upstream](https://github.com/LIghtJUNction/oni-skills) |
| Changelogs | [onim](CHANGELOG-onim.md) · [OniMcp](mods/OniMcp/CHANGELOG.md) · [CycleTrim](mods/CycleTrim/CHANGELOG.md) · [Template](mods/OniModTemplate/CHANGELOG.md) |
| Project background | [Open letter](docs/open-source-letter-en.md) · [中文](docs/open-source-letter-zh.md) · [Third-party gameplay recording](https://www.bilibili.com/video/BV1StHe6qESd/) · [Validation scope](mods/OniMcp/README_EN.md#validation-scope) |

## Update Workshop pages

Generate the [visuals-v1.0.0 illustrations](https://github.com/LIghtJUNction/OniMods/releases/tag/visuals-v1.0.0) with `python3 docs/visuals/render.py OUTPUT_DIR` using Pillow and DejaVu Sans. Keep [source](docs/visuals/render.py) in Git and the GitHub player guides on release asset URLs.

Steam BBCode uses its own image URLs. Preserve the `images.steamusercontent.com` links in the localized descriptions. Release links worked on GitHub but failed to render inside Steam. After a change, open each public language page and verify that every image actually loads. A successful metadata readback alone cannot confirm this.

For authorized page edits, match the item ID in [onim.toml](onim.toml) and inspect it with `onim workshop page show ID`. Use `onim workshop page set ID` with only the changed fields. Verify both languages, the Legacy file handle and unchanged ZIP size. Keep each localized BBCode file under 8,000 UTF-8 bytes.

**Publish mod files only through the [single-file Legacy ZIP workflow](docs/steam-publishing.md).** SteamCMD `workshop_build_item` and `SteamUGC.SetItemContent` irreversibly convert the item to directory mode and break ONI installation.

## Support and licensing

[Donations](https://donate.lmm.best/?project=onimcp) fund OniMcp development and test credits. Players choose their model provider. [LMM API](https://api.lmm.best) and its [source](https://github.com/TokenNotIncluded/lmm-api) are optional.

Original material LIghtJUNction can license uses the [Agent Upstream License 1.0-draft.1](LICENSE), a custom draft without OSI approval. [Historical MIT grants](LICENSE.MIT) remain valid. [Third-party and adapted material](LICENSING.md) retains its own terms.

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
