using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OniMcp.Tools
{
    /// <summary>
    /// Tokenizer-aligned text map formatting, transposed vertical-edit layout,
    /// 1D/2D geometry expansion, and multi-cell footprint anchor resolution.
    /// Every cell word and axis digit word is verified against real BPE tokenizers
    /// (o200k_base and cl100k_base) so that 1 word = 1 cell = 1 token with zero
    /// cross-cell merges and uniform 2-token row prefixes.
    /// </summary>
    internal static class TokenizerAlignedTextMap
    {
        internal static readonly string[] AxisDigitWords =
        {
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine"
        };

        internal static readonly string[] AllCellWords =
        {
            // Unknown / empty / vacuum
            "fog", "void", "empty",
            // Gases
            "air", "thin", "foul", "carbon", "hydro", "chlorine", "methane", "gas",
            // Liquids
            "water", "mud", "salt", "liquid",
            // Solids
            "stone", "dirt", "algae", "copper", "coal", "oxide", "iron", "gold",
            "granite", "rock", "shale", "fert", "slime", "ice", "solid", "sand",
            // Structures / overlays / entities (build/plan = anchor, span = multi-cell footprint)
            "tile", "ladder", "door", "build", "base", "plan", "mark", "span", "plant", "crew", "item",
            // Utility overlays
            "wire", "power", "duct", "pipe", "rail", "logic",
            // Temperature bands
            "freeze", "cold", "mild", "hot", "burn"
        };

        private static readonly HashSet<string> KnownCellWords =
            new HashSet<string>(AllCellWords, StringComparer.Ordinal);

        internal static bool IsKnownCellWord(string word)
        {
            return !string.IsNullOrEmpty(word) && KnownCellWords.Contains(word);
        }

        internal static string AxisDigitWord(int digit)
        {
            int normalized = Math.Abs(digit) % 10;
            return AxisDigitWords[normalized];
        }

        internal static void AppendColumnGuide(StringBuilder sb, int x1, int x2)
        {
            int width = x2 - x1 + 1;
            sb.AppendLine(
                "x: " + x1.ToString(CultureInfo.InvariantCulture)
                + ".." + x2.ToString(CultureInfo.InvariantCulture)
                + " (width=" + width.ToString(CultureInfo.InvariantCulture)
                + "; 1 word = 1 cell = 1 token; col i -> x="
                + x1.ToString(CultureInfo.InvariantCulture) + "+i)");

            var tens = new List<string>(width);
            var ones = new List<string>(width);
            for (int x = x1; x <= x2; x++)
            {
                tens.Add(AxisDigitWord((x / 10) % 10));
                ones.Add(AxisDigitWord(x % 10));
            }

            sb.AppendLine("ten | " + string.Join(" ", tens.ToArray()));
            sb.AppendLine("one | " + string.Join(" ", ones.ToArray()));
        }

        internal static void AppendTransposedColumnGuide(StringBuilder sb, int y1, int y2)
        {
            int height = y2 - y1 + 1;
            sb.AppendLine(
                "y: " + y1.ToString(CultureInfo.InvariantCulture)
                + ".." + y2.ToString(CultureInfo.InvariantCulture)
                + " (height=" + height.ToString(CultureInfo.InvariantCulture)
                + "; transposed rows=X cols=Y; 1 word = 1 cell = 1 token; col i -> y="
                + y1.ToString(CultureInfo.InvariantCulture) + "+i)");

            var tens = new List<string>(height);
            var ones = new List<string>(height);
            for (int y = y1; y <= y2; y++)
            {
                tens.Add(AxisDigitWord((y / 10) % 10));
                ones.Add(AxisDigitWord(y % 10));
            }

            sb.AppendLine("ten | " + string.Join(" ", tens.ToArray()));
            sb.AppendLine("one | " + string.Join(" ", ones.ToArray()));
        }

        internal static string FormatRow(int y, IEnumerable<string> cellWords)
        {
            return y.ToString(CultureInfo.InvariantCulture) + " | " + string.Join(" ", cellWords.ToArray());
        }

        internal static string FormatTransposedRow(int x, IEnumerable<string> cellWords)
        {
            return x.ToString(CultureInfo.InvariantCulture) + " | " + string.Join(" ", cellWords.ToArray());
        }

        internal static string NormalizeCellWord(string token)
        {
            string trimmed = (token ?? string.Empty).Trim();
            if (IsKnownCellWord(trimmed))
                return trimmed;
            return "fog";
        }

        internal static string WordForWorldTextMapSymbol(char symbol, bool isUtilityOverlayView)
        {
            switch (symbol)
            {
                case '?': return "fog";
                case '.': return isUtilityOverlayView ? "empty" : "void";
                case 'O': return "air";
                case 'P': return "foul";
                case 'C': return "carbon";
                case 'H': return "hydro";
                case 'L': return "liquid";
                case 'S': return "solid";
                case 'T': return "tile";
                case '@': return "plan";
                case 'b': return "span";
                case 'A': return "build";
                case 'B': return "span";
                case 'D': return "crew";
                case 'i': return "item";
                case 'w': return "wire";
                case 'g': return "duct";
                case 'l': return "pipe";
                case 's': return "rail";
                case 'a': return "logic";
                case 'p': return "power";
                case 'F': return "freeze";
                case 'c': return "cold";
                case 'm': return "mild";
                case 'h': return "hot";
                case 'X': return "burn";
                default: return "fog";
            }
        }

        internal static Dictionary<string, string> BuildWorldTextMapTokenLegend(string view)
        {
            if (view == "temperature")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unrevealed/outside",
                    ["freeze"] = "<0C",
                    ["cold"] = "0..18C",
                    ["mild"] = "18..35C",
                    ["hot"] = "35..70C",
                    ["burn"] = ">=70C"
                };
            }

            if (view == "power")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unrevealed/outside",
                    ["empty"] = "no power overlay",
                    ["wire"] = "power wire",
                    ["power"] = "power building"
                };
            }

            if (view == "gas_conduits")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unrevealed/outside",
                    ["empty"] = "no gas conduit",
                    ["duct"] = "gas conduit"
                };
            }

            if (view == "liquid_conduits")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unrevealed/outside",
                    ["empty"] = "no liquid conduit",
                    ["pipe"] = "liquid conduit"
                };
            }

            if (view == "solid_conveyor")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unrevealed/outside",
                    ["empty"] = "no conveyor",
                    ["rail"] = "solid conveyor"
                };
            }

            if (view == "logic")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unrevealed/outside",
                    ["empty"] = "no logic overlay",
                    ["logic"] = "logic wire/gate"
                };
            }

            return new Dictionary<string, string>
            {
                ["fog"] = "unrevealed/outside",
                ["void"] = "vacuum",
                ["air"] = "oxygen",
                ["foul"] = "polluted oxygen",
                ["carbon"] = "CO2",
                ["hydro"] = "other gas",
                ["liquid"] = "liquid",
                ["solid"] = "natural solid",
                ["tile"] = "foundation tile",
                ["build"] = "building anchor",
                ["plan"] = "blueprint anchor",
                ["span"] = "multi-cell footprint",
                ["crew"] = "duplicant",
                ["item"] = "pickupable item"
            };
        }

        internal static string[] AgentMapLegendLines()
        {
            return new[]
            {
                "legend (1 word = 1 cell = 1 token): fog=unexplored void=vacuum air=O2 thin=thinO2 foul=pO2 carbon=CO2 hydro=H2 chlorine=Cl2 methane=CH4 gas=otherGas",
                "liquids: water=H2O mud=pH2O salt=salt/brine liquid=otherLiquid | solids: stone=SandStone dirt algae copper coal oxide=OxyRock iron gold granite rock=Igneous shale=Sedimentary fert slime ice sand=falling solid=other",
                "objects: tile ladder door build=buildingAnchor plan=blueprintAnchor span=multiCellFootprint plant crew=duplicant wire pipe=liquid duct=gas logic"
            };
        }

        internal static bool ExpandGridLine(
            int x1,
            int y1,
            int x2,
            int y2,
            int strideX,
            int strideY,
            out List<System.Tuple<int, int>> points,
            out string error)
        {
            points = new List<System.Tuple<int, int>>();
            error = null;

            if (strideX < 1 || strideY < 1)
            {
                error = "Stride must be >= 1.";
                return false;
            }

            if (x1 != x2 && y1 != y2)
            {
                error = $"Line ({x1},{y1})->({x2},{y2}) must be strictly horizontal or vertical.";
                return false;
            }

            if (x1 == x2 && y1 == y2)
            {
                points.Add(System.Tuple.Create(x1, y1));
                return true;
            }

            if (y1 == y2)
            {
                int step = x2 >= x1 ? strideX : -strideX;
                int dist = Math.Abs(x2 - x1);
                if (strideX > 1 && dist % strideX != 0)
                {
                    error = $"Horizontal line length {dist + 1} does not align to strideX={strideX}.";
                    return false;
                }
                for (int x = x1; step > 0 ? x <= x2 : x >= x2; x += step)
                    points.Add(System.Tuple.Create(x, y1));
                return true;
            }

            int stepY = y2 >= y1 ? strideY : -strideY;
            int distY = Math.Abs(y2 - y1);
            if (strideY > 1 && distY % strideY != 0)
            {
                error = $"Vertical line length {distY + 1} does not align to strideY={strideY}.";
                return false;
            }
            for (int y = y1; stepY > 0 ? y <= y2 : y >= y2; y += stepY)
                points.Add(System.Tuple.Create(x1, y));
            return true;
        }

        internal static bool ExpandGridPath(
            IReadOnlyList<System.Tuple<int, int>> waypoints,
            int strideX,
            int strideY,
            out List<System.Tuple<int, int>> points,
            out string error)
        {
            points = new List<System.Tuple<int, int>>();
            error = null;

            if (waypoints == null || waypoints.Count == 0)
            {
                error = "Path requires at least one [x,y] waypoint.";
                return false;
            }

            if (waypoints.Count == 1)
            {
                points.Add(waypoints[0]);
                return true;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < waypoints.Count - 1; i++)
            {
                var a = waypoints[i];
                var b = waypoints[i + 1];
                if (!ExpandGridLine(a.Item1, a.Item2, b.Item1, b.Item2, strideX, strideY, out List<System.Tuple<int, int>> seg, out error))
                {
                    points.Clear();
                    return false;
                }
                foreach (var pt in seg)
                {
                    string key = pt.Item1.ToString(CultureInfo.InvariantCulture) + "," + pt.Item2.ToString(CultureInfo.InvariantCulture);
                    if (seen.Add(key))
                        points.Add(pt);
                }
            }

            return true;
        }

        internal static bool ExpandGridRect(
            int x1,
            int y1,
            int x2,
            int y2,
            int strideX,
            int strideY,
            out List<System.Tuple<int, int>> points,
            out string error)
        {
            points = new List<System.Tuple<int, int>>();
            error = null;

            if (strideX < 1 || strideY < 1)
            {
                error = "Stride must be >= 1.";
                return false;
            }

            int minX = Math.Min(x1, x2);
            int maxX = Math.Max(x1, x2);
            int minY = Math.Min(y1, y2);
            int maxY = Math.Max(y1, y2);
            int spanW = maxX - minX + 1;
            int spanH = maxY - minY + 1;

            // Single-cell anchor or 1D line delegates cleanly.
            if (spanW == 1 && spanH == 1)
            {
                points.Add(System.Tuple.Create(minX, minY));
                return true;
            }

            if (spanW == 1 && spanH > 1)
            {
                if (strideY > 1 && spanH % strideY != 0)
                {
                    error = $"Vertical span height {spanH} is not a multiple of footprint height {strideY}.";
                    return false;
                }
                for (int y = minY; y <= maxY; y += strideY)
                    points.Add(System.Tuple.Create(minX, y));
                return true;
            }

            if (spanH == 1 && spanW > 1)
            {
                if (strideX > 1 && spanW % strideX != 0)
                {
                    error = $"Horizontal span width {spanW} is not a multiple of footprint width {strideX}.";
                    return false;
                }
                for (int x = minX; x <= maxX; x += strideX)
                    points.Add(System.Tuple.Create(x, minY));
                return true;
            }

            if (spanW % strideX != 0 || spanH % strideY != 0)
            {
                error = $"Rectangle {spanW}x{spanH} is not a clean multiple of footprint {strideX}x{strideY}.";
                return false;
            }

            for (int y = minY; y <= maxY; y += strideY)
            {
                for (int x = minX; x <= maxX; x += strideX)
                    points.Add(System.Tuple.Create(x, y));
            }
            return true;
        }

        /// <summary>
        /// Resolves a set of edited cells for a building of size (width x height) into
        /// non-overlapping lower-left anchor coordinates. Supports:
        /// 1) Single-cell anchor placement (recommended for multi-cell buildings);
        /// 2) Side-by-side 1-cell anchors when width==1 (vertical prefab) or height==1 (horizontal prefab);
        /// 3) Exact single or tiled (k*width x m*height) solid footprints without holes.
        /// </summary>
        internal static bool ResolveFootprintAnchors(
            string prefabId,
            string orientation,
            int width,
            int height,
            IReadOnlyList<System.Tuple<int, int>> cells,
            out List<System.Tuple<int, int>> anchors,
            out string error)
        {
            anchors = new List<System.Tuple<int, int>>();
            error = null;

            int w = Math.Max(1, width);
            int h = Math.Max(1, height);
            if (cells == null || cells.Count == 0)
                return true;

            var unique = new Dictionary<string, System.Tuple<int, int>>(StringComparer.Ordinal);
            foreach (var c in cells)
            {
                string key = c.Item1.ToString(CultureInfo.InvariantCulture) + "," + c.Item2.ToString(CultureInfo.InvariantCulture);
                if (!unique.ContainsKey(key))
                    unique[key] = c;
            }

            if (w == 1 && h == 1)
            {
                anchors.AddRange(unique.Values.OrderBy(c => c.Item2).ThenBy(c => c.Item1));
                return true;
            }

            var remaining = new HashSet<string>(unique.Keys, StringComparer.Ordinal);
            while (remaining.Count > 0)
            {
                string start = remaining.First();
                remaining.Remove(start);
                var component = new List<System.Tuple<int, int>>();
                var queue = new Queue<string>();
                queue.Enqueue(start);

                while (queue.Count > 0)
                {
                    string key = queue.Dequeue();
                    var cell = unique[key];
                    component.Add(cell);

                    int cx = cell.Item1;
                    int cy = cell.Item2;
                    string[] neighbors =
                    {
                        (cx + 1).ToString(CultureInfo.InvariantCulture) + "," + cy.ToString(CultureInfo.InvariantCulture),
                        (cx - 1).ToString(CultureInfo.InvariantCulture) + "," + cy.ToString(CultureInfo.InvariantCulture),
                        cx.ToString(CultureInfo.InvariantCulture) + "," + (cy + 1).ToString(CultureInfo.InvariantCulture),
                        cx.ToString(CultureInfo.InvariantCulture) + "," + (cy - 1).ToString(CultureInfo.InvariantCulture)
                    };
                    foreach (string n in neighbors)
                    {
                        if (remaining.Remove(n))
                            queue.Enqueue(n);
                    }
                }

                if (!TryResolveComponentAnchors(prefabId, orientation, w, h, component, anchors, out error))
                {
                    anchors.Clear();
                    return false;
                }
            }

            anchors.Sort((a, b) => a.Item2 != b.Item2 ? a.Item2.CompareTo(b.Item2) : a.Item1.CompareTo(b.Item1));
            return true;
        }

        private static bool TryResolveComponentAnchors(
            string prefabId,
            string orientation,
            int width,
            int height,
            List<System.Tuple<int, int>> component,
            List<System.Tuple<int, int>> anchors,
            out string error)
        {
            error = null;
            int minX = component.Min(c => c.Item1);
            int maxX = component.Max(c => c.Item1);
            int minY = component.Min(c => c.Item2);
            int maxY = component.Max(c => c.Item2);
            int actualWidth = maxX - minX + 1;
            int actualHeight = maxY - minY + 1;

            // 1) Recommended agent shorthand: single lower-left anchor cell.
            if (component.Count == 1)
            {
                anchors.Add(System.Tuple.Create(minX, minY));
                return true;
            }

            // 2) Adjacent 1-cell anchors along the 1-wide axis (e.g. multiple 1x2 buildings placed side-by-side at y=minY).
            if (width == 1 && height > 1 && actualHeight == 1 && component.Count == actualWidth)
            {
                for (int x = minX; x <= maxX; x++)
                    anchors.Add(System.Tuple.Create(x, minY));
                return true;
            }

            if (height == 1 && width > 1 && actualWidth == 1 && component.Count == actualHeight)
            {
                for (int y = minY; y <= maxY; y++)
                    anchors.Add(System.Tuple.Create(minX, y));
                return true;
            }

            // 3) Single or tiled solid (k*width x m*height) rectangle with zero holes.
            if (actualWidth % width != 0 || actualHeight % height != 0 || component.Count != actualWidth * actualHeight)
            {
                error = $"Build token for {prefabId} covers {actualWidth}x{actualHeight}/{component.Count} cells, but prefab footprint is {width}x{height} for orientation {orientation}. Use only the lower-left anchor cell (recommended) or a full/tiled {width}x{height} footprint. Refusing ambiguous multi-cell edit.";
                return false;
            }

            var present = new HashSet<string>(
                component.Select(c => c.Item1.ToString(CultureInfo.InvariantCulture) + "," + c.Item2.ToString(CultureInfo.InvariantCulture)),
                StringComparer.Ordinal);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (!present.Contains(x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture)))
                    {
                        error = $"Build token for {prefabId} has a hole at ({x},{y}). Refusing ambiguous multi-cell edit.";
                        return false;
                    }
                }
            }

            for (int y = minY; y <= maxY; y += height)
            {
                for (int x = minX; x <= maxX; x += width)
                    anchors.Add(System.Tuple.Create(x, y));
            }
            return true;
        }
    }
}
