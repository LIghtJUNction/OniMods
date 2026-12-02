using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Support;

namespace OniMcp.Tools
{
    internal static class CodeModeCatalog
    {
        private const int DefaultLimit = 30;
        private const int MaximumLimit = 100;

        private static readonly string[] VirtualFiles =
        {
            "/active/colony/status.oni", "/active/colony/current.oni",
            "/active/dupes/index.oni", "/active/map/viewport.md", "/active/map/cell_{x}_{y}.md"
        };

        private static readonly string[] EventTypes =
        {
            "game_loaded", "cycle_start", "day_start", "night_start",
            "red_alert_on", "red_alert_off", "dupe_arrived", "dupe_died",
            "dupe_suffocating", "dupe_low_health", "dupe_starving",
            "building_complete", "research_complete", "notification"
        };

        private static readonly string[] Primitives =
        {
            "read", "ls", "grep", "search", "edit", "pause", "resume", "time",
            "waitFor", "waitEvent", "until", "sleep", "dashboard", "map", "ports",
            "dig", "build", "wire", "mop", "sweep", "harvest", "cancel",
            "deconstruct", "enable", "priority", "research", "moveDupe",
            "pod.list", "pod.claim", "element", "calc.*", "events.seq/since", "tools", "call"
        };

        internal static McpTool CreateSearchTool()
        {
            return new McpTool
            {
                Name = CodeModeTools.SearchToolName,
                Group = "code",
                Mode = "read",
                Risk = "none",
                Tags = new List<string> { "search", "discover", "catalog", "events", "files" },
                Description = "Discover virtual world files, awaitable game events, oni.* primitives, and operation schemas. Read-only. Exact operation names return complete inputSchema; filters and limit apply to operations.",
                Parameters = new Dictionary<string, McpToolParameter>
                {
                    ["query"] = new McpToolParameter { Type = "string", Description = "Optional operation name or keyword. Matches names, descriptions, groups, tags, parameter names, and enum values. Omit for overview." },
                    ["group"] = new McpToolParameter { Type = "string", Description = "Exact operation group filter; any or empty includes all groups." },
                    ["mode"] = new McpToolParameter { Type = "string", Description = "Declared capability filter. read also matches mixed read/execute operations, which may mutate game state.", EnumValues = new List<string> { "read", "write", "execute", "any" } },
                    ["risk"] = new McpToolParameter { Type = "string", Description = "Exact declared risk filter.", EnumValues = new List<string> { "none", "low", "medium", "dangerous", "any" } },
                    ["limit"] = new McpToolParameter { Type = "integer", Description = "Maximum matching operations to return, 1..100 (default 30). total and truncated describe the operation results." }
                },
                Handler = args => Describe(OniToolRegistry.GetAllOperations(), args)
            };
        }

        internal static CallToolResult Describe(IEnumerable<McpTool> operations, JObject arguments)
        {
            SearchOptions options;
            string error;
            if (!TryReadOptions(arguments, out options, out error))
                return CallToolResult.Error("search: " + error);

            var filtered = (operations ?? Enumerable.Empty<McpTool>())
                .Where(tool => tool != null && !string.IsNullOrWhiteSpace(tool.Name)
                    && tool.Name != CodeModeTools.ToolName && tool.Name != CodeModeTools.SearchToolName)
                .Where(tool => MatchesFilter(tool.Group, options.Group)
                    && MatchesMode(tool.Mode, options.Mode) && MatchesFilter(tool.Risk, options.Risk))
                .OrderBy(tool => tool.Name, StringComparer.Ordinal)
                .ToList();
            McpTool exact = options.Query.Length == 0 ? null : filtered.FirstOrDefault(tool =>
                string.Equals(tool.Name, options.Query, StringComparison.OrdinalIgnoreCase));
            if (exact != null)
            {
                var schema = FormatSchema(exact);
                AddResultCounts(schema, 1, options.Limit);
                return JsonResult(schema);
            }

            var matches = filtered.Where(tool => MatchesQuery(tool, options.Query)).ToList();
            var response = new JObject
            {
                ["query"] = options.Query,
                ["files"] = new JArray(VirtualFiles.Where(value => Contains(value, options.Query))),
                ["events"] = new JArray(EventTypes.Where(value => Contains(value, options.Query))),
                ["primitives"] = new JArray(Primitives.Where(value => Contains(value, options.Query))),
                ["operations"] = new JArray(matches.Take(options.Limit).Select(tool => new JObject
                {
                    ["name"] = tool.Name,
                    ["group"] = tool.Group,
                    ["mode"] = tool.Mode,
                    ["risk"] = tool.Risk,
                    ["description"] = options.Query.Length == 0 ? null : tool.Description
                }))
            };
            AddResultCounts(response, matches.Count, options.Limit);
            return JsonResult(response);
        }

