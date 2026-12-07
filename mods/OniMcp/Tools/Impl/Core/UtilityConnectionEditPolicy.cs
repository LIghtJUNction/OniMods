using System;
using System.Collections.Generic;

namespace OniMcp.Tools
{
    /// <summary>
    /// Plans reciprocal connection-mask edits without touching the game.
    /// The caller supplies one coherent (possibly virtual) four-neighbor
    /// snapshot and commits every returned node in one safe main-thread phase.
    /// </summary>
    internal static class UtilityConnectionEditPolicy
    {
        private const UtilityConnections AllDirections = UtilityConnections.Left
            | UtilityConnections.Right | UtilityConnections.Up | UtilityConnections.Down;

        internal readonly struct Neighbor
        {
            internal int Cell { get; }
            internal UtilityConnections Direction { get; }
            internal UtilityConnections Opposite { get; }
            internal bool Existing { get; }
            internal UtilityConnections CurrentMask { get; }
            internal bool CanAdd { get; }

            internal Neighbor(int cell, UtilityConnections direction, UtilityConnections opposite,
                bool existing, UtilityConnections currentMask, bool canAdd)
            {
                Cell = cell;
                Direction = direction;
                Opposite = opposite;
                Existing = existing;
                CurrentMask = currentMask;
                CanAdd = canAdd;
            }
        }

        internal static bool TryPlan(int rootCell, UtilityConnections beforeMask,
            UtilityConnections desiredMask, IReadOnlyList<Neighbor> neighbors,
            out Dictionary<int, UtilityConnections> updates, out string error)
        {
            updates = new Dictionary<int, UtilityConnections>();
            error = null;
            if (rootCell < 0)
                return Reject("The root cell is invalid.", out error);
            if (HasUnknownBits(beforeMask) || HasUnknownBits(desiredMask))
                return Reject("Unknown connection flags in the root mask.", out error);
            if (neighbors == null || neighbors.Count != 4)
                return Reject("Exactly four neighbor records are required.", out error);

            UtilityConnections seenDirections = (UtilityConnections)0;
            var existingCells = new HashSet<int>();

            // Validate everything before producing even one patch. In
            // particular, a late invalid neighbor cannot leave partial edits.
            for (int i = 0; i < neighbors.Count; i++)
            {
                Neighbor neighbor = neighbors[i];
                UtilityConnections expectedOpposite;
                if (!TryGetOpposite(neighbor.Direction, out expectedOpposite)
                    || neighbor.Opposite != expectedOpposite)
                    return Reject("A neighbor has an invalid direction or opposite direction.", out error);
                if ((seenDirections & neighbor.Direction) != (UtilityConnections)0)
                    return Reject("Duplicate neighbor direction.", out error);
                seenDirections |= neighbor.Direction;
                if (HasUnknownBits(neighbor.CurrentMask))
                    return Reject("Unknown connection flags in a neighbor mask.", out error);
                if (neighbor.Existing && (neighbor.Cell < 0 || neighbor.Cell == rootCell
                    || !existingCells.Add(neighbor.Cell)))
                    return Reject("An existing neighbor has an invalid or duplicate cell.", out error);

                bool wanted = (desiredMask & neighbor.Direction) != (UtilityConnections)0;
                if (!wanted)
                    continue;
                if (!neighbor.Existing)
                    return Reject("A requested connection has no existing neighbor.", out error);

                bool rootHadEdge = (beforeMask & neighbor.Direction) != (UtilityConnections)0;
                bool neighborHadEdge = (neighbor.CurrentMask & neighbor.Opposite) != (UtilityConnections)0;
                if ((!rootHadEdge || !neighborHadEdge) && !neighbor.CanAdd)
                    return Reject("A requested connection cannot be added to its neighbor.", out error);
            }

            if (seenDirections != AllDirections)
                return Reject("The neighbor records do not cover all four directions.", out error);

            if (beforeMask != desiredMask)
                updates.Add(rootCell, desiredMask);

            for (int i = 0; i < neighbors.Count; i++)
            {
                Neighbor neighbor = neighbors[i];
                if (!neighbor.Existing)
                    continue;

                // Change only the neighbor's bit that points at this root.
                // This also repairs an existing one-sided edge or removes a
                // stale reverse bit even when the root mask itself is unchanged.
                UtilityConnections target = (desiredMask & neighbor.Direction) != (UtilityConnections)0
                    ? neighbor.CurrentMask | neighbor.Opposite
                    : neighbor.CurrentMask & ~neighbor.Opposite;
                if (target != neighbor.CurrentMask)
                    updates.Add(neighbor.Cell, target);
            }

            // The native setter may incidentally alter a peer's effective mask.
            // The adapter must still write ALL planned nodes, including peers
            // whose effective value now matches, so their saved masks are set.
            return true;
        }

        private static bool HasUnknownBits(UtilityConnections mask)
        {
            return (mask & ~AllDirections) != (UtilityConnections)0;
        }

        private static bool TryGetOpposite(UtilityConnections direction, out UtilityConnections opposite)
        {
            switch (direction)
            {
                case UtilityConnections.Left: opposite = UtilityConnections.Right; return true;
                case UtilityConnections.Right: opposite = UtilityConnections.Left; return true;
                case UtilityConnections.Up: opposite = UtilityConnections.Down; return true;
                case UtilityConnections.Down: opposite = UtilityConnections.Up; return true;
                default: opposite = (UtilityConnections)0; return false;
            }
        }

        private static bool Reject(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
