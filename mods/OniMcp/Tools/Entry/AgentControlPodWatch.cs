using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Support;
using UnityEngine;

namespace OniMcp.Tools
{
    public static partial class AgentControlTools
    {
        // ------------------------------------------------------------------ printing pod (crash-safe)

        private static JObject PodArgs(string action) => new JObject
        {
            ["domain"] = "side_surface", ["surface"] = "facility", ["kind"] = "printing_pod", ["action"] = action, ["confirm"] = true
        };

        private static void ClosePodScreen()
        {
            try
            {
                var screen = ImmigrantScreen.instance;
                if (screen != null && screen.gameObject.activeInHierarchy)
                    screen.Show(false);
            }
            catch { }
        }

        private static readonly System.Reflection.FieldInfo SelectionContainersField = typeof(CharacterSelectionController)
            .GetField("containers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        /// <summary>True once every printing pod card has generated its duplicant stats or care package.</summary>
        private static bool PodOfferReady()
        {
            var screen = ImmigrantScreen.instance;
            if (screen == null || SelectionContainersField == null) return false;
            var containers = SelectionContainersField.GetValue(screen) as List<ITelepadDeliverableContainer>;
            if (containers == null || containers.Count == 0) return false;
            foreach (var container in containers)
            {
                if (container is CharacterContainer card) { if (card.Stats == null || !card.Stats.IsValid) return false; }
                else if (container is CarePackageContainer package) { if (package.Info == null) return false; }
            }
            return true;
        }

        private sealed class AgentFramePoller : MonoBehaviour
        {
            internal Func<bool> Ready;
            internal System.Action Done;
            internal float Deadline;
            internal int MinFrames = 3;

            private void Update()
            {
                if (Done == null) { Destroy(this); return; }
                bool ok = false;
                if (--MinFrames <= 0)
                {
                    try { ok = Ready == null || Ready(); } catch { ok = false; }
                }
                if (!ok && Time.realtimeSinceStartup < Deadline) return;
                var done = Done;
                Done = null;
                Destroy(this);
                done();
            }
        }

        /// <summary>Runs <paramref name="then"/> on the main thread once <paramref name="ready"/> holds (or after maxSeconds), as a deferred result.</summary>
        private static CallToolResult AfterFrames(Func<bool> ready, float maxSeconds, Func<CallToolResult> then)
        {
            var deferred = new DeferredCallToolResult();
            System.Action run = () =>
            {
                CallToolResult r;
                try { r = then(); }
                catch (Exception e) { r = CallToolResult.Error("agent_control deferred step failed: " + e.Message); }
                deferred.Complete(r);
            };
            var bridge = OniMcp.Server.MainThreadBridge.Instance;
            if (bridge == null) { run(); return deferred; }
            var poller = bridge.gameObject.AddComponent<AgentFramePoller>();
            poller.Ready = ready;
            poller.Deadline = Time.realtimeSinceStartup + maxSeconds;
            poller.Done = run;
            return deferred;
        }

        private static JObject ParseJsonObject(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            int start = text.IndexOf('{');
            if (start < 0) return null;
            try { return JObject.Parse(text.Substring(start)); } catch { return null; }
        }

        private static string DescribePodOffer(JObject args, out JArray candidates)
        {
            var sb = new StringBuilder();
            var rewards = ParseJsonObject(Text(Forward("building_control", PodArgs("list_rewards"), args)))?["printingRewards"]?["rewards"] as JArray;
            sb.Append("care packages (claim with rewardIndex):\n");
            if (rewards == null || rewards.Count == 0) sb.Append("  none\n");
            else
                foreach (var r in rewards)
                {
                    sb.Append("  ").Append(r["index"]).Append(": ").Append(r["name"]).Append(" x").Append(r["quantity"])
                      .Append(" (").Append(r["prefabId"]).Append(")");
                    // Liquid/gas packages are released at the pod and can flood the base.
                    var element = ElementLoader.GetElement(new Tag(r["prefabId"]?.ToString() ?? ""));
                    if (element != null && element.IsLiquid) sb.Append("  WARNING: liquid, spills around the pod");
                    else if (element != null && element.IsGas) sb.Append("  WARNING: gas, released at the pod");
                    sb.Append("\n");
                }
            candidates = ParseJsonObject(Text(Forward("building_control", PodArgs("list_immigrants"), args)))?["candidates"] as JArray;
            sb.Append("duplicants (claim with name or candidateId):\n");
            if (candidates == null || candidates.Count == 0) sb.Append("  none\n");
            else
                foreach (var c in candidates)
                {
                    var aptitudes = c["aptitudes"] as JObject;
                    var levels = c["startingLevels"] as JObject;
                    sb.Append("  ").Append(c["name"]).Append(" id=").Append(c["candidateId"])
                      .Append(" traits=").Append(string.Join(",", (c["traits"] as JArray)?.Select(t => t.ToString()) ?? new string[0]))
                      .Append(" interests=").Append(aptitudes == null ? "" : string.Join(",", aptitudes.Properties().Select(p => p.Name)))
                      .Append(" levels=").Append(levels == null ? "" : string.Join(",", levels.Properties().Where(p => p.Value.Type != JTokenType.Null && p.Value.ToString() != "0").Select(p => p.Name + ":" + p.Value)))
                      .Append(" stress=").Append(c["stressTrait"]).Append('\n');
                }
            return sb.ToString();
        }

        // One pod operation at a time: an overlapping claim would act on an offer the other one just changed.
        private static bool _podOperationActive;

        private static bool BeginPodOperation()
        {
            if (_podOperationActive) return false;
            _podOperationActive = true;
            return true;
        }

        private static void EndPodOperation() => _podOperationActive = false;

        /// <summary>Identifies the offer text pod_list printed. pod_claim with this offerKey refuses if the offer changed.</summary>
        private static string PodOfferKey(string offer) => ((uint)offer.GetHashCode()).ToString("x8");

        private static CallToolResult PodList(JObject args)
        {
            if (Immigration.Instance == null || !Immigration.Instance.ImmigrantsAvailable)
                return Json(new Dictionary<string, object> { ["ready"] = false, ["podInSec"] = Immigration.Instance == null ? (object)null : Math.Round(Immigration.Instance.GetTimeRemaining()) });
            if (!BeginPodOperation())
                return CallToolResult.Error("Another pod operation is still running; wait for it to finish.");
            CallToolResult open;
            try { open = Forward("building_control", PodArgs("open_immigrants"), args); }
            catch { EndPodOperation(); throw; }
            if (open.IsError) { ClosePodScreen(); EndPodOperation(); return open; }
            return AfterFrames(PodOfferReady, 4f, () =>
            {
                try
                {
                    // The poll can time out before the cards exist; say so rather than list a partial offer.
                    if (!PodOfferReady())
                        return Json(new Dictionary<string, object> { ["ready"] = false, ["note"] = "The offer cards did not finish loading. Run pod_list again." });
                    string offer = DescribePodOffer(args, out _);
                    return CallToolResult.Text("ready: true\nofferKey: " + PodOfferKey(offer) + "\n" + offer + "The pod screen is closed again; pod_claim reopens it and claims in one step.");
                }
                finally { ClosePodScreen(); EndPodOperation(); }
            });
        }

        private static CallToolResult PodClaim(JObject args)
        {
            if (!Confirmed(args)) return CallToolResult.Error("confirm=true required");
            if (Immigration.Instance == null || !Immigration.Instance.ImmigrantsAvailable)
                return CallToolResult.Error("Printing pod is not ready.");
            string wantedId = args["candidateId"]?.ToString();
            string wantedName = args["name"]?.ToString();
            int? index = ToolUtil.GetInt(args, "rewardIndex");
            string expectedKey = args["offerKey"]?.ToString();
            if (string.IsNullOrWhiteSpace(wantedId) && string.IsNullOrWhiteSpace(wantedName) && index == null)
                return CallToolResult.Error("pod_claim needs rewardIndex (care package) or name/candidateId (duplicant).");
            if (!BeginPodOperation())
                return CallToolResult.Error("Another pod operation is still running; wait for it to finish.");
            CallToolResult open;
            try { open = Forward("building_control", PodArgs("open_immigrants"), args); }
            catch { EndPodOperation(); throw; }
            if (open.IsError) { ClosePodScreen(); EndPodOperation(); return open; }
            return AfterFrames(PodOfferReady, 4f, () =>
            {
                try
                {
                    if (!PodOfferReady())
                        return CallToolResult.Error("The printing pod offer did not finish loading; nothing was claimed. Run pod_list, then pod_claim again.");
                    if (index != null && string.IsNullOrWhiteSpace(wantedId) && string.IsNullOrWhiteSpace(wantedName))
                    {
                        if (!string.IsNullOrWhiteSpace(expectedKey))
                        {
                            string current = DescribePodOffer(args, out _);
                            if (!string.Equals(PodOfferKey(current), expectedKey, StringComparison.Ordinal))
                                return CallToolResult.Error("The offer changed since pod_list (offerKey now " + PodOfferKey(current) + "). Nothing was claimed; run pod_list again.");
                        }
                        var c = PodArgs("claim");
                        c["rewardIndex"] = index.Value;
                        return Compact(Forward("building_control", c, args), args, "pod_claim care package #" + index.Value);
                    }
                    // Refresh the candidate list (registers ids for this offer) and match by id or name.
                    string offer = DescribePodOffer(args, out JArray candidates);
                    if (!string.IsNullOrWhiteSpace(expectedKey) && !string.Equals(PodOfferKey(offer), expectedKey, StringComparison.Ordinal))
                        return CallToolResult.Error("The offer changed since pod_list (offerKey now " + PodOfferKey(offer) + "). Nothing was claimed; run pod_list again.");
                    var match = candidates?.FirstOrDefault(c =>
                        (!string.IsNullOrWhiteSpace(wantedId) && c["candidateId"]?.ToString() == wantedId)
                        || (!string.IsNullOrWhiteSpace(wantedName) && string.Equals(c["name"]?.ToString(), wantedName.Trim(), StringComparison.OrdinalIgnoreCase)));
                    if (match == null)
                        return CallToolResult.Error("No matching duplicant in the current offer.\n" + offer);
                    var a = PodArgs("claim_duplicant");
                    a["candidateId"] = match["candidateId"].ToString();
                    var result = Forward("building_control", a, args);
                    return result.IsError ? result : CallToolResult.Text("claimed duplicant " + match["name"]);
                }
                finally { ClosePodScreen(); EndPodOperation(); }
            });
        }

        // ------------------------------------------------------------------ watch

        private static readonly string[] WatchSummaryKeys =
        {
            "status", "stopReason", "triggeredCondition", "elapsedGameSeconds", "elapsedWallSeconds",
            "criticalThreat", "endCycle", "newAlerts", "alerts", "alarms", "notifications", "error"
        };

        private static CallToolResult Watch(JObject args)
        {
            double maxGame = Math.Max(5, Math.Min(ToolUtil.GetFloat(args, "maxGameSeconds") ?? 150f, 600f));
            var forward = new JObject
            {
                ["domain"] = "speed",
                ["action"] = "step_until",
                ["condition"] = args["condition"]?.ToString() ?? "danger",
                ["maxGameSeconds"] = maxGame,
                ["maxWallSeconds"] = 45,
                ["speed"] = 3,
                ["wait"] = true
            };
            var r = Forward("game_control", forward, args);
            if (ToolUtil.GetBool(args, "verbose", false))
                return r;
            // step_until with wait=true returns a DeferredCallToolResult that the HTTP transport awaits.
            // Chain our own deferred result so the summary and dashboard are read after the step ends.
            if (r is DeferredCallToolResult inner && !inner.IsCompleted)
            {
                var outer = new DeferredCallToolResult();
                inner.RegisterCompletion((res, ex) =>
                {
                    CallToolResult summary;
                    try { summary = WatchSummary(res as CallToolResult, ex); }
                    catch (Exception e) { summary = CallToolResult.Error("watch summary failed: " + e.Message + " | raw: " + Text(res as CallToolResult)); }
                    outer.Complete(summary);
                });
                return outer;
            }
            var done = r as DeferredCallToolResult;
            return WatchSummary(done != null && done.Result != null ? done.Result : r, done?.Exception);
        }

        private static CallToolResult WatchSummary(CallToolResult r, Exception ex)
        {
            var summary = new Dictionary<string, object>();
            string raw = Text(r);
            JObject parsed = null;
            if (raw.TrimStart().StartsWith("{"))
            {
                try { parsed = JObject.Parse(raw); } catch { parsed = null; }
            }
            if (parsed != null)
            {
                foreach (string key in WatchSummaryKeys)
                {
                    var token = parsed[key];
                    if (token == null || token.Type == JTokenType.Null) continue;
                    if (token is JArray arr)
                    {
                        if (arr.Count == 0) continue;
                        summary[key] = arr.Take(8).Select(item => item is JObject o
                            ? string.Join(" ", o.Properties().Where(p => p.Value is JValue).Take(4).Select(p => p.Name + "=" + p.Value))
                            : item.ToString()).ToList();
                    }
                    else if (token is JValue)
                        summary[key] = token.ToString();
                    else
                        summary[key] = token.ToString(Formatting.None);
                }
            }
            else
            {
                foreach (var line in raw.Split('\n'))
                {
                    if (line.Length == 0 || char.IsWhiteSpace(line[0])) continue;
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    string key = line.Substring(0, colon);
                    int bracket = key.IndexOf('[');
                    string bare = bracket > 0 ? key.Substring(0, bracket) : key;
                    if (Array.IndexOf(WatchSummaryKeys, bare) < 0) continue;
                    string value = line.Substring(colon + 1).Trim();
                    if (value == "[]" || value == "null" || value.Length == 0) continue;
                    summary[bare] = value;
                }
            }
            if (ex != null) summary["error"] = ex.Message;
            if (r != null && r.IsError) summary["error"] = raw.Length > 600 ? raw.Substring(0, 600) : raw;
            // A watch that hit an error must come back as an MCP error, not as a successful result.
            string text = JsonConvert.SerializeObject(new Dictionary<string, object> { ["watch"] = summary, ["now"] = Dashboard() }, Formatting.None);
            return summary.ContainsKey("error") ? CallToolResult.Error(text) : CallToolResult.Text(text);
        }
    }
}
