using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Support;
using UnityEngine;

namespace OniMcp.Tools
{
    /// <summary>
    /// agent_control: a compact, coordinate-based entry designed for an autonomous agent.
    /// It bundles the reads an agent needs every loop (dashboard, readable ASCII map),
    /// safe coordinate actions (dig/build/wire/mop/sweep/cancel/deconstruct) with
    /// hazard checks, a crash-safe Printing Pod flow, and a danger-aware step runner.
    /// Every write forwards to the existing, validated building/orders/game handlers.
    /// </summary>
    public static partial class AgentControlTools
    {
        private const int MaxMapWidth = 80;
        private const int MaxMapHeight = 60;
        private const int MaxDigCells = 400;
        // Upper bound on the cells one rectangle may enumerate, checked before any loop runs.
        private const long MaxRectCells = 10000;

        private static readonly string[] StockElements =
        {
            "SandStone", "Dirt", "Algae", "Carbon", "Cuprite", "Copper", "IronOre", "Iron", "GoldAmalgam", "Gold",
            "OxyRock", "Sand", "ToxicSand", "Fertilizer", "Clay", "Granite", "IgneousRock", "SedimentaryRock",
            "Phosphorite", "Obsidian", "Ice", "Water", "DirtyWater", "SlimeMold", "BleachStone", "Rust", "Salt"
        };

