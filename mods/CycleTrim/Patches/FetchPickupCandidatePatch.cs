using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using CycleTrim.Core;
using HarmonyLib;

namespace CycleTrim.Patches
{
    internal static class FetchPickupCandidatePatch
    {
        private const string FastTrackPatchType =
            "PeterHan.FastTrack.GamePatches.FetchManagerFastUpdate";
        private const string EfficientSupplyType =
            "PeterHan.EfficientFetch.EfficientFetchManager";
        // QualityOfLifeONI@3709f6c985fc2a73836679da7a924a873c320d67 bundled
        // the same Efficient Fetch semantics under its own namespace.
        private const string BundledEfficientFetchType =
            "QualityOfLifeONI.EfficientFetchManager";
        private const string NoWasteWantPatchType =
            "PeterHan.NoWasteWant.NoWasteWantPatches";
        private static readonly Comparison<FetchManager.Pickup> FinalPickupOrder =
            CompareIncludingPriority;
        private static bool installAttempted;
        private static bool installRequested;

        private readonly struct PickupKey : IEquatable<PickupKey>
        {
            private readonly int tagBitsHash;
            private readonly int masterPriority;

            internal PickupKey(int tagBitsHash, int masterPriority)
            {
                this.tagBitsHash = tagBitsHash;
                this.masterPriority = masterPriority;
            }

            public bool Equals(PickupKey other)
            {
                return tagBitsHash == other.tagBitsHash
                    && masterPriority == other.masterPriority;
            }

            public override bool Equals(object value)
            {
                return value is PickupKey other && Equals(other);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public override int GetHashCode()
            {
                unchecked
                {
                    // Direct slots use the low six bits. Mix in the high tag
                    // bytes too, while keeping consecutive priorities distinct.
                    uint tag = (uint)tagBitsHash;
                    tag ^= tag >> 16;
                    tag ^= tag >> 8;
                    return (int)(tag * 397u) + masterPriority;
                }
            }
        }

        internal static void InstallAfterAllModsLoaded(Harmony harmony)
        {
            if (harmony == null)
            {
                throw new ArgumentNullException(nameof(harmony));
            }

            if (installAttempted)
            {
                return;
            }

            installAttempted = true;
            if (!CycleTrimPatchOptions.OptimizePickupCandidates
                || !IsFastTrackAbsent()
                || AccessTools.TypeByName(
                    FetchPatchCompatibility
                        .DeliveryTemperatureLimitSupercooledPickupGroupingType) != null)
            {
                return;
            }

            var target = ResolveTargetMethod();
            if (HasDeliveryTemperatureLimitTranspiler(target))
            {
                return;
            }

            installRequested = true;
            harmony.CreateClassProcessor(typeof(UpdatePickupsPatch)).Patch();
        }

        private static bool IsFastTrackAbsent()
        {
            return AccessTools.TypeByName(FastTrackPatchType) == null;
        }

        [HarmonyPatch]
        private static class UpdatePickupsPatch
        {
            // This patch is deliberately withheld from the initial PatchAll. The
            // loaded-mod graph is complete in OnAllModsLoaded, allowing CycleTrim
            // to avoid installing a skipping Prefix when a known fetch owner needs
            // the original UpdatePickups body to remain authoritative.
            private static bool Prepare()
            {
                if (!installRequested)
                {
                    return false;
                }

                if (!CycleTrimPatchOptions.OptimizePickupCandidates)
                    return false;
                if (!FetchPatchActivationPolicy.AllowsCycleTrimReplacement(
                        AccessTools.TypeByName(EfficientSupplyType) != null,
                        AccessTools.TypeByName(BundledEfficientFetchType) != null))
                {
                    return false;
                }

                // Waste Not, Want Not reverses the vanilla freshness comparator. This replacement
                // cannot preserve that transpiler safely, so leave the original method in control.
                if (AccessTools.TypeByName(NoWasteWantPatchType) != null)
                {
                    return false;
                }

                return AccessTools.TypeByName(FastTrackPatchType) == null;
            }

            private static MethodBase TargetMethod()
            {
                return ResolveTargetMethod();
            }

            private static bool Prefix(
                FetchManager.FetchablesByPrefabId __instance,
                Navigator worker_navigator,
                int worker,
                Dictionary<int, int> ___cellCosts)
            {
                // Capture once, including across callbacks and nested updates.
                var compact = FetchLayoutExperiment.Compact;
                FetchLayoutExperiment.RecordUpdate(compact);
                if (compact)
                    return UpdateCompact(__instance, worker_navigator, worker, ___cellCosts);

                var candidates = ThreadLocalObjectPool<PickupWinners>.Rent();
                try
                {
                    ___cellCosts.Clear();
                    __instance.finalPickups.Clear();
                    foreach (var fetchable in Jlib.Runtime.FetchWorkIndex.GetCandidates(__instance, worker_navigator))
                    {
                        var pickupable = fetchable.pickupable;
                        if (!pickupable.CouldBePickedUpByMinion(worker))
                        {
                            continue;
                        }

                        var cell = pickupable.cachedCell;
                        if (!___cellCosts.TryGetValue(cell, out var pathCost))
                        {
                            pathCost = pickupable.GetNavigationCost(worker_navigator, cell);
                            ___cellCosts[cell] = pathCost;
                        }

                        if (pathCost == -1)
                        {
                            continue;
                        }

                        candidates.Consider(fetchable, (ushort)pathCost);
                    }

                    candidates.AppendTo(__instance.finalPickups);
                    SortIfNeeded(__instance.finalPickups);
                    return false;
                }
                finally
                {
                    candidates.Clear();
                    ThreadLocalObjectPool<PickupWinners>.Return(candidates);
                }
            }

            // Each slot holds one exact (tag, priority) group. Collisions use
            // the dictionary, so the slot count affects cost, never grouping.
            private sealed class PickupWinners
            {
                private const int SlotCount = 64;
                private readonly FetchManager.Pickup[] slots = new FetchManager.Pickup[SlotCount];
                private readonly int[] used = new int[SlotCount];
                private readonly Dictionary<PickupKey, FetchManager.Pickup> overflow =
                    new Dictionary<PickupKey, FetchManager.Pickup>();
                private int count;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal void Consider(FetchManager.Fetchable item, ushort cost)
                {
                    var key = new PickupKey(item.tagBitsHash, item.masterPriority);
                    int index = key.GetHashCode() & (SlotCount - 1);
                    ref var winner = ref slots[index];
                    if (ReferenceEquals(winner.pickupable, null))
                        used[count++] = index;
                    else if (winner.tagBitsHash != item.tagBitsHash || winner.masterPriority != item.masterPriority)
                    {
                        if (!overflow.TryGetValue(key, out var other) ||
                            IsBetter(cost, item.foodQuality, item.freshness, in other))
                            overflow[key] = Pickup(item, cost);
                        return;
                    }
                    else if (!IsBetter(cost, item.foodQuality, item.freshness, in winner))
                        return;
                    winner = Pickup(item, cost);
                }

                internal void AppendTo(List<FetchManager.Pickup> result)
                {
                    for (int i = 0; i < count; i++) result.Add(slots[used[i]]);
                    if (overflow.Count != 0) result.AddRange(overflow.Values);
                }

                internal void Clear()
                {
                    for (int i = 0; i < count; i++) slots[used[i]] = default;
                    count = 0;
                    overflow.Clear();
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static FetchManager.Pickup Pickup(FetchManager.Fetchable item, ushort cost)
            {
                return new FetchManager.Pickup {
                    pickupable = item.pickupable, tagBitsHash = item.tagBitsHash,
                    PathCost = cost, masterPriority = item.masterPriority,
                    freshness = item.freshness, foodQuality = item.foodQuality
                };
            }

            private static bool UpdateCompact(
                FetchManager.FetchablesByPrefabId instance,
                Navigator navigator,
                int worker,
                Dictionary<int, int> cellCosts)
            {
                var candidates = ThreadLocalObjectPool<
                    FetchCandidateBuffer<PickupKey, FetchManager.Pickup>>.Rent();
                try
                {
                    cellCosts.Clear();
                    instance.finalPickups.Clear();
                    foreach (var fetchable in Jlib.Runtime.FetchWorkIndex.GetCandidates(instance, navigator))
                    {
                        var pickupable = fetchable.pickupable;
                        if (!pickupable.CouldBePickedUpByMinion(worker))
                            continue;

                        var cell = pickupable.cachedCell;
                        if (!cellCosts.TryGetValue(cell, out var pathCost))
                        {
                            pathCost = pickupable.GetNavigationCost(navigator, cell);
                            cellCosts[cell] = pathCost;
                        }
                        if (pathCost == -1)
                            continue;

                        var pickup = Pickup(fetchable, (ushort)pathCost);
                        var key = new PickupKey(pickup.tagBitsHash, pickup.masterPriority);
                        if (!candidates.TryGetIndex(key, out var index))
                            candidates.Add(key, pickup);
                        else if (IsBetter(pickup.PathCost, pickup.foodQuality, pickup.freshness, candidates[index]))
                            candidates[index] = pickup;
                    }

                    candidates.AppendTo(instance.finalPickups);
                    SortIfNeeded(instance.finalPickups);
                    return false;
                }
                finally
                {
                    candidates.Clear();
                    ThreadLocalObjectPool<
                        FetchCandidateBuffer<PickupKey, FetchManager.Pickup>>.Return(candidates);
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static bool IsBetter(ushort cost, int quality, int freshness, in FetchManager.Pickup current)
            {
                if (cost != current.PathCost) return cost < current.PathCost;
                if (quality != current.foodQuality) return quality > current.foodQuality;
                return freshness > current.freshness;
            }
        }

        private static MethodBase ResolveTargetMethod()
        {
            return AccessTools.Method(
                    typeof(FetchManager.FetchablesByPrefabId),
                    "UpdatePickups",
                    new[] { typeof(Navigator), typeof(int) })
                ?? throw new InvalidOperationException(
                    "CycleTrim could not find FetchablesByPrefabId.UpdatePickups(Navigator, int).");
        }

        private static bool HasDeliveryTemperatureLimitTranspiler(MethodBase target)
        {
            var patchInfo = Harmony.GetPatchInfo(target);
            if (patchInfo == null)
            {
                return false;
            }

            foreach (var patch in patchInfo.Transpilers)
            {
                var patchMethod = patch.PatchMethod;
                var declaringType = patchMethod == null ? null : patchMethod.DeclaringType;
                if (FetchPatchCompatibility.IsDeliveryTemperatureLimitTranspiler(
                    declaringType == null ? null : declaringType.FullName))
                {
                    return true;
                }
            }

            return false;
        }

        private static void SortIfNeeded(List<FetchManager.Pickup> result)
        {
            // Check the published list, including any earlier callback output.
            // Keep Sort for callback ties, since List.Sort can permute equal items.
            if (result.Count < 2) return;
            var previous = result[0];
            for (int i = 1; i < result.Count; i++)
            {
                var current = result[i];
                if (CompareIncludingPriority(previous, current) >= 0)
                {
                    result.Sort(FinalPickupOrder);
                    return;
                }
                previous = current;
            }
        }

        private static int CompareIncludingPriority(
            FetchManager.Pickup left,
            FetchManager.Pickup right)
        {
            var order = left.tagBitsHash.CompareTo(right.tagBitsHash);
            if (order != 0)
            {
                return order;
            }

            order = right.masterPriority.CompareTo(left.masterPriority);
            if (order != 0)
            {
                return order;
            }

            order = left.PathCost.CompareTo(right.PathCost);
            if (order != 0)
            {
                return order;
            }

            order = right.foodQuality.CompareTo(left.foodQuality);
            return order != 0 ? order : right.freshness.CompareTo(left.freshness);
        }
    }
}
