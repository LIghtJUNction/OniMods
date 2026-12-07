using System;
using System.Collections.Generic;
using Neighbor = OniMcp.Tools.UtilityConnectionEditPolicy.Neighbor;

namespace OniMcp.Tools
{
    internal static class UtilityConnectionEditPolicyRegression
    {
        private const int Root = 55;
        private const UtilityConnections None = (UtilityConnections)0;
        private const UtilityConnections Unknown = (UtilityConnections)16;
        private static readonly UtilityConnections[] Directions = {
            UtilityConnections.Left, UtilityConnections.Right, UtilityConnections.Up, UtilityConnections.Down
        };
        private static readonly UtilityConnections[] Opposites = {
            UtilityConnections.Right, UtilityConnections.Left, UtilityConnections.Down, UtilityConnections.Up
        };
        private static readonly int[] Offsets = { -1, 1, 10, -10 };

        internal static int Run()
        {
            int checks = 0;

            // Prove that the fake has the troublesome native behavior: writes
            // add reciprocal physical bits but neither clear them nor persist
            // the peer's changed mask automatically.
            var raw = NewT(false);
            raw.Write(Root, UtilityConnections.Right);
            Require((raw.Physical[56] & UtilityConnections.Left) != None, "fake must add reverse physical bit");
            Require((raw.Saved[56] & UtilityConnections.Left) == None, "fake must not save a peer incidentally");
            raw.Write(Root, None);
            Require((raw.Physical[56] & UtilityConnections.Left) != None, "fake must retain stale reverse bit");
            checks++;

            foreach (bool reverse in new[] { false, true })
            {
                var add = NewT(false);
                Dictionary<int, UtilityConnections> patch = Plan(add, None, UtilityConnections.Right);
                Require(patch.Count == 2, "addition must explicitly patch both ends");
                Require(add.Writes == 0, "planning must perform zero native writes");
                add.Apply(patch, reverse);
                add.CheckConverged();
                Require(add.Saved[56] == (UtilityConnections.Left | UtilityConnections.Up | UtilityConnections.Down),
                    "addition must preserve neighbor T branches");
                checks++;

                int written = add.Writes;
                patch = Plan(add, UtilityConnections.Right, UtilityConnections.Right);
                Require(patch.Count == 0, "repeated valid request must be empty");
                add.Apply(patch, reverse);
                Require(add.Writes == written, "idempotent request must not write");
                add.CheckConverged();
                checks++;

                var remove = NewT(true);
                remove.Seed(Root, UtilityConnections.Right | UtilityConnections.Up);
                remove.Seed(65, UtilityConnections.Down);
                patch = Plan(remove, remove.Physical[Root], UtilityConnections.Up);
                Require(patch.Count == 2, "removal must patch both ends");
                remove.Apply(patch, reverse);
                remove.CheckConverged();
                Require(remove.Saved[Root] == UtilityConnections.Up, "root branch must survive removal");
                Require(remove.Saved[56] == (UtilityConnections.Up | UtilityConnections.Down),
                    "peer T branches must survive removal");
                checks++;
            }

            var repair = NewCross();
            repair.Seed(Root, UtilityConnections.Right);
            var repairPatch = Plan(repair, UtilityConnections.Right, UtilityConnections.Right);
            Require(repairPatch.Count == 1 && repairPatch.ContainsKey(56), "repair must patch missing reverse only");
            repair.Apply(repairPatch, false);
            repair.CheckConverged();
            checks++;

            var stale = NewCross();
            stale.Seed(56, UtilityConnections.Left);
            var stalePatch = Plan(stale, None, None);
            Require(stalePatch.Count == 1 && stalePatch[56] == None, "stale reverse must be removed");
            stale.Apply(stalePatch, false);
            stale.CheckConverged();
            checks++;

            var kept = NewT(true);
            var keptPatch = Plan(kept, UtilityConnections.Right, UtilityConnections.Right,
                kept.Neighbors(UtilityConnections.Right));
            Require(keptPatch.Count == 0, "CanAdd=false must not reject a retained reciprocal edge");
            kept.CheckConverged();
            checks++;

            var missing = NewCross();
            missing.Physical.Remove(65);
            missing.Saved.Remove(65);
            Rejected(missing, None, UtilityConnections.Right | UtilityConnections.Up, missing.Neighbors());
            checks++;

            var denied = NewCross();
            Rejected(denied, None, UtilityConnections.Right, denied.Neighbors(UtilityConnections.Right));
            checks++;

            var deniedRepair = NewCross();
            deniedRepair.Seed(Root, UtilityConnections.Right);
            Rejected(deniedRepair, UtilityConnections.Right, UtilityConnections.Right,
                deniedRepair.Neighbors(UtilityConnections.Right));
            checks++;

            var orphan = NewCross();
            orphan.Seed(Root, UtilityConnections.Right);
            orphan.Physical.Remove(56);
            orphan.Saved.Remove(56);
            Rejected(orphan, UtilityConnections.Right, UtilityConnections.Right, orphan.Neighbors());
            var orphanPatch = Plan(orphan, UtilityConnections.Right, None);
            Require(orphanPatch.Count == 1 && orphanPatch.ContainsKey(Root), "orphan removal must touch only root");
            orphan.Apply(orphanPatch, false);
            orphan.CheckConverged();
            checks++;

            var invalid = NewCross();
            Rejected(invalid, None, Unknown, invalid.Neighbors());
            Rejected(invalid, Unknown, None, invalid.Neighbors());
            var bad = invalid.Neighbors();
            bad[1] = new Neighbor(56, UtilityConnections.Right, UtilityConnections.Left, true, Unknown, true);
            Rejected(invalid, None, None, bad);
            checks += 3;

            bad = invalid.Neighbors();
            bad[1] = new Neighbor(56, UtilityConnections.Right | UtilityConnections.Up,
                UtilityConnections.Left, true, None, true);
            Rejected(invalid, None, None, bad);
            bad = invalid.Neighbors();
            bad[1] = new Neighbor(56, UtilityConnections.Right, UtilityConnections.Up, true, None, true);
            Rejected(invalid, None, None, bad);
            bad = invalid.Neighbors();
            bad[1] = bad[0];
            Rejected(invalid, None, None, bad);
            bad = invalid.Neighbors();
            bad[2] = new Neighbor(56, UtilityConnections.Up, UtilityConnections.Down, true, None, true);
            Rejected(invalid, None, None, bad);
            bad = invalid.Neighbors();
            bad[1] = new Neighbor(Root, UtilityConnections.Right, UtilityConnections.Left, true, None, true);
            Rejected(invalid, None, None, bad);
            Rejected(invalid, None, None, null);
            bad = invalid.Neighbors();
            bad.RemoveAt(3);
            Rejected(invalid, None, None, bad);
            checks += 7;

            var isolated = new NativeAddOnlyFake();
            isolated.Seed(Root, None);
            var isolatedNeighbors = new List<Neighbor>();
            for (int i = 0; i < Directions.Length; i++)
                isolatedNeighbors.Add(new Neighbor(-1, Directions[i], Opposites[i], false, None, false));
            Require(Plan(isolated, None, None, isolatedNeighbors).Count == 0,
                "missing boundary cells may share the invalid-cell sentinel");
            checks++;

            return checks;
        }

