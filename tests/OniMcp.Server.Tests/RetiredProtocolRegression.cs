using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Jlib.Runtime;
using OniMcp.Config;
using OniMcp.Core;
using OniMcp.Server;
using OniMcp.Tools;

internal static class RetiredProtocolRegression
{
    private const string Current = "2025-11-25";
    private const string June = "2025-06-18";
    private const string Retired = "2026-07-28";

    internal static void Run()
    {
        RunScenario(VerifyDiscovery);
        RunScenario(VerifyHeaders);
        RunScenario(VerifyProtocol);
        RunScenario(VerifyResources);
        RunScenario(VerifyJuneCompatibility);
    }

    private static void RunScenario(Action<HttpClient, JlibDispatcher, McpHttpServer> verify)
    {
        var bridge = new JlibDispatcher();
        Invoke(bridge, "Awake");
        Invoke(new MainThreadBridge(), "Awake");
        var previousOptions = OniMcpOptions.Current;
        var server = new McpHttpServer();
        try
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            OniMcpOptions.Save(new OniMcpOptions { Port = port });
            server.StartServer();
            using (var client = new HttpClient(new HttpClientHandler { UseProxy = false })
            {
                BaseAddress = new Uri(OniMcpOptions.Current.EndpointUrl),
                Timeout = TimeSpan.FromSeconds(10)
            })
            {
                verify(client, bridge, server);
            }
        }
        finally
        {
            server.StopServer();
            OniMcpOptions.Save(previousOptions);
            Invoke(bridge, "OnDestroy");
        }

