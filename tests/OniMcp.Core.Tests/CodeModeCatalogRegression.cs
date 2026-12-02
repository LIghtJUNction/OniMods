using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Tools;

internal static class CodeModeCatalogRegression
{
    internal static void Run()
    {
        CompleteSchema();
        FiltersPrecedeExactMatch();
        CompositeModes();
        KeywordDiscovery();
        ResultBoundsAndOrdering();
        RejectMalformedOptions();
    }

    private static void CompleteSchema()
    {
        var tool = Tool("schema_probe");
        tool.Parameters = new Dictionary<string, McpToolParameter>
        {
            ["task"] = new McpToolParameter { Type = "string", Required = true },
            ["action"] = new McpToolParameter { Type = "string", Required = true,
                EnumValues = new List<string> { "wire", "inspect" } },
            ["x"] = new McpToolParameter { Type = "integer" },
            ["points"] = new McpToolParameter { Type = "array", Items = new SchemaProperty
                { Type = "array", Items = new SchemaProperty { Type = "integer" } } },
            ["speed"] = new McpToolParameter { Type = "integer",
                EnumValues = new List<string> { "1", "3" } },
            ["ratio"] = new McpToolParameter { Type = "number",
                EnumValues = new List<string> { "0.5", "1.5" } },
            ["records"] = new McpToolParameter { Type = "array", Items = new SchemaProperty
                { Type = "object", Properties = new Dictionary<string, SchemaProperty>
                    { ["id"] = new SchemaProperty { Type = "integer" } } } }
        };
        var result = Describe(new[] { tool }, new JObject { ["query"] = "SCHEMA_PROBE" });
        var schema = result["inputSchema"];
        var properties = schema["properties"];
        Require((string)schema["type"] == "object", "Missing standard object schema.");
        Require((string)properties["points"]["items"]["items"]["type"] == "integer",
            "Nested array item types were lost.");
        Require((string)properties["records"]["items"]["properties"]["id"]["type"] == "integer",
            "Object item properties were lost.");
        Require(properties["speed"]["enum"][0].Type == JTokenType.Integer
            && properties["ratio"]["enum"][0].Type == JTokenType.Float,
            "Numeric enum values became strings.");
        Require((string)result["parameters"]["points"]["items"]["items"]["type"] == "integer"
            && result["parameters"]["speed"]["values"][0].Type == JTokenType.Integer,
            "Existing parameter fields disagree with inputSchema.");
        Require((bool)result["parameters"]["action"]["required"], "Required parameter flag was lost.");
        Require(((JArray)schema["required"]).Select(value => (string)value).SequenceEqual(new[] { "action" }),
            "Required fields include task or omit action.");
        Require(properties["task"] == null && result["parameters"]["task"] == null,
            "The injected task parameter leaked into operation arguments.");
        Require(properties["x"] != null, "Code-mode coordinate parameters were removed.");
        Require(((JObject)properties["x"]).Property("enum") == null,
            "Standard schema contains invalid enum:null.");
        Require((int)result["total"] == 1 && !(bool)result["truncated"], "Exact result counts are wrong.");
    }

    private static void FiltersPrecedeExactMatch()
    {
        var tool = Tool("dangerous_action", "buildings", "execute", "dangerous");
        foreach (var filter in new[]
        {
            new JObject { ["group"] = "world" },
            new JObject { ["mode"] = "read" },
            new JObject { ["risk"] = "none" }
        })
        {
            filter["query"] = tool.Name;
            var result = Describe(new[] { tool }, filter);
            Require((int)result["total"] == 0 && ((JArray)result["operations"]).Count == 0,
                "Exact operation name bypassed a filter.");
        }
        var exact = Describe(new[] { tool }, new JObject
            { ["query"] = tool.Name, ["group"] = "BUILDINGS", ["mode"] = "EXECUTE", ["risk"] = "DANGEROUS" });
        Require((string)exact["name"] == tool.Name, "Matching case-insensitive filters rejected an exact name.");
    }

    private static void CompositeModes()
    {
        var tools = new[]
        {
            Tool("mixed", "world", " READ / EXECUTE ", "medium"),
            Tool("read_only"),
            Tool("substring", "world", "readiness"),
            Tool("writer", "world", "write", "medium")
        };
        var read = Describe(tools, new JObject { ["mode"] = "read" });
        Require(Names(read).SequenceEqual(new[] { "mixed", "read_only" }),
            "Mode filtering did not match whole capability segments.");
        Require((string)read["operations"][0]["mode"] == " READ / EXECUTE "
            && (string)read["operations"][0]["risk"] == "medium", "Mixed-mode metadata was rewritten.");
        Require(Names(Describe(tools, new JObject { ["mode"] = "execute" })).SequenceEqual(new[] { "mixed" }),
            "Mixed operation lost its execute capability.");
        Require(Names(Describe(tools, new JObject { ["mode"] = "write" })).SequenceEqual(new[] { "writer" }),
            "Unrelated mode passed the filter.");
        Require(Names(Describe(tools, new JObject { ["mode"] = "any" })).Length == tools.Length,
            "any did not preserve all operation modes.");
    }

