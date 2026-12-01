using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using OniMcp.Core;

namespace OniMcp.Tools
{
    /// <summary>
    /// MCP Tool 注册表
    /// 集中管理所有暴露给 AI 的游戏操作工具
    /// </summary>
    public static class OniToolRegistry
    {
        private static readonly Dictionary<string, McpTool> _tools = new Dictionary<string, McpTool>();
        private static readonly Dictionary<string, McpTool> _internalOperations = new Dictionary<string, McpTool>();
        private static bool _initialized;
        private static readonly OniToolRegistryCache ToolCache = new OniToolRegistryCache();
        private static List<McpToolInfo> _cachedToolInfos;

        /// <summary>
        /// 初始化所有工具
        /// </summary>
        public static void Initialize()
        {
            if (_initialized) return;

            Register(CoreToolEnglishDescriptions.Apply(ServerTools.ControlServer()));
            Register(CoreToolEnglishDescriptions.Apply(WorldEditorTools.ControlWorldEditor()));
            Register(CoreToolEnglishDescriptions.Apply(NavigationControlTools.ControlNavigation()));
            Register(CoreToolEnglishDescriptions.Apply(BuildingControlTools.ControlBuilding()));
            Register(CoreToolEnglishDescriptions.Apply(GameControlEntryTools.ControlGame()));
            Register(CoreToolEnglishDescriptions.Apply(OrdersControlEntryTools.ControlOrders()));
            Register(BenchmarkTools.Benchmark());
            Register(AgentControlTools.ControlAgent());
            Register(CodeModeTools.ControlCodeMode());
            RegisterInternal(ColonyTools.ControlColony());
            RegisterInternal(DuplicantTools.ControlDupes());
            RegisterInternal(ReadTools.ControlRead());
            RegisterInternal(SearchControlTools.ControlSearch());
            RegisterInternal(CoordinateControlTools.ControlCoordinate());
            // code_mode is the only public tool; the rest stay callable as oni.call(...) primitives.
            if (Environment.GetEnvironmentVariable("ONIMCP_LEGACY_TOOLS") != "1")
            {
                foreach (var tool in _tools.Values)
                    tool.Hidden = tool.Name != CodeModeTools.ToolName;
                ToolCache.Clear();
            }
            _cachedToolInfos = BuildToolInfos();
            _initialized = true;
        }

        private static void Register(McpTool tool)
        {
            ToolMetadata.ApplyDefaults(tool);
            _tools[tool.Name] = tool;
            ToolCache.Clear();
            _cachedToolInfos = null;
        }

        private static void RegisterInternal(McpTool operation)
        {
            ToolMetadata.ApplyDefaults(operation);
            _internalOperations[operation.Name] = operation;
        }

        internal static bool TryGetOperation(string name, out McpTool operation)
        {
            operation = null;
            if (string.IsNullOrWhiteSpace(name))
                return false;
            return TryGetTool(name, out operation) || _internalOperations.TryGetValue(name, out operation);
        }

        internal static List<McpTool> GetAllOperations()
        {
            return _tools.Values.Concat(_internalOperations.Values)
                .OrderBy(t => t.Name, StringComparer.Ordinal).ToList();
        }

        public static List<McpTool> GetTools()
        {
            return ToolCache.GetTools(_tools.Values);
        }

        public static List<McpTool> GetVisibleTools()
        {
            return ToolCache.GetVisibleTools(_tools.Values);
        }

        public static bool TryGetTool(string name, out McpTool tool)
        {
            tool = null;
            if (string.IsNullOrWhiteSpace(name))
                return false;

            return _tools.TryGetValue(name, out tool);
        }

        /// <summary>
        /// 获取公开 Tool 元信息；内部操作不进入 tools/list。
        /// </summary>
        public static List<McpToolInfo> GetToolInfos()
        {
            if (_cachedToolInfos == null)
                _cachedToolInfos = BuildToolInfos();
            return new List<McpToolInfo>(_cachedToolInfos);
        }

