using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Tools;
using UnityEngine;

namespace OniMcp.Server
{
    /// <summary>
    /// MCP Streamable HTTP 服务器实现
    /// 基于 System.Net.HttpListener（.NET Framework 内置）
    /// </summary>
    public partial class McpHttpServer : MonoBehaviour
{
        private object ProcessMethod(JsonRpcRequest request, string sessionId = null)
        {
            using (PushSessionContext(sessionId))
            {
                var parameterError = ValidateMethodParameters(request);
                if (parameterError != null)
                    return parameterError;
                switch (request.Method)
                {
                    case "notifications/initialized":
                        return null;

                    case "tools/list":
                        return ListTools(sessionId);

                    case "tools/call":
                        var callParams = request.Params?.ToObject<CallToolParams>();
                        if (callParams == null || string.IsNullOrEmpty(callParams.Name))
                            return CallToolResult.Error("Missing tool name");
                        if (callParams.Task != null)
                            return CreateToolTask(callParams, sessionId);
                        return OniToolRegistry.CallTool(callParams.Name, callParams.Arguments);

                    case "resources/list":
                        return new ListResourcesResult { Resources = OniResourceRegistry.GetResourceInfos() };

                    case "resources/templates/list":
                        return new ListResourceTemplatesResult { ResourceTemplates = OniResourceRegistry.GetResourceTemplateInfos() };

                    case "resources/read":
                        return HandleReadResource(request);

                    case "tasks/list":
                        return HandleListTasks();

                    case "tasks/get":
                        return HandleGetTask(request);

                    case "tasks/result":
                        return HandleGetTaskResult(request);

                    case "tasks/cancel":
                        return HandleCancelTask(request);

                    default:
                        return JsonRpcResponse.MakeError(request.Id, McpErrorCode.MethodNotFound, $"Unknown method: {request.Method}");
                }
            }
        }

        private const string JuneProtocolVersion = "2025-06-18";
        private const string CurrentProtocolVersion = "2025-11-25";

        private const int LegacyResourceNotFoundErrorCode = -32002;

        private static readonly string[] SupportedProtocolVersions = { CurrentProtocolVersion, JuneProtocolVersion };

        private static bool IsSupportedProtocolVersion(string protocolVersion)
        {
            return SupportedProtocolVersions.Any(version => string.Equals(version, protocolVersion, StringComparison.Ordinal));
        }

        private static JsonRpcResponse UnsupportedProtocolVersion(object id, string requestedVersion)
        {
            return JsonRpcResponse.MakeError(id, -32022,
                $"Unsupported protocol version: {requestedVersion}", new JObject
                {
                    ["requested"] = requestedVersion,
                    ["supported"] = new JArray(SupportedProtocolVersions)
                });
        }

        private bool SessionSupportsTasks(string sessionId)
        {
            lock (_sessionLock)
            {
                return sessionId != null && _sessions.TryGetValue(sessionId, out var session)
                    && session.ProtocolVersion == CurrentProtocolVersion;
            }
        }

        private ListToolsResult ListTools(string sessionId)
        {
            return new ListToolsResult
            {
                Tools = SessionSupportsTasks(sessionId) ? _toolManifest : _toolManifest
                    .Select(tool => new McpToolInfo
                    {
                        Name = tool.Name,
                        Description = tool.Description,
                        InputSchema = tool.InputSchema
                    }).ToList()
            };
        }

        private object HandleInitialize(InitializeParams @params, string sessionId, string negotiatedVersion)
        {
            if (!string.IsNullOrEmpty(sessionId))
            {
                lock (_sessionLock)
                {
                    McpSession session;
                    if (_sessions.TryGetValue(sessionId, out session))
                    {
                        session.ClientInfo = @params?.ClientInfo;
                        session.Capabilities = @params?.Capabilities;
                    }
                }
            }

            return new InitializeResult
            {
                ProtocolVersion = negotiatedVersion,
                Capabilities = new ServerCapabilities
                {
                    Tools = new ToolsCapability { ListChanged = false },
                    Resources = new ResourcesCapability { Subscribe = false, ListChanged = false },
                    Tasks = negotiatedVersion == CurrentProtocolVersion ? new TasksCapability
                    {
                        Requests = new JObject
                        {
                            ["tools"] = new JObject
                            {
                                ["call"] = new JObject()
                            }
                        }
                    } : null,
                    Experimental = new JObject
                    {
                        ["streamableHttpSse"] = new JObject(),
                        ["serverInitiatedRequests"] = new JObject
                        {
                            ["transport"] = "sse",
                            ["methods"] = new JArray("sampling/createMessage", "notifications/message")
                        }
                    }
                },
                ServerInfo = new Implementation
                {
                    Name = "OniMcp",
                    Version = ServerVersion
                }
            };
        }

        private object HandleReadResource(JsonRpcRequest request)
        {
            var @params = request.Params?.ToObject<ReadResourceParams>();
            if (@params == null || string.IsNullOrEmpty(@params.Uri))
                return JsonRpcResponse.MakeError(request.Id, McpErrorCode.InvalidParams, "Missing resource uri");

