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
    /// code_mode: the single public tool. The agent submits JavaScript that drives ONI through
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
            return new McpTool
            {
                Name = SearchToolName,
                Group = "code",
                Mode = "read",
                Risk = "none",
                Tags = new List<string> { "search", "discover", "catalog", "events", "files" },
                Description = "Discover virtual world files, awaitable game events, `oni.*` primitives, and underlying operation schemas. Cheap and read-only.",
                Parameters = new Dictionary<string, McpToolParameter>
                {
                    ["query"] = new McpToolParameter { Type = "string", Description = "Optional operation name or keyword filter. Omit for overview." }
                },
                Handler = args => CallToolResult.Text(SearchCatalog(args?["query"]?.ToString()))
            };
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

        private const string Prelude = @"
const print = (...a) => __print(a.map((x) => typeof x === 'string' ? x : (x === undefined ? 'undefined' : JSON.stringify(x))).join(' '));
const oni = (() => {
  const unwrap = (r) => {
    if (r.isError) throw new Error(r.text);
    const t = r.text;
    if (typeof t === 'string' && (t[0] === '{' || t[0] === '[')) { try { return JSON.parse(t); } catch (e) {} }
    return t;
  };
  const call = (tool, args) => unwrap(JSON.parse(__call(tool, JSON.stringify(args || {}))));
  const norm = (u) => typeof u === 'string' ? { condition: u } : { until: u };
  const game = (action, extra) => call('game_control', Object.assign({ domain: 'speed', action }, extra || {}));
  const we = (command, extra) => call('world_editor', Object.assign({ command }, extra || {}));
  const agent = (action, args) => call('agent_control', Object.assign({ action }, args || {}));
  const area = (action) => (x1, y1, x2, y2, o) => agent(action, Object.assign({ x1, y1, x2, y2, confirm: true }, o || {}));
  const api = {
    call, agent,
    tools: (q) => JSON.parse(__tools(q || '')),
    read: (path, o) => we('read', Object.assign({ path }, o || {})),
    ls: (path, o) => we('ls', Object.assign({ path: path || '/' }, o || {})),
    grep: (pattern, path, o) => we('grep', Object.assign({ pattern, path: path || '/active' }, o || {})),
    search: (query, o) => we('search', Object.assign({ query }, o || {})),
    edit: (path, content, o) => we('edit', Object.assign({ path, content, confirm: true }, o || {})),
    pause: () => game('pause'),
    resume: (speed) => speed ? game('set_speed', { speed }) : game('resume'),
    time: () => game('time'),
    waitFor: (until, o) => game('step_until', Object.assign(norm(until), { wait: true, speed: 3 }, o || {})),
    sleep: (sec) => game('step_until', { condition: 'never', maxGameSeconds: Math.max(1, Math.min(600, sec)), wait: true, speed: 3 }),
    element: (name) => JSON.parse(__element(name)),
    events: {
      seq: () => __seq(),
      since: (seq, types, limit) => JSON.parse(__events(seq || 0, JSON.stringify([].concat(types || [])), limit || 50))
    },
    waitEvent: (types, opts) => {
      const o = Object.assign({ run: true, speed: 3, maxGameSeconds: 120, maxWallSeconds: 60 }, opts || {});
      const from = o.fromSeq !== undefined ? o.fromSeq : __seq();
      if (o.run) api.resume(o.speed);
      try {
        return JSON.parse(__wait(JSON.stringify([].concat(types || '*')), from, o.maxGameSeconds, o.maxWallSeconds));
      } finally { if (o.run) api.pause(); }
    },
    calc: {
      cycleSeconds: 600,
      cToK: (c) => c + 273.15,
      kToC: (k) => k - 273.15,
      heatKDTU: (massKg, shc, dK) => massKg * shc * dK,
      perCycle: (v) => v * 600,
      perSecond: (v) => v / 600,
      clamp: (v, lo, hi) => Math.max(lo, Math.min(hi, v))
    },
    dashboard: () => agent('dashboard'),
    map: (x1, y1, x2, y2) => agent('map', { x1, y1, x2, y2 }),
    ports: (x, y, prefabId) => agent('ports', { x, y, prefabId }),
    dig: area('dig'), mop: area('mop'), sweep: area('sweep'), harvest: area('harvest'), cancel: area('cancel'),
    build: (prefabId, x, y, o) => agent('build', Object.assign({ prefabId, x, y, confirm: true }, o || {})),
    wire: (points, o) => agent('wire', Object.assign({ points, confirm: true }, o || {})),
    deconstruct: (x, y, type) => agent('deconstruct', { x, y, type, confirm: true }),
    enable: (x, y, enabled) => agent('enable', { x, y, enabled, confirm: true }),
    priority: (x, y, priority) => agent('priority', { x, y, priority, confirm: true }),
    research: (id) => agent('research', { id, confirm: !!id }),
    moveDupe: (name, x, y) => agent('move_dupe', { name, x, y, confirm: true }),
    pod: { list: () => agent('pod_list'), claim: (o) => agent('pod_claim', Object.assign({ confirm: true }, o || {})) },
    until: async (predicate, opts) => {
      const o = Object.assign({ everyGameSeconds: 5, maxGameSeconds: 120, stopOn: 'danger' }, opts || {});
      let spent = 0;
      while (true) {
        if (await predicate()) return { ok: true, spentGameSeconds: spent };
        if (spent >= o.maxGameSeconds) return { ok: false, reason: 'timeout', spentGameSeconds: spent };
        const step = Math.min(o.everyGameSeconds, o.maxGameSeconds - spent);
        const r = api.waitFor(o.stopOn || 'never', { maxGameSeconds: step });
        spent += step;
        if (o.stopOn && r && r.stopReason && r.stopReason !== 'timeout' && r.stopReason !== 'max_game_seconds')
          return { ok: false, reason: r.stopReason, spentGameSeconds: spent };
      }
    }
  };
  return api;
})();
";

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
            engine.SetValue("__wait", new Func<string, double, double, double, string>((types, from, maxGame, maxWall) =>
            {
                if (++calls > MaxPrimitiveCalls) throw new InvalidOperationException("code_mode primitive call limit reached.");
                double wall = Math.Min(maxWall, Math.Max(0.1, (budget - clock.Elapsed).TotalSeconds));
                return GameEventHub.Wait(ParseTypes(types), (long)from, maxGame, wall).ToString(Formatting.None);
            }));
            engine.SetValue("__element", new Func<string, string>(name => DescribeElement(name)));
            engine.SetValue("__tools", new Func<string, string>(name => DescribeOperations(name)));

            string payload;
            bool failed = false;
            try
            {
                engine.Execute(Prelude);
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

        internal static string SearchCatalog(string query)
        {
            var all = OniToolRegistry.GetAllOperations()
                .Where(t => t.Name != ToolName && t.Name != SearchToolName)
                .ToList();
            string q = (query ?? string.Empty).Trim();
            if (q.Length > 0)
            {
                var exact = all.FirstOrDefault(t => string.Equals(t.Name, q, StringComparison.OrdinalIgnoreCase));
                if (exact != null)
                    return JsonConvert.SerializeObject(FormatSchema(exact));
                bool Match(string s) => !string.IsNullOrEmpty(s) && s.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                return JsonConvert.SerializeObject(new
                {
                    query = q,
                    files = VirtualFiles.Where(Match).ToArray(),
                    events = EventTypes.Where(Match).ToArray(),
                    primitives = Primitives.Where(Match).ToArray(),
                    operations = all.Where(t => Match(t.Name) || Match(t.Description))
                        .Select(t => new { name = t.Name, mode = t.Mode, risk = t.Risk, description = t.Description })
                        .ToList()
                });
            }

            return JsonConvert.SerializeObject(new
            {
                files = VirtualFiles,
                events = EventTypes,
                primitives = Primitives,
                operations = all.Select(t => new { name = t.Name, mode = t.Mode, risk = t.Risk }).ToList()
            });
        }

        private static object FormatSchema(McpTool match)
        {
            return new
            {
                name = match.Name,
                mode = match.Mode,
                risk = match.Risk,
                description = match.Description,
                parameters = (match.Parameters ?? new Dictionary<string, McpToolParameter>())
                    .Where(p => p.Key != ToolCallMiddleware.TaskDescriptionParameter)
                    .ToDictionary(p => p.Key, p => new { type = p.Value.Type, required = p.Value.Required, description = p.Value.Description, values = p.Value.EnumValues })
            };
        }

        private static string DescribeOperations(string query)
        {
            return MainThreadBridge.Invoke(() => SearchCatalog(query), PrimitiveTimeoutMs);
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
                    using (var done = new ManualResetEventSlim(false))
                    {
                        CallToolResult final = null;
                        Exception failure = null;
                        deferred.RegisterCompletion((value, ex) => { final = value as CallToolResult; failure = ex; done.Set(); });
                        var remaining = remainingBudget();
                        if (remaining <= TimeSpan.Zero || !done.Wait(remaining))
                            return Pack(true, "Timed out waiting for " + tool + " to finish.");
                        if (failure != null)
                            return Pack(true, failure.Message);
                        result = final ?? result;
                    }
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
