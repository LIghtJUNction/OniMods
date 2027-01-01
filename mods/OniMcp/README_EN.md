# OniMcp

<img src="./assets/logo.svg" alt="OniMcp" width="180">

Read and operate an Oxygen Not Included colony with JavaScript.
Use `search` to discover interfaces and `code_mode` to combine virtual files, game operations and event waits.

[![Steam Workshop](https://img.shields.io/badge/Steam%20Workshop-OniMcp-1b2838?style=flat-square&logo=steam&logoColor=white)](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922)
[![Requires Jlib](https://img.shields.io/badge/Requires-Jlib%20%E2%89%A5%200.3.10-57534e?style=flat-square)](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839)

[简体中文](README.md) · [Quick start](#quick-start) · [Primitives & events](#oni-primitives-and-events) · [Validation](#validation-scope)

OniMcp exposes a running **Oxygen Not Included** game as a local MCP (Model Context Protocol) server. Any MCP client can inspect a colony, diagnose problems, and run bounded game operations. The mod provides the interface; you choose the model and client.

This README describes **OniMcp 0.2.15**, which requires an enabled **Jlib 0.3.10 or newer compatible provider** (dependent mods share one Jlib installation).

## Why `code_mode`?

OniMcp exposes **two public tools**: a read-only `search` discovery tool and `code_mode` (powered by an embedded Jint ES2020 engine):

| Tool | Purpose |
| --- | --- |
| `search` | Read-only discovery of virtual files, events, primitives and operation schemas |
| `code_mode` | Combine reads, game operations and event waits in JavaScript |

The scripting interface covers four areas:

| Dimension | Design |
| --- | --- |
| **Observation** | Read the live world like a repo of virtual files (`/active/map/viewport.md`, `/active/colony/status.oni`, `/active/dupes/index.oni`) |
| **Action** | Apply `SEARCH/REPLACE` text edits to virtual files, or call hazard-checked typed primitives (`oni.dig`, `oni.build`, `oni.wire`, …) |
| **Time** | `await oni.waitEvent(...)` / `oni.waitFor(...)` directly in JavaScript — the script blocks while the game keeps running |
| **Discovery** | `search` and `oni.tools(name?, options?)` discover operations on demand; an exact name returns the standard parameter schema |

> Need the legacy multi-tool surface? Set `ONIMCP_LEGACY_TOOLS=1` before starting the game.

## See `code_mode` in action

```js
// Pause, observe, act, await an event, verify — one tool call
await oni.pause();

const status = await oni.read('/active/colony/status.oni');
const water = oni.element('Water');
print('Water SHC:', water.specificHeatCapacity, 'kDTU for 1t +10C:', oni.calc.heatKDTU(1000, water.specificHeatCapacity, 10));

await oni.dig(112, 205, 118, 208);

// waitEvent resumes the game and pauses again once an event fires or times out
const hit = await oni.waitEvent(['building_complete', 'dupe_suffocating', 'cycle_start'], {
  maxGameSeconds: 120,
  speed: 3
});

return { status, hit };
```

## Quick start

1. Subscribe to and enable [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839) and [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922) in the game's **Mods** menu (keep Jlib ordered first), then restart.
2. Point your MCP client at `http://localhost:8788/mcp/` (browser status page: `http://localhost:8788/`).
3. Send `initialize`, then include the returned `Mcp-Session-Id` and negotiated `Mcp-Protocol-Version` headers. Supports MCP `2025-11-25` (including Tasks) and `2025-06-18`.

```json
{
  "mcpServers": {
    "oni": {
      "url": "http://localhost:8788/mcp/"
    }
  }
}
```

> See the [client integration guide](https://github.com/LIghtJUNction/OniMods/blob/main/docs/api-developer-guide.md) for full protocol details. Colony data requires a loaded save; responding in the main menu does not mean a map is ready. Every tool call requires a short `task` description displayed near the player's cursor in-game.

## `oni` primitives and events

| Area | API | Notes |
| --- | --- | --- |
| **Virtual files** | `oni.read(path)` · `oni.ls(path)` · `oni.grep(pat, path)` · `oni.search(q)` · `oni.edit(path, patch, opts)` | Read map, colony and duplicant files; `edit` applies `SEARCH/REPLACE` patches (`{confirm:false}` previews) |
| **Time & waits** | `oni.pause()` · `oni.resume(speed)` · `oni.time()` · `oni.waitFor(until, opts)` · `oni.sleep(sec)` · `oni.until(fn, opts)` | Advance simulation and pause automatically on condition, new danger, or timeout |
| **Event hub** | `oni.waitEvent(types, opts)` · `oni.events.since(seq, types)` · `oni.events.seq()` | Edge-triggered events: `cycle_start`, `day_start`, `night_start`, `red_alert_on/off`, `dupe_arrived/died/suffocating/low_health/starving`, `building_complete`, `research_complete`, `notification`, `game_loaded`, or `*` |
| **Guarded actions** | `oni.dashboard()` · `oni.map(x1,y1,x2,y2)` · `oni.ports(x,y,prefab)` · `oni.dig` · `oni.build` · `oni.wire` · `oni.mop/sweep/harvest/cancel` · `oni.deconstruct` · `oni.enable` · `oni.priority` · `oni.research` · `oni.moveDupe` · `oni.pod.list()/claim()` | Dig checks adjacent liquids/falling solids and cancels unreachable cells; build refuses missing material by default; pod claims flag liquid/gas spills |
| **Physics & math** | `oni.element(name)` · `oni.calc.cToK/kToC/heatKDTU/perCycle/perSecond/clamp` | Live element SHC, thermal conductivity and phase points for heat/throughput math |
| **Discovery** | `oni.tools(name?, options?)` · `oni.call(tool, args)` · `oni.agent(action, args)` | Filter operations and inspect their parameters; use `oni.call` to invoke underlying handlers (`world_editor`, `game_control`, `building_control`, …) |

### Discover operations on demand

`oni.tools(name?, options?)` accepts an optional exact name and filter options. An exact name returns the operation's standard `inputSchema`, preserving nested array `items` and the original types of `enum` values. Without a name, it returns a filtered catalog.

| Option | Purpose |
| --- | --- |
| `query` | Match operations by query text |
| `group` | Filter by operation group |
| `mode` | Filter by declared operation capability |
| `risk` | Filter by declared risk level |
| `limit` | Maximum results; defaults to 30 and accepts at most 100 |

`mode` describes a catalog capability; it does not grant execution permission. Calls still follow the underlying operation's validation and execution rules.

```js
return oni.tools("game_control");
```

<details>
<summary>Common virtual paths and MCP resource URIs</summary>

- Full current state: `oni.read('/active/colony/current.oni')`
- Colony summary & duplicant index: `oni.read('/active/colony/status.oni')`, `oni.read('/active/dupes/index.oni')`
- Viewport map & cell doc: `oni.read('/active/map/viewport.md')`, `oni.read('/active/map/cell_81_111.md')`
- MCP Resources: `oni://world/cell/{x}/{y}`, `oni://tools/manifest`, `oni://tools/guide`, `oni://colony/status`, `oni://resources/inventory`

</details>

## Multicomponent cells

When a multicomponent provider mod (such as CycleTrim / OniSim) is enabled, the cell resource's `multicomponent` object reports provider availability plus every component's mass and temperature. Without a snapshot it returns `available=false` with a reason.

Pressure and liquid occupancy expose separate `pressureAvailable` and `liquidVolumeFractionAvailable` flags. OniSim does not currently publish calibrated gas/liquid pressure or partial pressure — check the availability flags before interpreting those fields.

## Connection and safety boundaries

- **Local by default**: listens on loopback with `AuthEnabled=false`. Non-loopback bindings require authentication and are rejected without it.
- **Transport security**: Bearer tokens authenticate access without encrypting traffic. Use a VPN or TLS reverse proxy for remote access and keep the backend on loopback.
- **Configuration**: `OniMcpConfig.json` (see [`ModInfo.cs`](https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/ModInfo.cs)). Restart the service or game after edits.
- **High-impact actions**: clients should explain and confirm save loads, restarts, large world edits, or duplicant recruitment with the player.

## Validation scope

The following preserves the build and live-game record from the 0.2.12 single-tool checkpoint and lists current tool-surface acceptance separately:

| Layer | Current status |
| --- | --- |
| **Historical build & host tests (0.2.12)** | `0.2.12` builds and packages; protocol checks, task routing and the Jint prelude pass standalone host tests |
| **Historical live game (0.2.12 single-tool build)** | The mod loaded in ONI; `tools/list` then exposed only `code_mode`; `oni.tools()` returned the primitive catalog; `oni.call('game_control', ...)` started a save load (`loaded: true`) |
| **Current build & host tests** | Release build and packaging pass with no warnings or errors; 27 Core regression groups and 23 Server regressions pass, covering catalog schemas, wait cleanup and save-load context isolation |
| **Current tool-surface acceptance** | `search` + `code_mode`, filtered catalogs and standard schemas await a live-game check; ONI is not running on the development host during this iteration |
| **Colony behavior (pending)** | `oni.dashboard()`, `oni.waitEvent` and `GameEventHub` firing on a loaded colony; FPS impact of the throttled poller (1 s base, 5 s heavy scans — not yet deployed to a running game) |

See the [changelog](https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/CHANGELOG.md), [protocol compatibility record](https://github.com/LIghtJUNction/OniMods/blob/main/docs/mcp-protocol-retirement.md), and [surface verification script](https://github.com/LIghtJUNction/OniMods/blob/main/scripts/verify_onimcp_tool_surface.py).

## Demonstrations and feedback

<details>
<summary>Mod preview</summary>

<img src="preview.png" width="720" alt="OniMcp preview">

</details>

### Third-party gameplay & reference videos (Bilibili)

> Note: The Bilibili videos below are third-party gameplay and test runs of AI playing Oxygen Not Included. **They do not necessarily use OniMcp** — some may use other mods, custom bridges, or independent setups — and are listed for reference only.

- [Handing Oxygen Not Included to GPT — can these three Duplicants survive?](https://www.bilibili.com/video/BV1StHe6qESd/) (by lifatsas)
- [GPT-6.3 Astra zero-guide ONI challenge — ONI LLM Leaderboard 03](https://www.bilibili.com/video/BV1mJ2TzvEdb/) (by 王郁的小站)
- [Doubao plays ONI — ONI LLM Leaderboard EP05](https://www.bilibili.com/video/BV17t2yzRE6a/) (by 王郁的小站)
- [Qwen plays ONI — ONI LLM Leaderboard EP06](https://www.bilibili.com/video/BV1ML2tzfEhT/) (by 王郁的小站)
- [Astra 6.3 first ONI run Ep. 1](https://www.bilibili.com/video/BV191UKz1EJg/) (by 我是很厉害厉害的哦)
- [What it's like playing Oxygen Not Included with an AI](https://www.bilibili.com/video/BV1mbNb6CEHw/) (by 我就叫小瑞)
- [Claude plays ONI Ep. 01](https://www.bilibili.com/video/BV1caS5zHEPC/) (by 洛普说)
- [Letting AI learn and play ONI solo for 9 hours](https://www.bilibili.com/video/BV1sx2DznEqw/) (by 仁公智能)

Historical repository screenshots (not this 0.2.15 acceptance run):

| Read state & act | Colony construction | Colony overview |
| --- | --- | --- |
| ![Historical MCP workflow](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/mcp-workflow.jpg) | ![Historical colony building](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-building.jpg) | ![Historical colony overview](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-overview.jpg) |

Include game/mod versions, request arguments, error output and a minimal repro in an [issue](https://github.com/LIghtJUNction/OniMods/issues), redacting tokens and private addresses.

<div align="center">
  <p>Support development and testing: <a href="https://donate.lmm.best/?project=onimcp">Donate to OniMcp</a></p>
  <a href="https://donate.lmm.best/?project=onimcp"><img src="https://donate.lmm.best/badge.svg?project=onimcp&currency=CNY&lang=en&period=all&layout=compact&theme=dark&width=360&title=OniMCP" alt="OniMcp donation progress"></a>
</div>

## Sources

OniMcp is part of [OniMods](https://github.com/LIghtJUNction/OniMods); its `code_mode` + virtual files + awaitable events pattern is packaged as a reusable skill in [cae](https://github.com/LIghtJUNction/cae). Third-party components ([MCP](https://github.com/modelcontextprotocol), [Jint](https://github.com/sebastienros/jint), [Harmony](https://github.com/pardeike/Harmony), [PLib](https://github.com/peterhaneve/ONIMods)) retain their respective authors and licenses.