    private static void KeywordDiscovery()
    {
        var tool = Tool("sample_operation", "ThermalEngineering");
        tool.Description = "Inspect phase transitions";
        tool.Tags = new List<string> { "heat-capacity" };
        tool.Parameters["targetElement"] = new McpToolParameter { Type = "string",
            EnumValues = new List<string> { "SuperCoolant", "Water" } };
        foreach (string query in new[] { "SAMPLE", "TRANSITIONS", "THERMAL", "CAPACITY", "TARGETELEMENT", "SUPERCOOLANT" })
            Require(Names(Describe(new[] { tool }, new JObject { ["query"] = query }))
                .SequenceEqual(new[] { tool.Name }), "Keyword was not discoverable: " + query);
        var absent = Describe(new[] { tool }, new JObject { ["query"] = "no-such-operation" });
        Require(Names(absent).Length == 0 && (int)absent["total"] == 0, "Empty match was not reported.");
    }

    private static void ResultBoundsAndOrdering()
    {
        var tools = Enumerable.Range(0, 35).Reverse().Select(index => Tool("operation_" + index.ToString("D2"))).ToList();
        tools.Add(Tool(CodeModeTools.ToolName));
        tools.Add(Tool(CodeModeTools.SearchToolName));
        var overview = Describe(tools, null);
        Require((int)overview["total"] == 35 && (int)overview["limit"] == 30
            && (bool)overview["truncated"] && Names(overview).Length == 30,
            "Default bounds or orchestration-tool exclusion changed.");
        Require(Names(overview).First() == "operation_00" && Names(overview).Last() == "operation_29",
            "Result order is not stable by operation name.");
        Require(overview["files"] is JArray && overview["events"] is JArray && overview["primitives"] is JArray,
            "Overview lost a discovery category.");
        var one = Describe(tools, new JObject { ["limit"] = 1 });
        Require((int)one["total"] == 35 && Names(one).SequenceEqual(new[] { "operation_00" })
            && (bool)one["truncated"], "Explicit limit was ignored.");
        var all = Describe(tools, new JObject { ["limit"] = 100 });
        Require(Names(all).Length == 35 && !(bool)all["truncated"], "Maximum limit lost results.");
    }

    private static void RejectMalformedOptions()
    {
        var invalid = new[]
        {
            new JObject { ["query"] = 7 },
            new JObject { ["query"] = JValue.CreateNull() },
            new JObject { ["group"] = new JArray("world") },
            new JObject { ["mode"] = "readiness" },
            new JObject { ["risk"] = "unknown" },
            new JObject { ["limit"] = 0 },
            new JObject { ["limit"] = 101 },
            new JObject { ["limit"] = 1.5 },
            new JObject { ["limit"] = "2" },
            new JObject { ["limit"] = JValue.CreateNull() },
            JObject.Parse("{\"limit\":184467440737095516160}")
        };
        foreach (var options in invalid)
        {
            var result = CodeModeCatalog.Describe(UnexpectedEnumeration(), options);
            string name = options.Properties().Single().Name;
            Require(result.IsError && result.Content[0].Text.Contains(name),
                "Malformed option was not a named tool error: " + options);
        }
    }

    private static IEnumerable<McpTool> UnexpectedEnumeration()
    {
        throw new InvalidOperationException("Invalid options must be rejected before reading the registry.");
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    private static JObject Describe(IEnumerable<McpTool> tools, JObject options)
    {
        var result = CodeModeCatalog.Describe(tools, options);
        Require(!result.IsError, "Catalog returned an unexpected error: " + result.Content[0].Text);
        return JObject.Parse(result.Content[0].Text);
    }

    private static string[] Names(JObject result)
    {
        if (result["name"] != null)
            return new[] { (string)result["name"] };
        return ((JArray)result["operations"]).Select(tool => (string)tool["name"]).ToArray();
    }

    private static McpTool Tool(string name, string group = "world", string mode = "read", string risk = "none")
    {
        return new McpTool
        {
            Name = name,
            Description = "Fixture operation",
            Group = group,
            Mode = mode,
            Risk = risk,
            Tags = new List<string>(),
            Parameters = new Dictionary<string, McpToolParameter>()
        };
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