        public static McpTool ControlAgent()
        {
            return new McpTool
            {
                Name = "agent_control",
                Group = "world",
                Mode = "read/execute",
                Risk = "medium",
                Tags = new List<string> { "agent", "dashboard", "map", "dig", "build", "wire", "safety", "watch", "pod" },
                Description = "Agent-friendly entry with raw x/y coordinates. "
                    + "Reads: action=dashboard (dupe vitals with head-cell gas, reachable food (unreachable food listed separately), stocks, power, alerts, notifications, research, pod timer, pending/unsupplied builds, unreachable orders, disabled buildings, warnings) | "
                    + "map x1 y1 x2 y2 [transpose=true wikiTokens=true] (tokenizer-aligned 1-word=1-cell=1-token map, max 80x60; multi-cell buildings show build/plan at anchor and span on footprint cells; transpose=true sets rows=X cols=Y so vertical shafts become horizontal lines) | "
                    + "ports x y [prefabId] (power/pipe port cells of a building, or of a planned placement at lower-left x,y) | research (list researchable techs) | token_lookup query [category limit] (1-to-1 ONI Wiki token <-> item/description/effect/gameplay tips lookup; works offline). "
                    + "Writes (confirm=true): dig x1 y1 x2 y2 (refuses cells with liquid beside/above or falling solid above unless force=true; cancels and reports cells no duplicant can reach unless keepUnreachable=true) | "
                    + "build prefabId (x y | x1 y1 x2 y2 | points=[[x,y],...]) [material orientation priority] (single anchor, vertical/horizontal line/rect, or orthogonal path stepped by footprint stride; refuses when no material is lying around unless material=<element you will dig>; never auto-routes power) | "
                    + "wire points=[[x,y],...] [type=wire|liquid|gas|logic] (one connected run, never digs) | mop/sweep/cancel/harvest x1 y1 x2 y2 | uproot x1 y1 x2 y2 [prefabId filter] | plant x1 y1 x2 y2 seed=<tag> | "
                    + "deconstruct x y [type=building|wire|liquid|gas|solid|logic] | enable x y enabled=true|false | priority x y priority=1..9 | filter x y [tags|all] | research id=<tech> | move_dupe name x y. "
                    + "Pod: pod_list (opens, waits for the cards, lists, closes; liquid/gas packages are flagged) | pod_claim rewardIndex|name|candidateId. "
                    + "Time: watch [maxGameSeconds condition=danger|time|...] runs the game (about 90 game seconds per call) and auto-pauses on new problems, pod ready or research complete; returns the stop reason plus a fresh dashboard (verbose=true for the raw step result).",
                Parameters = new Dictionary<string, McpToolParameter>
                {
                    ["action"] = new McpToolParameter { Type = "string", Required = true, Description = "dashboard, map, ports, token_lookup, dig, build, wire, mop, sweep, cancel, harvest, uproot, plant, deconstruct, enable, priority, filter, research, move_dupe, pod_list, pod_claim, watch",
                        EnumValues = new List<string> { "dashboard", "map", "ports", "token_lookup", "dig", "build", "wire", "mop", "sweep", "cancel", "harvest", "uproot", "plant", "deconstruct", "enable", "priority", "filter", "research", "move_dupe", "pod_list", "pod_claim", "watch" } },
                    ["x"] = new McpToolParameter { Type = "integer", Description = "Cell X (build anchor = lower-left footprint cell; any footprint cell for enable/priority/deconstruct; target cell for move_dupe)." },
                    ["y"] = new McpToolParameter { Type = "integer", Description = "Cell Y." },
                    ["x1"] = new McpToolParameter { Type = "integer", Description = "Rectangle corner X." },
                    ["y1"] = new McpToolParameter { Type = "integer", Description = "Rectangle corner Y." },
                    ["wikiTokens"] = new McpToolParameter { Type = "boolean", Description = "map: emit exact 1-to-1 ONI Wiki single-BPE tokens (e.g. bed, wheel, battery, stone, mud) for buildings and elements instead of the compact 63-word palette." },
                    ["transpose"] = new McpToolParameter { Type = "boolean", Description = "map: transpose axes (rows=X, cols=Y) so vertical shafts/ladders/pipes appear as single horizontal lines." },
                    ["x2"] = new McpToolParameter { Type = "integer", Description = "Rectangle opposite corner X." },
                    ["y2"] = new McpToolParameter { Type = "integer", Description = "Rectangle opposite corner Y." },
                    ["prefabId"] = new McpToolParameter { Type = "string", Description = "build/ports: building prefab id or display name (e.g. Bed, Outhouse, MineralDeoxidizer). uproot: plant prefab id filter (comma list or array)." },
                    ["material"] = new McpToolParameter { Type = "string", Description = "build/wire: material tag, e.g. Cuprite, SandStone." },
                    ["orientation"] = new McpToolParameter { Type = "string", Description = "build: Neutral, R90, R180, R270." },
                    ["priority"] = new McpToolParameter { Type = "integer", Description = "Priority 1..9 (default 5); the value to set for action=priority." },
                    ["points"] = new McpToolParameter { Type = "array", Items = new SchemaProperty { Type = "array", Items = new SchemaProperty { Type = "integer" } }, Description = "wire: ordered path [[x,y],...]; consecutive points must share a row or column." },
                    ["type"] = new McpToolParameter { Type = "string", Description = "wire: wire (default), liquid, gas, solid, logic. deconstruct: which layer to remove when a cell holds several (building, wire, liquid, gas, solid, logic)." },
                    ["enabled"] = new McpToolParameter { Type = "boolean", Description = "enable: true to switch the building on, false to switch it off." },
                    ["seed"] = new McpToolParameter { Type = "string", Description = "plant: seed tag, e.g. BasicSingleHarvestPlantSeed, PrickleFlowerSeed." },
                    ["tags"] = new McpToolParameter { Type = "array", Items = new SchemaProperty { Type = "string" }, Description = "filter: tag names to accept. [\"all\"] or omit accepts every option (new storage accepts nothing)." },
                    ["query"] = new McpToolParameter { Type = "string", Description = "token_lookup: single BPE token (e.g. split, mud), PrefabID (e.g. Electrolyzer), English/Chinese Wiki name, or gameplay keyword (e.g. SPOM)." },
                    ["category"] = new McpToolParameter { Type = "string", Description = "token_lookup: optional category filter (Element, Building, Plant, Critter, Food, Equipment, Industrial, Medicine, Booster, Spice)." },
                    ["limit"] = new McpToolParameter { Type = "integer", Description = "token_lookup: max search matches (default 5, max 50)." },
                    ["id"] = new McpToolParameter { Type = "string", Description = "research: tech id (omit to list researchable techs)." },
                    ["name"] = new McpToolParameter { Type = "string", Description = "pod_claim: duplicant name from pod_list. move_dupe: duplicant to move." },
                    ["force"] = new McpToolParameter { Type = "boolean", Description = "dig/build: allow hazardous digs after you sealed the hazard." },
                    ["keepUnreachable"] = new McpToolParameter { Type = "boolean", Description = "dig: keep orders no duplicant can reach yet (default false: they are cancelled and reported)." },
                    ["confirm"] = new McpToolParameter { Type = "boolean", Description = "Required for writes." },
                    ["rewardIndex"] = new McpToolParameter { Type = "integer", Description = "pod_claim: care package index from pod_list." },
                    ["candidateId"] = new McpToolParameter { Type = "string", Description = "pod_claim: duplicant candidate id from pod_list." },
                    ["offerKey"] = new McpToolParameter { Type = "string", Description = "pod_claim: offerKey printed by pod_list. The claim is refused if the offer changed since." },
                    ["maxGameSeconds"] = new McpToolParameter { Type = "number", Description = "watch: game seconds to run at most (default 150, max 600; one call also stops after 30 wall seconds)." },
                    ["condition"] = new McpToolParameter { Type = "string", Description = "watch: danger (default; stops only on NEW problems, pod ready or research done), time (just advance), orders_complete, dupes_idle, cycle_end." },
                    ["verbose"] = new McpToolParameter { Type = "boolean", Description = "watch/build/wire: return the raw underlying result." },
                    ["task"] = new McpToolParameter { Type = "string", Required = true, Description = "Short description shown in game." }
                },
                Handler = Handle
            };
        }