        private static Dictionary<int, UtilityConnections> Plan(NativeAddOnlyFake fake,
            UtilityConnections before, UtilityConnections desired, IReadOnlyList<Neighbor> neighbors = null)
        {
            Dictionary<int, UtilityConnections> patch;
            string error;
            int writesBefore = fake.Writes;
            bool result = UtilityConnectionEditPolicy.TryPlan(Root, before, desired,
                neighbors ?? fake.Neighbors(), out patch, out error);
            Require(result && error == null, "valid plan rejected: " + error);
            Require(fake.Writes == writesBefore, "planning wrote native state");
            return patch;
        }

        private static void Rejected(NativeAddOnlyFake fake, UtilityConnections before,
            UtilityConnections desired, IReadOnlyList<Neighbor> neighbors)
        {
            Dictionary<int, UtilityConnections> patch;
            string error;
            int writesBefore = fake.Writes;
            bool result = UtilityConnectionEditPolicy.TryPlan(Root, before, desired, neighbors, out patch, out error);
            Require(!result && !String.IsNullOrWhiteSpace(error), "invalid plan must reject with an error");
            Require(patch != null && patch.Count == 0, "rejection must not leak partial patches");
            fake.Apply(patch, false);
            Require(fake.Writes == writesBefore, "rejected plan must cause zero writes");
        }

