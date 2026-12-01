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
    public static class AgentControlTools
    {
        private const int MaxMapWidth = 80;
        private const int MaxMapHeight = 60;
        private const int MaxDigCells = 400;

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
                    + "map x1 y1 x2 y2 (plain-text map, max 80x60: '%' falling solid, '~' water, 'w' polluted water, '.' oxygen, ':' thin oxygen, 'c' CO2, 'h' hydrogen, '-' wire, 'L'/'V' pipes) | "
                    + "ports x y [prefabId] (power/pipe port cells of a building, or of a planned placement at lower-left x,y) | research (list researchable techs). "
                    + "Writes (confirm=true): dig x1 y1 x2 y2 (refuses cells with liquid beside/above or falling solid above unless force=true; cancels and reports cells no duplicant can reach unless keepUnreachable=true) | "
                    + "build prefabId x y [material orientation priority] (prefabId or display name; refuses when no material is lying around unless material=<element you will dig>; never auto-routes power) | "
                    + "wire points=[[x,y],...] [type=wire|liquid|gas|logic] (one connected run, never digs) | mop/sweep/cancel/harvest x1 y1 x2 y2 | uproot x1 y1 x2 y2 [prefabId filter] | plant x1 y1 x2 y2 seed=<tag> | "
                    + "deconstruct x y [type=building|wire|liquid|gas|solid|logic] | enable x y enabled=true|false | priority x y priority=1..9 | filter x y [tags|all] | research id=<tech> | move_dupe name x y. "
                    + "Pod: pod_list (opens, waits for the cards, lists, closes; liquid/gas packages are flagged) | pod_claim rewardIndex|name|candidateId. "
                    + "Time: watch [maxGameSeconds condition=danger|time|...] runs the game (about 90 game seconds per call) and auto-pauses on new problems, pod ready or research complete; returns the stop reason plus a fresh dashboard (verbose=true for the raw step result).",
                Parameters = new Dictionary<string, McpToolParameter>
                {
                    ["action"] = new McpToolParameter { Type = "string", Required = true, Description = "dashboard, map, ports, dig, build, wire, mop, sweep, cancel, harvest, uproot, plant, deconstruct, enable, priority, filter, research, move_dupe, pod_list, pod_claim, watch",
                        EnumValues = new List<string> { "dashboard", "map", "ports", "dig", "build", "wire", "mop", "sweep", "cancel", "harvest", "uproot", "plant", "deconstruct", "enable", "priority", "filter", "research", "move_dupe", "pod_list", "pod_claim", "watch" } },
                    ["x"] = new McpToolParameter { Type = "integer", Description = "Cell X (build anchor = lower-left footprint cell; any footprint cell for enable/priority/deconstruct; target cell for move_dupe)." },
                    ["y"] = new McpToolParameter { Type = "integer", Description = "Cell Y." },
                    ["x1"] = new McpToolParameter { Type = "integer", Description = "Rectangle corner X." },
                    ["y1"] = new McpToolParameter { Type = "integer", Description = "Rectangle corner Y." },
                    ["x2"] = new McpToolParameter { Type = "integer", Description = "Rectangle opposite corner X." },
                    ["y2"] = new McpToolParameter { Type = "integer", Description = "Rectangle opposite corner Y." },
                    ["prefabId"] = new McpToolParameter { Type = "string", Description = "build/ports: building prefab id or display name (e.g. Bed, Outhouse, MineralDeoxidizer). uproot: plant prefab id filter (comma list or array)." },
                    ["material"] = new McpToolParameter { Type = "string", Description = "build/wire: material tag, e.g. Cuprite, SandStone." },
                    ["orientation"] = new McpToolParameter { Type = "string", Description = "build: Neutral, R90, R180, R270." },
                    ["priority"] = new McpToolParameter { Type = "integer", Description = "Priority 1..9 (default 5); the value to set for action=priority." },
                    ["points"] = new McpToolParameter { Type = "array", Description = "wire: ordered path [[x,y],...]; consecutive points must share a row or column." },
                    ["type"] = new McpToolParameter { Type = "string", Description = "wire: wire (default), liquid, gas, solid, logic. deconstruct: which layer to remove when a cell holds several (building, wire, liquid, gas, solid, logic)." },
                    ["enabled"] = new McpToolParameter { Type = "boolean", Description = "enable: true to switch the building on, false to switch it off." },
                    ["seed"] = new McpToolParameter { Type = "string", Description = "plant: seed tag, e.g. BasicSingleHarvestPlantSeed, PrickleFlowerSeed." },
                    ["tags"] = new McpToolParameter { Type = "array", Description = "filter: tags to accept, or omit / \"all\" to accept every option (new storage accepts nothing)." },
                    ["id"] = new McpToolParameter { Type = "string", Description = "research: tech id (omit to list researchable techs)." },
                    ["name"] = new McpToolParameter { Type = "string", Description = "pod_claim: duplicant name from pod_list. move_dupe: duplicant to move." },
                    ["force"] = new McpToolParameter { Type = "boolean", Description = "dig/build: allow hazardous digs after you sealed the hazard." },
                    ["keepUnreachable"] = new McpToolParameter { Type = "boolean", Description = "dig: keep orders no duplicant can reach yet (default false: they are cancelled and reported)." },
                    ["confirm"] = new McpToolParameter { Type = "boolean", Description = "Required for writes." },
                    ["rewardIndex"] = new McpToolParameter { Type = "integer", Description = "pod_claim: care package index from pod_list." },
                    ["candidateId"] = new McpToolParameter { Type = "string", Description = "pod_claim: duplicant candidate id from pod_list." },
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
            if (Game.Instance == null && action != "pod_list")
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

        // ------------------------------------------------------------------ dashboard

        private static Dictionary<string, object> Dashboard()
        {
            var d = new Dictionary<string, object>();
            var clock = GameClock.Instance;
            if (clock != null)
            {
                d["cycle"] = clock.GetCycle() + 1;
                d["cyclePct"] = Math.Round(clock.GetCurrentCycleAsPercentage() * 100f, 1);
            }
            var speed = SpeedControlScreen.Instance;
            d["paused"] = speed == null || speed.IsPaused;

            var dupes = new List<object>();
            var warnings = new List<string>();
            if (Components.LiveMinionIdentities != null)
            {
                foreach (var m in Components.LiveMinionIdentities.Items)
                {
                    if (m == null) continue;
                    int cell = Grid.PosToCell(m);
                    Grid.CellToXY(cell, out int x, out int y);
                    int head = Grid.CellAbove(cell);
                    string gas = "?";
                    float gasKg = 0f;
                    if (Grid.IsValidCell(head))
                    {
                        gas = Grid.Element[head]?.id.ToString() ?? "?";
                        gasKg = Grid.Mass[head];
                    }
                    float breath = DupeAmountUtil.AmountValueByName(m, "Breath", 100f);
                    float kcal = DupeAmountUtil.AmountValueByName(m, "Calories", 4000000f) / 1000f;
                    float stress = DupeAmountUtil.StressValue(m);
                    float health = DupeAmountUtil.AmountValueByName(m, "HitPoints", 100f);
                    float bladder = DupeAmountUtil.AmountValueByName(m, "Bladder", 0f);
                    bool incapacitated = m.HasTag(GameTags.Incapacitated);
                    var chore = m.GetComponent<ChoreDriver>()?.GetCurrentChore();
                    string choreName = chore?.choreType?.Name ?? (chore != null ? chore.GetType().Name : "none");
                    dupes.Add(new Dictionary<string, object>
                    {
                        ["name"] = m.GetProperName(),
                        ["x"] = x, ["y"] = y,
                        ["breath"] = Math.Round(breath),
                        ["kcal"] = Math.Round(kcal),
                        ["stress"] = Math.Round(stress, 1),
                        ["health"] = Math.Round(health),
                        ["bladder"] = Math.Round(bladder),
                        ["chore"] = choreName,
                        ["headGas"] = gas,
                        ["headGasKg"] = Math.Round(gasKg, 2),
                        ["incapacitated"] = incapacitated
                    });
                    string name = m.GetProperName();
                    if (incapacitated) warnings.Add(name + " INCAPACITATED");
                    if (breath < 80) warnings.Add(name + " breath " + Math.Round(breath));
                    if (kcal < 1000) warnings.Add(name + " hungry " + Math.Round(kcal) + "kcal");
                    if (stress > 40) warnings.Add(name + " stress " + Math.Round(stress));
                    if (gasKg < 0.5f || (gas != "Oxygen" && gas != "ContaminatedOxygen")) warnings.Add(name + " bad air " + gas + " " + Math.Round(gasKg, 2) + "kg");
                    if (bladder > 90) warnings.Add(name + " bladder " + Math.Round(bladder));
                }
            }
            d["dupes"] = dupes;

            // Food: only count edibles a duplicant can actually reach. Items that fell into a lake or lie
            // in an unexplored corner look like stock but cannot be eaten (two dupes starved on that).
            try
            {
                var navigators = LiveNavigators();
                double reachableKcal = 0, unreachableKcal = 0;
                var unreachableAt = new List<string>();
                foreach (var edible in UnityEngine.Object.FindObjectsByType<Edible>(FindObjectsSortMode.None))
                {
                    if (edible == null) continue;
                    double kcal = edible.Calories / 1000.0;
                    var pickupable = edible.GetComponent<Pickupable>();
                    bool stored = pickupable != null && pickupable.storage != null;
                    bool reachable = stored ? AnyCanReach(navigators, pickupable.storage.GetComponent<Workable>()) || AnyCanReachCell(navigators, Grid.PosToCell(pickupable.storage))
                        : pickupable != null && (AnyCanReach(navigators, pickupable) || AnyCanReachCell(navigators, Grid.PosToCell(pickupable)));
                    if (reachable) reachableKcal += kcal;
                    else
                    {
                        unreachableKcal += kcal;
                        if (unreachableAt.Count < 6) unreachableAt.Add(global::STRINGS.UI.StripLinkFormatting(edible.GetProperName()) + DigSafety.Describe(Grid.PosToCell(edible)));
                    }
                }
                d["foodKcal"] = Math.Round(reachableKcal);
                if (unreachableKcal > 0)
                {
                    d["foodUnreachableKcal"] = Math.Round(unreachableKcal);
                    d["foodUnreachableAt"] = unreachableAt;
                }
                int dupeCount = Components.LiveMinionIdentities?.Count ?? 0;
                if (dupeCount > 0 && reachableKcal < dupeCount * 1000.0)
                    warnings.Add("reachable food " + Math.Round(reachableKcal) + " kcal is less than one day for " + dupeCount + " dupes");
            }
            catch
            {
                var food = ReadResourceJson("oni://resources/food");
                if (food != null) d["foodKcal"] = food["totalCaloriesKcal"];
            }

            var stocks = new Dictionary<string, object>();
            var inventory = ClusterManager.Instance?.activeWorld?.worldInventory;
            if (inventory != null)
            {
                foreach (var id in StockElements)
                {
                    float kg = inventory.GetTotalAmount(new Tag(id), false);
                    if (kg >= 1f) stocks[id] = Math.Round(kg);
                }
            }
            d["stocksKg"] = stocks;

            var power = ReadResourceJson("oni://power/summary");
            if (power?["summary"] != null)
            {
                var s = power["summary"];
                d["power"] = new Dictionary<string, object>
                {
                    ["generators"] = s["generatorOperational"] + "/" + s["generatorCount"],
                    ["consumersPowered"] = s["consumerPowered"] + "/" + s["consumerCount"],
                    ["neededW"] = s["consumerNeededWatts"],
                    ["battery%"] = s["batteryStoredPercent"],
                    ["circuits"] = (power["circuits"] as JArray)?.Count ?? 0
                };
            }

            var alerts = ReadResourceJson("oni://colony/alerts");
            if (alerts is JArray alertArray)
                d["alerts"] = alertArray.Select(a => a["severity"] + ":" + a["message"]).ToList();

            var notes = ReadResourceJson("oni://colony/notifications");
            if (notes?["notifications"] is JArray noteArray)
                d["notifications"] = noteArray.Take(12).Select(n => (n["type"] ?? n["notificationType"]) + ":" + (n["title"] ?? n["text"])).ToList();

            var research = ReadResourceJson("oni://research/status");
            if (research != null)
            {
                var queue = research["queue"] as JArray;
                d["research"] = queue == null || queue.Count == 0 ? "IDLE (queue empty)"
                    : string.Join(" > ", queue.Select(q => q["id"] + "(" + q["progress"] + ")"));
            }

            try
            {
                bool ready = Immigration.Instance != null && Immigration.Instance.ImmigrantsAvailable;
                d["podReady"] = ready;
                if (!ready && Immigration.Instance != null)
                    d["podInSec"] = Math.Round(Immigration.Instance.GetTimeRemaining());
            }
            catch { }

            int stuck = 0, pending = 0;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Constructable>(FindObjectsSortMode.None))
            {
                if (c == null) continue;
                pending++;
                var storage = c.GetComponent<Storage>();
                if (storage != null && storage.MassStored() <= 0f) stuck++;
            }
            d["pendingBuilds"] = pending;
            d["pendingBuildsWithoutMaterial"] = stuck;
            // Buildings switched off (easy to forget after a power crisis, e.g. a disabled food machine).
            try
            {
                var disabled = new List<string>();
                foreach (var button in UnityEngine.Object.FindObjectsByType<BuildingEnabledButton>(FindObjectsSortMode.None))
                {
                    if (button == null || button.IsEnabled) continue;
                    var kpid = button.GetComponent<KPrefabID>();
                    if (disabled.Count < 12) disabled.Add((kpid != null ? kpid.PrefabTag.Name : button.name) + DigSafety.Describe(Grid.PosToCell(button)));
                }
                if (disabled.Count > 0) d["disabledBuildings"] = disabled;
            }
            catch { }
            try
            {
                var unreachable = UnreachableOrders();
                int digs = (int)unreachable["digs"], builds = (int)unreachable["builds"];
                if (digs + builds > 0)
                {
                    d["unreachableOrders"] = unreachable;
                    warnings.Add("unreachable orders: " + digs + " dig, " + builds + " build (" + string.Join(" ", (List<string>)unreachable["samples"]) + ")");
                }
            }
            catch { }
            d["warnings"] = warnings;
            return d;
        }

        // ------------------------------------------------------------------ map

        private static CallToolResult Map(JObject args)
        {
            if (!TryRect(args, out int x1, out int y1, out int x2, out int y2, out string error))
                return CallToolResult.Error(error);
            if (x2 - x1 + 1 > MaxMapWidth || y2 - y1 + 1 > MaxMapHeight)
                return CallToolResult.Error("map is limited to " + MaxMapWidth + "x" + MaxMapHeight + " cells.");

            var dupeCells = new Dictionary<int, string>();
            if (Components.LiveMinionIdentities != null)
                foreach (var m in Components.LiveMinionIdentities.Items)
                    if (m != null) dupeCells[Grid.PosToCell(m)] = m.GetProperName();

            var buildings = new Dictionary<int, Dictionary<string, object>>();
            var sb = new StringBuilder();
            var header1 = new StringBuilder("      ");
            var header2 = new StringBuilder("      ");
            for (int x = x1; x <= x2; x++)
            {
                header1.Append((x / 10 % 10).ToString());
                header2.Append((x % 10).ToString());
            }
            sb.AppendLine(header1.ToString());
            sb.AppendLine(header2.ToString());
            for (int y = y2; y >= y1; y--)
            {
                sb.Append(y.ToString().PadLeft(4)).Append("  ");
                for (int x = x1; x <= x2; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (dupeCells.ContainsKey(cell)) { sb.Append('@'); continue; }
                    sb.Append(CellChar(cell, buildings));
                }
                sb.AppendLine();
            }

            sb.AppendLine();
            sb.AppendLine("legend: @ dupe | T tile | H ladder | | door | B building | P planned/under construction | Y plant | - wire | L liquid pipe | V gas pipe | z logic wire (utilities shown only where no building/tile covers them)");
            sb.AppendLine("solids: s sandstone, d dirt, a algae, u copper ore, k coal, o oxylite, i iron ore, g gold amalgam, G granite, I igneous, r sedimentary, f fertilizer, x polluted dirt, e ice, # other solid, % FALLING solid (sand etc: never dig below)");
            sb.AppendLine("liquids: ~ water, w polluted water, b brine/salt water, = other liquid");
            sb.AppendLine("gases: . oxygen, : thin oxygen (<0.5kg), p polluted oxygen, c CO2, h hydrogen, C chlorine, n natural gas, * other gas, ' ' vacuum, ? unknown/unrevealed");
            var groups = buildings.Values
                .GroupBy(b => (string)b["prefab"] + (((bool)b["planned"]) ? "(planned)" : ""))
                .OrderBy(g => g.Key);
            sb.Append("buildings:");
            foreach (var g in groups)
            {
                sb.Append(' ').Append(g.Key).Append(' ');
                sb.Append(string.Join(",", g.Take(12).Select(b => "(" + b["x"] + "," + b["y"] + ")")));
                if (g.Count() > 12) sb.Append(",+" + (g.Count() - 12));
                sb.Append(';');
            }
            sb.AppendLine();
            sb.Append("dupes: ").AppendLine(string.Join(" ", dupeCells.Select(kv => { Grid.CellToXY(kv.Key, out int dx, out int dy); return kv.Value + "@(" + dx + "," + dy + ")"; })));
            return CallToolResult.Text(sb.ToString().Replace("\r\n", "\n"));
        }

        private static char CellChar(int cell, Dictionary<int, Dictionary<string, object>> buildings)
        {
            if (!Grid.IsValidCell(cell)) return '?';
            if (Grid.Visible[cell] == 0) return '?';

            var tile = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
            var building = Grid.Objects[cell, (int)ObjectLayer.Building];
            GameObject obj = tile != null ? tile : building;
            if (obj != null)
            {
                var kpid = obj.GetComponent<KPrefabID>();
                string prefab = kpid != null ? kpid.PrefabTag.Name : obj.name;
                bool planned = obj.GetComponent<Constructable>() != null;
                int id = obj.GetInstanceID();
                if (!buildings.ContainsKey(id))
                {
                    int anchor = Grid.PosToCell(obj);
                    Grid.CellToXY(anchor, out int ax, out int ay);
                    buildings[id] = new Dictionary<string, object> { ["prefab"] = prefab, ["x"] = ax, ["y"] = ay, ["planned"] = planned };
                }
                if (planned) return 'P';
                if (kpid != null && kpid.HasTag(GameTags.Plant)) return 'Y';
                if (prefab.IndexOf("Ladder", StringComparison.OrdinalIgnoreCase) >= 0) return 'H';
                if (prefab.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0) return '|';
                if (tile != null) return 'T';
                return 'B';
            }

            var plant = Grid.Objects[cell, (int)ObjectLayer.Plants];
            if (plant != null) return 'Y';

            if (Grid.Objects[cell, (int)ObjectLayer.Wire] != null) return '-';
            if (Grid.Objects[cell, (int)ObjectLayer.LiquidConduit] != null) return 'L';
            if (Grid.Objects[cell, (int)ObjectLayer.GasConduit] != null) return 'V';
            if (Grid.Objects[cell, (int)ObjectLayer.LogicWire] != null) return 'z';

            var element = Grid.Element[cell];
            if (element == null) return '?';
            if (element.id == SimHashes.Vacuum) return ' ';
            if (element.IsSolid)
            {
                if (element.IsUnstable) return '%';
                switch (element.id)
                {
                    case SimHashes.SandStone: return 's';
                    case SimHashes.Dirt: return 'd';
                    case SimHashes.Algae: return 'a';
                    case SimHashes.Cuprite: return 'u';
                    case SimHashes.Carbon: return 'k';
                    case SimHashes.OxyRock: return 'o';
                    case SimHashes.IronOre: return 'i';
                    case SimHashes.GoldAmalgam: return 'g';
                    case SimHashes.Granite: return 'G';
                    case SimHashes.IgneousRock: return 'I';
                    case SimHashes.SedimentaryRock: return 'r';
                    case SimHashes.Fertilizer: return 'f';
                    case SimHashes.ToxicSand: return 'x';
                    case SimHashes.Ice: return 'e';
                    default: return '#';
                }
            }
            if (element.IsLiquid)
            {
                switch (element.id)
                {
                    case SimHashes.Water: return '~';
                    case SimHashes.DirtyWater: return 'w';
                    case SimHashes.SaltWater: case SimHashes.Brine: return 'b';
                    default: return '=';
                }
            }
            switch (element.id)
            {
                case SimHashes.Oxygen: return Grid.Mass[cell] < 0.5f ? ':' : '.';
                case SimHashes.ContaminatedOxygen: return 'p';
                case SimHashes.CarbonDioxide: return 'c';
                case SimHashes.Hydrogen: return 'h';
                case SimHashes.ChlorineGas: return 'C';
                case SimHashes.Methane: return 'n';
                default: return '*';
            }
        }

        // ------------------------------------------------------------------ writes

        private static CallToolResult Dig(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            if (!TryRect(args, out int x1, out int y1, out int x2, out int y2, out string error))
                return CallToolResult.Error(error);
            var cells = new List<int>();
            for (int y = y1; y <= y2; y++)
                for (int x = x1; x <= x2; x++)
                {
                    int cell = Grid.XYToCell(x, y);
                    if (Grid.IsValidCell(cell) && Grid.Solid[cell] && Grid.Objects[cell, (int)ObjectLayer.FoundationTile] == null)
                        cells.Add(cell);
                }
            if (cells.Count == 0) return Json(new { ok = true, marked = 0, note = "No natural solid cells in the rectangle." });
            if (cells.Count > MaxDigCells) return CallToolResult.Error("Too many cells; dig at most " + MaxDigCells + " per call.");

            bool force = ToolUtil.GetBool(args, "force", false);
            var unsafeCells = force ? new Dictionary<int, string>() : DigSafety.UnsafeCells(cells);
            var safe = cells.Where(c => !unsafeCells.ContainsKey(c)).ToList();
            int priority = ToolUtil.GetInt(args, "priority") ?? 5;
            int marked = 0;
            var failures = new List<string>();
            if (safe.Count == cells.Count)
            {
                var r = Forward("orders_control", new JObject { ["domain"] = "area", ["action"] = "dig", ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["priority"] = priority, ["confirm"] = true }, args);
                if (r.IsError) failures.Add(Text(r)); else marked = safe.Count;
            }
            else
            {
                foreach (int cell in safe)
                {
                    Grid.CellToXY(cell, out int cx, out int cy);
                    var r = Forward("orders_control", new JObject { ["domain"] = "area", ["action"] = "dig", ["x1"] = cx, ["y1"] = cy, ["x2"] = cx, ["y2"] = cy, ["priority"] = priority, ["confirm"] = true }, args);
                    if (r.IsError) failures.Add(DigSafety.Describe(cell) + " " + Text(r)); else marked++;
                }
            }
            // Reachability: a dig order no duplicant can ever work on just sits there as an
            // "unreachable" errand. Check every marked cell with the game's own navigator test.
            // New dig placers get their work offsets when they spawn on a later frame,
            // so the reachability check runs a few frames after marking.
            int markedCount = marked;
            return AfterFrames(() => true, 2f, () =>
            {
            int marked2 = markedCount;
            var stranded = StrandedDigCells(safe, out int reachableNow);
            bool keepUnreachable = ToolUtil.GetBool(args, "keepUnreachable", false);
            if (stranded.Count > 0 && !keepUnreachable)
            {
                foreach (int cell in stranded)
                {
                    Grid.CellToXY(cell, out int cx, out int cy);
                    Forward("orders_control", new JObject { ["domain"] = "area", ["action"] = "cancel", ["x1"] = cx, ["y1"] = cy, ["x2"] = cx, ["y2"] = cy, ["confirm"] = true }, args);
                }
                marked2 = Math.Max(0, marked2 - stranded.Count);
            }
            var result = new Dictionary<string, object>
            {
                ["ok"] = failures.Count == 0,
                ["marked"] = marked2,
                ["reachableNow"] = reachableNow,
                ["refused"] = unsafeCells.Select(kv => DigSafety.Describe(kv.Key) + " " + kv.Value).ToList(),
                ["errors"] = failures.Take(5).ToList()
            };
            if (stranded.Count > 0)
            {
                result["unreachable"] = stranded.Take(12).Select(DigSafety.Describe).ToList();
                result["unreachableCount"] = stranded.Count;
                result["unreachableNote"] = keepUnreachable
                    ? "Kept (keepUnreachable=true), but no duplicant can work these cells until a path exists."
                    : "Not marked: no duplicant can stand within reach (needs a standing cell with floor and 2 free cells of headroom, plus a path). Add a ladder/tile platform or dig a 2-high approach first, or pass keepUnreachable=true.";
            }
            return Json(result);
            });
        }

        private static List<Navigator> LiveNavigators()
        {
            var navigators = new List<Navigator>();
            if (Components.LiveMinionIdentities == null) return navigators;
            foreach (var minion in Components.LiveMinionIdentities.Items)
            {
                var navigator = minion != null ? minion.GetComponent<Navigator>() : null;
                if (navigator != null) navigators.Add(navigator);
            }
            return navigators;
        }

        private static bool AnyCanReach(List<Navigator> navigators, Workable workable)
        {
            if (workable == null) return false;
            foreach (var navigator in navigators)
            {
                try { if (navigator.CanReach(workable)) return true; }
                catch { }
            }
            return false;
        }

        private static bool AnyCanReachCell(List<Navigator> navigators, int cell)
        {
            if (!Grid.IsValidCell(cell)) return false;
            foreach (var navigator in navigators)
            {
                try { if (navigator.CanReach(cell)) return true; }
                catch { }
            }
            return false;
        }

        private static Diggable DiggableAt(int cell)
        {
            var go = Grid.IsValidCell(cell) ? Grid.Objects[cell, (int)ObjectLayer.DigPlacer] : null;
            return go != null ? go.GetComponent<Diggable>() : null;
        }

        /// <summary>
        /// Cells of a dig set that no duplicant can reach now and that do not touch (4-neighbour,
        /// through the set) a cell that is reachable now. Tunnel digs therefore stay intact:
        /// inner cells open up as their neighbours are dug.
        /// </summary>
        private static List<int> StrandedDigCells(List<int> cells, out int reachableNow)
        {
            reachableNow = 0;
            var navigators = LiveNavigators();
            var set = new HashSet<int>(cells);
            var open = new Queue<int>();
            var connected = new HashSet<int>();
            foreach (int cell in cells)
            {
                var diggable = DiggableAt(cell);
                if (diggable != null && AnyCanReach(navigators, diggable))
                {
                    reachableNow++;
                    connected.Add(cell);
                    open.Enqueue(cell);
                }
            }
            while (open.Count > 0)
            {
                int cell = open.Dequeue();
                foreach (int next in new[] { Grid.CellAbove(cell), Grid.CellBelow(cell), Grid.CellLeft(cell), Grid.CellRight(cell) })
                    if (set.Contains(next) && connected.Add(next))
                        open.Enqueue(next);
            }
            return cells.Where(c => !connected.Contains(c)).ToList();
        }

        /// <summary>Pending dig and construction errands that no duplicant can reach right now.</summary>
        private static Dictionary<string, object> UnreachableOrders()
        {
            var navigators = LiveNavigators();
            int digs = 0, builds = 0;
            var samples = new List<string>();
            foreach (var diggable in UnityEngine.Object.FindObjectsByType<Diggable>(FindObjectsSortMode.None))
            {
                if (diggable == null || AnyCanReach(navigators, diggable)) continue;
                digs++;
                if (samples.Count < 8) samples.Add("dig" + DigSafety.Describe(Grid.PosToCell(diggable)));
            }
            foreach (var constructable in UnityEngine.Object.FindObjectsByType<Constructable>(FindObjectsSortMode.None))
            {
                if (constructable == null || AnyCanReach(navigators, constructable)) continue;
                builds++;
                if (samples.Count < 8) samples.Add(constructable.GetComponent<KPrefabID>()?.PrefabTag.Name + DigSafety.Describe(Grid.PosToCell(constructable)));
            }
            return new Dictionary<string, object> { ["digs"] = digs, ["builds"] = builds, ["samples"] = samples };
        }

        private static CallToolResult Build(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            string requested = args["prefabId"]?.ToString();
            int? x = ToolUtil.GetInt(args, "x"), y = ToolUtil.GetInt(args, "y");
            if (string.IsNullOrWhiteSpace(requested) || x == null || y == null)
                return CallToolResult.Error("build needs prefabId, x, y");
            var def = ResolveBuildingDef(requested, out string suggestions);
            if (def == null)
                return CallToolResult.Error("Unknown building '" + requested + "'." + suggestions);
            string prefab = def.PrefabID;
            string material = ExplicitMaterial(args);
            if (material == null)
            {
                string problem = MaterialProblem(def, args);
                if (problem != null) return CallToolResult.Error(problem);
            }
            var forward = new JObject
            {
                ["domain"] = "planning",
                ["action"] = "build_area",
                ["prefabId"] = prefab,
                ["anchors"] = new JArray(new JObject { ["x"] = x.Value, ["y"] = y.Value }),
                ["priority"] = ToolUtil.GetInt(args, "priority") ?? 5,
                ["autoConnectPower"] = false,
                ["allowPartial"] = false,
                ["confirm"] = true
            };
            if (!string.IsNullOrWhiteSpace(material)) forward["material"] = material;
            if (args["orientation"] != null) forward["orientation"] = args["orientation"].ToString();
            if (ToolUtil.GetBool(args, "force", false)) forward["allowUnsafeDig"] = true;
            forward["task"] = args["task"]?.ToString() ?? "agent_control build";
            // build_area is reserved for validated callers; agent_control validates prefab, material and dig safety itself.
            bool previous = BuildPlanningTools.AllowMaterialShortage;
            BuildPlanningTools.AllowMaterialShortage = material != null;
            CallToolResult result;
            try { result = BuildingControlTools.ControlBuildingFromVirtualFile(forward); }
            finally { BuildPlanningTools.AllowMaterialShortage = previous; }
            return Compact(result, args, "build " + prefab + " @(" + x + "," + y + ")" + (material != null ? " material=" + material : ""));
        }

        private static readonly string[] CompactKeys =
        {
            "committed", "valid", "actionable", "planned", "placed", "queued", "reused", "reusedExisting", "failed",
            "status", "applied", "autoMarkedObstructions", "error", "reasonCode", "next"
        };

        /// <summary>Shrinks a large planning result to the fields an agent acts on (verbose=true keeps the raw text).</summary>
        private static CallToolResult Compact(CallToolResult r, JObject args, string what)
        {
            if (r == null || ToolUtil.GetBool(args, "verbose", false)) return r;
            string raw = Text(r);
            var sb = new StringBuilder(what).Append('\n');
            var seen = new HashSet<string>();
            JToken parsed = null;
            string trimmedRaw = raw.TrimStart();
            if (trimmedRaw.StartsWith("{") || trimmedRaw.StartsWith("["))
            {
                try { parsed = JToken.Parse(trimmedRaw); } catch { parsed = null; }
            }
            if (parsed != null)
            {
                // Breadth-first: the shallowest occurrence of each key wins.
                var queue = new Queue<JToken>();
                queue.Enqueue(parsed);
                while (queue.Count > 0)
                {
                    var token = queue.Dequeue();
                    if (token is JObject obj)
                    {
                        foreach (var prop in obj.Properties())
                        {
                            if (prop.Value is JValue v && Array.IndexOf(CompactKeys, prop.Name) >= 0 && v.Type != JTokenType.Null && seen.Add(prop.Name))
                            {
                                string value = v.ToString();
                                if (value.Length > 300) value = value.Substring(0, 300) + "...";
                                sb.Append(prop.Name).Append(": ").Append(value).Append('\n');
                            }
                            else if (prop.Value is JContainer)
                                queue.Enqueue(prop.Value);
                        }
                    }
                    else if (token is JArray arr)
                    {
                        foreach (var item in arr.Take(4)) queue.Enqueue(item);
                    }
                }
                if (seen.Count == 0) sb.Append(raw.Length > 1200 ? raw.Substring(0, 1200) + "..." : raw);
                return r.IsError ? CallToolResult.Error(sb.ToString()) : CallToolResult.Text(sb.ToString());
            }
            foreach (var line in raw.Split('\n'))
            {
                string trimmed = line.TrimStart();
                int colon = trimmed.IndexOf(':');
                if (colon <= 0) continue;
                string key = trimmed.Substring(0, colon);
                if (Array.IndexOf(CompactKeys, key) < 0 || !seen.Add(key)) continue;
                string value = trimmed.Substring(colon + 1).Trim();
                if (value.Length == 0) continue;
                if (value.Length > 300) value = value.Substring(0, 300) + "...";
                sb.Append(key).Append(": ").Append(value).Append('\n');
            }
            if (seen.Count == 0) sb.Append(raw.Length > 1200 ? raw.Substring(0, 1200) + "..." : raw);
            return r.IsError ? CallToolResult.Error(sb.ToString()) : CallToolResult.Text(sb.ToString());
        }

        private static string ExplicitMaterial(JObject args)
        {
            string material = args["material"]?.ToString();
            return string.IsNullOrWhiteSpace(material) || material.Equals("auto", StringComparison.OrdinalIgnoreCase) ? null : material.Trim();
        }

        /// <summary>Null when the building can pick a material that exists; otherwise an explanation.</summary>
        private static string MaterialProblem(BuildingDef def, JObject args)
        {
            var defs = Forward("building_control", new JObject { ["domain"] = "planning", ["action"] = "search_defs", ["query"] = def.PrefabID, ["limit"] = 1 }, args);
            string text = Text(defs);
            if (!text.Contains("autoMaterial: unavailable") && !text.Contains("\"autoMaterial\":\"unavailable\""))
                return null;
            return "No reachable material for " + def.PrefabID + " (needs " + string.Join(" / ", def.MaterialCategory ?? new string[0])
                + ") is lying around or stored right now. Without a material the game would lock its default (often an exotic one) and the blueprint would stall. "
                + "Either dig/gather first, or pass material=<element you are about to dig>, e.g. material=SandStone for raw minerals or material=Cuprite for metal ore.";
        }

        private static BuildingDef ResolveBuildingDef(string requested, out string suggestions)
        {
            suggestions = "";
            string key = requested.Trim();
            var exact = Assets.GetBuildingDef(key);
            if (exact != null) return exact;
            BuildingDef byName = null;
            var near = new List<string>();
            foreach (var def in Assets.BuildingDefs)
            {
                if (def == null || def.Deprecated) continue;
                string name = global::STRINGS.UI.StripLinkFormatting(def.Name ?? "");
                if (string.Equals(def.PrefabID, key, StringComparison.OrdinalIgnoreCase))
                    return def;
                if (!def.ShowInBuildMenu) continue;
                if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
                {
                    if (byName == null) byName = def;
                    continue;
                }
                if (near.Count < 8 && (def.PrefabID.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0))
                    near.Add(def.PrefabID + " (" + name + ")");
            }
            if (byName == null && near.Count > 0)
                suggestions = " Did you mean: " + string.Join(", ", near) + "?";
            return byName;
        }

        private static CallToolResult Wire(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            if (!(args["points"] is JArray points) || points.Count == 0)
                return CallToolResult.Error("wire needs points=[[x,y],...] with at least one point");
            string type = (args["type"]?.ToString() ?? "wire").ToLowerInvariant();
            string wirePrefab = args["prefabId"]?.ToString();
            if (string.IsNullOrWhiteSpace(wirePrefab))
            {
                switch (type)
                {
                    case "liquid": wirePrefab = "LiquidConduit"; break;
                    case "gas": wirePrefab = "GasConduit"; break;
                    case "solid": wirePrefab = "SolidConduit"; break;
                    case "logic": wirePrefab = "LogicWire"; break;
                    default: wirePrefab = "Wire"; break;
                }
            }
            if (ExplicitMaterial(args) == null)
            {
                var wireDef = Assets.GetBuildingDef(wirePrefab);
                string problem = wireDef == null ? null : MaterialProblem(wireDef, args);
                if (problem != null) return CallToolResult.Error(problem);
            }
            var forward = new JObject
            {
                ["domain"] = "planning",
                ["action"] = "auto_connect",
                ["type"] = type,
                ["points"] = points.DeepClone(),
                ["autoDigObstructions"] = false,
                ["autoUprootObstructions"] = false,
                ["priority"] = ToolUtil.GetInt(args, "priority") ?? 5,
                ["confirm"] = true
            };
            if (args["prefabId"] != null) forward["prefabId"] = args["prefabId"].ToString();
            string wireMaterial = ExplicitMaterial(args);
            if (wireMaterial != null) forward["material"] = wireMaterial;
            bool previous = BuildPlanningTools.AllowMaterialShortage;
            BuildPlanningTools.AllowMaterialShortage = wireMaterial != null;
            CallToolResult result;
            try { result = Forward("building_control", forward, args); }
            finally { BuildPlanningTools.AllowMaterialShortage = previous; }
            return Compact(result, args, "wire " + wirePrefab + " points=" + points.Count + (wireMaterial != null ? " material=" + wireMaterial : ""));
        }

        private static CallToolResult AreaOrder(JObject args, string action)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            if (!TryRect(args, out int x1, out int y1, out int x2, out int y2, out string error))
                return CallToolResult.Error(error);
            return Forward("orders_control", new JObject { ["domain"] = "area", ["action"] = action, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["priority"] = ToolUtil.GetInt(args, "priority") ?? 5, ["confirm"] = true }, args);
        }

        private static CallToolResult Deconstruct(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            int? x = ToolUtil.GetInt(args, "x"), y = ToolUtil.GetInt(args, "y");
            if (x == null || y == null) return CallToolResult.Error("deconstruct needs x y");
            var forward = new JObject { ["domain"] = "designation", ["action"] = "deconstruct", ["x"] = x.Value, ["y"] = y.Value, ["priority"] = ToolUtil.GetInt(args, "priority") ?? 5, ["confirm"] = true };
            // type picks one layer when a cell holds a building plus wires/pipes: building, wire, liquid, gas, solid, logic.
            string layer = args["type"]?.ToString();
            if (!string.IsNullOrWhiteSpace(layer)) forward["type"] = layer.Trim().ToLowerInvariant();
            return Forward("orders_control", forward, args);
        }

        /// <summary>The completed building whose footprint covers x,y (ids change when construction finishes, coordinates do not).</summary>
        private static GameObject BuildingAt(JObject args, out string error)
        {
            error = null;
            int? x = ToolUtil.GetInt(args, "x"), y = ToolUtil.GetInt(args, "y");
            if (x == null || y == null) { error = "needs x y of the building"; return null; }
            int cell = Grid.XYToCell(x.Value, y.Value);
            if (!Grid.IsValidCell(cell)) { error = "invalid cell"; return null; }
            var go = Grid.Objects[cell, (int)ObjectLayer.Building] ?? Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
            if (go == null) { error = "No building at (" + x + "," + y + ")."; return null; }
            return go;
        }

        private static CallToolResult EnableBuilding(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            var go = BuildingAt(args, out string error);
            if (go == null) return CallToolResult.Error(error);
            var kpid = go.GetComponent<KPrefabID>();
            bool enabled = ToolUtil.GetBool(args, "enabled", true);
            var r = Forward("building_control", new JObject { ["action"] = "set_enabled", ["id"] = kpid != null ? kpid.InstanceID : 0, ["enabled"] = enabled, ["confirm"] = true }, args);
            return r.IsError ? r : Json(new Dictionary<string, object> { ["building"] = kpid?.PrefabTag.Name, ["enabled"] = enabled });
        }

        private static CallToolResult SetBuildingPriority(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            var go = BuildingAt(args, out string error);
            if (go == null) return CallToolResult.Error(error);
            int? priority = ToolUtil.GetInt(args, "priority");
            if (priority == null || priority < 1 || priority > 9) return CallToolResult.Error("priority must be 1..9");
            var kpid = go.GetComponent<KPrefabID>();
            var r = Forward("orders_control", new JObject { ["domain"] = "priority", ["action"] = "set", ["id"] = kpid != null ? kpid.InstanceID : 0, ["priority"] = priority.Value, ["confirm"] = true }, args);
            return r.IsError ? r : Json(new Dictionary<string, object> { ["building"] = kpid?.PrefabTag.Name, ["priority"] = priority.Value });
        }

        private static CallToolResult MoveDupe(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            string name = args["name"]?.ToString();
            int? x = ToolUtil.GetInt(args, "x"), y = ToolUtil.GetInt(args, "y");
            if (string.IsNullOrWhiteSpace(name) || x == null || y == null) return CallToolResult.Error("move_dupe needs name x y (a standable cell the duplicant can reach)");
            return Forward("dupes_control", new JObject { ["domain"] = "command", ["action"] = "move_to", ["name"] = name, ["x"] = x.Value, ["y"] = y.Value, ["confirm"] = true }, args);
        }

        // ------------------------------------------------------------------ ports, farming

        private static Dictionary<string, object> CellXY(int cell)
        {
            if (!Grid.IsValidCell(cell)) return null;
            Grid.CellToXY(cell, out int x, out int y);
            return new Dictionary<string, object> { ["x"] = x, ["y"] = y };
        }

        /// <summary>Power and conduit port cells of the building at x,y, or of prefabId if placed with its lower-left cell at x,y.</summary>
        private static CallToolResult Ports(JObject args)
        {
            int? x = ToolUtil.GetInt(args, "x"), y = ToolUtil.GetInt(args, "y");
            if (x == null || y == null) return CallToolResult.Error("ports needs x y (and optionally prefabId for a planned placement)");
            int cell = Grid.XYToCell(x.Value, y.Value);
            if (!Grid.IsValidCell(cell)) return CallToolResult.Error("invalid cell");
            string requested = args["prefabId"]?.ToString();
            var result = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(requested))
            {
                var def = ResolveBuildingDef(requested, out string suggestions);
                if (def == null) return CallToolResult.Error("Unknown building '" + requested + "'." + suggestions);
                int origin = Grid.OffsetCell(cell, new CellOffset((def.WidthInCells - 1) / 2, 0));
                result["prefab"] = def.PrefabID;
                result["lowerLeft"] = CellXY(cell);
                result["size"] = def.WidthInCells + "x" + def.HeightInCells;
                if (def.RequiresPowerInput) result["powerIn"] = CellXY(Grid.OffsetCell(origin, def.PowerInputOffset));
                if (def.RequiresPowerOutput) result["powerOut"] = CellXY(Grid.OffsetCell(origin, def.PowerOutputOffset));
                if (def.InputConduitType != ConduitType.None) { result["conduitIn"] = CellXY(Grid.OffsetCell(origin, def.UtilityInputOffset)); result["conduitInType"] = def.InputConduitType.ToString(); }
                if (def.OutputConduitType != ConduitType.None) { result["conduitOut"] = CellXY(Grid.OffsetCell(origin, def.UtilityOutputOffset)); result["conduitOutType"] = def.OutputConduitType.ToString(); }
                result["note"] = "Unrotated placement; ports of a built building are exact with ports x y (no prefabId).";
                return Json(result);
            }
            GameObject go = Grid.Objects[cell, (int)ObjectLayer.Building];
            var building = go != null ? go.GetComponent<Building>() : null;
            if (building == null) return CallToolResult.Error("No building at (" + x + "," + y + ").");
            var bdef = building.Def;
            result["prefab"] = bdef.PrefabID;
            result["origin"] = CellXY(Grid.PosToCell(go));
            result["size"] = bdef.WidthInCells + "x" + bdef.HeightInCells;
            if (bdef.RequiresPowerInput) result["powerIn"] = CellXY(building.GetPowerInputCell());
            if (bdef.RequiresPowerOutput) result["powerOut"] = CellXY(building.GetPowerOutputCell());
            if (bdef.InputConduitType != ConduitType.None) { result["conduitIn"] = CellXY(building.GetUtilityInputCell()); result["conduitInType"] = bdef.InputConduitType.ToString(); }
            if (bdef.OutputConduitType != ConduitType.None) { result["conduitOut"] = CellXY(building.GetUtilityOutputCell()); result["conduitOutType"] = bdef.OutputConduitType.ToString(); }
            return Json(result);
        }

        private static GameObject ObjectWithComponent<T>(int cell) where T : Component
        {
            foreach (var layer in new[] { ObjectLayer.Building, ObjectLayer.Plants, ObjectLayer.FoundationTile })
            {
                var go = Grid.Objects[cell, (int)layer];
                if (go != null && go.GetComponent<T>() != null) return go;
            }
            return null;
        }

        private static CallToolResult Uproot(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            if (!TryRect(args, out int x1, out int y1, out int x2, out int y2, out string error)) return CallToolResult.Error(error);
            // Optional prefab filter so an area uproot does not take ripe food plants by accident.
            var only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var filter = args["prefabId"];
            if (filter is JArray filterArray) foreach (var f in filterArray) only.Add(f.ToString());
            else if (filter != null && !string.IsNullOrWhiteSpace(filter.ToString())) foreach (var f in filter.ToString().Split(',')) only.Add(f.Trim());
            var marked = new List<string>();
            var skipped = new List<string>();
            var seen = new HashSet<int>();
            for (int y = y1; y <= y2; y++)
                for (int x = x1; x <= x2; x++)
                {
                    var go = ObjectWithComponent<Uprootable>(Grid.XYToCell(x, y));
                    if (go == null || !seen.Add(go.GetInstanceID())) continue;
                    var kpid = go.GetComponent<KPrefabID>();
                    if (only.Count > 0 && (kpid == null || !only.Contains(kpid.PrefabTag.Name)))
                    {
                        if (skipped.Count < 12) skipped.Add((kpid != null ? kpid.PrefabTag.Name : go.name) + "@(" + x + "," + y + ")");
                        continue;
                    }
                    var r = Forward("building_control", new JObject
                    {
                        ["domain"] = "side_surface", ["surface"] = "user_menu", ["action"] = "press",
                        ["id"] = kpid != null ? kpid.InstanceID : 0, ["actionKey"] = "uproot", ["confirm"] = true
                    }, args);
                    marked.Add((kpid != null ? kpid.PrefabTag.Name : go.name) + "@(" + x + "," + y + ")" + (r.IsError ? " FAILED: " + Text(r) : ""));
                }
            var result = new Dictionary<string, object> { ["uproot"] = marked };
            if (skipped.Count > 0) result["skippedByFilter"] = skipped;
            return Json(result);
        }

        private static CallToolResult Plant(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            string seed = args["seed"]?.ToString() ?? args["seedTag"]?.ToString();
            if (string.IsNullOrWhiteSpace(seed)) return CallToolResult.Error("plant needs seed=<seed tag>, e.g. BasicSingleHarvestPlantSeed (Mealwood), PrickleFlowerSeed (Bristle Blossom), MushroomSeed (Dusk Cap)");
            if (!TryRect(args, out int x1, out int y1, out int x2, out int y2, out string error)) return CallToolResult.Error(error);
            float available = ClusterManager.Instance?.activeWorld?.worldInventory?.GetTotalAmount(new Tag(seed), false) ?? 0f;
            var results = new List<string>();
            var seen = new HashSet<int>();
            for (int y = y1; y <= y2; y++)
                for (int x = x1; x <= x2; x++)
                {
                    var go = ObjectWithComponent<PlantablePlot>(Grid.XYToCell(x, y));
                    if (go == null || !seen.Add(go.GetInstanceID())) continue;
                    var kpid = go.GetComponent<KPrefabID>();
                    var r = OniToolRegistry.CallToolFromWorldEditor("colony_control", new JObject
                    {
                        ["domain"] = "bio", ["bioDomain"] = "farming", ["action"] = "set_planting",
                        ["id"] = kpid != null ? kpid.InstanceID : 0, ["seedTag"] = seed, ["confirm"] = true,
                        ["task"] = args["task"]?.ToString() ?? "agent_control plant"
                    }, true);
                    string text = Text(r);
                    string reason = null;
                    if (r.IsError)
                    {
                        var parsed = ParseJsonObject(text);
                        reason = parsed?["error"]?.ToString() ?? (text.Length > 160 ? text.Substring(0, 160) : text);
                        if (parsed?["plot"]?["validPreview"]?.Type == JTokenType.Boolean && !(bool)parsed["plot"]["validPreview"])
                            reason += " (plant preview invalid: space above blocked or bad conditions)";
                    }
                    results.Add("plot@(" + x + "," + y + ") " + (r.IsError ? "FAILED " + reason : "requested"));
                }
            if (results.Count == 0) return CallToolResult.Error("No planter box / farm tile in that rectangle.");
            return Json(new Dictionary<string, object> { ["seed"] = seed, ["seedsInColony"] = Math.Round(available), ["plots"] = results });
        }

        // ------------------------------------------------------------------ storage filters & research

        private static CallToolResult Filter(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            int? x = ToolUtil.GetInt(args, "x"), y = ToolUtil.GetInt(args, "y");
            if (x == null || y == null) return CallToolResult.Error("filter needs x y of the storage building");
            int cell = Grid.XYToCell(x.Value, y.Value);
            if (!Grid.IsValidCell(cell)) return CallToolResult.Error("invalid cell");
            var go = Grid.Objects[cell, (int)ObjectLayer.Building];
            var tree = go != null ? go.GetComponent<TreeFilterable>() : null;
            if (tree == null) return CallToolResult.Error("No filterable storage building at (" + x + "," + y + ").");
            var options = TreeFilterSelection.GetOptions(tree);
            var requested = new List<Tag>();
            var tags = args["tags"];
            bool all = tags == null || (tags.Type == JTokenType.String && tags.ToString().Equals("all", StringComparison.OrdinalIgnoreCase));
            if (all) requested.AddRange(options);
            else if (tags is JArray arr) requested.AddRange(arr.Select(t => new Tag(t.ToString())));
            else requested.Add(new Tag(tags.ToString()));
            if (requested.Count == 0) return CallToolResult.Error("No selectable filter tags on this building yet.");
            if (!TreeFilterSelection.TryApply(tree, requested, "replace", out string error))
                return CallToolResult.Error(error + " | options: " + string.Join(",", options.Select(t => t.Name)));
            return Json(new Dictionary<string, object>
            {
                ["building"] = go.GetComponent<KPrefabID>()?.PrefabTag.Name,
                ["accepted"] = tree.GetTags().Select(t => t.Name).OrderBy(n => n).ToList(),
                ["options"] = options.Select(t => t.Name).OrderBy(n => n).ToList()
            });
        }

        private static CallToolResult SetResearch(JObject args)
        {
            if (Research.Instance == null || Db.Get()?.Techs == null) return CallToolResult.Error("Research not initialized");
            string id = args["id"]?.ToString()?.Trim();
            if (string.IsNullOrEmpty(id))
            {
                var available = Db.Get().Techs.resources
                    .Where(t => !t.IsComplete() && t.requiredTech.All(r => r.IsComplete()))
                    .Select(t => t.Id + " (" + global::STRINGS.UI.StripLinkFormatting(t.Name) + ")").ToList();
                var active = Research.Instance.GetActiveResearch();
                return Json(new Dictionary<string, object>
                {
                    ["active"] = active?.tech?.Id,
                    ["queue"] = Research.Instance.GetResearchQueue().Select(q => q.tech.Id).ToList(),
                    ["researchableNow"] = available
                });
            }
            var tech = Db.Get().Techs.TryGet(id);
            if (tech == null) return CallToolResult.Error("Unknown tech id " + id + ". Call action=research without id to list researchable techs.");
            if (tech.IsComplete()) return CallToolResult.Error(id + " is already researched.");
            Research.Instance.SetActiveResearch(tech, true);
            return Json(new Dictionary<string, object>
            {
                ["active"] = Research.Instance.GetActiveResearch()?.tech?.Id,
                ["queue"] = Research.Instance.GetResearchQueue().Select(q => q.tech.Id).ToList()
            });
        }

        // ------------------------------------------------------------------ printing pod (crash-safe)

        private static JObject PodArgs(string action) => new JObject
        {
            ["domain"] = "side_surface", ["surface"] = "facility", ["kind"] = "printing_pod", ["action"] = action, ["confirm"] = true
        };

        private static void ClosePodScreen()
        {
            try
            {
                var screen = ImmigrantScreen.instance;
                if (screen != null && screen.gameObject.activeInHierarchy)
                    screen.Show(false);
            }
            catch { }
        }

        private static readonly System.Reflection.FieldInfo SelectionContainersField = typeof(CharacterSelectionController)
            .GetField("containers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>True once every printing pod card has generated its duplicant stats or care package.</summary>
        private static bool PodOfferReady()
        {
            var screen = ImmigrantScreen.instance;
            if (screen == null || SelectionContainersField == null) return false;
            var containers = SelectionContainersField.GetValue(screen) as List<ITelepadDeliverableContainer>;
            if (containers == null || containers.Count == 0) return false;
            foreach (var container in containers)
            {
                if (container is CharacterContainer card) { if (card.Stats == null || !card.Stats.IsValid) return false; }
                else if (container is CarePackageContainer package) { if (package.Info == null) return false; }
            }
            return true;
        }

        private sealed class AgentFramePoller : MonoBehaviour
        {
            internal Func<bool> Ready;
            internal System.Action Done;
            internal float Deadline;
            internal int MinFrames = 3;

            private void Update()
            {
                if (Done == null) { Destroy(this); return; }
                bool ok = false;
                if (--MinFrames <= 0)
                {
                    try { ok = Ready == null || Ready(); } catch { ok = false; }
                }
                if (!ok && Time.realtimeSinceStartup < Deadline) return;
                var done = Done;
                Done = null;
                Destroy(this);
                done();
            }
        }

        /// <summary>Runs <paramref name="then"/> on the main thread once <paramref name="ready"/> holds (or after maxSeconds), as a deferred result.</summary>
        private static CallToolResult AfterFrames(Func<bool> ready, float maxSeconds, Func<CallToolResult> then)
        {
            var deferred = new DeferredCallToolResult();
            System.Action run = () =>
            {
                CallToolResult r;
                try { r = then(); }
                catch (Exception e) { r = CallToolResult.Error("agent_control deferred step failed: " + e.Message); }
                deferred.Complete(r);
            };
            var bridge = OniMcp.Server.MainThreadBridge.Instance;
            if (bridge == null) { run(); return deferred; }
            var poller = bridge.gameObject.AddComponent<AgentFramePoller>();
            poller.Ready = ready;
            poller.Deadline = Time.realtimeSinceStartup + maxSeconds;
            poller.Done = run;
            return deferred;
        }

        private static JObject ParseJsonObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            int start = text.IndexOf('{');
            if (start < 0) return null;
            try { return JObject.Parse(text.Substring(start)); } catch { return null; }
        }

        private static string DescribePodOffer(JObject args, out JArray candidates)
        {
            var sb = new StringBuilder();
            var rewards = ParseJsonObject(Text(Forward("building_control", PodArgs("list_rewards"), args)))?["printingRewards"]?["rewards"] as JArray;
            sb.Append("care packages (claim with rewardIndex):\n");
            if (rewards == null || rewards.Count == 0) sb.Append("  none\n");
            else
                foreach (var r in rewards)
                {
                    sb.Append("  ").Append(r["index"]).Append(": ").Append(r["name"]).Append(" x").Append(r["quantity"])
                      .Append(" (").Append(r["prefabId"]).Append(")");
                    // Liquid/gas packages are released at the pod and can flood the base.
                    var element = ElementLoader.GetElement(new Tag(r["prefabId"]?.ToString() ?? ""));
                    if (element != null && element.IsLiquid) sb.Append("  WARNING: liquid, spills around the pod");
                    else if (element != null && element.IsGas) sb.Append("  WARNING: gas, released at the pod");
                    sb.Append("\n");
                }
            candidates = ParseJsonObject(Text(Forward("building_control", PodArgs("list_immigrants"), args)))?["candidates"] as JArray;
            sb.Append("duplicants (claim with name or candidateId):\n");
            if (candidates == null || candidates.Count == 0) sb.Append("  none\n");
            else
                foreach (var c in candidates)
                {
                    var aptitudes = c["aptitudes"] as JObject;
                    var levels = c["startingLevels"] as JObject;
                    sb.Append("  ").Append(c["name"]).Append(" id=").Append(c["candidateId"])
                      .Append(" traits=").Append(string.Join(",", (c["traits"] as JArray)?.Select(t => t.ToString()) ?? new string[0]))
                      .Append(" interests=").Append(aptitudes == null ? "" : string.Join(",", aptitudes.Properties().Select(p => p.Name)))
                      .Append(" levels=").Append(levels == null ? "" : string.Join(",", levels.Properties().Where(p => p.Value.Type != JTokenType.Null && p.Value.ToString() != "0").Select(p => p.Name + ":" + p.Value)))
                      .Append(" stress=").Append(c["stressTrait"]).Append('\n');
                }
            return sb.ToString();
        }

        private static CallToolResult PodList(JObject args)
        {
            if (Immigration.Instance == null || !Immigration.Instance.ImmigrantsAvailable)
                return Json(new Dictionary<string, object> { ["ready"] = false, ["podInSec"] = Immigration.Instance == null ? (object)null : Math.Round(Immigration.Instance.GetTimeRemaining()) });
            var open = Forward("building_control", PodArgs("open_immigrants"), args);
            if (open.IsError) { ClosePodScreen(); return open; }
            return AfterFrames(PodOfferReady, 4f, () =>
            {
                try
                {
                    string offer = DescribePodOffer(args, out _);
                    return CallToolResult.Text("ready: true\n" + offer + "The pod screen is closed again; pod_claim reopens it and claims in one step.");
                }
                finally { ClosePodScreen(); }
            });
        }

        private static CallToolResult PodClaim(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            if (Immigration.Instance == null || !Immigration.Instance.ImmigrantsAvailable)
                return CallToolResult.Error("Printing pod is not ready.");
            string wantedId = args["candidateId"]?.ToString();
            string wantedName = args["name"]?.ToString();
            int? index = ToolUtil.GetInt(args, "rewardIndex");
            if (string.IsNullOrWhiteSpace(wantedId) && string.IsNullOrWhiteSpace(wantedName) && index == null)
                return CallToolResult.Error("pod_claim needs rewardIndex (care package) or name/candidateId (duplicant).");
            var open = Forward("building_control", PodArgs("open_immigrants"), args);
            if (open.IsError) { ClosePodScreen(); return open; }
            return AfterFrames(PodOfferReady, 4f, () =>
            {
                try
                {
                    if (index != null && string.IsNullOrWhiteSpace(wantedId) && string.IsNullOrWhiteSpace(wantedName))
                    {
                        var c = PodArgs("claim");
                        c["rewardIndex"] = index.Value;
                        return Compact(Forward("building_control", c, args), args, "pod_claim care package #" + index.Value);
                    }
                    // Refresh the candidate list (registers ids for this offer) and match by id or name.
                    string offer = DescribePodOffer(args, out JArray candidates);
                    var match = candidates?.FirstOrDefault(c =>
                        (!string.IsNullOrWhiteSpace(wantedId) && c["candidateId"]?.ToString() == wantedId)
                        || (!string.IsNullOrWhiteSpace(wantedName) && string.Equals(c["name"]?.ToString(), wantedName.Trim(), StringComparison.OrdinalIgnoreCase)));
                    if (match == null)
                        return CallToolResult.Error("No matching duplicant in the current offer.\n" + offer);
                    var a = PodArgs("claim_duplicant");
                    a["candidateId"] = match["candidateId"].ToString();
                    var result = Forward("building_control", a, args);
                    return result.IsError ? result : CallToolResult.Text("claimed duplicant " + match["name"]);
                }
                finally { ClosePodScreen(); }
            });
        }

        // ------------------------------------------------------------------ watch

        private static readonly string[] WatchSummaryKeys =
        {
            "status", "stopReason", "triggeredCondition", "elapsedGameSeconds", "elapsedWallSeconds",
            "criticalThreat", "endCycle", "newAlerts", "alerts", "alarms", "notifications", "error"
        };

        private static CallToolResult Watch(JObject args)
        {
            double maxGame = Math.Max(5, Math.Min(ToolUtil.GetFloat(args, "maxGameSeconds") ?? 150f, 600f));
            var forward = new JObject
            {
                ["domain"] = "speed",
                ["action"] = "step_until",
                ["condition"] = args["condition"]?.ToString() ?? "danger",
                ["maxGameSeconds"] = maxGame,
                ["maxWallSeconds"] = 45,
                ["speed"] = 3,
                ["wait"] = true
            };
            var r = Forward("game_control", forward, args);
            if (ToolUtil.GetBool(args, "verbose", false))
                return r;
            // step_until with wait=true returns a DeferredCallToolResult that the HTTP transport awaits.
            // Chain our own deferred result so the summary and dashboard are read after the step ends.
            if (r is DeferredCallToolResult inner && !inner.IsCompleted)
            {
                var outer = new DeferredCallToolResult();
                inner.RegisterCompletion((res, ex) =>
                {
                    CallToolResult summary;
                    try { summary = WatchSummary(res as CallToolResult, ex); }
                    catch (Exception e) { summary = CallToolResult.Error("watch summary failed: " + e.Message + " | raw: " + Text(res as CallToolResult)); }
                    outer.Complete(summary);
                });
                return outer;
            }
            var done = r as DeferredCallToolResult;
            return WatchSummary(done != null && done.Result != null ? done.Result : r, done?.Exception);
        }

        private static CallToolResult WatchSummary(CallToolResult r, Exception ex)
        {
            var summary = new Dictionary<string, object>();
            string raw = Text(r);
            JObject parsed = null;
            if (raw.TrimStart().StartsWith("{"))
            {
                try { parsed = JObject.Parse(raw); } catch { parsed = null; }
            }
            if (parsed != null)
            {
                foreach (string key in WatchSummaryKeys)
                {
                    var token = parsed[key];
                    if (token == null || token.Type == JTokenType.Null) continue;
                    if (token is JArray arr)
                    {
                        if (arr.Count == 0) continue;
                        summary[key] = arr.Take(8).Select(item => item is JObject o
                            ? string.Join(" ", o.Properties().Where(p => p.Value is JValue).Take(4).Select(p => p.Name + "=" + p.Value))
                            : item.ToString()).ToList();
                    }
                    else if (token is JValue)
                        summary[key] = token.ToString();
                    else
                        summary[key] = token.ToString(Formatting.None);
                }
            }
            else
            {
                foreach (var line in raw.Split('\n'))
                {
                    if (line.Length == 0 || char.IsWhiteSpace(line[0])) continue;
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    string key = line.Substring(0, colon);
                    int bracket = key.IndexOf('[');
                    string bare = bracket > 0 ? key.Substring(0, bracket) : key;
                    if (Array.IndexOf(WatchSummaryKeys, bare) < 0) continue;
                    string value = line.Substring(colon + 1).Trim();
                    if (value == "[]" || value == "null" || value.Length == 0) continue;
                    summary[bare] = value;
                }
            }
            if (ex != null) summary["error"] = ex.Message;
            if (r != null && r.IsError) summary["error"] = raw.Length > 600 ? raw.Substring(0, 600) : raw;
            return Json(new Dictionary<string, object> { ["watch"] = summary, ["now"] = Dashboard() });
        }
    }
}