        private static List<McpToolInfo> BuildToolInfos()
        {
            var infos = new List<McpToolInfo>();
            foreach (var tool in GetVisibleTools())
            {
                var properties = new Dictionary<string, SchemaProperty>();
                var required = new List<string>();

                if (tool.Parameters != null)
                {
                    foreach (var param in tool.Parameters)
                    {
                        if (param.Key == ToolCallMiddleware.TaskDescriptionParameter)
                            continue;

                        if (IsCoordinateParameter(param.Key) && !IsCoordinateTool(tool.Name)
                            && !CameraCoordinatePolicy.ExposesParameter(tool.Name, param.Key))
                            continue;

                        properties[param.Key] = BuildSchemaProperty(param.Value);
                        if (param.Value.Required)
                            required.Add(param.Key);
                    }
                }

                properties[ToolCallMiddleware.TaskDescriptionParameter] = new SchemaProperty
                {
                    Type = "string",
                    Description = "Required for every tool call: briefly describe what you are doing so it can be shown near the player's mouse in-game."
                };
                required.Add(ToolCallMiddleware.TaskDescriptionParameter);

                infos.Add(new McpToolInfo
                {
                    Name = tool.Name,
                    Description = ToolMetadata.FormatDescription(tool),
                    Execution = new ToolExecution { TaskSupport = "optional" },
                    InputSchema = new InputSchema
                    {
                        Properties = properties,
                        Required = required.Count > 0 ? required : null
                    }
                });
            }
            return infos;
        }

        internal static SchemaProperty BuildSchemaProperty(McpToolParameter parameter)
        {
            if (parameter == null)
                return null;

            var property = new SchemaProperty
            {
                Type = parameter.Type,
                Description = parameter.Description,
                Enum = parameter.SchemaEnumValues,
                Items = CopySchemaProperty(parameter.Items)
            };
            if (property.Items == null
                && string.Equals(property.Type, "array", StringComparison.Ordinal))
            {
                // JSON Schema clients reject array parameters without items.
                // Legacy and internal parameters may omit the precise item type;
                // keep the advertised schema valid with the common string form.
                property.Items = new SchemaProperty { Type = "string" };
            }
            return property;
        }

        private static SchemaProperty CopySchemaProperty(SchemaProperty source)
        {
            if (source == null)
                return null;
            return new SchemaProperty
            {
                Type = source.Type,
                Description = source.Description,
                Enum = source.Enum == null ? null : new List<object>(source.Enum),
                Items = CopySchemaProperty(source.Items),
                Properties = source.Properties == null
                    ? null
                    : source.Properties.ToDictionary(
                        pair => pair.Key,
                        pair => CopySchemaProperty(pair.Value))
            };
        }

        public static int GetDefaultToolInfoCount()
        {
            return _cachedToolInfos?.Count ?? _tools.Values.Count(tool => !tool.Hidden);
        }

        /// <summary>
        /// 调用指定 Tool
        /// </summary>
        public static CallToolResult CallTool(string name, JObject arguments)
        {
            return CallToolCore(name, arguments, false);
        }

        internal static CallToolResult CallToolFromWorldEditor(string name, JObject arguments, bool allowValidatedCoordinates)
        {
            if (string.IsNullOrWhiteSpace(name))
                return CallToolResult.Error("Operation name is required.");
            if (_tools.ContainsKey(name))
                return CallToolCore(name, arguments, allowValidatedCoordinates);
            if (!_internalOperations.TryGetValue(name, out var operation))
                return CallToolResult.Error($"Operation not found: {name}");
            return CallOperationCore(operation, arguments, allowValidatedCoordinates);
        }

        private static CallToolResult CallOperationCore(McpTool operation, JObject arguments, bool allowValidatedCoordinates)
        {
            var notifications = ToolCallMiddleware.DrainNotifications();
            try
            {
                if (!ToolCallMiddleware.TryGetTaskDescription(arguments, out var taskDescription))
                    return ToolCallMiddleware.MissingTaskDescription(operation.Name, notifications);
                ToolCallMiddleware.PresentTaskDescription(taskDescription);
                if (!allowValidatedCoordinates && operation.Name != "coordinate_control" && ContainsCoordinateArguments(arguments))
                    return ToolCallMiddleware.Inject(CallToolResult.Error("Raw coordinate arguments require a validated world-editor semantic command."), notifications);
                return ToolCallMiddleware.Inject(operation.Handler(arguments ?? new JObject()), notifications);
            }
            catch (Exception ex)
            {
                return ToolCallMiddleware.Inject(CallToolResult.Error($"Internal operation error: {ex.Message}"), notifications);
            }
        }

        internal static bool HasCoordinateArguments(JToken token)
        {
            return ContainsCoordinateArguments(token);
        }

