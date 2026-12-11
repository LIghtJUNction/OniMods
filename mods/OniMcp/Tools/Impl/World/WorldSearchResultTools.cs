using System;
using System.Collections.Generic;
using System.Linq;

namespace OniMcp.Tools
{
    public static partial class WorldSearchTools
    {
        private sealed class SearchHit
        {
            public string Kind;
            public string Id;
            public string Name;
            public string PrefabId;
            public string ElementId;
            public int X;
            public int Y;
            public int WorldId;
            public float? MassKg;
            public float? TemperatureC;
            public string State;
            public bool? Solid;
            public bool? Stored;
            public bool? Operational;
            public bool Visible;

            public Dictionary<string, object> ToDictionary(SearchRequest request)
            {
                var result = new Dictionary<string, object>
                {
                    ["kind"] = Kind,
                    ["id"] = Id,
                    ["name"] = Name,
                    ["prefabId"] = PrefabId,
                    ["elementId"] = ElementId,
                    ["x"] = X,
                    ["y"] = Y,
                    ["worldId"] = WorldId,
                    ["visible"] = Visible
                };
                if (MassKg.HasValue)
                    result["massKg"] = Math.Round(MassKg.Value, 3);
                if (TemperatureC.HasValue)
                    result["temperatureC"] = Math.Round(TemperatureC.Value, 2);
                if (!string.IsNullOrWhiteSpace(State))
                    result["state"] = State;
                if (Solid.HasValue)
                    result["solid"] = Solid.Value;
                if (Stored.HasValue)
                    result["stored"] = Stored.Value;
                if (Operational.HasValue)
                    result["operational"] = Operational.Value;
                if (request.HasNear)
                    result["distance"] = Math.Round(Math.Sqrt(request.DistanceSquared(X, Y)), 2);
                return result;
            }
        }

        private static Dictionary<string, object> BuildResult(string tool, SearchRequest request, IEnumerable<SearchHit> rawHits)
        {
            var counts = new Dictionary<string, int>();
            var hits = request.ReturnMode == "summary" ? null : new List<SearchHit>();
            int matched = 0;
            foreach (var hit in rawHits)
            {
                counts.TryGetValue(hit.Kind, out int count);
                counts[hit.Kind] = count + 1;
                matched++;
                hits?.Add(hit);
            }

            var result = new Dictionary<string, object>
            {
                ["v"] = 1,
                ["tool"] = tool,
                ["returnMode"] = request.ReturnMode,
                ["query"] = request.Query,
                ["kinds"] = request.Kinds.ToArray(),
                ["worldId"] = request.WorldId,
                ["rect"] = new[] { request.Rect["x1"], request.Rect["y1"], request.Rect["x2"], request.Rect["y2"] },
                ["visibleOnly"] = request.VisibleOnly,
                ["matched"] = matched,
                ["sort"] = request.Sort,
                ["near"] = request.HasNear ? (object)new[] { request.NearX.Value, request.NearY.Value } : null,
                ["summary"] = counts,
                ["recommendedFollowUp"] = "For terrain context, use world_editor command=read path=/active/map/zoom_X1_Y1_X2_Y2.md worldId=W task=\"Inspect selected terrain\". Use a bounded cluster bbox, or the selected cell as both corners. Replace W with the result worldId; maps require that world to be active. If needed, first call navigation_control domain=camera action=set_active_world worldId=W task=\"Inspect result world\". For visual inspection, use navigation_control domain=camera action=focus_cell x=X y=Y worldId=W task=\"Inspect selected result\"; replace X/Y with a hit or suggestedCells coordinate."
            };

            if (request.ReturnMode == "summary")
            {
                result["returned"] = 0;
                return result;
            }

            if (request.ReturnMode == "clusters")
            {
                var clusters = BuildClusters(hits, request).Take(request.Limit).ToList();
                result["returned"] = clusters.Count;
                result["clusters"] = clusters;
                return result;
            }

            var sorted = SortHits(hits, request).Take(request.Limit).Select(hit => hit.ToDictionary(request)).ToList();
            result["returned"] = sorted.Count;
            result["items"] = sorted;
            return result;
        }

        private static IEnumerable<Dictionary<string, object>> BuildClusters(List<SearchHit> hits, SearchRequest request)
        {
            var groups = BuildCellClusters(hits.Where(hit => hit.Kind == "cell"))
                .Concat(hits.Where(hit => hit.Kind != "cell")
                    .GroupBy(hit => (hit.WorldId, hit.Kind, hit.PrefabId))
                    .OrderByDescending(group => group.Count())
                    .Select(group => group.ToList()));

            // A group's best hit determines its rank, even when object and terrain
            // results compete for the same limit. Render only the selected groups.
            var rank = RankKey(request);
            if (rank != null)
                groups = groups.OrderBy(members => members.Min(rank));

            int cellIndex = 0;
            int objectIndex = 0;
            foreach (var members in groups)
            {
                if (members[0].Kind == "cell")
                    yield return CellClusterInfo($"cell_cluster_{cellIndex++}", members, request);
                else
                    yield return ObjectGroupInfo($"object_group_{objectIndex++}", members, request);
            }
        }

