using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;
using Jlib.Runtime;
using OniMcp.Config;
using OniMcp.Core;
using OniMcp.Server;
using OniMcp.Tools;

internal static class ProtocolMetadataRegression
{
    public static void Run()
    {
        var bridge = new JlibDispatcher();
        Invoke(bridge, "Awake");
        Invoke(new MainThreadBridge(), "Awake");
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        OniMcpOptions.Save(new OniMcpOptions { Port = port });
        var server = new McpHttpServer();
        server.StartServer();
        try
        {
            using (var client = new HttpClient { BaseAddress = new Uri(OniMcpOptions.Current.EndpointUrl),
                Timeout = TimeSpan.FromSeconds(3) })
            {
                string owner = Initialize(client, 1);
                string other = Initialize(client, 2);
                RejectBadParametersWithoutPumping(client, owner);
                var created = (CreateTaskResult)Invoke(server, "ProcessMethod",
                    new JsonRpcRequest { Id = 3, Method = "tools/call", Params = new JObject
                    { ["name"] = "test", ["task"] = new JObject() } }, owner);
                string taskId = created.Task.TaskId;
                var taskArgs = new JObject { ["taskId"] = taskId };
                int calls = OniToolRegistry.Calls;

                // Fill every gameplay admission slot without advancing Unity.
                for (int i = 0; i < McpHttpServer.MaxPendingMainThreadHttpRequests; i++)
                {
                    using (var response = Send(client, owner, new JObject
                    { ["jsonrpc"] = "2.0", ["method"] = "notifications/test_queue" }))
                        Require(response.StatusCode == HttpStatusCode.Accepted, "Could not fill gameplay queue");
                }

                var listed = Rpc(client, owner, 4, "tasks/list", new JObject());
                Require(((JArray)listed["result"]["tasks"]).Count == 1, "Pending task was not listed");
                var status = Rpc(client, owner, 5, "tasks/get", taskArgs);
                Require((string)status["result"]["status"] == "working", "Pending task status was lost");
                var result = Rpc(client, owner, 6, "tasks/result", taskArgs);
                Require(result["result"] != null && result["error"] == null, "Pending task result was inaccessible");
                Require((string)result["result"]?["_meta"]?["io.modelcontextprotocol/related-task"]?["taskId"] == taskId,
                    "Pending task result lost related-task metadata");
                Require((bool?)result["result"]?["isError"] == true, "Pending task result did not report an error state");
                Require(((JArray)Rpc(client, other, 7, "tasks/list", new JObject())["result"]["tasks"]).Count == 0,
                    "Task listing crossed sessions");
                foreach (string method in new[] { "tasks/get", "tasks/result", "tasks/cancel" })
                    Require(Rpc(client, other, 8, method, taskArgs)["error"] != null, "Foreign task accessible: " + method);
                var cancelled = Rpc(client, owner, 9, "tasks/cancel", taskArgs);
                Require((string)cancelled["result"]["status"] == "cancelled", "Queued task was not cancelled");
                Require(OniToolRegistry.Calls == calls, "Metadata request executed game work");
                for (int i = 0; i < 10; i++) Invoke(bridge, "Update");
                Require(OniToolRegistry.Calls == calls, "Cancelled task executed when Unity resumed");
                Require((string)Rpc(client, owner, 10, "tasks/get", taskArgs)["result"]["status"] == "cancelled",
                    "Queue drain overwrote cancellation");
                var cancelledResult = Rpc(client, owner, 11, "tasks/result", taskArgs);
                Require((bool?)cancelledResult["result"]?["isError"] == true,
                    "Cancelled task result did not report an error state");
                Require(((string)cancelledResult["result"]?["content"]?[0]?["text"] ?? "")
                    .IndexOf("cancelled", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Cancelled task result did not report cancellation");
                var running = (CreateTaskResult)Invoke(server, "ProcessMethod",
                    new JsonRpcRequest { Id = 30, Method = "tools/call", Params = new JObject
                    { ["name"] = "test", ["task"] = new JObject() } }, owner);
                var runningArgs = new JObject { ["taskId"] = running.Task.TaskId };
                OniToolRegistry.OnCall = (name, arguments) =>
                {
                    var response = Rpc(client, owner, 31, "tasks/cancel", runningArgs);
                    Require(((string)response["result"]["statusMessage"]).Contains("started"),
                        "In-flight cancellation claimed the tool never ran");
                };
                try { Invoke(bridge, "Update"); }
                finally { OniToolRegistry.OnCall = null; }
                Require(OniToolRegistry.Calls == calls + 1, "In-flight tool did not run exactly once");
                var finished = Rpc(client, owner, 32, "tasks/result", runningArgs);
                var finishedContent = finished["result"]?["content"] as JArray;
                Require(finishedContent != null && finishedContent.Count > 0
                    && (string)finishedContent[0]?["text"] == "ok",
                    "In-flight task result lost the tool content");
                Require((bool?)finished["result"]?["isError"] == false,
                    "In-flight task result was marked as an error");
                Require((string)finished["result"]?["_meta"]?["tool"]?["trace"] == "stub-meta",
                    "In-flight task result lost the tool metadata");
                Require((string)finished["result"]?["_meta"]?["io.modelcontextprotocol/related-task"]?["taskId"]
                    == running.Task.TaskId, "In-flight task result lost related-task metadata");
                Require((string)Rpc(client, owner, 33, "tasks/get", runningArgs)["result"]["status"] == "cancelled",
                    "Completion overwrote the cancellation request");
                DeferredToolTasks(server, bridge, client, owner);
                Console.WriteLine("PASS protocol metadata: saturated-queue reads, deferred task completion, cancellation boundaries and malformed parameters");
            }
        }
        finally
        {
            server.StopServer();
            Invoke(bridge, "OnDestroy");
        }
    }

    private static void DeferredToolTasks(McpHttpServer server, JlibDispatcher bridge, HttpClient client, string owner)
    {
        try
        {
            var deferred = new DeferredCallToolResult();
            var args = QueueDeferredTask(server, owner, deferred);
            Invoke(bridge, "Update");
            Require((string)Rpc(client, owner, 40, "tasks/get", args)["result"]["status"] == "working",
                "Deferred task completed before its callback");
            var pending = Rpc(client, owner, 41, "tasks/result", args)["result"];
            Require((bool?)pending["isError"] == true
                && ((string)pending["content"]?[0]?["text"] ?? "").Contains("not available"),
                "Deferred task exposed its unfinished envelope as a result");
            Require((string)pending["_meta"]?["io.modelcontextprotocol/related-task"]?["taskId"] == (string)args["taskId"],
                "Pending deferred task lost related-task metadata");
            CompleteDeferred(deferred, DeferredResult("async success"));
            AssertDeferredResult(client, owner, args, "completed", "async success", false);
            Require((string)Rpc(client, owner, 42, "tasks/cancel", args)["result"]["status"] == "completed",
                "Cancellation after the callback changed a completed task");

            deferred = new DeferredCallToolResult();
            deferred.Complete(DeferredResult("already complete"));
            args = QueueDeferredTask(server, owner, deferred);
            Invoke(bridge, "Update");
            AssertDeferredResult(client, owner, args, "completed", "already complete", false);

            deferred = new DeferredCallToolResult();
            args = QueueDeferredTask(server, owner, deferred);
            Invoke(bridge, "Update");
            CompleteDeferred(deferred, DeferredResult("tool failure", true));
            AssertDeferredResult(client, owner, args, "failed", "tool failure", true);

            deferred = new DeferredCallToolResult();
            args = QueueDeferredTask(server, owner, deferred);
            Invoke(bridge, "Update");
            CompleteDeferred(deferred, DeferredResult("partial"), new InvalidOperationException("callback failure"));
            AssertDeferredResult(client, owner, args, "failed", "callback failure", true);

            deferred = new DeferredCallToolResult();
            args = QueueDeferredTask(server, owner, deferred);
            Invoke(bridge, "Update");
            CompleteDeferred(deferred, null);
            Require((string)Rpc(client, owner, 43, "tasks/get", args)["result"]["status"] == "failed",
                "A deferred callback without a result completed successfully");
            Require((bool?)Rpc(client, owner, 44, "tasks/result", args)["result"]?["isError"] == true,
                "Missing deferred result did not produce a tool error");

            deferred = new DeferredCallToolResult();
            args = QueueDeferredTask(server, owner, deferred);
            int calls = OniToolRegistry.Calls;
            Require((string)Rpc(client, owner, 45, "tasks/cancel", args)["result"]["status"] == "cancelled",
                "Deferred task could not be cancelled before execution");
            Invoke(bridge, "Update");
            CompleteDeferred(deferred, DeferredResult("must not execute"));
            Require(OniToolRegistry.Calls == calls, "Cancelled deferred task executed its handler");
            Require((string)Rpc(client, owner, 46, "tasks/get", args)["result"]["status"] == "cancelled",
                "Unregistered callback resurrected a queued cancelled task");
            var cancelled = Rpc(client, owner, 47, "tasks/result", args)["result"];
            Require((bool?)cancelled["isError"] == true
                && ((string)cancelled["content"]?[0]?["text"] ?? "").Contains("cancelled"),
                "Queued cancelled task acquired an unexecuted result");

            deferred = new DeferredCallToolResult();
            args = QueueDeferredTask(server, owner, deferred);
            Invoke(bridge, "Update");
            Require((string)Rpc(client, owner, 48, "tasks/cancel", args)["result"]["status"] == "cancelled",
                "Pending deferred task could not be cancelled");
            CompleteDeferred(deferred, DeferredResult("late success"));
            AssertDeferredResult(client, owner, args, "cancelled", "late success", false);
            CompleteDeferred(deferred, DeferredResult("duplicate failure", true));
            AssertDeferredResult(client, owner, args, "cancelled", "late success", false);

            deferred = new DeferredCallToolResult();
            args = QueueDeferredTask(server, owner, deferred);
            Invoke(bridge, "Update");
            Rpc(client, owner, 49, "tasks/cancel", args);
            CompleteDeferred(deferred, DeferredResult("partial"), new InvalidOperationException("late failure"));
            AssertDeferredResult(client, owner, args, "cancelled", "late failure", true);

            RetiredDeferredTasks(server, bridge, client, owner);
        }
        finally
        {
            OniToolRegistry.ResultFactory = null;
        }
    }

    private static void RetiredDeferredTasks(McpHttpServer server, JlibDispatcher bridge, HttpClient client, string owner)
    {
        var tasks = (System.Collections.Generic.Dictionary<string, McpTaskEntry>)typeof(McpHttpServer)
            .GetField("_tasks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(server);
        var deferred = new DeferredCallToolResult();
        var args = QueueDeferredTask(server, owner, deferred);
        Invoke(bridge, "Update");
        Rpc(client, owner, 50, "tasks/cancel", args);
        var expired = tasks[(string)args["taskId"]];
        expired.LastUpdatedAt = DateTime.UtcNow.AddMilliseconds(-expired.TtlMilliseconds - 1000);
        DateTime expiredAt = expired.LastUpdatedAt;
        Require(Rpc(client, owner, 51, "tasks/get", args)["error"] != null, "Expired task was not removed");
        CompleteDeferred(deferred, DeferredResult("expired completion"));
        Require(!tasks.ContainsKey(expired.TaskId) && expired.Result == null && expired.LastUpdatedAt == expiredAt,
            "Late callback updated a task removed by TTL cleanup");

        string retiredSession = Initialize(client, 52);
        deferred = new DeferredCallToolResult();
        args = QueueDeferredTask(server, retiredSession, deferred);
        Invoke(bridge, "Update");
        var retired = tasks[(string)args["taskId"]];
        DateTime retiredAt = retired.LastUpdatedAt;
        using (var request = new HttpRequestMessage(HttpMethod.Delete, client.BaseAddress))
        {
            request.Headers.TryAddWithoutValidation("Mcp-Session-Id", retiredSession);
            request.Headers.TryAddWithoutValidation("Mcp-Protocol-Version", "2025-11-25");
            using (var response = client.SendAsync(request).GetAwaiter().GetResult())
                Require(response.StatusCode == HttpStatusCode.NoContent, "Could not retire deferred task session");
        }
        CompleteDeferred(deferred, DeferredResult("retired completion"));
        Require(!tasks.ContainsKey(retired.TaskId) && retired.Result == null && retired.LastUpdatedAt == retiredAt,
            "Late callback updated a task whose session was retired");
    }

    private static JObject QueueDeferredTask(McpHttpServer server, string owner, DeferredCallToolResult deferred)
    {
        OniToolRegistry.ResultFactory = (name, arguments) => deferred;
        var created = (CreateTaskResult)Invoke(server, "ProcessMethod", new JsonRpcRequest
        {
            Id = 60, Method = "tools/call", Params = new JObject { ["name"] = "test", ["task"] = new JObject() }
        }, owner);
        return new JObject { ["taskId"] = created.Task.TaskId };
    }

    private static CallToolResult DeferredResult(string text, bool isError = false)
    {
        var result = isError ? CallToolResult.Error(text) : CallToolResult.Text(text);
        result.Meta = new JObject { ["tool"] = new JObject { ["trace"] = "deferred-meta" } };
        return result;
    }

    private static void CompleteDeferred(DeferredCallToolResult deferred, CallToolResult result, Exception error = null)
    {
        System.Threading.Tasks.Task.Run(() => deferred.Complete(result, error)).GetAwaiter().GetResult();
    }

    private static void AssertDeferredResult(HttpClient client, string owner, JObject args,
        string status, string text, bool isError)
    {
        Require((string)Rpc(client, owner, 61, "tasks/get", args)["result"]["status"] == status,
            "Incorrect deferred task status for " + text);
        var result = Rpc(client, owner, 62, "tasks/result", args)["result"];
        Require((string)result?["content"]?[0]?["text"] == text && (bool?)result?["isError"] == isError,
            "Deferred task lost final content or error state for " + text);
        Require((string)result?["_meta"]?["tool"]?["trace"] == "deferred-meta",
            "Deferred task lost original tool metadata for " + text);
        Require((string)result?["_meta"]?["io.modelcontextprotocol/related-task"]?["taskId"] == (string)args["taskId"],
            "Deferred task lost related-task metadata for " + text);
    }

    private static void RejectBadParametersWithoutPumping(HttpClient client, string session)
    {
        int calls = OniToolRegistry.Calls;
        var invalid = new[]
        {
            new JObject { ["name"] = 42 },
            new JObject { ["name"] = "test", ["arguments"] = new JArray() },
            new JObject { ["name"] = "test", ["task"] = true },
            new JObject { ["name"] = "test", ["task"] = new JObject { ["ttl"] = 2147483648L } },
            new JObject { ["name"] = "test", ["task"] = new JObject { ["title"] = new JArray() } }
        };
        foreach (var args in invalid)
        {
            var response = Rpc(client, session, 20, "tools/call", args);
            Require((int)response["error"]["code"] == McpErrorCode.InvalidParams, "Bad tool envelope was accepted");
            Require((string)response["error"]["data"]["reasonCode"] == "invalid_params", "Missing recovery reason");
            Require((int)response["id"] == 20, "Invalid params lost request id");
        }
        foreach (string method in new[] { "tasks/get", "tasks/result", "tasks/cancel", "resources/read" })
        {
            var response = Rpc(client, session, 21, method, new JObject());
            Require((int)response["error"]["code"] == McpErrorCode.InvalidParams, "Missing selector was queued");
        }
        using (var response = Send(client, session, new JObject
        { ["jsonrpc"] = "2.0", ["id"] = 22, ["method"] = "tools/call", ["params"] = new JArray() }))
        {
            var body = JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            Require((int)body["error"]["code"] == McpErrorCode.InvalidParams && (int)body["id"] == 22,
                "Array params were reported as a parse error or lost their id");
        }
        Require(OniToolRegistry.Calls == calls, "Bad parameters executed a game handler");
    }

    private static string Initialize(HttpClient client, int id)
    {
        using (var response = Send(client, null, new JObject
        {
            ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = "initialize",
            ["params"] = new JObject { ["protocolVersion"] = "2025-11-25", ["capabilities"] = new JObject() }
        }))
        {
            response.EnsureSuccessStatusCode();
            foreach (var value in response.Headers.GetValues("Mcp-Session-Id")) return value;
            throw new InvalidOperationException("No session id");
        }
    }

    private static JObject Rpc(HttpClient client, string session, int id, string method, JObject args)
    {
        using (var response = Send(client, session, new JObject
        { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = args }))
        {
            Require(response.StatusCode == HttpStatusCode.OK, method + " blocked behind game-thread work");
            return JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        }
    }

    private static HttpResponseMessage Send(HttpClient client, string session, JObject message)
    {
        using (var request = new HttpRequestMessage(HttpMethod.Post, client.BaseAddress))
        {
            request.Headers.TryAddWithoutValidation("Accept", "application/json, text/event-stream");
            request.Headers.TryAddWithoutValidation("Mcp-Protocol-Version", "2025-11-25");
            if (session != null) request.Headers.TryAddWithoutValidation("Mcp-Session-Id", session);
            request.Content = new StringContent(message.ToString(), Encoding.UTF8, "application/json");
            return client.SendAsync(request).GetAwaiter().GetResult();
        }
    }

    private static object Invoke(object target, string name, params object[] args)
    {
        return target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