            var result = OniResourceRegistry.ReadResource(@params.Uri);
            if (result == null)
                return JsonRpcResponse.MakeError(request.Id, LegacyResourceNotFoundErrorCode,
                    $"Resource not found: {@params.Uri}");

            return result;
        }

        private object HandleListTasks()
        {
            lock (_taskLock)
            {
                CleanupExpiredTasks();
                return new ListTasksResult
                {
                    Tasks = _tasks.Values
                        .Where(task => string.Equals(task.SessionId, CurrentSessionId, StringComparison.Ordinal))
                        .OrderByDescending(task => task.CreatedAt)
                        .Select(task => task.ToInfo())
                        .ToList()
                };
            }
        }

        private object HandleGetTask(JsonRpcRequest request)
        {
            lock (_taskLock)
            {
                JsonRpcResponse error;
                var task = FindTask(request, out error);
                return error != null ? (object)error : task.ToInfo();
            }
        }

        private object HandleGetTaskResult(JsonRpcRequest request)
        {
            lock (_taskLock)
            {
                JsonRpcResponse error;
                var task = FindTask(request, out error);
                if (error != null)
                    return error;

                // MCP tasks/result returns the underlying request result verbatim
                // (a CallToolResult for tools/call), plus related-task metadata.
                var result = task.Result as CallToolResult;
                if (result == null)
                {
                    if (!string.IsNullOrEmpty(task.Error))
                        result = CallToolResult.Error(task.Error);
                    else if (string.Equals(task.Status, "cancelled", StringComparison.Ordinal))
                        result = CallToolResult.Error("Task was cancelled before the tool produced a result.");
                    else
                        result = CallToolResult.Error("Task result is not available yet; poll tasks/get until the task reaches a terminal status.");
                }
                MergeRelatedTaskMeta(result, task.TaskId);
                return result;
            }
        }

        private object HandleCancelTask(JsonRpcRequest request)
        {
            lock (_taskLock)
            {
                JsonRpcResponse error;
                var task = FindTask(request, out error);
                if (error != null)
                    return error;

                if (task.Status != "completed" && task.Status != "failed" && task.Status != "cancelled")
                {
                    task.CancelRequested = true;
                    task.Status = "cancelled";
                    task.StatusMessage = task.ExecutionStarted
                        ? "Cancellation requested after tool started; inspect game state before retrying"
                        : "Task cancelled before execution";
                    task.LastUpdatedAt = System.DateTime.UtcNow;
                }
                return task.ToInfo();
            }
        }

        private McpTaskEntry FindTask(JsonRpcRequest request, out JsonRpcResponse error)
        {
            error = null;
            var @params = request.Params?.ToObject<TaskIdParams>();
            if (@params == null || string.IsNullOrEmpty(@params.TaskId))
            {
                error = JsonRpcResponse.MakeError(request.Id, McpErrorCode.InvalidParams, "Missing taskId");
                return null;
            }

            lock (_taskLock)
            {
                CleanupExpiredTasks();
                McpTaskEntry task;
                if (!_tasks.TryGetValue(@params.TaskId, out task)
                    || !string.Equals(task.SessionId, CurrentSessionId, StringComparison.Ordinal))
                {
                    error = JsonRpcResponse.MakeError(request.Id, McpErrorCode.InvalidParams, $"Task not found: {@params.TaskId}");
                    return null;
                }
                return task;
            }
        }

        private CreateTaskResult CreateToolTask(CallToolParams callParams, string sessionId)
        {
            var task = new McpTaskEntry
            {
                TaskId = Guid.NewGuid().ToString("N"),
                SessionId = sessionId,
                Status = "working",
                StatusMessage = string.IsNullOrEmpty(callParams.Task.Title) ? $"Calling tool {callParams.Name}" : callParams.Task.Title,
                CreatedAt = System.DateTime.UtcNow,
                LastUpdatedAt = System.DateTime.UtcNow,
                Method = "tools/call",
                Target = callParams.Name,
                Metadata = callParams.Task.Metadata,
                TtlMilliseconds = NormalizeTaskTtl(callParams.Task.Ttl)
            };

            lock (_sessionLock)
            {
                if (!_running || !_sessions.ContainsKey(sessionId))
                    throw new InvalidOperationException("Session not found or terminated");
                lock (_taskLock)
                {
                    CleanupExpiredTasks();
                    _tasks[task.TaskId] = task;
                }
            }

            ExecuteToolTask(task.TaskId, callParams.Name, callParams.Arguments, sessionId);
            lock (_taskLock)
                return new CreateTaskResult { Task = task.ToInfo(), Meta = RelatedTaskMeta(task.TaskId) };
        }

