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
    public static partial class AgentControlTools
    {
        // ------------------------------------------------------------------ dashboard

        // Unexplored cells must not leak what is in them (names, coordinates, counts).
        private static bool IsRevealed(int cell) => Grid.IsValidCell(cell) && Grid.IsVisible(cell);

        private static bool IsLiquidCell(int cell)
        {
            if (!Grid.IsValidCell(cell)) return false;
            var element = Grid.Element[cell];
            return element != null && element.IsLiquid;
        }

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
                    if (edible == null || !IsRevealed(Grid.PosToCell(edible))) continue;
                    double kcal = edible.Calories / 1000.0;
                    var pickupable = edible.GetComponent<Pickupable>();
                    bool stored = pickupable != null && pickupable.storage != null;
                    bool reachable = stored ? AnyCanReach(navigators, pickupable.storage.GetComponent<Workable>()) || AnyCanReachCell(navigators, Grid.PosToCell(pickupable.storage))
                        : pickupable != null && (AnyCanReach(navigators, pickupable) || AnyCanReachCell(navigators, Grid.PosToCell(pickupable)));
                    // Loose food sitting in liquid is not something a duplicant can pick up safely.
                    if (reachable && !stored && pickupable != null && IsLiquidCell(Grid.PosToCell(pickupable)))
                        reachable = false;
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
            catch (Exception ex)
            {
                // Do not fall back to the unfiltered calorie total: it counts food no duplicant can reach.
                d["foodReachability"] = "unavailable";
                warnings.Add("reachable food could not be measured (" + ex.Message + "); treat food as unknown, not as available");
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
                    if (button == null || button.IsEnabled || !IsRevealed(Grid.PosToCell(button))) continue;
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

            bool transpose = ToolUtil.GetBool(args, "transpose", false);
            bool wikiTokens = ToolUtil.GetBool(args, "wikiTokens", false);
            var buildings = new Dictionary<int, Dictionary<string, object>>();
            var sb = new StringBuilder();
            if (transpose)
            {
                TokenizerAlignedTextMap.AppendTransposedColumnGuide(sb, y1, y2);
                int height = y2 - y1 + 1;
                for (int x = x1; x <= x2; x++)
                {
                    var colWords = new List<string>(height);
                    for (int y = y1; y <= y2; y++)
                    {
                        int cell = Grid.XYToCell(x, y);
                        if (dupeCells.ContainsKey(cell)) { colWords.Add("crew"); continue; }
                        colWords.Add(CellWord(cell, buildings, wikiTokens));
                    }
                    sb.AppendLine(TokenizerAlignedTextMap.FormatTransposedRow(x, colWords));
                }
            }
            else
            {
                TokenizerAlignedTextMap.AppendColumnGuide(sb, x1, x2);
                int width = x2 - x1 + 1;
                for (int y = y2; y >= y1; y--)
                {
                    var rowWords = new List<string>(width);
                    for (int x = x1; x <= x2; x++)
                    {
                        int cell = Grid.XYToCell(x, y);
                        if (dupeCells.ContainsKey(cell)) { rowWords.Add("crew"); continue; }
                        rowWords.Add(CellWord(cell, buildings, wikiTokens));
                    }
                    sb.AppendLine(TokenizerAlignedTextMap.FormatRow(y, rowWords));
                }
            }

            sb.AppendLine();
            foreach (string legendLine in TokenizerAlignedTextMap.AgentMapLegendLines())
                sb.AppendLine(legendLine);
            var groups = buildings.Values
                .GroupBy(b =>
                {
                    string label = (string)b["prefab"];
                    int bw = (int)b["w"];
                    int bh = (int)b["h"];
                    if (bw > 1 || bh > 1) label += "(" + bw + "x" + bh + ")";
                    if ((bool)b["planned"]) label += "(planned)";
                    return label;
                })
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

        private static string CellWord(int cell, Dictionary<int, Dictionary<string, object>> buildings, bool wikiTokens = false)
        {
            if (!Grid.IsValidCell(cell)) return "fog";
            if (Grid.Visible[cell] == 0) return "fog";

            var tile = Grid.Objects[cell, (int)ObjectLayer.FoundationTile];
            var building = Grid.Objects[cell, (int)ObjectLayer.Building];
            GameObject obj = tile != null ? tile : building;
            if (obj != null)
            {
                var kpid = obj.GetComponent<KPrefabID>();
                string prefab = kpid != null ? kpid.PrefabTag.Name : obj.name;
                bool planned = obj.GetComponent<Constructable>() != null;
                int id = obj.GetInstanceID();
                int anchor = Grid.PosToCell(obj);
                if (!buildings.ContainsKey(id))
                {
                    Grid.CellToXY(anchor, out int ax, out int ay);
                    var bdef = obj.GetComponent<Building>()?.Def ?? Assets.GetBuildingDef(prefab);
                    int bw = bdef != null ? Math.Max(1, bdef.WidthInCells) : 1;
                    int bh = bdef != null ? Math.Max(1, bdef.HeightInCells) : 1;
                    buildings[id] = new Dictionary<string, object> { ["prefab"] = prefab, ["x"] = ax, ["y"] = ay, ["w"] = bw, ["h"] = bh, ["planned"] = planned };
                }
                if (kpid != null && kpid.HasTag(GameTags.Plant)) return "plant";
                if (prefab.IndexOf("Ladder", StringComparison.OrdinalIgnoreCase) >= 0) return "ladder";
                if (prefab.IndexOf("Door", StringComparison.OrdinalIgnoreCase) >= 0) return "door";
                if (tile != null) return "tile";
                if (cell != anchor) return "span";
                if (planned) return "plan";
                if (wikiTokens && OniWikiTokenCatalog.TryGetToken(prefab, out string bTok)) return bTok;
                return "build";
            }

            var plant = Grid.Objects[cell, (int)ObjectLayer.Plants];
            if (plant != null) return "plant";

            if (Grid.Objects[cell, (int)ObjectLayer.Wire] != null) return "wire";
            if (Grid.Objects[cell, (int)ObjectLayer.LiquidConduit] != null) return "pipe";
            if (Grid.Objects[cell, (int)ObjectLayer.GasConduit] != null) return "duct";
            if (Grid.Objects[cell, (int)ObjectLayer.LogicWire] != null) return "logic";

            var element = Grid.Element[cell];
            if (element == null) return "fog";
            if (element.id == SimHashes.Vacuum) return "void";
            if (wikiTokens && OniWikiTokenCatalog.TryGetToken(element.id.ToString(), out string eTok))
                return eTok;
            if (element.IsSolid)
            {
                if (element.IsUnstable) return "sand";
                switch (element.id)
                {
                    case SimHashes.SandStone: return "stone";
                    case SimHashes.Dirt: return "dirt";
                    case SimHashes.Algae: return "algae";
                    case SimHashes.Cuprite: return "copper";
                    case SimHashes.Carbon: return "coal";
                    case SimHashes.OxyRock: return "oxide";
                    case SimHashes.IronOre: return "iron";
                    case SimHashes.GoldAmalgam: return "gold";
                    case SimHashes.Granite: return "granite";
                    case SimHashes.IgneousRock: return "rock";
                    case SimHashes.SedimentaryRock: return "shale";
                    case SimHashes.Fertilizer: return "fert";
                    case SimHashes.ToxicSand: return "slime";
                    case SimHashes.Ice: return "ice";
                    default: return "solid";
                }
            }
            if (element.IsLiquid)
            {
                switch (element.id)
                {
                    case SimHashes.Water: return "water";
                    case SimHashes.DirtyWater: return "mud";
                    case SimHashes.SaltWater: case SimHashes.Brine: return "salt";
                    default: return "liquid";
                }
            }
            switch (element.id)
            {
                case SimHashes.Oxygen: return Grid.Mass[cell] < 0.5f ? "thin" : "air";
                case SimHashes.ContaminatedOxygen: return "foul";
                case SimHashes.CarbonDioxide: return "carbon";
                case SimHashes.Hydrogen: return "hydro";
                case SimHashes.ChlorineGas: return "chlorine";
                case SimHashes.Methane: return "methane";
                default: return "gas";
            }
        }
    }
}
