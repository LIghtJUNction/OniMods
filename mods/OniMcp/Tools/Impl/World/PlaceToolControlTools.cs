using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Support;

namespace OniMcp.Tools
{
    /// <summary>
    /// Controls the game's PlaceTool when it is armed (for example after a rocket
    /// scout/pioneer module starts deploying a lander). The vanilla flow requires
    /// a player mouse click on the target asteroid surface; this exposes the same
    /// placement step (PlaceTool.OnDragTool with a validated cell) to MCP callers.
    /// </summary>
    public static class PlaceToolControlTools
    {
        private static readonly FieldInfo SourceField =
            typeof(PlaceTool).GetField("source", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo ActiveField =
            typeof(PlaceTool).GetField("active", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo CallbackField =
            typeof(PlaceTool).GetField("onPlacedCallback", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo OnDragToolMethod =
            typeof(PlaceTool).GetMethod("OnDragTool", BindingFlags.Instance | BindingFlags.NonPublic);

        public static McpTool ControlPlaceTool()
        {
            return new McpTool
            {
                Name = "place_tool_control",
                Group = "world",
                Mode = "execute",
                Risk = "medium",
                Tags = new List<string> { "place", "placement", "lander", "rover", "scout", "pioneer", "rocket", "放置", "着陆器", "侦察舱", "先锋舱" },
                Description = "放置工具控制（火箭侦察舱/先锋舱着陆器等进入待放置状态时使用）：action=status 查看当前待放置对象与指定格子校验；action=place 在指定格子完成放置（需 confirm=true）；action=cancel 取消当前放置（需 confirm=true）。",
                Parameters = new Dictionary<string, McpToolParameter>
                {
                    ["action"] = new McpToolParameter { Type = "string", Description = "status、place 或 cancel", Required = true, EnumValues = new List<string> { "status", "place", "cancel" } },
                    ["x"] = new McpToolParameter { Type = "integer", Description = "目标格子 X（place 必填；status 时可选用于校验）", Required = false },
                    ["y"] = new McpToolParameter { Type = "integer", Description = "目标格子 Y（place 必填；status 时可选用于校验）", Required = false },
                    ["worldId"] = new McpToolParameter { Type = "integer", Description = "目标世界 ID；默认使用待放置对象的 restrictWorldId，其次当前激活世界", Required = false },
                    ["confirm"] = new McpToolParameter { Type = "boolean", Description = "action=place 或 cancel 必须为 true", Required = false }
                },
                Handler = args => Handle(args)
            };
        }

        private static CallToolResult Handle(JObject args)
        {
            string action = (args["action"]?.ToString() ?? "status").Trim().ToLowerInvariant();
            var tool = PlaceTool.Instance;
            if (tool == null)
                return CallToolResult.Error("PlaceTool.Instance is not available");

            var source = SourceField?.GetValue(tool) as Placeable;
            bool active = ActiveField != null && ActiveField.GetValue(tool) is bool b && b;

            if (action == "status")
            {
                var result = new Dictionary<string, object>
                {
                    ["active"] = active,
                    ["hasSource"] = source != null,
                    ["hasCallback"] = CallbackField?.GetValue(tool) != null
                };
                if (source != null)
                {
                    var kpid = source.GetComponent<KPrefabID>();
                    result["prefabId"] = kpid != null ? kpid.PrefabTag.Name : source.name;
                    result["name"] = ToolUtil.CleanName(source.GetProperName());
                    result["restrictWorldId"] = source.restrictWorldId;

                    int? x = ToolUtil.GetInt(args, "x");
                    int? y = ToolUtil.GetInt(args, "y");
                    if (x.HasValue && y.HasValue)
                    {
                        int probeWorldId = ResolveWorldId(args, source);
                        if (probeWorldId >= 0 && ClusterManager.Instance.activeWorldId != probeWorldId)
                            ClusterManager.Instance.SetActiveWorld(probeWorldId);
                        int probeCell = Grid.XYToCell(x.Value, y.Value);
                        string probeReason = null;
                        bool probeValid = false;
                        if (Grid.IsValidCell(probeCell))
                            probeValid = source.IsValidPlaceLocation(probeCell, out probeReason);
                        result["probeWorldId"] = probeWorldId;
                        result["probeCell"] = probeCell;
                        result["probeValid"] = probeValid;
                        result["probeReason"] = probeReason;
                    }
                }
                return CallToolResult.Text(JsonConvert.SerializeObject(result, Formatting.None));
            }

            if (!ToolUtil.GetBool(args, "confirm", false))
                return CallToolResult.Error("confirm=true is required");

            if (action == "cancel")
            {
                try { tool.DeactivateTool(); }
                catch (Exception ex) { return CallToolResult.Error("DeactivateTool failed: " + ex.Message); }
                return CallToolResult.Text(JsonConvert.SerializeObject(new Dictionary<string, object>
                {
                    ["action"] = "cancel",
                    ["deactivated"] = true
                }, Formatting.None));
            }

            if (action != "place")
                return CallToolResult.Error("action must be status, place, or cancel");

            if (!active || source == null)
                return CallToolResult.Error("PlaceTool is not armed; start the deploy action first (e.g. rocket flight_utility empty)");

            int? px = ToolUtil.GetInt(args, "x");
            int? py = ToolUtil.GetInt(args, "y");
            if (!px.HasValue || !py.HasValue)
                return CallToolResult.Error("x and y are required for action=place");

            int placeWorldId = ResolveWorldId(args, source);
            if (placeWorldId >= 0 && ClusterManager.Instance.activeWorldId != placeWorldId)
                ClusterManager.Instance.SetActiveWorld(placeWorldId);

            int targetCell = Grid.XYToCell(px.Value, py.Value);
            if (!Grid.IsValidCell(targetCell))
                return CallToolResult.Error("Target cell is invalid");

            string failReason;
            bool canPlace = source.IsValidPlaceLocation(targetCell, out failReason);
            if (!canPlace)
                return CallToolResult.Error("Target cell is not a valid placement location: " + (failReason ?? "unknown reason"));

            if (OnDragToolMethod == null)
                return CallToolResult.Error("PlaceTool.OnDragTool not found via reflection");

            try
            {
                OnDragToolMethod.Invoke(tool, new object[] { targetCell, 0 });
            }
            catch (Exception ex)
            {
                return CallToolResult.Error("Placement failed: " + (ex.InnerException != null ? ex.InnerException.Message : ex.Message));
            }

            return CallToolResult.Text(JsonConvert.SerializeObject(new Dictionary<string, object>
            {
                ["action"] = "place",
                ["placed"] = true,
                ["x"] = px.Value,
                ["y"] = py.Value,
                ["worldId"] = placeWorldId,
                ["cell"] = targetCell,
                ["toolStillActive"] = ActiveField != null && ActiveField.GetValue(tool) is bool still && still
            }, Formatting.None));
        }

        private static int ResolveWorldId(JObject args, Placeable source)
        {
            int? requested = ToolUtil.GetInt(args, "worldId");
            if (requested.HasValue)
                return requested.Value;
            if (source != null && source.restrictWorldId >= 0)
                return source.restrictWorldId;
            return ClusterManager.Instance != null ? ClusterManager.Instance.activeWorldId : -1;
        }
    }
}