        private static NativeAddOnlyFake NewCross()
        {
            var fake = new NativeAddOnlyFake();
            foreach (int cell in new[] { Root, 54, 56, 65, 45 })
                fake.Seed(cell, None);
            return fake;
        }

        private static NativeAddOnlyFake NewT(bool connectedToRoot)
        {
            var fake = NewCross();
            fake.Seed(Root, connectedToRoot ? UtilityConnections.Right : None);
            fake.Seed(56, UtilityConnections.Up | UtilityConnections.Down
                | (connectedToRoot ? UtilityConnections.Left : None));
            fake.Seed(66, UtilityConnections.Down);
            fake.Seed(46, UtilityConnections.Up);
            return fake;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException("UtilityConnectionEditPolicy regression failed: " + message);
        }

        private sealed class NativeAddOnlyFake
        {
            internal readonly Dictionary<int, UtilityConnections> Saved = new Dictionary<int, UtilityConnections>();
            internal readonly Dictionary<int, UtilityConnections> Physical = new Dictionary<int, UtilityConnections>();
            internal int Writes { get; private set; }

            internal void Seed(int cell, UtilityConnections mask)
            {
                Saved[cell] = mask;
                Physical[cell] = mask;
            }

            internal List<Neighbor> Neighbors(UtilityConnections cannotAdd = None)
            {
                var result = new List<Neighbor>();
                for (int i = 0; i < Directions.Length; i++)
                {
                    int cell = Root + Offsets[i];
                    UtilityConnections mask;
                    bool existing = Physical.TryGetValue(cell, out mask);
                    result.Add(new Neighbor(cell, Directions[i], Opposites[i], existing, mask,
                        existing && (cannotAdd & Directions[i]) == None));
                }
                return result;
            }

            internal void Write(int cell, UtilityConnections mask)
            {
                Require(Physical.ContainsKey(cell), "fake cannot write an absent node");
                Writes++;
                Saved[cell] = mask;
                Physical[cell] = mask;
                for (int i = 0; i < Directions.Length; i++)
                {
                    int other = cell + Offsets[i];
                    if ((mask & Directions[i]) != None && Physical.ContainsKey(other))
                        Physical[other] |= Opposites[i];
                }
            }

            internal void Apply(Dictionary<int, UtilityConnections> patch, bool reverse)
            {
                var ordered = new List<KeyValuePair<int, UtilityConnections>>(patch);
                ordered.Sort((a, b) => a.Key.CompareTo(b.Key));
                if (reverse)
                    ordered.Reverse();
                foreach (var item in ordered)
                    Write(item.Key, item.Value);
            }

            internal void CheckConverged()
            {
                foreach (var item in Physical)
                {
                    Require(Saved[item.Key] == item.Value, "physical and saved masks must match");
                    for (int i = 0; i < Directions.Length; i++)
                    {
                        int other = item.Key + Offsets[i];
                        bool forward = (item.Value & Directions[i]) != None;
                        UtilityConnections peer;
                        bool exists = Physical.TryGetValue(other, out peer);
                        bool backward = exists && (peer & Opposites[i]) != None;
                        Require(forward == backward, "physical masks must be reciprocal");
                        if (exists)
                            Require(((Saved[item.Key] & Directions[i]) != None)
                                == ((Saved[other] & Opposites[i]) != None), "saved masks must be reciprocal");
                    }
                }
            }
        }
    }
}
