using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OniMcp.Tools
{
    /// <summary>
    /// Updates physical utility masks through the component that persists them.
    /// Called synchronously by the MCP main-thread handler: no frame or network
    /// rebuild may be yielded between the two ends of an edge.
    /// </summary>
    internal static class SandboxUtilityConnections
    {
        private sealed class Node
        {
            internal int Cell;
            internal BuildingDef Def;
            internal KAnimGraphTileVisualizer Visual;
            internal IUtilityNetworkMgr Manager;
            internal UtilityConnections Before;
        }

        private sealed class Plan
        {
            internal Node Root;
            internal UtilityConnections Desired;
            internal Dictionary<int, Node> Nodes;
            internal Dictionary<int, UtilityConnections> Updates;
            internal List<UtilityConnectionEditPolicy.Neighbor> Neighbors;
        }

        private static readonly CellOffset[] Offsets =
        {
            new CellOffset(-1, 0), new CellOffset(1, 0),
            new CellOffset(0, 1), new CellOffset(0, -1)
        };
        private static readonly UtilityConnections[] Directions =
        {
            UtilityConnections.Left, UtilityConnections.Right,
            UtilityConnections.Up, UtilityConnections.Down
        };
        private static readonly UtilityConnections[] Opposites =
        {
            UtilityConnections.Right, UtilityConnections.Left,
            UtilityConnections.Down, UtilityConnections.Up
        };

        internal static void ValidateBatch(IReadOnlyList<JObject> operations)
        {
            var plans = operations.Select(Prepare).ToList();
            var requested = new Dictionary<System.Tuple<IUtilityNetworkMgr, int>, UtilityConnections>();
            foreach (var plan in plans)
            {
                var key = System.Tuple.Create(plan.Root.Manager, plan.Root.Cell);
                if (requested.TryGetValue(key, out UtilityConnections other) && other != plan.Desired)
                    throw new ArgumentException("Conflicting masks for utility cell " + Grid.CellToXY(plan.Root.Cell));
                requested[key] = plan.Desired;
            }
            foreach (var plan in plans)
                foreach (var neighbor in plan.Neighbors)
                    if (neighbor.Existing && requested.TryGetValue(
                        System.Tuple.Create(plan.Root.Manager, neighbor.Cell), out UtilityConnections other)
                        && ((plan.Desired & neighbor.Direction) != 0) != ((other & neighbor.Opposite) != 0))
                        throw new ArgumentException("Explicit masks disagree across utility edge "
                            + Grid.CellToXY(plan.Root.Cell) + " <-> " + Grid.CellToXY(neighbor.Cell));
        }

        internal static int Apply(JObject operation)
        {
            // Re-read after prior operations: a neighboring edit may have
            // changed the current mask even within this same batch.
            Plan plan = Prepare(operation);
            var changed = plan.Updates.Keys.OrderBy(cell => cell).ToList();
            try
            {
                foreach (int cell in changed)
                    plan.Nodes[cell].Visual.UpdateConnections(plan.Updates[cell]);

                // Reconnect only adds reverse bits. Every planned peer must be
                // written even if a previous setter already changed its manager
                // value, otherwise the serialized component would remain stale.
                foreach (Node node in plan.Nodes.Values)
                {
                    bool written = plan.Updates.TryGetValue(node.Cell, out UtilityConnections target);
                    if (!written) target = node.Before;
                    if (node.Manager.GetConnections(node.Cell, true) != target
                        || (written && node.Visual.Connections != target))
                        throw new InvalidOperationException("Native utility mask readback disagrees at "
                            + Grid.CellToXY(node.Cell));
                }
                foreach (int cell in changed)
                {
                    Node node = plan.Nodes[cell];
                    TileVisualizer.RefreshCell(cell, node.Def.TileLayer, node.Def.ReplacementLayer);
                }
                return changed.Count;
            }
            catch (Exception failure)
            {
                // No await or frame boundary here either. Restore the coherent
                // physical snapshot where possible. Saved fields on written
                // nodes are normalized to that physical snapshot, rather than
                // restoring potentially stale original saved fields.
                var restoreFailures = new List<string>();
                foreach (int cell in changed)
                {
                    try { plan.Nodes[cell].Visual.UpdateConnections(plan.Nodes[cell].Before); }
                    catch (Exception restore) { restoreFailures.Add(cell + ": " + restore.Message); }
                }
                foreach (Node node in plan.Nodes.Values)
                {
                    try
                    {
                        if (node.Manager.GetConnections(node.Cell, true) != node.Before)
                            restoreFailures.Add(node.Cell + ": physical mask differs after restore");
                        if (plan.Updates.ContainsKey(node.Cell) && node.Visual.Connections != node.Before)
                            restoreFailures.Add(node.Cell + ": saved mask differs from the restored physical snapshot");
                    }
                    catch (Exception restore)
                    {
                        restoreFailures.Add(node.Cell + ": restore readback failed: " + restore.Message);
                    }
                }
                throw new InvalidOperationException("Utility connection update failed: " + failure.Message
                    + (restoreFailures.Count == 0
                        ? "; physical snapshot restored; saved masks of written nodes synchronized to that snapshot."
                        : "; restoration incomplete: " + string.Join("; ", restoreFailures)), failure);
            }
        }

        private static Plan Prepare(JObject operation)
        {
            if (SandboxControlTools.Cells(operation).Take(2).Count() != 1)
                throw new ArgumentException("connect requires one exact target cell.");
            Node root = ReadNode(SandboxControlTools.Target(operation));
            if (root == null)
                throw new ArgumentException("connect requires a spawned, completed native utility component.");
            if (!Enum.TryParse(operation.Value<string>("connections"), true, out UtilityConnections desired))
                throw new ArgumentException("Use native Left, Right, Up, Down flags, or 0.");

            var nodes = new Dictionary<int, Node> { [root.Cell] = root };
            var neighbors = new List<UtilityConnectionEditPolicy.Neighbor>();
            for (int i = 0; i < Offsets.Length; i++)
            {
                Node peer = ReadNeighbor(root, i, out int cell);
                bool canAdd = true;
                bool wanted = (desired & Directions[i]) != 0;
                bool adding = (root.Before & Directions[i]) == 0
                    || (peer != null && (peer.Before & Opposites[i]) == 0);
                if (wanted && peer != null && adding
                    && root.Def.PrefabID.IndexOf("Wire", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    canAdd = root.Manager.CanAddConnection(Directions[i], root.Cell, true, out string ignored)
                        && root.Manager.CanAddConnection(Opposites[i], cell, true, out ignored);
                }
                if (peer != null) nodes[cell] = peer;
                neighbors.Add(new UtilityConnectionEditPolicy.Neighbor(cell, Directions[i], Opposites[i],
                    peer != null, peer?.Before ?? (UtilityConnections)0, canAdd));
            }

            if (!UtilityConnectionEditPolicy.TryPlan(root.Cell, root.Before, desired, neighbors,
                out Dictionary<int, UtilityConnections> updates, out string error))
                throw new ArgumentException(error + " Target: " + Grid.CellToXY(root.Cell));

            // A previous version wrote only the manager. Synchronize stale
            // persistent fields too, without inventing extra physical edges.
            if (root.Visual.Connections != desired) updates[root.Cell] = desired;
            foreach (var peer in nodes.Values)
            {
                UtilityConnections target = updates.TryGetValue(peer.Cell, out UtilityConnections changed)
                    ? changed : peer.Before;
                if (peer.Visual.Connections != target) updates[peer.Cell] = target;
            }
            ValidateWriteBoundary(nodes, updates);
            return new Plan { Root = root, Desired = desired, Nodes = nodes, Updates = updates, Neighbors = neighbors };
        }

        private static void ValidateWriteBoundary(Dictionary<int, Node> nodes,
            Dictionary<int, UtilityConnections> updates)
        {
            // A native setter can OR reverse bits into every adjacent node,
            // including one outside the original root's four-neighbor plan.
            // Check both snapshots so commit AND rollback can only reassert
            // existing boundary bits. Do not expand the set of written nodes.
            foreach (int cell in updates.Keys)
            {
                Node node = nodes[cell];
                UtilityConnections target = updates[cell];
                for (int i = 0; i < Offsets.Length; i++)
                {
                    Node peer = ReadNeighbor(node, i, out int peerCell);
                    if (nodes.TryGetValue(peerCell, out Node cached))
                    {
                        if (peer == null || !ReferenceEquals(cached.Visual, peer.Visual)
                            || !ReferenceEquals(cached.Manager, peer.Manager) || cached.Before != peer.Before)
                            throw new InvalidOperationException("Utility snapshot changed during preflight at "
                                + Grid.CellToXY(peerCell));
                        peer = cached;
                    }
                    else if (peer != null)
                    {
                        nodes.Add(peer.Cell, peer);
                    }

                    bool beforeEdge = (node.Before & Directions[i]) != 0;
                    bool finalEdge = (target & Directions[i]) != 0;
                    if (peer == null)
                    {
                        if (beforeEdge || finalEdge)
                            throw new ArgumentException("Utility write boundary has no compatible endpoint at "
                                + Grid.CellToXY(cell) + " toward " + Directions[i]);
                        continue;
                    }

                    UtilityConnections peerTarget = updates.TryGetValue(peer.Cell, out UtilityConnections planned)
                        ? planned : peer.Before;
                    if (beforeEdge != ((peer.Before & Opposites[i]) != 0))
                        throw new ArgumentException("Existing physical utility masks are asymmetric across write boundary "
                            + Grid.CellToXY(cell) + " <-> " + Grid.CellToXY(peer.Cell)
                            + "; no edits applied.");
                    if (finalEdge != ((peerTarget & Opposites[i]) != 0))
                        throw new ArgumentException("Planned utility masks are asymmetric across write boundary "
                            + Grid.CellToXY(cell) + " <-> " + Grid.CellToXY(peer.Cell)
                            + "; no edits applied.");
                }
            }
        }

        private static Node ReadNeighbor(Node node, int directionIndex, out int cell)
        {
            cell = -1;
            if (!Grid.IsCellOffsetValid(node.Cell, Offsets[directionIndex]))
                return null;
            cell = Grid.OffsetCell(node.Cell, Offsets[directionIndex]);
            if (!Grid.IsValidCell(cell) || Grid.WorldIdx[cell] != ClusterManager.Instance.activeWorld.id)
                return null;
            Node peer = ReadNode(Grid.Objects[cell, (int)node.Def.ObjectLayer]);
            if (peer != null && (peer.Cell != cell || peer.Def.ObjectLayer != node.Def.ObjectLayer
                || !ReferenceEquals(peer.Manager, node.Manager)))
                return null;
            return peer;
        }

        private static Node ReadNode(GameObject go)
        {
            var building = go?.GetComponent<BuildingComplete>();
            var visual = go?.GetComponent<KAnimGraphTileVisualizer>();
            if (building == null || visual == null || !visual.isPhysicalBuilding || !visual.isSpawned
                || visual.connectionManager == null
                || !ReferenceEquals(visual.connectionManager, visual.ConnectionManager))
                return null;
            int cell = Grid.PosToCell(go);
            var manager = visual.ConnectionManager;
            return new Node { Cell = cell, Def = building.Def, Visual = visual, Manager = manager,
                Before = manager.GetConnections(cell, true) };
        }
    }
}
