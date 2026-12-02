// Only game/configuration boundaries are stubbed. Every Server implementation and
// protocol type is compiled from production source, including HttpListener transport.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using OniMcp.Core;

namespace UnityEngine
{
    public class Object
    {
        public static T FindFirstObjectByType<T>() where T : Object { return null; }
    }

    public sealed class GameObject : Object
    {
        public GameObject(string name) { }
        public T AddComponent<T>() where T : MonoBehaviour, new() { return new T(); }
    }

    public static class Debug
    {
        public static void LogError(object message) { }
    }

    public class MonoBehaviour : Object
    {
        protected GameObject gameObject { get; } = new GameObject("host-test");
        protected static void Destroy(object value) { }
        protected static void DontDestroyOnLoad(object value) { }
    }
}

public sealed class Game
{
    public static Game Instance { get; set; }
    public bool Loading { get; set; }
    public bool IsLoading() { return Loading; }
}

public static class Grid
{
    public static int CellCount { get; set; } = 1;
}

namespace OniMcp.Support
{
    public static class OniMcpLog
    {
        public static void Debug(string message) { }
        public static void Warning(string message) { }
        public static void Error(string message) { System.Console.Error.WriteLine(message); }
    }
}

namespace OniMcp.Config
{
    public sealed class OniMcpOptions
    {
        public static OniMcpOptions Current { get; private set; } = new OniMcpOptions();
        public static void Save(OniMcpOptions options) { Current = options; }
        public int SecurityMigrationVersion { get; set; }
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; }
        public bool AuthEnabled { get; set; }
        public string AuthToken { get; set; }
        public bool GlobalAutoDisinfectDisabled { get; set; }
        // Protocol tests select text encoding explicitly; most exercise JSON mode.
        public string ToolTextFormat { get; set; } = "json";
        public bool ScreenshotCleanupEnabled { get; set; }
        public int ScreenshotRetentionMinutes { get; set; }
        public int ScreenshotMaxFiles { get; set; }
        public string EndpointUrl => "http://" + Host + ":" + Port + "/mcp/";
        public IEnumerable<string> ListenPrefixes => new[] { "http://" + Host + ":" + Port + "/" };
    }
}

namespace OniMcp.Tools
{
    public static class GameRestartCoordinator { public static void EnsureIntentConsumerStarted() { } }
    public static class CameraTools { public static void CleanupTemporaryScreenshots() { } }
    public static class WorldEditorTools
    {
        public static string ReadFileDirectly(string path) => "test";
        public static object BuildBrowserListing(string path, string endpoint, string version) => new JObject();
    }
    public static class WorldEditor
    {
        public static string LatestScreenshotPath() => null;
        public static string ScreenshotPathForFile(string file) => null;
    }
    public sealed class McpTool
    {
        public string Name { get; set; }
        public Func<JObject, CallToolResult> Handler { get; set; }
    }
    public static class ToolCallMiddleware
    {
        public const string TaskDescriptionParameter = "task";
        public static int Presentations;

        public static bool TryGetTaskDescription(JObject arguments, out string description)
        {
            var token = arguments?[TaskDescriptionParameter];
            description = token?.Type == JTokenType.String ? token.Value<string>()?.Trim() : null;
            return !string.IsNullOrWhiteSpace(description);
        }

        public static void PresentTaskDescription(string description)
        {
            Presentations++;
        }

        public static CallToolResult MissingTaskDescription(string toolName,
            List<Dictionary<string, object>> notifications)
        {
            return CallToolResult.Error("task is required: describe what you are doing before every tool call.");
        }
    }
    public static class OniToolRegistry
    {
        public static int Calls;
        public static Action<string, JObject> OnCall;
        public static int MiddlewareCalls;
        public static string LastName;
        public static JObject LastArguments;
        public static Func<string, JObject, CallToolResult> ResultFactory;
        public static List<McpToolInfo> GetToolInfos()
        {
            return new[] { "server_control", "world_editor", "navigation_control", "building_control", "game_control", "orders_control", "benchmark" }
                .Select(name => new McpToolInfo
                {
                    Name = name,
                    InputSchema = new InputSchema(),
                    Execution = new ToolExecution { TaskSupport = "optional" }
                }).ToList();
        }

