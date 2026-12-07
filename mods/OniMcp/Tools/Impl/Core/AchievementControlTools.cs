using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Config;
using OniMcp.Support;
using Steamworks;

namespace OniMcp.Tools
{
    internal static class AchievementControlTools
    {
        private const uint AppId = 457140;
        private static Callback<UserStatsStored_t> storedCallback;
        private static Callback<UserStatsReceived_t> receivedCallback;
        private static int operation;
        private static int storeOperation;
        private static int refreshOperation;
        private static bool storePending;
        private static bool refreshPending;
        private static string storeRequestedUtc;
        private static string storeCompletedUtc;
        private static string storeResult;
        private static string refreshRequestedUtc;
        private static string refreshCompletedUtc;
        private static string refreshResult;
        private static string victoryStartedUtc;
        private static Game victoryGame;

        internal static CallToolResult Handle(JObject args)
        {
            string action = (args?["action"]?.ToString() ?? "").Trim().ToLowerInvariant();
            if (!CheatAccessPolicy.Validate("achievements", action, OniMcpOptions.Current.EnableCheats, out string cheatError))
                return CallToolResult.Error(cheatError);
            if (action != "status" && action != "refresh" && action != "unlock_all" && action != "victory")
                return CallToolResult.Error("achievements action must be status, refresh, unlock_all, or victory.");
            if (!SteamManager.Initialized || SteamUtils.GetAppID().m_AppId != AppId)
                return CallToolResult.Error("The Oxygen Not Included Steam session is not initialized.");
            EnsureCallbacks();

            if (action == "status")
                return Result(Status());
            if (!SteamUser.BLoggedOn())
                return CallToolResult.Error("Steam is offline; connect the existing account before changing or refreshing achievements.");
            if (storePending || refreshPending)
                return CallToolResult.Error("A Steam stats operation is pending; poll achievements/status before another operation.");

            if (action == "refresh")
            {
                refreshOperation = ++operation;
                refreshRequestedUtc = System.DateTime.UtcNow.ToString("O");
                refreshCompletedUtc = null;
                refreshResult = null;
                refreshPending = true;
                bool queued = SteamUserStats.RequestCurrentStats();
                if (!queued)
                {
                    refreshPending = false;
                    refreshResult = "request_rejected";
                }
                return Result(Status());
            }

            var tracker = SaveGame.Instance?.ColonyAchievementTracker;
            if (Game.Instance == null || tracker == null || SpeedControlScreen.Instance == null)
                return CallToolResult.Error("Load a colony before changing its achievements or playing its ending.");
            if (!SpeedControlScreen.Instance.IsPaused)
                return CallToolResult.Error("Pause the colony before changing achievements.");
            if (args?["confirm"]?.Type != JTokenType.Boolean || !args.Value<bool>("confirm"))
                return CallToolResult.Error("This explicitly cheats achievement progress. Use confirm=true only with the player's authorization.");

            if (action == "victory")
            {
                ColonyAchievementStatus thriving;
                if (!tracker.achievements.TryGetValue("Thriving", out thriving) || !thriving.success || thriving.failed)
                    return CallToolResult.Error("The Thriving colony achievement must be complete before playing its ending.");
                if (victoryGame == Game.Instance && victoryStartedUtc != null)
                    return CallToolResult.Error("The native Thriving ending was already started in this game process.");
                victoryGame = Game.Instance;
                victoryStartedUtc = System.DateTime.UtcNow.ToString("O");
                ThrivingSequence.Start(tracker);
                UnityEngine.Debug.Log("[OniMcp] Started native Thriving victory sequence.");
                return Result(Status());
            }

            JObject platformBefore = PlatformStatus();
            if (platformBefore.Value<int>("total") == 0 || ((JArray)platformBefore["readFailures"]).Count != 0)
                return CallToolResult.Error("Steam achievement enumeration is incomplete; no achievement changes were made.");

            var colonyChanged = new JArray();
            foreach (var achievement in Db.Get().ColonyAchievements.resources)
            {
                if (achievement.Disabled || !achievement.IsValidForSave())
                    continue;
                ColonyAchievementStatus state;
                if (!tracker.achievements.TryGetValue(achievement.Id, out state))
                    continue;
                if (!state.success || state.failed)
                {
                    tracker.DebugTriggerAchievement(achievement.Id);
                    if (!tracker.achievementsToDisplay.Contains(achievement.Id))
                        tracker.achievementsToDisplay.Add(achievement.Id);
                    colonyChanged.Add(achievement.Id);
                }
            }

            var platformChanged = new JArray();
            var platformWriteFailures = new JArray();
            foreach (string achievementId in ((JArray)platformBefore["missing"]).Values<string>())
            {
                if (SteamUserStats.SetAchievement(achievementId))
                    platformChanged.Add(achievementId);
                else
                    platformWriteFailures.Add(achievementId);
            }

            storeOperation = ++operation;
            storeRequestedUtc = System.DateTime.UtcNow.ToString("O");
            storeCompletedUtc = null;
            storeResult = null;
            storePending = true;
            bool storeQueued = SteamUserStats.StoreStats();
            if (!storeQueued)
            {
                storePending = false;
                storeResult = "request_rejected";
            }
            UnityEngine.Debug.LogFormat("[OniMcp] Explicit achievement cheat operation {0}: colony={1}, platform={2}, failed={3}, storeQueued={4}",
                storeOperation, colonyChanged.Count, platformChanged.Count, platformWriteFailures.Count, storeQueued);
            var result = Status();
            result["cheatApplied"] = true;
            result["colonyChanged"] = colonyChanged;
            result["platformChanged"] = platformChanged;
            result["platformWriteFailures"] = platformWriteFailures;
            result["storeQueued"] = storeQueued;
            result["colonySaved"] = false;
            return Result(result);
        }

