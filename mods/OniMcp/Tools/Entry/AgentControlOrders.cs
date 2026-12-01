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
            bool all = tags == null || tags.Type == JTokenType.Null
                || (tags.Type == JTokenType.String && tags.ToString().Equals("all", StringComparison.OrdinalIgnoreCase))
                || (tags is JArray only && only.Count == 1 && only[0].ToString().Equals("all", StringComparison.OrdinalIgnoreCase));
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
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required to change the active research");
            Research.Instance.SetActiveResearch(tech, true);
            return Json(new Dictionary<string, object>
            {
                ["active"] = Research.Instance.GetActiveResearch()?.tech?.Id,
                ["queue"] = Research.Instance.GetResearchQueue().Select(q => q.tech.Id).ToList()
            });
        }
    }
}
