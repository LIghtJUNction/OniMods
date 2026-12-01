using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniMcp.Tools
{
    public static partial class BuildPlanningTools
    {
        private static Dictionary<string, object> TryAutoConnectPower(
            BuildingDef def,
            int anchorX,
            int anchorY,
            Orientation orientation,
            JObject args,
            HashSet<int> plannedSupportCells,
            AutoDigContext autoDigContext)
        {
            bool enabled = def != null
                && def.RequiresPowerInput
                && ToolUtil.GetBool(args, "autoConnectPower", true);
            if (!enabled)
            {
                return new Dictionary<string, object>
                {
                    ["enabled"] = false,
                    ["reason"] = def == null || !def.RequiresPowerInput ? "building_has_no_power_input" : "disabled_by_argument"
                };
            }

            int worldId = ToolUtil.ResolveWorldId(args);
            int inputCell = PowerInputCell(def, anchorX, anchorY, orientation);
            if (!Grid.IsValidCell(inputCell) || !ToolUtil.CellMatchesWorld(inputCell, worldId))
            {
                return new Dictionary<string, object>
                {
                    ["enabled"] = true,
                    ["status"] = "no_valid_power_input_cell",
                    ["planned"] = 0,
                    ["failed"] = 0
                };
            }

            int sourceCell;
            int radius = ToolUtil.GetInt(args, "maxAutoConnectRadius") ?? 80;
            if (!TryFindNearestWireOrPowerOutput(inputCell, worldId, radius, out sourceCell))
            {
                return new Dictionary<string, object>
                {
                    ["enabled"] = true,
                    ["status"] = "no_connected_power_source",
                    ["input"] = CellCoordDictionary(inputCell),
                    ["planned"] = 0,
                    ["failed"] = 0,
                    ["next"] = "Connect a power producer/output first, provide fromQuery/fromX/fromY for a powered source, or pass autoConnectPower=false."
                };
            }

            int maxCells = Math.Max(1, Math.Min(ToolUtil.GetInt(args, "maxCells") ?? 200, 500));
            var path = new List<CellCoord>();
            string pathError;
            if (!AddManhattanSegment(path, CellCoordFromCell(sourceCell), CellCoordFromCell(inputCell), maxCells, out pathError))
            {
                return new Dictionary<string, object>
                {
                    ["enabled"] = true,
                    ["status"] = "path_too_large",
                    ["input"] = CellCoordDictionary(inputCell),
                    ["source"] = CellCoordDictionary(sourceCell),
                    ["error"] = pathError,
                    ["pathCells"] = path.Count,
                    ["maxCells"] = maxCells,
                    ["planned"] = 0,
                    ["failed"] = 0
                };
            }

            foreach (var step in path)
            {
                int stepCell = Grid.XYToCell(step.x, step.y);
                if (Grid.IsValidCell(stepCell) && IsNaturalDiggableSolidCell(stepCell, worldId))
                {
                    return new Dictionary<string, object>
                    {
                        ["enabled"] = true,
                        ["status"] = "path_blocked_by_natural_solid",
                        ["input"] = CellCoordDictionary(inputCell),
                        ["source"] = CellCoordDictionary(sourceCell),
                        ["blockedAt"] = new { x = step.x, y = step.y },
                        ["pathCells"] = path.Count,
                        ["planned"] = 0,
                        ["failed"] = 0,
                        ["next"] = "Automatic power wiring never digs. Route the wire yourself through open cells (agent_control action=wire points=[...])."
                    };
                }
            }

            var wireArgs = new JObject
            {
                ["autoDigObstructions"] = false,
                ["prefabId"] = "Wire",
                ["material"] = args["wireMaterial"] ?? args["material"] ?? new JValue("auto"),
                ["autoConnectPower"] = false,
                ["confirm"] = true,
                ["dryRun"] = IsDryRun(args),
                ["worldId"] = worldId,
                ["maxCells"] = maxCells,
                ["points"] = new JArray(path.Select(p => new JArray(p.x, p.y)))
            };

            var connectResult = AutoConnectUtility().Handler(wireArgs);
            var connectPayload = ParseToolJsonPayload(connectResult);
            if (connectPayload == null)
            {
                return new Dictionary<string, object>
                {
                    ["enabled"] = true,
                    ["status"] = "connect_result_unparseable",
                    ["dryRun"] = IsDryRun(args),
                    ["input"] = CellCoordDictionary(inputCell),
                    ["source"] = CellCoordDictionary(sourceCell),
                    ["pathCells"] = path.Count,
                    ["planned"] = 0,
                    ["failed"] = 1,
                    ["path"] = path.Select(p => new { x = p.x, y = p.y }).ToList(),
                    ["error"] = connectResult.Content.FirstOrDefault()?.Text
                };
            }

            int planned = GetInt(connectPayload, "planned");
            int reused = GetInt(connectPayload, "reusedExisting");
            int autoDigQueued = GetInt(connectPayload, "autoMarkedObstructions");
            int failed = Math.Max(GetInt(connectPayload, "failed"), connectResult.IsError ? 1 : 0);
            return new Dictionary<string, object>
            {
                ["enabled"] = true,
                ["status"] = failed > 0
                    ? (planned > 0 || reused > 0 || autoDigQueued > 0 ? "partially_connected" : "connection_failed")
                    : "connected_or_planned",
                ["dryRun"] = IsDryRun(args),
                ["input"] = CellCoordDictionary(inputCell),
                ["source"] = CellCoordDictionary(sourceCell),
                ["pathMode"] = "continuous_manhattan_path",
                ["pathCells"] = path.Count,
                ["planned"] = planned,
                ["reused"] = reused,
                ["failed"] = failed,
                ["autoDigQueued"] = autoDigQueued,
                ["path"] = path.Select(p => new { x = p.x, y = p.y }).ToList(),
                ["segments"] = BuildPathSegments(path),
                ["connectResult"] = connectPayload
            };
        }

        private static Dictionary<string, object> CellCoordDictionary(int cell)
        {
            return new Dictionary<string, object>
            {
                ["cell"] = cell,
                ["x"] = Grid.IsValidCell(cell) ? Grid.CellColumn(cell) : -1,
                ["y"] = Grid.IsValidCell(cell) ? Grid.CellRow(cell) : -1
            };
        }

        private static IEnumerable<CellCoord> LineCells(int x1, int y1, int x2, int y2, HashSet<string> seen)
        {
            int dx = Math.Sign(x2 - x1);
            int dy = Math.Sign(y2 - y1);
            int x = x1;
            int y = y1;
            while (true)
            {
                string key = x + "," + y;
                if (seen.Add(key))
                    yield return new CellCoord(x, y);
                if (x == x2 && y == y2)
                    yield break;
                if (x != x2)
                    x += dx;
                else if (y != y2)
                    y += dy;
            }
        }

        private static IEnumerable<CellCoord> StraightLineCells(int x1, int y1, int x2, int y2)
        {
            var seen = new HashSet<string>();
            foreach (var cell in LineCells(x1, y1, x2, y2, seen))
                yield return cell;
        }

        private static bool TryDirection(string direction, out int dx, out int dy)
        {
            dx = 0;
            dy = 0;
            switch ((direction ?? "").Trim().ToLowerInvariant())
            {
                case "right":
                case "east":
                case "e":
                    dx = 1;
                    return true;
                case "left":
                case "west":
                case "w":
                    dx = -1;
                    return true;
                case "up":
                case "north":
                case "n":
                    dy = 1;
                    return true;
                case "down":
                case "south":
                case "s":
                    dy = -1;
                    return true;
                default:
                    return false;
            }
        }

    }
}