        private static void EnsureCallbacks()
        {
            if (storedCallback == null)
                storedCallback = Callback<UserStatsStored_t>.Create(data =>
                {
                    if (data.m_nGameID != AppId || !storePending)
                        return;
                    storePending = false;
                    storeCompletedUtc = System.DateTime.UtcNow.ToString("O");
                    storeResult = data.m_eResult.ToString();
                    UnityEngine.Debug.LogFormat("[OniMcp] Achievement StoreStats operation {0}: {1}", storeOperation, storeResult);
                });
            if (receivedCallback == null)
                receivedCallback = Callback<UserStatsReceived_t>.Create(data =>
                {
                    if (data.m_nGameID != AppId || data.m_steamIDUser != SteamUser.GetSteamID() || !refreshPending)
                        return;
                    refreshPending = false;
                    refreshCompletedUtc = System.DateTime.UtcNow.ToString("O");
                    refreshResult = data.m_eResult.ToString();
                    UnityEngine.Debug.LogFormat("[OniMcp] Achievement stats refresh operation {0}: {1}", refreshOperation, refreshResult);
                });
        }

        private static JObject Status()
        {
            return new JObject
            {
                ["appId"] = AppId,
                ["cheatsEnabled"] = OniMcpOptions.Current.EnableCheats,
                ["steamOnline"] = SteamUser.BLoggedOn(),
                ["platform"] = PlatformStatus(),
                ["colony"] = ColonyStatus(),
                ["store"] = new JObject
                {
                    ["operation"] = storeOperation,
                    ["pending"] = storePending,
                    ["requestedUtc"] = storeRequestedUtc,
                    ["completedUtc"] = storeCompletedUtc,
                    ["result"] = storeResult
                },
                ["refresh"] = new JObject
                {
                    ["operation"] = refreshOperation,
                    ["pending"] = refreshPending,
                    ["requestedUtc"] = refreshRequestedUtc,
                    ["completedUtc"] = refreshCompletedUtc,
                    ["result"] = refreshResult
                },
                ["nativeVictorySequenceStartedUtc"] = victoryGame == Game.Instance ? victoryStartedUtc : null,
                ["videoScreenActive"] = UnityEngine.Object.FindFirstObjectByType<VideoScreen>()?.isActiveAndEnabled ?? false
            };
        }

        private static JObject PlatformStatus()
        {
            uint total = SteamUserStats.GetNumAchievements();
            var missing = new JArray();
            var readFailures = new JArray();
            var unlockedIds = new JArray();
            var unlockTimes = new JObject();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (uint index = 0; index < total; index++)
            {
                string name = SteamUserStats.GetAchievementName(index);
                bool unlocked;
                uint unlockTime;
                if (string.IsNullOrEmpty(name) || !names.Add(name)
                    || !SteamUserStats.GetAchievementAndUnlockTime(name, out unlocked, out unlockTime))
                {
                    readFailures.Add(name ?? ("index:" + index));
                    continue;
                }
                if (unlocked)
                {
                    unlockedIds.Add(name);
                    unlockTimes[name] = unlockTime;
                }
                else
                    missing.Add(name);
            }
            return new JObject
            {
                ["total"] = total,
                ["unlocked"] = unlockedIds.Count,
                ["allUnlocked"] = total > 0 && unlockedIds.Count == total && readFailures.Count == 0,
                ["missing"] = missing,
                ["readFailures"] = readFailures,
                ["unlockedIds"] = unlockedIds,
                ["unlockTimes"] = unlockTimes
            };
        }

        private static JObject ColonyStatus()
        {
            var tracker = SaveGame.Instance?.ColonyAchievementTracker;
            if (Game.Instance == null || tracker == null)
                return new JObject { ["loaded"] = false };
            var missing = new JArray();
            var completedIds = new JArray();
            var victories = new JArray();
            int total = 0;
            foreach (var achievement in Db.Get().ColonyAchievements.resources)
            {
                if (achievement.Disabled || !achievement.IsValidForSave())
                    continue;
                total++;
                ColonyAchievementStatus state;
                bool completed = tracker.achievements.TryGetValue(achievement.Id, out state) && state.success && !state.failed;
                if (completed)
                    completedIds.Add(achievement.Id);
                else
                    missing.Add(achievement.Id);
                if (achievement.isVictoryCondition)
                    victories.Add(new JObject
                    {
                        ["id"] = achievement.Id,
                        ["platformId"] = achievement.platformAchievementId,
                        ["completed"] = completed
                    });
            }
            return new JObject
            {
                ["loaded"] = true,
                ["cycle"] = GameUtil.GetCurrentCycle(),
                ["paused"] = SpeedControlScreen.Instance != null && SpeedControlScreen.Instance.IsPaused,
                ["total"] = total,
                ["completed"] = completedIds.Count,
                ["allCompleted"] = total > 0 && completedIds.Count == total,
                ["missing"] = missing,
                ["completedIds"] = completedIds,
                ["victories"] = victories,
                ["sandboxEnabled"] = SaveGame.Instance.sandboxEnabled,
                ["debugWasUsed"] = Game.Instance.debugWasUsed,
                ["instantBuildMode"] = DebugHandler.InstantBuildMode
            };
        }

        private static CallToolResult Result(JObject result)
        {
            return CallToolResult.Text(JsonConvert.SerializeObject(result, McpJsonUtil.Settings));
        }
    }
}