        private static CallToolResult CallToolCore(string name, JObject arguments, bool allowValidatedCoordinates)
        {
            var middlewareNotifications = ToolCallMiddleware.DrainNotifications();
            if (string.IsNullOrWhiteSpace(name))
                return ToolCallMiddleware.Inject(CallToolResult.Error("Tool name is required."), middlewareNotifications);
            if (!_tools.TryGetValue(name, out var tool))
                return ToolCallMiddleware.Inject(CallToolResult.Error($"Tool not found: {name}"), middlewareNotifications);

            try
            {
                if (!ToolCallMiddleware.TryGetTaskDescription(arguments, out var taskDescription))
                    return ToolCallMiddleware.MissingTaskDescription(tool.Name, middlewareNotifications);

                ToolCallMiddleware.PresentTaskDescription(taskDescription);

                if (!allowValidatedCoordinates && !IsCoordinateTool(tool.Name) && ContainsCoordinateArguments(arguments)
                    && !CameraCoordinatePolicy.AllowsArguments(tool.Name, arguments))
                {
                    return ToolCallMiddleware.Inject(CallToolResult.Error("Coordinate arguments require a supported navigation_control camera action or a validated world_editor operation; use semantic query/target/areaId for gameplay tools."), middlewareNotifications);
                }

                return ToolCallMiddleware.Inject(tool.Handler(arguments ?? new JObject()), middlewareNotifications);
            }
            catch (Exception ex)
            {
                return ToolCallMiddleware.Inject(CallToolResult.Error($"Tool execution error: {ex.Message}"), middlewareNotifications);
            }
        }

        internal static bool IsCoordinateTool(string name)
        {
            return string.Equals(name, "coordinate_control", StringComparison.Ordinal)
                || string.Equals(name, "world_editor", StringComparison.Ordinal)
                || string.Equals(name, "agent_control", StringComparison.Ordinal);
        }

        internal static bool IsCoordinateParameter(string name)
        {
            switch (name)
            {
                case "x":
                case "y":
                case "x1":
                case "y1":
                case "x2":
                case "y2":
                case "dx":
                case "dy":
                case "cell":
                case "cells":
                case "points":
                case "anchors":
                    return true;
                default:
                    return false;
            }
        }

