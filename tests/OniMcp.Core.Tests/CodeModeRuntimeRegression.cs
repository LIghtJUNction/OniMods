using System;
using System.Collections.Generic;
using System.Threading;
using Jint;
using Jint.Native;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Tools;

internal static class CodeModeRuntimeRegression
{
    internal static void Run()
    {
        DeferredCompletion();
        ToolsPreserveDiscoveryOptions();
        UntilUsesActualElapsedTime();
        UntilPreservesTerminalReasons();
        UntilWithoutStopCondition();
        SleepUsesTimeOnlyCondition();
        WaitEventRunsInsideHost();
        WaitEventPreservesRunFalse();
        WaitEventPausesWhenWaitFails();
        WaitEventPausesBeforeScriptTimeout();
    }

    private static void ToolsPreserveDiscoveryOptions()
    {
        JObject received = null;
        var tool = new McpTool
        {
            Name = "readback", Mode = "read", Risk = "none", Group = "world",
            Parameters = new Dictionary<string, McpToolParameter>()
        };
        var engine = CreateEngine((name, json) => { throw new InvalidOperationException("Discovery executed a game operation."); });
        engine.SetValue("__tools", new Func<string, string>(json =>
        {
            received = JObject.Parse(json);
            var result = CodeModeCatalog.Describe(new[] { tool }, received);
            return JsonConvert.SerializeObject(new { isError = result.IsError, text = result.Content[0].Text });
        }));
        var schema = Evaluate(engine, "return oni.tools('readback', {mode:'read',risk:'none',limit:1});");
        Require((string)schema["name"] == "readback" && schema["inputSchema"] != null
            && (string)received["mode"] == "read" && (int)received["limit"] == 1,
            "oni.tools dropped discovery options or its complete schema.");
        var filtered = Evaluate(engine, "return oni.tools(undefined, {query:'readback', mode:'execute'});");
        Require((int)filtered["total"] == 0 && (string)received["query"] == "readback",
            "Options-only discovery lost query or bypassed mode filtering.");
        bool rejected = false;
        try { Evaluate(engine, "return oni.tools(undefined, {limit:0});"); }
        catch (Exception ex) { rejected = ex.Message.Contains("limit"); }
        Require(rejected, "Invalid discovery options did not become a script error.");
    }

    private static void DeferredCompletion()
    {
        var late = new DeferredCallToolResult();
        Require(!DeferredToolResultWaiter.TryWait(late, () => TimeSpan.Zero, out var result, out var failure),
            "Expired observation unexpectedly completed.");
        var expected = CallToolResult.Text("late completion");
        late.Complete(expected);
        Require(ReferenceEquals(late.Result, expected), "Late completion was lost after the observer timed out.");

        var ready = new DeferredCallToolResult();
        ready.Complete(expected);
        Require(DeferredToolResultWaiter.TryWait(ready, () => TimeSpan.FromSeconds(1), out result, out failure)
            && ReferenceEquals(result, expected) && failure == null, "An already completed result changed.");

        var failed = new DeferredCallToolResult();
        var expectedFailure = new InvalidOperationException("native failure");
        failed.Complete(null, expectedFailure);
        Require(DeferredToolResultWaiter.TryWait(failed, () => TimeSpan.FromSeconds(1), out result, out failure)
            && result == null && ReferenceEquals(failure, expectedFailure), "Native failure was wrapped or lost.");

        var pending = new DeferredCallToolResult();
        ThreadPool.QueueUserWorkItem(_ => pending.Complete(expected));
        Require(DeferredToolResultWaiter.TryWait(pending, () => TimeSpan.FromSeconds(2), out result, out failure)
            && ReferenceEquals(result, expected) && failure == null, "Pending completion was not delivered.");
    }

    private static void UntilUsesActualElapsedTime()
    {
        var requested = new List<double>();
        var engine = CreateEngine((tool, json) =>
        {
            var args = JObject.Parse(json);
            Require(tool == "game_control" && (string)args["action"] == "step_until", "Unexpected until operation.");
            requested.Add((double)args["maxGameSeconds"]);
            return Pack(new { stopReason = "timeout_game_time", elapsedGameSeconds = requested.Count == 1 ? 6.0 : 2.0 });
        });
        var result = Evaluate(engine, "let checks = 0; const r = await oni.until(() => ++checks === 3, {everyGameSeconds:5,maxGameSeconds:8}); return {checks, r};");
        Require((bool)result["r"]["ok"] && (int)result["checks"] == 3 && requested.Count == 2,
            "A normal game-time slice stopped predicate polling.");
        Require(requested[0] == 5 && requested[1] == 2 && (double)result["r"]["spentGameSeconds"] == 8,
            "Until used requested time instead of observed elapsed time.");
    }

    private static void UntilPreservesTerminalReasons()
    {
        foreach (string reason in new[] { "timeout_wall_clock", "alert:suffocating", "scene_unloaded" })
        {
            int calls = 0;
            var engine = CreateEngine((tool, json) => { calls++; return Pack(new { stopReason = reason, elapsedGameSeconds = 0.2 }); });
            var result = Evaluate(engine, "return await oni.until(() => false, {maxGameSeconds:20});");
            Require(!(bool)result["ok"] && (string)result["reason"] == reason && calls == 1
                && (double)result["spentGameSeconds"] == 0.2, "Until ignored a terminal reason or overstated elapsed time.");
        }
        var stopped = CreateEngine((tool, json) => Pack(new { stopReason = "timeout_game_time", elapsedGameSeconds = 0.0 }));
        var noProgress = Evaluate(stopped, "return await oni.until(() => false);");
        Require((string)noProgress["reason"] == "no_game_time_progress", "Zero game-time progress would poll indefinitely.");
    }

