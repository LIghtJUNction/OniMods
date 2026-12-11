using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using OniMcp.Core;
using OniMcp.Tools;

internal static class WorldSearchKindRegression
{
    internal static void Run()
    {
        // Execute the production factory, request parser and kind dispatch.
        // Only the small grid below is a host double; results use production rendering.
        WorldSearchTools.FixtureCellScans = 0;
        var plural = Search(new JArray("cells"));
        Require((int)plural["matched"] == 1 && (string)plural["items"][0]["elementId"] == "Water",
            "the documented cells request must reach the owned liquid fixture");

        foreach (JToken kind in new JToken[] { new JValue("cell"), new JArray("cell"), new JValue(" CeLl ") })
        {
            var singular = Search(kind);
            Require(JToken.DeepEquals(plural, singular),
                "result.kind=cell must be reusable as an equivalent kinds filter");
        }
        Require(WorldSearchTools.FixtureCellScans == 4,
            "each cell/cells request must execute the production cell-search branch");

        var buildings = Search(new JArray("buildings"));
        Require((int)buildings["matched"] == 0 && WorldSearchTools.FixtureCellScans == 4,
            "the cell alias must not broaden unrelated kind routing");
        Require(JToken.DeepEquals(Search(new JValue("element")), Search(new JArray("elements"))),
            "the existing element alias changed");
    }