        private static bool ContainsCoordinateArguments(JToken token)
        {
            if (token == null)
                return false;

            if (token.Type == JTokenType.Object)
            {
                foreach (var property in ((JObject)token).Properties())
                {
                    if (IsCoordinateParameter(property.Name) || ContainsCoordinateArguments(property.Value))
                        return true;
                }
            }
            else if (token.Type == JTokenType.Array)
            {
                foreach (var item in (JArray)token)
                {
                    if (ContainsCoordinateArguments(item))
                        return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Tool 定义
    /// </summary>
    public class McpTool
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public string Group { get; set; }
        public string Mode { get; set; }
        public string Risk { get; set; }
        public bool Hidden { get; set; }
        public List<string> Tags { get; set; }
        public Dictionary<string, McpToolParameter> Parameters { get; set; }
        public Func<JObject, CallToolResult> Handler { get; set; }
    }

    public class McpToolParameter
    {
        public string Type { get; set; }
        public string Description { get; set; }
        public bool Required { get; set; }
        public SchemaProperty Items { get; set; }
        public List<string> EnumValues { get; set; }

        public List<object> SchemaEnumValues
        {
            get
            {
                if (EnumValues == null)
                    return null;

                var values = new List<object>();
                foreach (var value in EnumValues)
                {
                    if (Type == "integer")
                    {
                        int intValue;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue))
                        {
                            values.Add(intValue);
                            continue;
                        }
                    }
                    else if (Type == "number")
                    {
                        double numberValue;
                        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out numberValue))
                        {
                            values.Add(numberValue);
                            continue;
                        }
                    }

                    values.Add(value);
                }

                return values;
            }
        }
    }

    internal static class ToolMetadata
    {
        public static void ApplyDefaults(McpTool tool)
        {
            if (string.IsNullOrEmpty(tool.Group))
                tool.Group = InferGroup(tool.Name);
            if (string.IsNullOrEmpty(tool.Mode))
                tool.Mode = InferMode(tool.Name);
            if (string.IsNullOrEmpty(tool.Risk))
                tool.Risk = InferRisk(tool.Name);
            if (tool.Parameters == null)
                tool.Parameters = new Dictionary<string, McpToolParameter>();
            if (tool.Tags == null)
                tool.Tags = new List<string>();
        }

        public static string FormatDescription(McpTool tool)
        {
            return $"[{tool.Group}/{tool.Mode}/{tool.Risk}] {tool.Description}";
        }

        private static string InferGroup(string name)
        {
            name = (name ?? "").ToLowerInvariant();

            if (name.StartsWith("tools_")) return "tools";
            if (name.StartsWith("server_") || name.StartsWith("logs_") || name.StartsWith("mcp_") || name.Contains("mcp")) return "server";
            if (name.StartsWith("database_")) return "database";
            if (name.StartsWith("research_")) return "research";
            if (name.StartsWith("ui_")) return "ui";
            if (name.StartsWith("map_")) return "map";
            if (name.StartsWith("sandbox_") || name.StartsWith("debug_")) return "sandbox";
            if (name.StartsWith("rocket") || name.StartsWith("launch_") || name.StartsWith("assignment_group_") || name.Contains("spacecraft")) return "rockets";
            if (name.StartsWith("space_") || name.StartsWith("starmap_") || name.StartsWith("temporal_") || name.StartsWith("warp_")) return "space";
            if (name.StartsWith("story_") || name.StartsWith("lore_") || name.StartsWith("printerceptor") || name.StartsWith("remote_work_") || name.StartsWith("artifact_")) return "story";
            if (name.StartsWith("diet_")) return "diet";
            if (name.StartsWith("game_") || name.Contains("speed") || name.Contains("pause")) return "game";
            if (name.StartsWith("camera_")) return "camera";
            if (name.StartsWith("dupe") || name.StartsWith("assignable") || name.StartsWith("minion_") || name.StartsWith("bionic_") || name.Contains("duplicant")) return "dupes";
            if (name.StartsWith("schedule_")) return "schedules";
            if (name.StartsWith("resources_") || name.StartsWith("storage_") || name.StartsWith("receptacle") || name.Contains("inventory") || name.Contains("food") || name.Contains("resources")) return "resources";
            if (name.StartsWith("filters_")) return "filters";
            if (name.StartsWith("automation_") || name.StartsWith("automatable_") || name.StartsWith("logic_") || name.StartsWith("critter_sensor") || name.StartsWith("comet_detector") || name.StartsWith("cluster_location_sensor")) return "automation";
            if (name.StartsWith("side_") || name.StartsWith("state_") || name.StartsWith("direction_") || name.StartsWith("few_option_") || name.StartsWith("capacity_") || name.StartsWith("checkbox_") || name.StartsWith("time_range_") || name.StartsWith("activation_") || name.StartsWith("progress_") || name.StartsWith("user_menu_") || name.StartsWith("maintenance_") || name.StartsWith("related_") || name.StartsWith("n_toggle")) return "controls";
            if (name.StartsWith("building") || name.StartsWith("buildings_") || name.StartsWith("doors_") || name.StartsWith("access_control_") || name.StartsWith("lights_") || name.StartsWith("pixel_") || name.StartsWith("geo_") || name.StartsWith("dispenser") || name.StartsWith("suit_locker") || name.StartsWith("telepad") || name.Contains("building")) return "buildings";
            if (name.StartsWith("production_") || name.StartsWith("configurable_consumer") || name.StartsWith("mutant_seed")) return "production";
            if (name.StartsWith("orders_") || name.StartsWith("priorities_") || name.StartsWith("conduits_") || name.StartsWith("plants_uproot") || name.Contains("dig") || name.Contains("sweep") || name.Contains("deconstruct")) return "orders";
            if (name.StartsWith("critters_") || name.StartsWith("incubator") || name.StartsWith("creature_lure")) return "ranching";
            if (name.StartsWith("farming_")) return "farming";
            if (name.StartsWith("medical_") || name.StartsWith("doctor_")) return "medical";
            if (name.StartsWith("power_")) return "power";
            if (name.StartsWith("rooms_")) return "rooms";
            if (name.StartsWith("world_") || name.StartsWith("area_") || name.StartsWith("layout_") || name.StartsWith("thermal_") || name.Contains("cell")) return "world";
            if (name.StartsWith("notification") || name.StartsWith("colony_") || name.Contains("colony") || name.Contains("alerts")) return "colony";
            return "misc";
        }

        private static string InferMode(string name)
        {
            if (name.Contains("set_") || name.Contains("rename") || name.Contains("assign") || name.Contains("deconstruct") || name.Contains("sweep") || name.Contains("dig"))
                return "write";
            if (name.Contains("pause") || name.Contains("resume") || name.Contains("speed") || name.Contains("screenshot") || name.Contains("focus"))
                return "execute";
            return "read";
        }

        private static string InferRisk(string name)
        {
            if (name.Contains("deconstruct") || name.Contains("dig"))
                return "dangerous";
            if (name.Contains("rename") || name.Contains("assign") || name.Contains("set_") || name.Contains("sweep") || name.Contains("launch") || name.Contains("cancel"))
                return "medium";
            if (name.Contains("pause") || name.Contains("resume") || name.Contains("speed") || name.Contains("focus") || name.Contains("screenshot"))
                return "low";
            return "none";
        }
    }
}