    private static void UntilWithoutStopCondition()
    {
        var engine = CreateEngine((tool, json) =>
        {
            var args = JObject.Parse(json);
            Require(args["condition"] == null && (string)args["until"]["fact"] == "never",
                "Disabling stopOn became a notification keyword search.");
            return Pack(new { stopReason = "timeout_game_time", elapsedGameSeconds = 3.0 });
        });
        var result = Evaluate(engine, "return await oni.until(() => false, {stopOn:false,maxGameSeconds:3});");
        Require(!(bool)result["ok"] && (string)result["reason"] == "timeout"
            && (double)result["spentGameSeconds"] == 3, "Until did not respect its total game-time budget.");
    }

    private static void SleepUsesTimeOnlyCondition()
    {
        var engine = CreateEngine((tool, json) =>
        {
            var args = JObject.Parse(json);
            Require(tool == "game_control" && (string)args["action"] == "step_until"
                && args["condition"] == null && (string)args["until"]["fact"] == "never"
                && (double)args["maxGameSeconds"] == 10 && (bool)args["wait"],
                "Sleep can stop early on a notification containing the word never.");
            return Pack(new { stopReason = "timeout_game_time", elapsedGameSeconds = 10.0 });
        });
        var result = Evaluate(engine, "return oni.sleep(10);");
        Require((string)result["stopReason"] == "timeout_game_time"
            && (double)result["elapsedGameSeconds"] == 10, "Sleep lost its elapsed-time result.");
    }

    private static void WaitEventRunsInsideHost()
    {
        bool paused = true;
        var actions = new List<string>();
        var engine = CreateEngine((tool, json) => { throw new InvalidOperationException("Wait lifecycle escaped into a script primitive."); });
        engine.SetValue("__seq", new Func<double>(() => 42));
        engine.SetValue("__wait", new Func<string, double, double, double, bool, double, string>((types, from, maxGame, maxWall, run, speed) =>
        {
            Require(run && speed == 3 && from == 42 && maxGame == 120 && maxWall == 60,
                "Wait options changed crossing the host boundary.");
            return CodeModeScript.WaitEvent(run,
                () => { actions.Add("resume"); paused = false; },
                () => { actions.Add("wait"); return "{\"event\":null,\"timeout\":\"wall\",\"seq\":42}"; },
                () => { actions.Add("pause"); paused = true; });
        }));
        var result = Evaluate(engine, "return await oni.waitEvent('research_complete');");
        Require(paused && string.Join(",", actions) == "resume,wait,pause" && (string)result["timeout"] == "wall",
            "Wait did not pause inside the host before returning.");
    }

    private static void WaitEventPreservesRunFalse()
    {
        foreach (bool initialPause in new[] { true, false })
        {
            bool paused = initialPause;
            int mutations = 0;
            var engine = CreateEngine((tool, json) => { throw new InvalidOperationException("Unexpected script speed command."); });
            engine.SetValue("__seq", new Func<double>(() => 0));
            engine.SetValue("__wait", new Func<string, double, double, double, bool, double, string>((types, from, maxGame, maxWall, run, speed) =>
                CodeModeScript.WaitEvent(run,
                    () => { mutations++; paused = false; },
                    () => "{\"event\":null,\"timeout\":\"wall\",\"seq\":0}",
                    () => { mutations++; paused = true; })));
            Evaluate(engine, "return await oni.waitEvent('*', {run:false});");
            Require(mutations == 0 && paused == initialPause, "run:false changed the existing pause state.");
        }
    }

    private static void WaitEventPausesWhenWaitFails()
    {
        bool paused = true;
        bool failed = false;
        try
        {
            CodeModeScript.WaitEvent<string>(true, () => paused = false,
                () => { throw new InvalidOperationException("native wait failed"); }, () => paused = true);
        }
        catch (InvalidOperationException ex) { failed = ex.Message == "native wait failed"; }
        Require(failed && paused, "A failing native wait left the game running.");
    }

    private static void WaitEventPausesBeforeScriptTimeout()
    {
        bool paused = true;
        bool waited = false;
        bool timedOut = false;
        var engine = new Engine(options => options.TimeoutInterval(TimeSpan.FromMilliseconds(500)));
        engine.SetValue("__hostWait", new Func<string>(() => CodeModeScript.WaitEvent(true,
            () => paused = false,
            () => { waited = true; Thread.Sleep(600); return "done"; },
            () => paused = true)));
        try { engine.Execute("__hostWait(); while (true) {}"); }
        catch (Exception ex) { timedOut = ex.GetType().Name == "TimeoutException"; }
        Require(waited && timedOut && paused, "Jint timeout interrupted pause cleanup after a blocking native wait.");
    }

    private static Engine CreateEngine(Func<string, string, string> call)
    {
        var engine = new Engine(options => options.TimeoutInterval(TimeSpan.FromSeconds(5)).Strict());
        engine.SetValue("__call", call);
        engine.SetValue("__print", new Action<string>(_ => { }));
        engine.Execute(CodeModeScript.Prelude);
        return engine;
    }

    private static JObject Evaluate(Engine engine, string code)
    {
        var value = engine.Evaluate("(async () => {" + code + "})()").UnwrapIfPromise();
        engine.SetValue("__value", value);
        return JObject.Parse(engine.Evaluate("JSON.stringify(__value)").ToString());
    }

    private static string Pack(object value)
    {
        return JsonConvert.SerializeObject(new { isError = false, text = JsonConvert.SerializeObject(value) });
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