    internal static void ClusterOrder()
    {
        var args = JObject.Parse(@"{kinds:['cells'],query:'Water',nearX:2,nearY:0,limit:1,
            x1:0,y1:0,x2:2,y2:0,worldId:0}");
        var nearest = Execute(args);
        Require((int)nearest["matched"] == 2 && (int)nearest["returned"] == 1
            && (int)nearest["clusters"][0]["bbox"][0] == 2,
            "a distant water pocket must not hide the closest pocket");
        var acrossWorlds = Execute(JObject.Parse(@"{kinds:['cells'],query:'Water',worldId:-1,
            nearX:3,nearY:0,x1:0,y1:0,x2:4,y2:0}"));
        var clusters = (JArray)acrossWorlds["clusters"];
        Require(clusters.Count == 3 && (int)clusters[0]["cells"] == 2
            && (int)clusters[0]["suggestedCells"][0][0] == 3
            && (int)clusters[1]["worldId"] == 1 && (int)clusters[2]["bbox"][0] == 0,
            "only adjacent cells in the same world may merge, and the best member determines rank");

        args["kinds"] = new JArray("cells", "items");
        args["nearX"] = 1;
        foreach (string sort in new[] { "nearest", "mass", "temperature" })
        {
            args["sort"] = sort;
            var mixed = Execute(args);
            Require((int)mixed["matched"] == 3 && (string)mixed["clusters"][0]["kind"] == "item",
                "cell clusters and object groups must compete before truncation for " + sort);
        }
        args["sort"] = "kind";
        Require((string)Execute(args)["clusters"][0]["kind"] == "cell_cluster",
            "kind sorting must retain cell-first traversal");
        args["returnMode"] = "summary";
        var summary = Execute(args);
        Require((int)summary["summary"]["cell"] == 2 && (int)summary["summary"]["item"] == 1
            && (int)summary["returned"] == 0 && summary["clusters"] == null,
            "the summary must count all hits regardless of the limit");
    }

    internal static void KindFilter()
    {
        var args = JObject.Parse(@"{kind:'item',x1:0,y1:0,x2:2,y2:0,returnMode:'hits'}");
        var result = Execute(args);
        Require((int)result["matched"] == 1 && (string)result["items"][0]["kind"] == "item",
            "the singular kind filter must not broaden the search to all targets");
        args["kinds"] = new JArray("cell");
        Require((int)Execute(args)["matched"] == 3, "explicit kinds must take precedence over kind");
    }

    internal static void Bounds()
    {
        var args = JObject.Parse(@"{kinds:['items'],x1:0,y1:0,x2:2,y2:0,returnMode:'hits',
            nearX:-2147483648,nearY:0}");
        var result = Execute(args);
        Require((int)result["matched"] == 1, "a missing item position must not pass a rectangular search");
        Require((double)result["items"][0]["distance"] == 2147483649d,
            "coordinate subtraction must not wrap before distance calculation");
    }

    internal static void RegionLimits()
    {
        var args = JObject.Parse(@"{x1:0,y1:0,x2:100,y2:0,kinds:['cells'],maxCells:100}");
        int scans = WorldSearchTools.FixtureCellScans;
        foreach (var tool in new[] { WorldSearchTools.SearchWorld(), WorldSearchTools.SearchCells() })
        {
            var oversized = tool.Handler(args);
            Require(oversized.IsError && oversized.Content[0].Text.Contains("maxCells")
                && WorldSearchTools.FixtureCellScans == scans, "oversized rectangles must fail before any scan");
        }
        args["pattern"] = "Water-Oxygen";
        Require(WorldSearchTools.SearchWorld().Handler(args).IsError,
            "a pattern must not bypass the same area limit");
        args.Remove("pattern");
        args["x2"] = 99;
        Require(!WorldSearchTools.SearchCells().Handler(args).IsError, "exactly maxCells must still be accepted");

        var area = JObject.Parse(@"{areaId:'other',x1:0,y1:0,x2:4,y2:0,kinds:['cells']}");
        var other = Execute(area);
        Require((int)other["worldId"] == 1 && (int)other["matched"] == 1,
            "a remote area must use its owning world instead of the camera world");
        area["worldId"] = 0;
        Require((int)Execute(area)["matched"] == 4, "an explicit world must override the area default");
    }

    internal static JObject Search(JToken kinds, string returnMode = "hits")
    {
        var args = JObject.Parse(@"{query:'Water',state:'liquid',minMassKg:0.001,
            x1:0,y1:0,x2:2,y2:0,worldId:0,returnMode:'hits'}");
        args["kinds"] = kinds;
        args["returnMode"] = returnMode;
        return Execute(args);
    }

    private static JObject Execute(JObject args)
    {
        CallToolResult result = WorldSearchTools.SearchWorld().Handler(args);
        Require(!result.IsError && result.Content.Count == 1, "world search returned an error");
        return JObject.Parse(result.Content[0].Text);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

// These doubles are confined to the Core host; no game assembly or live world is loaded.
internal static class Game
{
    internal static readonly object Instance = new object();
}

internal sealed class ClusterManager
{
    internal static readonly ClusterManager Instance = new ClusterManager();
    internal int activeWorldId = 0;
}

internal static class Grid
{
    internal static readonly int[] WorldIdx = { 0, 0, 0, 0, 1 };
    internal static int XYToCell(int x, int y) { return y == 0 ? x : -1; }
    internal static bool IsValidCell(int cell) { return cell >= 0 && cell < WorldIdx.Length; }
    internal static bool IsWorldValidCell(int cell) { return IsValidCell(cell); }
    internal static int CellColumn(int cell) { return cell; }
    internal static int CellRow(int cell) { return 0; }
    internal static bool IsVisible(int cell) { return IsValidCell(cell); }
}

namespace OniMcp.Tools
{
    internal static class WorldEditor
    {
        internal static int ResolveWorldId(JObject args, int fallbackWorldId)
        {
            return (int?)args["worldId"] ?? ((string)args["areaId"] == "other" ? 1 : fallbackWorldId);
        }

        internal static Dictionary<string, int> ResolveRectOrCamera(JObject args, int maxCells)
        {
            return new Dictionary<string, int> {
                ["x1"] = (int)args["x1"], ["y1"] = (int)args["y1"],
                ["x2"] = (int)args["x2"], ["y2"] = (int)args["y2"]
            };
        }
    }

    internal static class ToolUtil
    {
        internal static int? GetInt(JObject args, string name) { return (int?)args[name]; }
        internal static float? GetFloat(JObject args, string name) { return (float?)args[name]; }
        internal static bool GetBool(JObject args, string name, bool fallback)
        { return (bool?)args[name] ?? fallback; }
    }

    public static partial class WorldSearchTools
    {
        internal static int FixtureCellScans;

        private static IEnumerable<SearchHit> SearchCells(SearchRequest request)
        {
            FixtureCellScans++;
            foreach (int cell in request.Cells())
            {
                string element = cell == 1 ? "Oxygen" : "Water";
                string state = cell == 1 ? "gas" : "liquid";
                float mass = cell == 2 ? 0f : 10f;
                if (!request.MatchesQuery(element) || !request.MatchesState(state)
                    || request.MinMassKg.HasValue && mass < request.MinMassKg.Value)
                    continue;
                yield return new SearchHit {
                    Kind = "cell", Id = "cell:" + cell, Name = element, PrefabId = null,
                    ElementId = element, X = cell, Y = 0, WorldId = Grid.WorldIdx[cell], MassKg = mass,
                    TemperatureC = 20f, State = state, Solid = false, Stored = null,
                    Operational = null, Visible = true
                };
            }
        }

        private static IEnumerable<SearchHit> SearchBuildings(SearchRequest request) { return new SearchHit[0]; }
        private static IEnumerable<SearchHit> SearchItems(SearchRequest request)
        {
            foreach (int cell in new[] { 1, -1 })
            {
                if (request.MatchesCell(cell, 0))
                    yield return new SearchHit {
                        Kind = "item", Name = "Water", PrefabId = "Water", Id = "item:" + cell,
                        WorldId = 0, X = cell, Y = 0, MassKg = 20f, TemperatureC = 30f
                    };
            }
        }
        private static IEnumerable<SearchHit> SearchDupes(SearchRequest request) { return new SearchHit[0]; }
        private static object BuildPatternResult(SearchRequest request)
        { throw new InvalidOperationException("pattern search is outside this fixture"); }

    }
}
