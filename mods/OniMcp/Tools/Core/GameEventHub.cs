using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OniMcp.Tools
{
    /// <summary>
    /// Watches the running game and records discrete events (cycle/day/night, notifications,
    /// duplicant arrival/death/vitals, completed buildings, finished research, red alert) in a
    /// sequenced ring buffer. code_mode scripts block on it with Wait(); the worker thread sleeps
    /// until the main-thread poller publishes a matching event or the game/wall deadline passes.
    /// Detection is polling-based diffing, so it installs no game patches.
    /// </summary>
    public static class GameEventHub
    {
        private const int Capacity = 512;
        private const float PollSeconds = 1f;
        private const int HeavyScanEvery = 5;

        private sealed class Waiter
        {
            public HashSet<string> Types;
            public long FromSeq;
            public float DeadlineGameTime;
            public JObject Result;
            public bool GameTimedOut;
            public readonly ManualResetEventSlim Signal = new ManualResetEventSlim(false);
        }

        private static readonly object Gate = new object();
        private static readonly List<JObject> Buffer = new List<JObject>();
        private static readonly List<Waiter> Waiters = new List<Waiter>();
        private static long _seq;
        private static Poller _poller;

        private static readonly FieldInfo NotificationsField = AccessTools.Field(typeof(NotificationManager), "notifications");

        public static long Seq { get { lock (Gate) return _seq; } }

        public static void EnsureStarted()
        {
            if (_poller != null) return;
            var go = new GameObject("OniMcp_GameEventHub");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _poller = go.AddComponent<Poller>();
        }

        public static JArray Since(long seq, ICollection<string> types, int limit)
        {
            var result = new JArray();
            lock (Gate)
            {
                foreach (var e in Buffer)
                {
                    if (e.Value<long>("seq") <= seq || !Matches(types, e.Value<string>("type"))) continue;
                    result.Add(e.DeepClone());
                    if (result.Count >= limit) break;
                }
            }
            return result;
        }

        /// <summary>Blocks the calling (non-main) thread until a matching event with seq &gt; fromSeq exists.</summary>
        public static JObject Wait(ICollection<string> types, long fromSeq, double maxGameSeconds, double maxWallSeconds)
        {
            float now = OniMcp.Server.MainThreadBridge.Invoke(() => GameClock.Instance != null ? GameClock.Instance.GetTime() : 0f, 10000);
            var waiter = new Waiter
            {
                Types = new HashSet<string>(types ?? new string[0], StringComparer.OrdinalIgnoreCase),
                FromSeq = fromSeq,
                DeadlineGameTime = maxGameSeconds > 0 ? now + (float)maxGameSeconds : float.MaxValue
            };
            lock (Gate)
            {
                var existing = FindMatch(waiter);
                if (existing != null) return Wrap(existing, false);
                Waiters.Add(waiter);
            }

            bool signaled = waiter.Signal.Wait(TimeSpan.FromSeconds(Math.Max(0.1, maxWallSeconds)));
            lock (Gate) Waiters.Remove(waiter);
            if (signaled && waiter.Result != null) return Wrap(waiter.Result, false);
            return new JObject
            {
                ["event"] = null,
                ["timeout"] = waiter.GameTimedOut ? "game" : "wall",
                ["seq"] = Seq
            };
        }

        private static JObject Wrap(JObject e, bool timeout) => new JObject { ["event"] = e, ["seq"] = Seq };

        private static bool Matches(ICollection<string> types, string type)
        {
            if (types == null || types.Count == 0) return true;
            foreach (var t in types)
                if (t == "*" || string.Equals(t, type, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static JObject FindMatch(Waiter w)
        {
            foreach (var e in Buffer)
                if (e.Value<long>("seq") > w.FromSeq && Matches(w.Types, e.Value<string>("type"))) return e;
            return null;
        }

        private static void Publish(string type, JObject data)
        {
            var e = new JObject
            {
                ["type"] = type,
                ["cycle"] = GameClock.Instance != null ? GameClock.Instance.GetCycle() + 1 : 0,
                ["gameTime"] = GameClock.Instance != null ? Math.Round(GameClock.Instance.GetTime(), 1) : 0
            };
            if (data != null)
                foreach (var p in data.Properties()) e[p.Name] = p.Value;
            lock (Gate)
            {
                e["seq"] = ++_seq;
                Buffer.Add(e);
                if (Buffer.Count > Capacity) Buffer.RemoveRange(0, Buffer.Count - Capacity);
                foreach (var w in Waiters)
                {
                    if (w.Result == null && e.Value<long>("seq") > w.FromSeq && Matches(w.Types, type))
                    {
                        w.Result = e;
                        w.Signal.Set();
                    }
                }
            }
        }

        private sealed class Poller : MonoBehaviour
        {
            private object _game;
            private float _next;
            private int _cycle = -1;
            private bool _night, _redAlert;
            private bool _baselined;
            private readonly HashSet<string> _dupes = new HashSet<string>();
            private readonly HashSet<int> _buildings = new HashSet<int>();
            private readonly HashSet<string> _techs = new HashSet<string>();
            private readonly HashSet<object> _notifications = new HashSet<object>();
            private readonly HashSet<string> _vitalFlags = new HashSet<string>();

            private int _scanCount;

            private void Update()
            {
                if (Time.realtimeSinceStartup < _next) return;
                _next = Time.realtimeSinceStartup + PollSeconds;
                try { Scan(); }
                catch (Exception ex) { OniMcp.Support.OniMcpLog.Warning("[OniMcp] GameEventHub scan failed: " + ex.Message); }
            }

            private void Scan()
            {
                if (Game.Instance == null || GameClock.Instance == null)
                {
                    _game = null;
                    return;
                }
                if (!ReferenceEquals(_game, Game.Instance))
                {
                    _game = Game.Instance;
                    _baselined = false;
                    _dupes.Clear(); _buildings.Clear(); _techs.Clear(); _notifications.Clear(); _vitalFlags.Clear();
                    _cycle = -1;
                    Publish("game_loaded", null);
                }

                bool quiet = !_baselined;
                int cycle = GameClock.Instance.GetCycle();
                bool night = GameClock.Instance.IsNighttime();
                if (!quiet)
                {
                    if (cycle != _cycle) Publish("cycle_start", new JObject { ["number"] = cycle + 1 });
                    if (night != _night) Publish(night ? "night_start" : "day_start", null);
                }
                _cycle = cycle; _night = night;

                bool red = ClusterManager.Instance?.activeWorld?.AlertManager != null && ClusterManager.Instance.activeWorld.AlertManager.IsRedAlert();
                if (!quiet && red != _redAlert) Publish(red ? "red_alert_on" : "red_alert_off", null);
                _redAlert = red;

                ScanDupes(quiet);
                if (quiet || ++_scanCount % HeavyScanEvery == 0)
                {
                    ScanBuildings(quiet);
                    ScanResearch(quiet);
                }
                ScanNotifications(quiet);
                _baselined = true;
                ExpireGameDeadlines();
            }

            private void ScanDupes(bool quiet)
            {
                var live = new HashSet<string>();
                foreach (var dupe in Components.LiveMinionIdentities.Items)
                {
                    if (dupe == null) continue;
                    string name = dupe.GetProperName();
                    live.Add(name);
                    if (!quiet && !_dupes.Contains(name)) Publish("dupe_arrived", new JObject { ["name"] = name });
                    CheckVital(quiet, name, "suffocating", DupeAmountUtil.AmountValueByName(dupe, "Breath", 100f) < 30f);
                    CheckVital(quiet, name, "low_health", DupeAmountUtil.AmountValueByName(dupe, "HitPoints", 100f) < 35f);
                    CheckVital(quiet, name, "starving", DupeAmountUtil.AmountValueByName(dupe, "Calories", 5000000f) < 800000f);
                }
                if (!quiet)
                    foreach (var gone in _dupes.Where(n => !live.Contains(n)))
                        Publish("dupe_died", new JObject { ["name"] = gone });
                _dupes.Clear();
                foreach (var n in live) _dupes.Add(n);
            }

            private void CheckVital(bool quiet, string name, string flag, bool active)
            {
                string key = name + "|" + flag;
                bool was = _vitalFlags.Contains(key);
                if (active && !was) { _vitalFlags.Add(key); if (!quiet) Publish("dupe_" + flag, new JObject { ["name"] = name }); }
                else if (!active && was) _vitalFlags.Remove(key);
            }

            private void ScanBuildings(bool quiet)
            {
                foreach (var b in Components.BuildingCompletes.Items)
                {
                    if (b == null) continue;
                    if (_buildings.Add(b.GetInstanceID()) && !quiet)
                        Publish("building_complete", new JObject
                        {
                            ["name"] = b.name,
                            ["x"] = Grid.CellToXY(Grid.PosToCell(b)).x,
                            ["y"] = Grid.CellToXY(Grid.PosToCell(b)).y
                        });
                }
            }

            private void ScanResearch(bool quiet)
            {
                var techs = Db.Get()?.Techs?.resources;
                if (techs == null) return;
                foreach (var tech in techs)
                    if (tech.IsComplete() && _techs.Add(tech.Id) && !quiet)
                        Publish("research_complete", new JObject { ["id"] = tech.Id });
            }

            private void ScanNotifications(bool quiet)
            {
                var manager = NotificationManager.Instance;
                var list = manager == null || NotificationsField == null ? null : NotificationsField.GetValue(manager) as IEnumerable<Notification>;
                if (list == null) return;
                var current = new HashSet<object>();
                foreach (var n in list.ToList())
                {
                    if (n == null) continue;
                    current.Add(n);
                    if (_notifications.Add(n) && !quiet)
                        Publish("notification", new JObject { ["title"] = n.titleText ?? "", ["kind"] = n.Type.ToString() });
                }
                _notifications.IntersectWith(current);
            }

            private void ExpireGameDeadlines()
            {
                float now = GameClock.Instance.GetTime();
                lock (Gate)
                    foreach (var w in Waiters)
                        if (w.Result == null && now >= w.DeadlineGameTime)
                        {
                            w.GameTimedOut = true;
                            w.Signal.Set();
                        }
            }
        }
    }
}
