using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace OniMcp.Tools
{
    public static partial class WorldEditorTools
    {
        private static bool TryBuildAnchorsForPrefabFootprints(
            JObject parentArgs,
            string prefabId,
            IEnumerable<MapEditCell> cells,
            out JArray anchors,
            out string error)
        {
            anchors = new JArray();
            error = null;
            var def = Assets.GetBuildingDef(prefabId);
            if (def == null)
            {
                foreach (var cell in cells)
                    anchors.Add(new JObject { ["x"] = cell.X, ["y"] = cell.Y });
                return true;
            }

            int width = Math.Max(1, def.WidthInCells);
            int height = Math.Max(1, def.HeightInCells);
            string orientation = NormalizeMapEditOrientation(parentArgs);
            if (orientation == "R90" || orientation == "R270")
            {
                int tmp = width;
                width = height;
                height = tmp;
            }

            var coords = cells.Select(c => System.Tuple.Create(c.X, c.Y)).ToList();
            if (!TokenizerAlignedTextMap.ResolveFootprintAnchors(prefabId, orientation, width, height, coords, out List<System.Tuple<int, int>> resolved, out error))
                return false;

            foreach (var pt in resolved)
                anchors.Add(new JObject { ["x"] = pt.Item1, ["y"] = pt.Item2 });
            return true;
        }

        private static string NormalizeMapEditOrientation(JObject args)
        {
            string value = args?["orientation"]?.ToString();
            if (string.IsNullOrWhiteSpace(value))
                value = args?["rotation"]?.ToString();

            switch ((value ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "90":
                case "r90":
                case "right":
                case "clockwise":
                case "cw":
                    return "R90";
                case "180":
                case "r180":
                    return "R180";
                case "270":
                case "-90":
                case "r270":
                case "left":
                case "counterclockwise":
                case "ccw":
                    return "R270";
                default:
                    return "Neutral";
            }
        }
    }
}
