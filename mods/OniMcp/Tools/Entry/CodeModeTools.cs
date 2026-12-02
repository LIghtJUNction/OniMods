using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using Jint;
using Jint.Native;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Server;
using OniMcp.Support;

namespace OniMcp.Tools
{
    /// <summary>
    /// code_mode: the execution tool paired with read-only search. The agent submits JavaScript that drives ONI through
    /// a small `oni` primitive API. Observation reads virtual files, action edits virtual text,
    /// and waiting primitives block the script (not the game) until a game event fires.
    /// The script runs on a worker thread; every primitive is marshalled to the Unity main thread.
    /// </summary>
    public static class CodeModeTools
    {
        private const int DefaultTimeoutSeconds = 300;
        private const int MaxTimeoutSeconds = 1800;
        private const int MaxOutputChars = 60000;
        private const int PrimitiveTimeoutMs = 30000;
        private const int MaxPrimitiveCalls = 5000;

        public const string ToolName = "code_mode";
        public const string SearchToolName = "search";

        private static int _running;

        public static McpTool ControlSearch()
        {
            return CodeModeCatalog.CreateSearchTool();
        }

        public static McpTool ControlCodeMode()
        {
            return new McpTool
            {
                Name = ToolName,
                Group = "code",
                Mode = "execute",
                Risk = "dangerous",
                Tags = new List<string> { "code", "script", "javascript", "async", "world", "wait" },
                Description = Prompt,
                Parameters = new Dictionary<string, McpToolParameter>
                {
                    ["code"] = new McpToolParameter { Type = "string", Required = true, Description = "JavaScript (ES2020) async function body. Use `oni.*`, `await`, `print()`, and `return`." },
                    ["timeoutSeconds"] = new McpToolParameter { Type = "integer", Description = "Real-time budget in seconds (default 300, max 1800)." }
                },
                Handler = Handle
            };
        }

        private const string Prompt =
            "Run JavaScript against the live game. Call `search` first to discover virtual files, events, `oni.*` primitives, and schemas.\n"
            + "Observe: oni.read/ls/grep/search | Act: oni.edit (SEARCH/REPLACE) or guarded oni.dig/build/wire/dashboard/map/pod/...\n"
            + "Wait: await oni.waitEvent(types, {run=true,maxGameSeconds=120}) | oni.waitFor(until) | oni.until(fn) | oni.sleep(sec)\n"
            + "Calc & discovery: oni.element(name) | oni.calc.* | oni.tools(query?) | oni.call(tool, args) | print(...).\n"
            + "Keep paused while observing; act, await an event, then re-read to verify.";


        private static CallToolResult Handle(JObject args)
        {
            string code = args?["code"]?.ToString();
            if (string.IsNullOrWhiteSpace(code))
                return CallToolResult.Error("code is required.");
            int timeout = Math.Max(5, Math.Min(args["timeoutSeconds"]?.Value<int?>() ?? DefaultTimeoutSeconds, MaxTimeoutSeconds));
            string task = args["task"]?.ToString() ?? "code_mode";

            if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
                return CallToolResult.Error("Another code_mode script is still running; wait for it to finish.");

            GameEventHub.EnsureStarted();
            var deferred = new DeferredCallToolResult();
            var thread = new Thread(() =>
            {
                CallToolResult result;
                try { result = Run(code, task, timeout); }
                catch (Exception ex) { result = CallToolResult.Error("code_mode crashed: " + ex.GetType().Name + ": " + ex.Message); }
                finally { Interlocked.Exchange(ref _running, 0); }
                deferred.Complete(result);
            }) { IsBackground = true, Name = "OniMcp.CodeMode" };
            thread.Start();
            return deferred;
        }