        private void ExecuteToolTask(string taskId, string toolName, JObject arguments, string sessionId)
        {
            int contextGeneration = GameContextLifecycle.CaptureGeneration();
            MainThreadBridge.EnqueueDeferred(new System.Action(() =>
            {
                if (!_running || !IsSessionActive(sessionId))
                    return;
                McpTaskEntry task;
                lock (_taskLock)
                {
                    if (!_tasks.TryGetValue(taskId, out task) || task.CancelRequested)
                        return;
                    task.ExecutionStarted = true;
                    task.Status = "working";
                    task.StatusMessage = $"Calling tool {toolName}";
                    task.LastUpdatedAt = System.DateTime.UtcNow;
                }

                try
                {
                    string contextError = GameContextLifecycle.RejectionReason(contextGeneration);
                    if (contextError != null)
                    {
                        lock (_taskLock)
                        {
                            if (!task.CancelRequested)
                            {
                                task.Status = "failed";
                                task.StatusMessage = "Game context changed; retry tool call";
                                task.Error = contextError + " (retryable)";
                                task.LastUpdatedAt = System.DateTime.UtcNow;
                            }
                        }
                        return;
                    }

                    CallToolResult result;
                    using (PushSessionContext(sessionId))
                    {
                        result = OniToolRegistry.CallTool(toolName, arguments);
                    }
                    var deferred = result as IDeferredMcpResponse;
                    if (deferred != null)
                    {
                        deferred.RegisterCompletion((value, error) =>
                        {
                            var completed = value as CallToolResult;
                            if (error == null && completed == null)
                                error = new InvalidOperationException("Deferred tool completed without a CallToolResult.");
                            CompleteToolTask(task, completed, error);
                        });
                    }
                    else
                    {
                        CompleteToolTask(task, result, null);
                    }
                }
                catch (Exception ex)
                {
                    CompleteToolTask(task, null, ex);
                }
            }));
        }

        private void CompleteToolTask(McpTaskEntry task, CallToolResult result, Exception error)
        {
            // Follow the session -> task lock order used by creation and session cleanup.
            lock (_sessionLock)
            {
                if (!_running || !_sessions.ContainsKey(task.SessionId))
                    return;
                lock (_taskLock)
                {
                    McpTaskEntry registered;
                    if (!_tasks.TryGetValue(task.TaskId, out registered) || !ReferenceEquals(registered, task)
                        || task.Status == "completed" || task.Status == "failed" || task.Result != null)
                        return;

                    if (error != null)
                    {
                        var failure = CallToolResult.Error(error.Message);
                        failure.Meta = result?.Meta;
                        result = failure;
                    }
                    // Store the callback's final result, not the mutable deferred envelope.
                    task.Result = result;
                    task.Error = error != null ? error.Message
                        : result != null && result.IsError ? ExtractToolText(result) : null;
                    if (task.CancelRequested)
                    {
                        task.Status = "cancelled";
                        task.StatusMessage = error != null
                            ? "Cancellation requested after tool started; tool ended with an error"
                            : "Cancellation requested after tool started; inspect the returned result and game state";
                    }
                    else if (error != null || (result != null && result.IsError))
                    {
                        task.Status = "failed";
                        task.StatusMessage = error != null ? "Task failed" : "Tool returned an error";
                    }
                    else
                    {
                        task.Status = "completed";
                        task.StatusMessage = "Task completed";
                    }
                    task.LastUpdatedAt = System.DateTime.UtcNow;
                }
            }
            try
            {
                EnqueueResourceListChangedNotification();
                EnqueueResourceUpdatedNotification("oni://tasks/" + task.TaskId);
                EnqueueResourceUpdatedNotification("oni://reports/" + task.TaskId);
            }
            catch { }
        }

        private static string ExtractToolText(CallToolResult result)
        {
            if (result == null || result.Content == null)
                return "";
            return string.Join("\n", result.Content.Where(content => content != null).Select(content => content.Text ?? "").ToArray());
        }

        private void CleanupExpiredTasks()
        {
            var expired = _tasks.Values
                .Where(task => task.LastUpdatedAt.AddMilliseconds(task.TtlMilliseconds) < System.DateTime.UtcNow && (task.Status == "completed" || task.Status == "failed" || task.Status == "cancelled"))
                .Select(task => task.TaskId)
                .ToList();
            foreach (var taskId in expired)
                _tasks.Remove(taskId);
        }

        private static int NormalizeTaskTtl(int? ttl)
        {
            if (!ttl.HasValue)
                return TaskTtlMilliseconds;
            return Math.Max(TaskPollIntervalMilliseconds, Math.Min(ttl.Value, TaskTtlMilliseconds));
        }

        private static void MergeRelatedTaskMeta(CallToolResult result, string taskId)
        {
            var meta = result.Meta ?? new JObject();
            meta["io.modelcontextprotocol/related-task"] = new JObject
            {
                ["taskId"] = taskId
            };
            result.Meta = meta;
        }

        private static JObject RelatedTaskMeta(string taskId)
        {
            return new JObject
            {
                ["io.modelcontextprotocol/related-task"] = new JObject
                {
                    ["taskId"] = taskId
                }
            };
        }
}
}
