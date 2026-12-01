# OniMcp

[![OniMcp preview](preview.png)](README.md)

OniMcp exposes a running **Oxygen Not Included** game as a local MCP service. A compatible client can inspect a colony, investigate a problem, and request explicit game actions. The mod supplies the interface; you choose the model and client.

This README describes **OniMcp 0.2.11**, which requires an enabled **Jlib 0.3.10 or a newer compatible provider**. Dependent mods share one Jlib installation. Check the installed package and your client's support separately.

After opening the Printing Pod, use `building_control` with `domain=side_surface surface=facility kind=printing_pod action=list_immigrants` to inspect the current candidates and their stats. Preview your chosen `candidateId` with `claim_duplicant` and `dryRun=true`. Recruit with the same ID and `confirm=true`. Use `list_rewards` and `claim` for care packages.

A single map edit can queue excavation and construction on natural terrain. Pass the returned `pendingStatusRead` to `world_editor` to check the coordinates, status and current blocker for up to 128 deferred placements at once.

## Start here

1. Subscribe to and enable [Jlib](https://steamcommunity.com/sharedfiles/filedetails/?id=3835083839) and [OniMcp](https://steamcommunity.com/sharedfiles/filedetails/?id=3807166922) in the game's **Mods** menu, then restart.
2. Connect your MCP client to `http://localhost:8788/mcp/`. The browser status page is `http://localhost:8788/`.
3. Discover this session's tools and resources before reading state. Colony data requires a loaded save; a service responding in the main menu does not mean a map is ready.

The service supports MCP `2025-06-18` and `2025-11-25` for tool and resource access. Call `initialize`, then send the returned `Mcp-Session-Id` and negotiated `Mcp-Protocol-Version` on session requests. Tasks require a `2025-11-25` session. A conforming MCP client should handle this exchange. See the [client integration guide](https://github.com/LIghtJUNction/OniMods/blob/main/docs/api-developer-guide.md).

## Read first, then choose an action

Eight tools form the public interface. Use `tools/list` for their current parameters. `read_control` is no longer a public tool.

| Entry | Purpose |
| --- | --- |
| `world_editor` | List, search and read world data through virtual paths; perform supported edits |
| `game_control` | Pause, speed, bounded simulation advance and other game controls |
| `navigation_control` | Camera, overlays and screenshots |
| `building_control` | Building plans, placement and facility controls |
| `orders_control` | Digging, sweeping, mopping, deconstruction and related orders |
| `server_control` | Service status, catalog and task management |
| `benchmark` | Measurement and diagnostics of tool call paths |
| `agent_control` | Compact, coordinate-based entry for autonomous agents: dashboard, text map, guarded dig/build/wire, Printing Pod and bounded watch |

Useful starting reads:

- Complete current state: `world_editor command=read path=/active/colony/current.oni`.
- Structured cell data: `resources/read` with `{"uri":"oni://world/cell/81/111"}`. Replace the coordinates with a cell in your map.
- A cell document with further reads: `world_editor command=read path=/active/map/cell_81_111.md`.

Other starting resources include `oni://tools/manifest`, `oni://tools/guide`, `oni://colony/status` and `oni://resources/inventory`. Discover URI templates with `resources/list` and `resources/templates/list`.

The directory's current-state preview remains valid JSON and points to the complete document. A preview is not the full result. Follow-up guidance must still match the tools and resources exposed by the current session.

## `agent_control` for autonomous agents

`agent_control` wraps the existing controls behind one `action` argument with raw `x`/`y` (or `x1,y1,x2,y2`) coordinates and short JSON results. It is meant for long unattended sessions where every token and every mistake counts.

| Action | What it does |
| --- | --- |
| `dashboard` | Dupe vitals and head-cell gas, stocks, **reachable** food kcal (stored or loose food no dupe can reach is reported separately with its location), power, alerts, notifications, research, pod timer, pending builds, unreachable orders and disabled buildings |
| `map` | Plain-text map of an area with building, wire and pipe glyphs |
| `ports` | Input/output port cells of a building at a coordinate |
| `dig` | Marks digs after a safety check (liquid next to the cell, falling solids above). A few frames later it reports digs no dupe can reach and cancels them unless `keepUnreachable=true`; the BFS also names cells that would strand a dupe |
| `build`, `wire` | Places a building or wire run. Refuses when the default material is short instead of silently locking an unavailable material; pass `material` to override |
| `mop`, `sweep`, `cancel`, `harvest`, `uproot`, `plant`, `deconstruct` | Area orders. `uproot` accepts a `prefabId` filter; `deconstruct` accepts `type` (for example `wire`) to target one layer |
| `enable`, `priority` | Toggle or reprioritise the building at a coordinate, which survives the instance-id change after construction finishes |
| `filter`, `research` | Storage filters and the active research target |
| `move_dupe` | Sends a named duplicant to a cell |
| `pod_list`, `pod_claim` | Lists the current Printing Pod offer (care packages of liquids or gases are flagged because they spill at the pod) and claims one |
| `watch` | Advances the simulation until a condition, a new danger or a timeout, then returns a summary plus the dashboard |

`watch` and the `step_until` danger bundle only stop on alerts, bad notifications and vitals that are **new or clearly worse** than when the wait started, so a long-standing warning no longer stops every wait immediately.

## Reading multicomponent cells

When a mod provides multicomponent inventory, the cell resource's `multicomponent` object reports provider availability and all published components, including mass and temperature. Without a snapshot it returns `available=false` and a reason. Missing data does not mean an empty cell.

Pressure and volume fractions have separate availability fields. The current OniSim provider does not supply calibrated gas/liquid pressure or partial pressure; those quantities are unavailable. Do not interpret a missing value, or an older zero placeholder, as a vacuum. Liquid occupancy is calculated from the solver's nominal capacity; it is not a measured geometric volume or a pressure in kPa. Check `pressureAvailable`, `liquidVolumeFractionAvailable` and the corresponding component flags first.

## Connection and action boundaries

The default listener is local, with `AuthEnabled=false`. A non-loopback listener requires authentication; the service rejects that configuration without it. A Bearer token authenticates access but does not encrypt traffic. For remote access, use a VPN or TLS reverse proxy you configure, retaining a loopback backend.

Settings are in `OniMcpConfig.json`; see the [implementation](https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/ModInfo.cs) for configuration and precedence. Restart the service through its options or restart the game after changes. A client should explain and obtain user approval for loading saves, restarting, or making large world changes.

## Validation scope

This iteration checked discovery of the public tools, current-state JSON and cell reads in a U60 game. Separate hosts exercise protocol validation, background task responses and public continuation routing. The focused current-state/public-read regression passed 50 assertions, with game handlers stubbed.

The latest six follow-up hint corrections are committed; their game recheck remains pending. These checks do not validate every tool, every third-party client or long autonomous campaigns, and do not establish an FPS improvement. See the [changelog](https://github.com/LIghtJUNction/OniMods/blob/main/mods/OniMcp/CHANGELOG.md), [protocol compatibility record](https://github.com/LIghtJUNction/OniMods/blob/main/docs/mcp-protocol-retirement.md) and [interface verification script](https://github.com/LIghtJUNction/OniMods/blob/main/scripts/verify_onimcp_tool_surface.py).

## Demonstrations and feedback

These retained images show historical repository demonstrations, not this iteration's U60 acceptance run.

![Historical MCP workflow](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/mcp-workflow.jpg)

![Historical colony building](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-building.jpg)

![Historical colony overview](https://raw.githubusercontent.com/LIghtJUNction/OniMods/main/docs/images/gpt-oni-demo/colony-overview.jpg)

Please include the game/mod versions, request arguments, error response and a minimal reproduction in an [issue](https://github.com/LIghtJUNction/OniMods/issues). Remove tokens, private addresses and account details from logs.

Support development and testing: [Donate](https://donate.lmm.best/?project=onimcp).

[![OniMcp donation progress](https://donate.lmm.best/badge.svg?project=onimcp&currency=CNY&lang=en&period=all&layout=compact&theme=dark&width=360&title=OniMCP)](https://donate.lmm.best/?project=onimcp)

## Sources

OniMcp is part of [OniMods](https://github.com/LIghtJUNction/OniMods); development and release instructions live in that repository. The project uses AI-generated development and iteration. Third-party code, specifications and game assets, including [MCP](https://github.com/modelcontextprotocol), [Harmony](https://github.com/pardeike/Harmony) and [PLib](https://github.com/peterhaneve/ONIMods), retain their authorship and licenses.