        internal static CallToolResult Run(string code, string task, int timeoutSeconds)
        {
            var output = new StringBuilder();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var budget = TimeSpan.FromSeconds(timeoutSeconds);
            int calls = 0;

            var engine = new Engine(options =>
            {
                options.TimeoutInterval(TimeSpan.FromSeconds(timeoutSeconds));
                options.LimitRecursion(200);
                options.MaxStatements(2000000);
                options.Strict();
            });

            engine.SetValue("__print", new Action<string>(line =>
            {
                if (output.Length < MaxOutputChars)
                    output.AppendLine(line);
            }));

            engine.SetValue("__call", new Func<string, string, string>((tool, json) =>
            {
                if (++calls > MaxPrimitiveCalls)
                    throw new InvalidOperationException("code_mode primitive call limit reached (" + MaxPrimitiveCalls + ").");
                if (clock.Elapsed > budget)
                    throw new TimeoutException("code_mode time budget exhausted.");
                return CallPrimitive(tool, json, task, () => budget - clock.Elapsed);
            }));

            engine.SetValue("__seq", new Func<double>(() => GameEventHub.Seq));
            engine.SetValue("__events", new Func<double, string, double, string>((since, types, limit) =>
                GameEventHub.Since((long)since, ParseTypes(types), (int)Math.Max(1, Math.Min(limit, 200))).ToString(Formatting.None)));
            engine.SetValue("__wait", new Func<string, double, double, double, bool, double, string>((types, from, maxGame, maxWall, run, speed) =>
            {
                if ((calls += run ? 2 : 1) > MaxPrimitiveCalls)
                    throw new InvalidOperationException("code_mode primitive call limit reached.");
                if (clock.Elapsed >= budget)
                    throw new TimeoutException("code_mode time budget exhausted.");
                return CodeModeScript.WaitEvent(run,
                    () => InvokeWaitControl(speed != 0 && !double.IsNaN(speed) ? "set_speed" : "resume", speed, task),
                    () =>
                    {
                        var remaining = budget - clock.Elapsed;
                        if (remaining <= TimeSpan.Zero)
                            throw new TimeoutException("code_mode time budget exhausted.");
                        double wall = Math.Min(maxWall, remaining.TotalSeconds);
                        return GameEventHub.Wait(ParseTypes(types), (long)from, maxGame, wall).ToString(Formatting.None);
                    },
                    () =>
                    {
                        ++calls;
                        InvokeWaitControl("pause", 0, task);
                    });
            }));
            engine.SetValue("__element", new Func<string, string>(name => DescribeElement(name)));
            engine.SetValue("__tools", new Func<string, string>(name => DescribeOperations(name)));

            string payload;
            bool failed = false;
            try
            {
                engine.Execute(CodeModeScript.Prelude);
                var promise = engine.Evaluate("(async () => {\n" + code + "\n})()");
                var value = promise.UnwrapIfPromise();
                if (value == null || value.IsUndefined()) payload = null;
                else
                {
                    engine.SetValue("__result", value);
                    payload = engine.Evaluate("JSON.stringify(__result)").ToString();
                }
            }
            catch (Exception ex)
            {
                failed = true;
                payload = null;
                output.AppendLine("ERROR: " + Describe(ex));
            }

            var body = new StringBuilder();
            if (output.Length > 0)
                body.Append(output.Length > MaxOutputChars ? output.ToString(0, MaxOutputChars) + "\n...[output truncated]" : output.ToString());
            if (payload != null && payload != "undefined")
                body.Append("\nresult: ").Append(payload);
            string text = body.Length == 0 ? "(script finished with no output)" : body.ToString().TrimEnd();
            return failed ? CallToolResult.Error(text) : CallToolResult.Text(text);
        }

        private static void InvokeWaitControl(string action, double speed, string task)
        {
            var args = new JObject { ["domain"] = "speed", ["action"] = action, ["task"] = task };
            if (action == "set_speed")
                args["speed"] = speed;
            var result = MainThreadBridge.Invoke(
                () => OniToolRegistry.CallToolFromWorldEditor("game_control", args, true), PrimitiveTimeoutMs);
            if (result != null && result.IsError)
                throw new InvalidOperationException(result.Content?.FirstOrDefault()?.Text ?? "game_control failed.");
        }

        private static List<string> ParseTypes(string json)
        {
            try { return JArray.Parse(json).Select(t => t.ToString()).ToList(); }
            catch { return new List<string>(); }
        }

        private static string DescribeElement(string name)
        {
            return MainThreadBridge.Invoke(() =>
            {
                var e = ElementLoader.FindElementByName(name);
                if (e == null)
                    return "null";
                return JsonConvert.SerializeObject(new
                {
                    id = e.id.ToString(),
                    state = e.IsGas ? "gas" : e.IsLiquid ? "liquid" : "solid",
                    specificHeatCapacity = e.specificHeatCapacity,
                    thermalConductivity = e.thermalConductivity,
                    molarMass = e.molarMass,
                    lowTempK = e.lowTemp,
                    highTempK = e.highTemp,
                    strength = e.strength
                });
            }, PrimitiveTimeoutMs);
        }

        private static string DescribeOperations(string json)
        {
            return MainThreadBridge.Invoke(() =>
            {
                var result = CodeModeCatalog.Describe(OniToolRegistry.GetAllOperations(), JObject.Parse(json));
                return Pack(result.IsError, result.Content[0].Text);
            }, PrimitiveTimeoutMs);
        }

        private static string Describe(Exception ex)
        {
            if (ex is Jint.Runtime.JavaScriptException js)
                return js.Message + (js.Location.Start.Line > 0 ? " (line " + (js.Location.Start.Line - 1) + ")" : "");
            return ex.GetType().Name + ": " + ex.Message;
        }

        private static string CallPrimitive(string tool, string json, string task, Func<TimeSpan> remainingBudget)
        {
            JObject args;
            try { args = string.IsNullOrWhiteSpace(json) ? new JObject() : JObject.Parse(json); }
            catch (Exception ex) { return Pack(true, "Invalid arguments JSON: " + ex.Message); }
            if (string.Equals(tool, ToolName, StringComparison.OrdinalIgnoreCase))
                return Pack(true, "code_mode cannot call itself.");
            args["task"] = task;

            CallToolResult result;
            try
            {
                result = MainThreadBridge.Invoke(() => OniToolRegistry.CallToolFromWorldEditor(tool, args, true), PrimitiveTimeoutMs);
                if (result is IDeferredMcpResponse deferred)
                {
                    if (!DeferredToolResultWaiter.TryWait(deferred, remainingBudget, out var final, out var failure))
                        return Pack(true, "Timed out waiting for " + tool + " to finish.");
                    if (failure != null)
                        return Pack(true, failure.Message);
                    result = final ?? result;
                }
            }
            catch (Exception ex)
            {
                return Pack(true, tool + " failed: " + ex.Message);
            }

            string text = result?.Content?.FirstOrDefault()?.Text ?? string.Empty;
            return Pack(result != null && result.IsError, text);
        }

        private static string Pack(bool isError, string text)
        {
            return JsonConvert.SerializeObject(new Dictionary<string, object> { ["isError"] = isError, ["text"] = text });
        }
    }
}