        private static IEnumerable<List<SearchHit>> BuildCellClusters(IEnumerable<SearchHit> cellHits)
        {
            var orderedGroups = cellHits
                .GroupBy(hit => (hit.WorldId, hit.ElementId, hit.State))
                .OrderByDescending(group => group.Count());

            var queue = new Queue<SearchHit>();
            foreach (var group in orderedGroups)
            {
                var remaining = group.ToDictionary(hit => (hit.X, hit.Y));
                // Scan seeds once in source order. Repeatedly asking a shrinking
                // dictionary for its first value rescans already visited cells.
                foreach (var first in group)
                {
                    if (!remaining.Remove((first.X, first.Y)))
                        continue;
                    var members = new List<SearchHit>();
                    queue.Enqueue(first);
                    while (queue.Count > 0)
                    {
                        var current = queue.Dequeue();
                        members.Add(current);
                        TryEnqueueNeighbor(current.X + 1, current.Y, remaining, queue);
                        TryEnqueueNeighbor(current.X - 1, current.Y, remaining, queue);
                        TryEnqueueNeighbor(current.X, current.Y + 1, remaining, queue);
                        TryEnqueueNeighbor(current.X, current.Y - 1, remaining, queue);
                    }
                    yield return members;
                }
            }
        }

        private static Dictionary<string, object> ObjectGroupInfo(string id, List<SearchHit> members, SearchRequest request)
        {
            return new Dictionary<string, object>
            {
                ["id"] = id,
                ["kind"] = members[0].Kind,
                ["prefabId"] = members[0].PrefabId,
                ["name"] = members[0].Name,
                ["worldId"] = members[0].WorldId,
                ["bbox"] = BBox(members),
                ["count"] = members.Count,
                ["nearestDistance"] = request.HasNear ? (object)Math.Round(Math.Sqrt(members.Min(hit => request.DistanceSquared(hit.X, hit.Y))), 2) : null,
                ["sampleItems"] = SortHits(members, request).Take(8).Select(hit => hit.ToDictionary(request)).ToList()
            };
        }

        private static Dictionary<string, object> CellClusterInfo(string id, List<SearchHit> members, SearchRequest request)
        {
            float mass = members.Sum(hit => hit.MassKg ?? 0f);
            var temps = members.Where(hit => hit.TemperatureC.HasValue).Select(hit => hit.TemperatureC.Value).ToList();
            var sorted = SortHits(members, request).Take(12).ToList();
            return new Dictionary<string, object>
            {
                ["id"] = id,
                ["kind"] = "cell_cluster",
                ["elementId"] = members[0].ElementId,
                ["state"] = members[0].State,
                ["worldId"] = members[0].WorldId,
                ["bbox"] = BBox(members),
                ["cells"] = members.Count,
                ["estimatedMassKg"] = Math.Round(mass, 2),
                ["avgMassKg"] = Math.Round(mass / Math.Max(1, members.Count), 3),
                ["avgTemperatureC"] = temps.Count == 0 ? (object)null : Math.Round(temps.Average(), 2),
                ["minTemperatureC"] = temps.Count == 0 ? (object)null : Math.Round(temps.Min(), 2),
                ["maxTemperatureC"] = temps.Count == 0 ? (object)null : Math.Round(temps.Max(), 2),
                ["nearestDistance"] = request.HasNear ? (object)Math.Round(Math.Sqrt(members.Min(hit => request.DistanceSquared(hit.X, hit.Y))), 2) : null,
                ["suggestedCells"] = sorted.Select(hit => new[] { hit.X, hit.Y }).ToList()
            };
        }

        private static int[] BBox(List<SearchHit> members)
        {
            return new[] { members.Min(hit => hit.X), members.Min(hit => hit.Y), members.Max(hit => hit.X), members.Max(hit => hit.Y) };
        }

        private static void TryEnqueueNeighbor(int x, int y, Dictionary<(int, int), SearchHit> remaining, Queue<SearchHit> queue)
        {
            if (!remaining.TryGetValue((x, y), out var hit))
                return;
            remaining.Remove((x, y));
            queue.Enqueue(hit);
        }

        // Smaller keys sort first. Missing measurements follow all measured values.
        private static Func<SearchHit, double> RankKey(SearchRequest request)
        {
            if (request.Sort == "nearest" && request.HasNear)
                return hit => request.DistanceSquared(hit.X, hit.Y);
            if (request.Sort == "mass")
                return hit => hit.MassKg.HasValue ? -hit.MassKg.Value : double.PositiveInfinity;
            if (request.Sort == "temperature")
                return hit => hit.TemperatureC.HasValue ? -hit.TemperatureC.Value : double.PositiveInfinity;
            return null;
        }

        private static IEnumerable<SearchHit> SortHits(List<SearchHit> hits, SearchRequest request)
        {
            var rank = RankKey(request);
            if (rank != null)
                return hits.OrderBy(rank).ThenBy(hit => hit.Kind).ThenBy(hit => hit.Name);
            return hits.OrderBy(hit => hit.Kind).ThenBy(hit => hit.Name).ThenBy(hit => hit.X).ThenBy(hit => hit.Y);
        }

        private static bool Contains(string value, string query)
        {
            return !string.IsNullOrEmpty(value)
                   && !string.IsNullOrEmpty(query)
                   && value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