        private static CallToolResult Handle(JObject args)
        {
            string action = (args["action"]?.ToString() ?? "").Trim().ToLowerInvariant();
            if (Game.Instance == null && action != "pod_list" && action != "token_lookup")
                return CallToolResult.Error("No colony is loaded.");
            try
            {
                switch (action)
                {
                    case "dashboard": return Json(Dashboard());
                    case "map": return Map(args);
                    case "dig": return Dig(args);
                    case "build": return Build(args);
                    case "wire": return Wire(args);
                    case "mop": case "sweep": case "cancel": return AreaOrder(args, action);
                    case "deconstruct": return Deconstruct(args);
                    case "enable": return EnableBuilding(args);
                    case "priority": return SetBuildingPriority(args);
                    case "move_dupe": return MoveDupe(args);
                    case "pod_list": return PodList(args);
                    case "pod_claim": return PodClaim(args);
                    case "watch": return Watch(args);
                    case "filter": return Filter(args);
                    case "research": return SetResearch(args);
                    case "ports": return Ports(args);
                    case "token_lookup": return CallToolResult.Text(OniWikiTokenCatalog.FormatQueryResponse(args["query"]?.ToString() ?? args["id"]?.ToString() ?? args["prefabId"]?.ToString(), args["category"]?.ToString(), ToolUtil.GetInt(args, "limit") ?? 5));
                    case "harvest": return AreaOrder(args, "harvest");
                    case "uproot": return Uproot(args);
                    case "plant": return Plant(args);
                    default: return CallToolResult.Error("Unknown action: " + action);
                }
            }
            catch (Exception e)
            {
                return CallToolResult.Error("agent_control " + action + " failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static CallToolResult Json(object value) => CallToolResult.Text(JsonConvert.SerializeObject(value, Formatting.None));

        private static string Text(CallToolResult r) => r?.Content?.FirstOrDefault()?.Text ?? "";

        private static CallToolResult Forward(string tool, JObject forwardArgs, JObject source)
        {
            forwardArgs["task"] = source?["task"]?.ToString() ?? "agent_control";
            return OniToolRegistry.CallToolFromWorldEditor(tool, forwardArgs, true);
        }

        private static bool Confirmed(JObject args) => ToolUtil.GetBool(args, "confirm", false);

        private static bool TryRect(JObject args, out int x1, out int y1, out int x2, out int y2, out string error)
        {
            error = null;
            int? ax = ToolUtil.GetInt(args, "x1") ?? ToolUtil.GetInt(args, "x");
            int? ay = ToolUtil.GetInt(args, "y1") ?? ToolUtil.GetInt(args, "y");
            int? bx = ToolUtil.GetInt(args, "x2") ?? ax;
            int? by = ToolUtil.GetInt(args, "y2") ?? ay;
            x1 = y1 = x2 = y2 = 0;
            if (ax == null || ay == null || bx == null || by == null)
            {
                error = "Provide x1 y1 x2 y2 (or x y for one cell).";
                return false;
            }
            x1 = Math.Min(ax.Value, bx.Value); x2 = Math.Max(ax.Value, bx.Value);
            y1 = Math.Min(ay.Value, by.Value); y2 = Math.Max(ay.Value, by.Value);
            // Grid cells are row-major, so an out-of-range x silently maps to another row's cell.
            if (x1 < 0 || y1 < 0 || x2 >= Grid.WidthInCells || y2 >= Grid.HeightInCells)
            {
                error = "Coordinates must lie inside the world grid (x 0.." + (Grid.WidthInCells - 1) + ", y 0.." + (Grid.HeightInCells - 1) + ").";
                return false;
            }
            long area = ((long)x2 - x1 + 1) * ((long)y2 - y1 + 1);
            if (area > MaxRectCells)
            {
                error = "Rectangle covers " + area + " cells; at most " + MaxRectCells + " per call.";
                return false;
            }
            return true;
        }

        private static JToken ReadResourceJson(string uri)
        {
            try
            {
                var result = OniResourceRegistry.ReadResource(uri);
                string text = result?.Contents?.FirstOrDefault()?.Text;
                if (string.IsNullOrWhiteSpace(text)) return null;
                return JToken.Parse(text);
            }
            catch
            {
                return null;
            }
        }
    }
}