        Console.WriteLine("PASS: " + verify.Method.Name + " supported protocol and retired-wire regressions");
    }

    private static void VerifyDiscovery(HttpClient client, JlibDispatcher bridge, McpHttpServer server)
    {
        AssertRetired(client, bridge, server, "server/discover",
            Rpc("server/discover", 1001, ModernMeta()), Retired, null);
        AssertRetired(client, bridge, server, "tools/list",
            Rpc("tools/list", 1002, ModernMeta()), Retired, null);

        string session = Initialize(client, bridge, server);
        using (var response = Post(client, bridge, Rpc("tools/list", 1003, new JObject()),
            Current, session))
        {
            Require(response.StatusCode == HttpStatusCode.OK, "Current tools/list HTTP status changed");
            JToken tools = Json(response)["result"]?["tools"];
            Require(tools is JArray && ((JArray)tools).Count > 0,
                "Current tools/list unexpectedly returned no public tools");
            Require(((JArray)tools).Any(t => (string)t["name"] == "benchmark"),
                "Current public benchmark tool disappeared");
        }

        using (var response = Post(client, bridge,
            Rpc("server/discover", 1004, ModernMeta()), Current, session))
        {
            Require(response.StatusCode == HttpStatusCode.BadRequest
                || response.StatusCode == HttpStatusCode.OK,
                "Retired discovery produced unexpected transport status");
            JObject result = Json(response);
            Require(result["result"] == null,
                "Removed 2026 discovery endpoint returned a success payload");
            int code = (int)result["error"]["code"];
            Require(code == McpErrorCode.MethodNotFound || code == -32022,
                "Retired discovery was not rejected by current protocol");
        }
    }

    private static void VerifyHeaders(HttpClient client, JlibDispatcher bridge, McpHttpServer server)
    {
        var modernHeaders = new Dictionary<string, string>
        {
            ["Mcp-Method"] = "tools/call",
            ["Mcp-Name"] = "benchmark",
            ["Mcp-Param-task"] = "run old call"
        };
        AssertRetired(client, bridge, server, "tools/call",
            Rpc("tools/call", 2001, new JObject
            {
                ["name"] = "benchmark",
                ["arguments"] = new JObject { ["task"] = "no retired dispatch" }
            }), Retired, modernHeaders);

        var encodedHeaders = new Dictionary<string, string>
        {
            ["Mcp-Method"] = "resources/read",
            ["Mcp-Name"] = "=?base64?" + Convert.ToBase64String(Encoding.UTF8.GetBytes("oni://测试")) + "?="
        };
        AssertRetired(client, bridge, server, "resources/read",
            Rpc("resources/read", 2002, new JObject { ["uri"] = "oni://测试" }),
            Retired, encodedHeaders);

        AssertRetired(client, bridge, server, "tools/list",
            Rpc("tools/list", 2003, ModernMeta()), null, null);

        using (var response = Post(client, bridge,
            Rpc("initialize", 2004, new JObject { ["protocolVersion"] = Current }),
            Current, "client-forged-session"))
        {
            Require(response.StatusCode == HttpStatusCode.NotFound,
                "Legacy initialize accepted a client-chosen session");
            Require((int)Json(response)["error"]["code"] == McpErrorCode.InvalidRequest,
                "Forged legacy session used wrong error code");
            Require(server.GetSessionSummaries().Count == 0,
                "Forged legacy session allocated state");
        }

        using (var response = Post(client, bridge,
            Rpc("initialize", 2005, new JObject { ["protocolVersion"] = Current }),
            Current, null, new Dictionary<string, string> { ["Origin"] = "https://example.invalid" }))
        {
            Require(response.StatusCode == HttpStatusCode.Forbidden,
                "Foreign CORS origin bypassed origin validation");
            Require(server.GetSessionSummaries().Count == 0,
                "Rejected CORS origin allocated a session");
        }

        Initialize(client, bridge, server);
    }

    private static void VerifyProtocol(HttpClient client, JlibDispatcher bridge, McpHttpServer server)
    {
        foreach (string invalidVersion in new[] { Retired, "2027-01-01" })
            AssertRetired(client, bridge, server, "initialize", "{broken json",
                invalidVersion, null);

        using (var response = Post(client, bridge, "{broken json", Current, null))
        {
            Require(response.StatusCode == HttpStatusCode.OK,
                "Legacy JSON parse error changed transport status");
            Require((int)Json(response)["error"]["code"] == McpErrorCode.ParseError,
                "Malformed legacy JSON did not use ParseError");
        }

        const string batch = "[{\"jsonrpc\":\"2.0\",\"method\":\"tools/list\",\"id\":1},"
            + "{\"jsonrpc\":\"2.0\",\"method\":\"ping\",\"id\":2}]";
        using (var response = Post(client, bridge, batch, Current, null))
        {
            Require(response.StatusCode == HttpStatusCode.BadRequest,
                "Legacy JSON-RPC batch was accepted");
            Require((int)Json(response)["error"]["code"] == McpErrorCode.InvalidRequest,
                "Legacy batch did not use InvalidRequest");
        }

        using (var response = Post(client, bridge,
            "{\"jsonrpc\":\"2.0\",\"method\":\"tools/list\",\"id\":true}", Current, null))
        {
            Require(response.StatusCode == HttpStatusCode.OK,
                "Invalid legacy request-id transport status changed");
            Require((int)Json(response)["error"]["code"] == McpErrorCode.InvalidRequest,
                "Invalid request-id was not rejected");
        }

        using (var response = Post(client, bridge, Rpc("tools/list", 3001, new JObject()),
            Current, null))
        {
            Require(response.StatusCode == HttpStatusCode.BadRequest,
                "Unauthenticated legacy tools/list bypassed session admission");
            Require((int)Json(response)["error"]["code"] == McpErrorCode.InvalidRequest,
                "Missing session did not use InvalidRequest");
        }

        string session = Initialize(client, bridge, server);
        int calls = OniToolRegistry.Calls;
        using (var response = Post(client, bridge,
            Rpc("tools/call", 3002, new JObject
            {
                ["name"] = "benchmark",
                ["arguments"] = new JObject { ["task"] = "current protocol dispatch" }
            }), Current, session))
        {
            Require(response.StatusCode == HttpStatusCode.OK,
                "Supported protocol could not dispatch a tool call");
            Require(Json(response)["result"] != null, "Current tool response was not JSON-RPC success");
        }
        Require(OniToolRegistry.Calls == calls + 1 && OniToolRegistry.LastName == "benchmark",
            "Supported protocol did not dispatch exactly one tool call");
    }

    private static void VerifyResources(HttpClient client, JlibDispatcher bridge, McpHttpServer server)
    {
        foreach (string uri in new[]
        {
            "oni://tools/read/map_marker_list",
            "oni://mcp/sessions",
            "oni://game/saves",
            "oni://world/coordinate-screenshot"
        })
        {
            AssertRetired(client, bridge, server, "resources/read",
                Rpc("resources/read", 4001, new JObject { ["uri"] = uri }),
                Retired, new Dictionary<string, string>
                {
                    ["Mcp-Method"] = "resources/read",
                    ["Mcp-Name"] = uri
                });
        }

        AssertRetired(client, bridge, server, "resources/list",
            Rpc("resources/list", 4002, ModernMeta()), null, null);
        AssertRetired(client, bridge, server, "resources/templates/list",
            Rpc("resources/templates/list", 4003, ModernMeta()), null, null);

        string session = Initialize(client, bridge, server);
        using (var response = Post(client, bridge,
            Rpc("resources/read", 4004, new JObject { ["uri"] = "oni://test" }),
            Current, session))
        {
            Require(response.StatusCode == HttpStatusCode.OK,
                "Current read-only resource failed");
            JToken contents = Json(response)["result"]?["contents"];
            Require(contents is JArray && ((JArray)contents).Count == 1,
                "Current resource contents were lost");
            Require((string)contents[0]["uri"] == "oni://test"
                && (string)contents[0]["text"] == "test",
                "Current resource identity/content was corrupted");
        }

        using (var response = Post(client, bridge,
            Rpc("resources/read", 4005, new JObject { ["uri"] = "oni://not-found" }),
            Current, session))
        {
            Require(response.StatusCode == HttpStatusCode.OK,
                "Not-found resource changed JSON-RPC application status");
            Require((int)Json(response)["error"]["code"] == -32002,
                "Not-found resource was not reported as missing");
        }
    }

    private static void VerifyJuneCompatibility(HttpClient client, JlibDispatcher bridge, McpHttpServer server)
    {
        string juneSession = Initialize(client, bridge, server, June, June, sendHeader: false);
        string novemberSession = Initialize(client, bridge, server, Retired, Current, sendHeader: false);
        Require(juneSession != novemberSession, "Version negotiation reused a session");

        foreach (var session in new[] { (Id: juneSession, Version: June), (Id: novemberSession, Version: Current) })
        {
            using (var response = Post(client, bridge, Rpc("tools/list", 6001, new JObject()),
                session.Version, session.Id))
            {
                var benchmark = ((JArray)Json(response)["result"]["tools"])
                    .Single(tool => (string)tool["name"] == "benchmark");
                Require((string)benchmark["execution"]?["taskSupport"] ==
                    (session.Version == Current ? "optional" : null),
                    "Tool execution capability leaked across sessions");
            }
        }

        using (var mismatch = Post(client, bridge, Rpc("tasks/list", 6002, new JObject()),
            Current, juneSession))
            Require(mismatch.StatusCode == HttpStatusCode.BadRequest, "A version header upgraded the June session");

        using (var reinitialize = Post(client, bridge,
            Rpc("initialize", 6008, new JObject { ["protocolVersion"] = Current }), Current, juneSession))
            Require(reinitialize.StatusCode == HttpStatusCode.BadRequest, "Reinitialization upgraded the June session");

        foreach (string method in new[] { "tasks/list", "tasks/get", "tasks/result", "tasks/cancel" })
        {
            using (var response = Post(client, bridge, Rpc(method, 6003, new JObject { ["taskId"] = "test" }),
                June, juneSession))
                Require((int)Json(response)["error"]["code"] == McpErrorCode.MethodNotFound,
                    "June session exposed " + method);
        }

        var args = new JObject { ["name"] = "benchmark", ["task"] = new JObject() };
        int calls = OniToolRegistry.Calls;
        using (var response = Post(client, bridge, Rpc("tools/call", 6004, args), June, juneSession))
            Require((int)Json(response)["error"]["code"] == McpErrorCode.InvalidParams,
                "June session accepted task augmentation");
        Require(OniToolRegistry.Calls == calls, "Rejected task request invoked a tool");
        args.Remove("task");
        using (var response = Post(client, bridge, Rpc("tools/call", 6005, args), June, juneSession))
            Require(Json(response)["result"] != null, "June session could not call a tool");
        Require(OniToolRegistry.Calls == calls + 1, "June tool call did not dispatch exactly once");

        using (var response = Post(client, bridge,
            Rpc("resources/read", 6006, new JObject { ["uri"] = "oni://test" }), June, juneSession))
            Require((string)Json(response)["result"]?["contents"]?[0]?["text"] == "test",
                "June session could not read a resource");

        using (var response = Post(client, bridge, Rpc("tasks/list", 6007, new JObject()), Current, novemberSession))
            Require(Json(response)["result"]?["tasks"] is JArray, "November session lost task access");
    }

    private static void AssertRetired(HttpClient client, JlibDispatcher bridge,
        McpHttpServer server, string method, string body, string version,
        Dictionary<string, string> headers)
    {
        int toolCalls = OniToolRegistry.Calls;
        int resourceReads = OniResourceRegistry.ResourceReads;
        int catalogReads = OniResourceRegistry.CatalogReads;
        int sessions = server.GetSessionSummaries().Count;

        using (var response = Post(client, bridge, body, version, null, headers))
        {
            Require(response.StatusCode == HttpStatusCode.BadRequest,
                "Retired request was not rejected before dispatch: " + method);
            var json = Json(response);
            Require((int)json["error"]["code"] == -32022,
                "Retired request returned an unexpected JSON-RPC error: " + method);
            Require(version == null || json["id"]?.Type == JTokenType.Null,
                "Pre-parse retired request echoed an id: " + method);
            Require((string)json["error"]["data"]["requested"] == (version ?? Retired),
                "Rejected protocol identifier disappeared");
            var supported = json["error"]["data"]["supported"] as JArray;
            Require(supported != null && supported.Values<string>().SequenceEqual(new[] { Current, June }),
                "Retired request advertised unsupported protocols");
            Require(!response.Headers.Contains("Mcp-Session-Id"),
                "Retired request allocated a legacy session header");
        }
        Require(OniToolRegistry.Calls == toolCalls
            && OniResourceRegistry.ResourceReads == resourceReads
            && OniResourceRegistry.CatalogReads == catalogReads
            && server.GetSessionSummaries().Count == sessions,
            "Rejected retired request dispatched a tool, read a resource or allocated a session: " + method);
    }

    private static string Initialize(HttpClient client, JlibDispatcher bridge, McpHttpServer server,
        string requested = Current, string negotiated = Current, bool sendHeader = true)
    {
        using (var response = Post(client, bridge,
            Rpc("initialize", 9001, new JObject
            {
                ["protocolVersion"] = requested,
                ["capabilities"] = new JObject(),
                ["clientInfo"] = new JObject { ["name"] = "version-check", ["version"] = "1.0" }
            }), sendHeader ? requested : null))
        {
            Require(response.StatusCode == HttpStatusCode.OK,
                "Current initialize returned an unsuccessful HTTP status");
            JObject json = Json(response);
            Require((string)json["result"]?["protocolVersion"] == negotiated
                && response.Headers.GetValues("Mcp-Protocol-Version").Single() == negotiated,
                "Initialize returned the wrong negotiated protocol");
            var capabilities = json["result"]["capabilities"];
            Require(capabilities["tools"] != null && capabilities["resources"] != null,
                "Initialize omitted basic capabilities");
            Require((capabilities["tasks"] != null) == (negotiated == Current),
                "Initialize advertised the wrong task capability");
            Require((string)json["result"]?["serverInfo"]?["name"] == "OniMcp",
                "Current server identity was lost");
            Require(response.Headers.Contains("Mcp-Session-Id"),
                "Current initialize did not allocate a session");
            string session = response.Headers.GetValues("Mcp-Session-Id").Single();
            Require(server.GetSessionSummaries().Any(s => (string)s["id"] == session
                && (string)s["protocolVersion"] == negotiated),
                "Initialized session was not registered");
            return session;
        }
    }

    private static JObject ModernMeta()
    {
        return new JObject
        {
            ["_meta"] = new JObject
            {
                ["io.modelcontextprotocol/protocolVersion"] = Retired,
                ["io.modelcontextprotocol/clientCapabilities"] = new JObject()
            }
        };
    }

    private static string Rpc(string method, int id, JObject parameters)
    {
        return new JObject
        {
            ["jsonrpc"] = "2.0",
            ["method"] = method,
            ["id"] = id,
            ["params"] = parameters
        }.ToString(Formatting.None);
    }

    private static HttpResponseMessage Post(HttpClient client, JlibDispatcher bridge,
        string body, string version, string session = null,
        Dictionary<string, string> extraHeaders = null)
    {
        using (var request = new HttpRequestMessage(HttpMethod.Post, ""))
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            request.Headers.TryAddWithoutValidation("Accept", "application/json, text/event-stream");
            if (version != null)
                request.Headers.TryAddWithoutValidation("Mcp-Protocol-Version", version);
            if (session != null)
                request.Headers.TryAddWithoutValidation("Mcp-Session-Id", session);
            if (extraHeaders != null)
                foreach (var header in extraHeaders)
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);

            Task<HttpResponseMessage> work = client.SendAsync(request);
            var elapsed = Stopwatch.StartNew();
            while (!work.IsCompleted && elapsed.ElapsedMilliseconds < 10000)
            {
                Invoke(bridge, "Update");
                Thread.Sleep(1);
            }
            Require(work.IsCompleted, "HTTP request did not finish before regression deadline");
            return work.GetAwaiter().GetResult();
        }
    }

    private static JObject Json(HttpResponseMessage response)
    {
        return JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
    }

    private static void Invoke(object instance, string name)
    {
        var method = instance.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance);
        Require(method != null, "Host main-thread bridge method is missing: " + name);
        method.Invoke(instance, null);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
