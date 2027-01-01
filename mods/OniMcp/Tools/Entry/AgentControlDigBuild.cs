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
            if (!force)
            {
                // Digging the floor a live duplicant stands on, or walks beside, drops it into a pit it cannot climb out of.
                foreach (int floor in DupeFloorCells(cells))
                    unsafeCells[floor] = "dupe_standing_floor";
            }
            var safe = cells.Where(c => !unsafeCells.ContainsKey(c)).ToList();
            int priority = ToolUtil.GetInt(args, "priority") ?? 5;
            // Dig placers that already existed are someone else's orders; cleanup must never cancel them.
            var preexisting = new HashSet<int>(safe.Where(c => DiggableAt(c) != null));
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
                // Cancel only the digs this call created; the coordinate-wide cancel would also remove other orders there.
                var ownStranded = stranded.Where(c => !preexisting.Contains(c)).ToList();
                foreach (int cell in ownStranded)
                {
                    Grid.CellToXY(cell, out int cx, out int cy);
                    Forward("orders_control", new JObject { ["domain"] = "area", ["action"] = "cancel", ["x1"] = cx, ["y1"] = cy, ["x2"] = cx, ["y2"] = cy, ["confirm"] = true }, args);
                }
                marked2 = Math.Max(0, marked2 - ownStranded.Count);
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
        /// <summary>Cells under or beside a live duplicant's standing cell. Digging them can drop the duplicant.</summary>
        private static List<int> DupeFloorCells(List<int> cells)
        {
            var floors = new HashSet<int>();
            foreach (var navigator in LiveNavigators())
            {
                if (navigator == null) continue;
                int cell = Grid.PosToCell(navigator);
                if (!Grid.IsValidCell(cell)) continue;
                int x = Grid.CellColumn(cell), y = Grid.CellRow(cell);
                // Floor under the duplicant and under the two cells either side: the walkway it uses.
                // Digging any of these drops a duplicant into a pit it may not climb out of.
                if (y - 1 < 0) continue;
                for (int dx = -2; dx <= 2; dx++)
                {
                    int fx = x + dx;
                    if (fx < 0 || fx >= Grid.WidthInCells) continue;
                    floors.Add(Grid.XYToCell(fx, y - 1));
                }
            }
            return cells.Where(floors.Contains).ToList();
        }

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
                if (diggable == null || !IsRevealed(Grid.PosToCell(diggable)) || AnyCanReach(navigators, diggable)) continue;
                digs++;
                if (samples.Count < 8) samples.Add("dig" + DigSafety.Describe(Grid.PosToCell(diggable)));
            }
            foreach (var constructable in UnityEngine.Object.FindObjectsByType<Constructable>(FindObjectsSortMode.None))
            {
                if (constructable == null || !IsRevealed(Grid.PosToCell(constructable)) || AnyCanReach(navigators, constructable)) continue;
                builds++;
                if (samples.Count < 8) samples.Add(constructable.GetComponent<KPrefabID>()?.PrefabTag.Name + DigSafety.Describe(Grid.PosToCell(constructable)));
            }
            return new Dictionary<string, object> { ["digs"] = digs, ["builds"] = builds, ["samples"] = samples };
        }

        private static CallToolResult Build(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            string requested = args["prefabId"]?.ToString();
            if (string.IsNullOrWhiteSpace(requested))
                return CallToolResult.Error("build needs prefabId and (x, y) or (x1, y1, x2, y2) or points=[[x,y],...]");
            var def = ResolveBuildingDef(requested, out string suggestions);
            if (def == null)
                return CallToolResult.Error("Unknown building '" + requested + "'." + suggestions);
            string prefab = def.PrefabID;

            int strideX = Math.Max(1, def.WidthInCells);
            int strideY = Math.Max(1, def.HeightInCells);
            string orient = (args["orientation"]?.ToString() ?? string.Empty).Trim().ToLowerInvariant();
            if (orient == "r90" || orient == "90" || orient == "r270" || orient == "270" || orient == "-90")
            {
                int tmp = strideX;
                strideX = strideY;
                strideY = tmp;
            }

            List<System.Tuple<int, int>> anchorPoints;
            string geomError;
            string targetDesc;
            if (args["points"] is JArray rawPoints && rawPoints.Count > 0)
            {
                var waypoints = new List<System.Tuple<int, int>>(rawPoints.Count);
                foreach (var item in rawPoints)
                {
                    if (item is JArray pair && pair.Count >= 2 && int.TryParse(pair[0]?.ToString(), out int px) && int.TryParse(pair[1]?.ToString(), out int py))
                        waypoints.Add(System.Tuple.Create(px, py));
                    else
                        return CallToolResult.Error("points must be an array of [x, y] integer pairs.");
                }
                if (!TokenizerAlignedTextMap.ExpandGridPath(waypoints, strideX, strideY, out anchorPoints, out geomError))
                    return CallToolResult.Error(geomError);
                targetDesc = "path(" + anchorPoints.Count + " anchors)";
            }
            else if (ToolUtil.GetInt(args, "x1") != null && ToolUtil.GetInt(args, "y1") != null
                && ToolUtil.GetInt(args, "x2") != null && ToolUtil.GetInt(args, "y2") != null)
            {
                int x1 = ToolUtil.GetInt(args, "x1").Value;
                int y1 = ToolUtil.GetInt(args, "y1").Value;
                int x2 = ToolUtil.GetInt(args, "x2").Value;
                int y2 = ToolUtil.GetInt(args, "y2").Value;
                if (!TokenizerAlignedTextMap.ExpandGridRect(x1, y1, x2, y2, strideX, strideY, out anchorPoints, out geomError))
                    return CallToolResult.Error(geomError);
                targetDesc = "(" + x1 + "," + y1 + ")..(" + x2 + "," + y2 + ")[" + anchorPoints.Count + "]";
            }
            else
            {
                int? x = ToolUtil.GetInt(args, "x"), y = ToolUtil.GetInt(args, "y");
                if (x == null || y == null)
                    return CallToolResult.Error("build needs prefabId and (x, y) or (x1, y1, x2, y2) or points=[[x,y],...]");
                anchorPoints = new List<System.Tuple<int, int>> { System.Tuple.Create(x.Value, y.Value) };
                targetDesc = "@(" + x.Value + "," + y.Value + ")";
            }

            string material = ExplicitMaterial(args);
            if (material == null)
            {
                string problem = MaterialProblem(def, args);
                if (problem != null) return CallToolResult.Error(problem);
            }
            var anchors = new JArray(anchorPoints.Select(pt => new JObject { ["x"] = pt.Item1, ["y"] = pt.Item2 }));
            var forward = new JObject
            {
                ["domain"] = "planning",
                ["action"] = "build_area",
                ["prefabId"] = prefab,
                ["anchors"] = anchors,
                ["priority"] = ToolUtil.GetInt(args, "priority") ?? 5,
                ["autoConnectPower"] = false,
                ["allowPartial"] = false,
                ["confirm"] = true
            };
            if (!string.IsNullOrWhiteSpace(material)) forward["material"] = material;
            // Carried into deferred retries, which run later without the thread flag set below.
            if (material != null) forward["agentAllowMaterialShortage"] = true;
            if (args["orientation"] != null) forward["orientation"] = args["orientation"].ToString();
            if (ToolUtil.GetBool(args, "force", false)) forward["allowUnsafeDig"] = true;
            forward["task"] = args["task"]?.ToString() ?? "agent_control build";
            // build_area is reserved for validated callers; agent_control validates prefab, material and dig safety itself.
            bool previous = BuildPlanningTools.AllowMaterialShortage;
            BuildPlanningTools.AllowMaterialShortage = material != null;
            CallToolResult result;
            try { result = BuildingControlTools.ControlBuildingFromVirtualFile(forward); }
            finally { BuildPlanningTools.AllowMaterialShortage = previous; }
            return Compact(result, args, "build " + prefab + " " + targetDesc + (material != null ? " material=" + material : ""));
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
    }
}