        private static JObject FormatSchema(McpTool tool)
        {
            var properties = new Dictionary<string, SchemaProperty>();
            var required = new List<string>();
            var parameters = new JObject();
            var serializer = JsonSerializer.Create(McpJsonUtil.Settings);
            foreach (var entry in (tool.Parameters ?? new Dictionary<string, McpToolParameter>())
                .OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (entry.Key == ToolCallMiddleware.TaskDescriptionParameter)
                    continue;
                var schema = OniToolRegistry.BuildSchemaProperty(entry.Value);
                properties[entry.Key] = schema;
                if (entry.Value.Required)
                    required.Add(entry.Key);
                var parameter = new JObject
                {
                    ["type"] = schema.Type,
                    ["required"] = entry.Value.Required,
                    ["description"] = schema.Description,
                    ["values"] = schema.Enum == null ? JValue.CreateNull() : JToken.FromObject(schema.Enum, serializer)
                };
                if (schema.Items != null)
                    parameter["items"] = JToken.FromObject(schema.Items, serializer);
                if (schema.Properties != null)
                    parameter["properties"] = JToken.FromObject(schema.Properties, serializer);
                parameters[entry.Key] = parameter;
            }
            return new JObject
            {
                ["name"] = tool.Name,
                ["group"] = tool.Group,
                ["mode"] = tool.Mode,
                ["risk"] = tool.Risk,
                ["description"] = tool.Description,
                ["parameters"] = parameters,
                ["inputSchema"] = JToken.FromObject(new InputSchema
                {
                    Properties = properties,
                    Required = required
                }, serializer)
            };
        }

        private static void AddResultCounts(JObject response, int total, int limit)
        {
            response["total"] = total;
            response["limit"] = limit;
            response["truncated"] = total > limit;
        }

        private static CallToolResult JsonResult(JObject result)
        {
            return CallToolResult.Text(JsonConvert.SerializeObject(result, McpJsonUtil.Settings));
        }

        private static bool MatchesQuery(McpTool tool, string query)
        {
            if (Contains(tool.Name, query) || Contains(tool.Description, query) || Contains(tool.Group, query))
                return true;
            if (tool.Tags != null && tool.Tags.Any(tag => Contains(tag, query)))
                return true;
            return tool.Parameters != null && tool.Parameters.Any(parameter =>
                parameter.Key != ToolCallMiddleware.TaskDescriptionParameter
                && (Contains(parameter.Key, query) || (parameter.Value.EnumValues != null
                    && parameter.Value.EnumValues.Any(value => Contains(value, query)))));
        }

        private static bool Contains(string value, string query)
        {
            return query.Length == 0 || (!string.IsNullOrEmpty(value)
                && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool MatchesFilter(string value, string filter)
        {
            return filter.Length == 0 || string.Equals(filter, "any", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, filter, StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesMode(string value, string filter)
        {
            return MatchesFilter(value, filter) || (value != null && value.Split('/')
                .Any(mode => string.Equals(mode.Trim(), filter, StringComparison.OrdinalIgnoreCase)));
        }

        private static bool TryReadOptions(JObject arguments, out SearchOptions options, out string error)
        {
            options = new SearchOptions();
            arguments = arguments ?? new JObject();
            if (!TryReadString(arguments, "query", out options.Query, out error)
                || !TryReadString(arguments, "group", out options.Group, out error)
                || !TryReadString(arguments, "mode", out options.Mode, out error)
                || !TryReadString(arguments, "risk", out options.Risk, out error))
                return false;
            if (!IsAllowed(options.Mode, "read", "write", "execute", "any"))
            {
                error = "mode must be read, write, execute, or any.";
                return false;
            }
            if (!IsAllowed(options.Risk, "none", "low", "medium", "dangerous", "any"))
            {
                error = "risk must be none, low, medium, dangerous, or any.";
                return false;
            }
            JToken token;
            if (arguments.TryGetValue("limit", out token))
            {
                long value;
                if (token.Type != JTokenType.Integer
                    || !long.TryParse(token.ToString(Formatting.None), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out value)
                    || value < 1 || value > MaximumLimit)
                {
                    error = "limit must be an integer between 1 and 100.";
                    return false;
                }
                options.Limit = (int)value;
            }
            return true;
        }

        private static bool TryReadString(JObject arguments, string name, out string value, out string error)
        {
            value = string.Empty;
            error = null;
            JToken token;
            if (!arguments.TryGetValue(name, out token))
                return true;
            if (token.Type != JTokenType.String)
            {
                error = name + " must be a string.";
                return false;
            }
            value = ((string)token).Trim();
            return true;
        }

        private static bool IsAllowed(string value, params string[] allowed)
        {
            return value.Length == 0 || allowed.Any(candidate =>
                string.Equals(candidate, value, StringComparison.OrdinalIgnoreCase));
        }

        private sealed class SearchOptions
        {
            internal string Query;
            internal string Group;
            internal string Mode;
            internal string Risk;
            internal int Limit = DefaultLimit;
        }
    }
}