        public static CallToolResult CallTool(string name, JObject arguments)
        {
            MiddlewareCalls++;
            string taskDescription;
            if (ToolCallMiddleware.TryGetTaskDescription(arguments, out taskDescription))
                ToolCallMiddleware.PresentTaskDescription(taskDescription);
            Calls++;
            LastName = name;
            LastArguments = arguments;
            OnCall?.Invoke(name, arguments);
            if (ResultFactory != null)
                return ResultFactory(name, arguments);
            var result = CallToolResult.Text("ok");
            result.Meta = new JObject
            {
                ["tool"] = new JObject { ["trace"] = "stub-meta" }
            };
            return result;
        }
    }
    public static class OniResourceRegistry
    {
        public static int ResourceReads;
        public static int CatalogReads;

        public static List<McpResourceInfo> GetResourceInfos() => new List<McpResourceInfo>
        {
            new McpResourceInfo { Uri = "oni://test", Name = "test", MimeType = "text/plain" },
            new McpResourceInfo { Uri = "oni://tools/manifest", Name = "server_control", MimeType = "application/json" },
            new McpResourceInfo { Uri = "oni://mcp/sessions", Name = "server_control", MimeType = "application/json" },
            new McpResourceInfo { Uri = "oni://测试", Name = "unicode-test", MimeType = "text/plain" },
            new McpResourceInfo { Uri = "oni://world/coordinate-screenshot", Name = "navigation_control", MimeType = "application/json" }
        };

        public static List<McpResourceTemplateInfo> GetResourceTemplateInfos() => new List<McpResourceTemplateInfo>
        {
            new McpResourceTemplateInfo
            {
                UriTemplate = "oni://template/{id}/data",
                Name = "template-test",
                MimeType = "application/json"
            },
            new McpResourceTemplateInfo
            {
                UriTemplate = "oni://world/coordinate-screenshot{?filename}",
                Name = "navigation_control",
                MimeType = "application/json"
            }
        };

        public static ReadResourceResult ReadResource(string uri)
        {
            if (uri != null && (uri.StartsWith("oni://tools/manifest", StringComparison.Ordinal)
                || uri == "oni://mcp/sessions"))
            {
                CatalogReads++;
                return new ReadResourceResult
                {
                    Contents = new List<TextResourceContent>
                    {
                        new TextResourceContent { Uri = uri, MimeType = "application/json", Text = "{\"catalog\":true}" }
                    }
                };
            }

            if (uri == "oni://world/coordinate-screenshot")
            {
                ResourceReads++;
                return new ReadResourceResult
                {
                    Contents = new List<TextResourceContent>
                    {
                        new TextResourceContent
                        {
                            Uri = uri,
                            MimeType = "application/json",
                            Text = "{\"queued\":true,\"sideEffect\":true}"
                        }
                    }
                };
            }

            if (uri == "oni://test" || uri == "oni://测试")
            {
                return new ReadResourceResult
                {
                    Contents = new List<TextResourceContent>
                    {
                        new TextResourceContent { Uri = uri, MimeType = "text/plain", Text = "test" }
                    }
                };
            }

            const string templatePrefix = "oni://template/";
            const string templateSuffix = "/data";
            if (uri != null && uri.StartsWith(templatePrefix) && uri.EndsWith(templateSuffix))
            {
                string id = uri.Substring(templatePrefix.Length,
                    uri.Length - templatePrefix.Length - templateSuffix.Length);
                if (id.Length > 0)
                {
                    return new ReadResourceResult
                    {
                        Contents = new List<TextResourceContent>
                        {
                            new TextResourceContent
                            {
                                Uri = uri,
                                MimeType = "application/json",
                                Text = "{\"id\":\"" + id + "\",\"templateTest\":true}"
                            }
                        }
                    };
                }
            }

            return null;
        }
    }
}
