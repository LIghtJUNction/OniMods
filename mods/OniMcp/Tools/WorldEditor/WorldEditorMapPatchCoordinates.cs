using System;
using System.Collections.Generic;
using System.Linq;

namespace OniMcp.Tools
{
    public static partial class WorldEditorTools
    {
        private static bool TryParseMapEditChangesFromPatchCoordinates(
            string current,
            string search,
            string replacement,
            out List<MapEditCell> changes,
            out string error)
        {
            changes = null;
            error = null;

            int[] currentThousands;
            int[] currentHundreds;
            int[] currentTens;
            int[] currentOnes;
            var currentRows = ParseMapRows(current, out currentThousands, out currentHundreds, out currentTens, out currentOnes, out error);
            if (currentRows == null)
                return true;

            int[] thousands;
            int[] hundreds;
            int[] tens;
            int[] ones;
            var searchRows = ParseMapRows(search, out thousands, out hundreds, out tens, out ones, out error, false);
            if (hundreds == null || tens == null || ones == null)
            {
                bool attempted = thousands != null || hundreds != null || tens != null || ones != null;
                if (attempted)
                    error = "SEARCH has incomplete X headers; copy all axis rows from format=edit (include 千位X when the map snapshot has one; it is required to address X>=1000).";
                return attempted;
            }

            int[] replacementThousands;
            int[] replacementHundreds;
            int[] replacementTens;
            int[] replacementOnes;
            var replacementRows = ParseMapRows(replacement, out replacementThousands, out replacementHundreds, out replacementTens, out replacementOnes, out error, false);
            if (replacementHundreds == null || replacementTens == null || replacementOnes == null)
            {
                error = "REPLACE must preserve explicit X coordinate headers (including 千位X when SEARCH has one).";
                return true;
            }
            if (searchRows == null || searchRows.Count == 0)
            {
                error = "SEARCH must include copied Y=... grid rows from the map snapshot.";
                changes = null;
                return true;
            }

            if (replacementRows == null || replacementRows.Count == 0)
            {
                error = "REPLACE must include edited Y=... grid rows.";
                changes = null;
                return true;
            }

            if (!TryBuildAxisCoordinates(thousands, hundreds, tens, ones, out int[] searchX, out error)
                || !TryBuildAxisCoordinates(replacementThousands, replacementHundreds, replacementTens, replacementOnes, out int[] replacementX, out error)
                || !TryBuildAxisCoordinates(currentThousands, currentHundreds, currentTens, currentOnes, out int[] currentX, out error))
                return true;
            if (!searchX.SequenceEqual(replacementX))
            {
                error = "REPLACE X coordinate headers differ from SEARCH.";
                return true;
            }
            if (!new HashSet<int>(searchRows.Keys).SetEquals(replacementRows.Keys))
            {
                error = "SEARCH and REPLACE must contain exactly the same Y rows.";
                return true;
            }
            var currentIndex = currentX.Select((x, index) => new { x, index }).ToDictionary(item => item.x, item => item.index);
            var result = new List<MapEditCell>();
            foreach (var row in searchRows)
            {
                if (!currentRows.TryGetValue(row.Key, out string[] currentSymbols))
                {
                    error = "SEARCH row Y=" + row.Key + " is outside the current map snapshot.";
                    return true;
                }
                string[] replacementSymbols;
                if (!replacementRows.TryGetValue(row.Key, out replacementSymbols))
                {
                    error = "REPLACE missing row Y=" + row.Key;
                    changes = null;
                    return true;
                }

                if (row.Value.Length != searchX.Length || replacementSymbols.Length != searchX.Length)
                {
                    error = "SEARCH/REPLACE row Y=" + row.Key + " width must exactly match the X headers after RLE expansion.";
                    return true;
                }
                for (int i = 0; i < searchX.Length; i++)
                {
                    int x = searchX[i];
                    if (!currentIndex.TryGetValue(x, out int currentOffset) || currentOffset >= currentSymbols.Length)
                    {
                        error = "X=" + x + " is outside the current map snapshot.";
                        return true;
                    }
                    string actual = currentSymbols[currentOffset];
                    if (!SearchTokenMatches(actual, row.Value[i]))
                    {
                        error = "Stale map snapshot at (" + x + "," + row.Key + "): expected `" + row.Value[i] + "`, current `" + actual + "`.";
                        return true;
                    }
                    if (ReplacementKeepsOriginal(replacementSymbols[i]))
                        continue;
                    if (MapTokensEquivalent(actual, replacementSymbols[i]))
                        continue;
                    result.Add(new MapEditCell
                    {
                        X = x,
                        Y = row.Key,
                        FromToken = actual,
                        ToToken = replacementSymbols[i]
                    });
                }
            }

            changes = result;
            return true;
        }

        private static bool TryGetPatchExplicitBounds(
            string search,
            out bool headersAttempted,
            out int x1,
            out int y1,
            out int x2,
            out int y2,
            out string error)
        {
            headersAttempted = false;
            x1 = y1 = x2 = y2 = 0;
            error = null;
            bool attemptedThousands = false;
            bool attemptedHundreds = false;
            bool attemptedTens = false;
            bool attemptedOnes = false;
            bool hasThousands = false;
            bool hasHundreds = false;
            bool hasTens = false;
            bool hasOnes = false;
            foreach (string rawLine in NormalizeSearchText(search).Split('\n'))
            {
                string line = rawLine.Trim();
                attemptedThousands |= line.StartsWith("千位X", StringComparison.Ordinal);
                attemptedHundreds |= line.StartsWith("百位X", StringComparison.Ordinal);
                attemptedTens |= line.StartsWith("十位X", StringComparison.Ordinal);
                attemptedOnes |= line.StartsWith("个位X", StringComparison.Ordinal);
                hasThousands |= line.StartsWith("千位X:", StringComparison.Ordinal);
                hasHundreds |= line.StartsWith("百位X:", StringComparison.Ordinal);
                hasTens |= line.StartsWith("十位X:", StringComparison.Ordinal);
                hasOnes |= line.StartsWith("个位X:", StringComparison.Ordinal);
            }
            headersAttempted = attemptedThousands || attemptedHundreds || attemptedTens || attemptedOnes;
            if (!headersAttempted)
                return false;
            if (attemptedThousands && !hasThousands)
            {
                error = "千位X header is malformed; it must use the exact '千位X: d d ...' form copied from format=edit (it is required to address X>=1000).";
                return false;
            }
            if (!hasHundreds || !hasTens || !hasOnes)
            {
                error = "Explicit X coordinate headers require 百位X, 十位X, and 个位X together; also copy 千位X when the map snapshot has one (required to address X>=1000).";
                return false;
            }

            int[] thousands;
            int[] hundreds;
            int[] tens;
            int[] ones;
            string parseError;
            var rows = ParseMapRows(search, out thousands, out hundreds, out tens, out ones, out parseError, false);
            if (rows == null || rows.Count == 0)
            {
                error = "Explicit X coordinate headers require at least one Y=... map row.";
                return false;
            }
            int[] coordinates;
            if (!TryBuildAxisCoordinates(thousands, hundreds, tens, ones, out coordinates, out parseError) || coordinates.Length == 0)
            {
                error = "Invalid explicit X coordinate headers: " + (parseError ?? "empty coordinate range");
                return false;
            }
            x1 = coordinates.Min();
            x2 = coordinates.Max();
            y1 = rows.Keys.Min();
            y2 = rows.Keys.Max();
            return true;
        }

        private static bool TryBuildAxisCoordinates(int[] thousands, int[] hundreds, int[] tens, int[] ones, out int[] coordinates, out string error)
        {
            coordinates = null;
            error = null;
            if (hundreds == null || tens == null || ones == null || hundreds.Length != tens.Length || tens.Length != ones.Length || ones.Length == 0)
            {
                error = "X coordinate headers must have equal non-zero widths.";
                return false;
            }
            if (thousands != null && thousands.Length != ones.Length)
            {
                error = "X coordinate headers must have equal non-zero widths.";
                return false;
            }
            if (hundreds.Any(value => value < 0 || value > 9)
                || tens.Any(value => value < 0 || value > 9)
                || ones.Any(value => value < 0 || value > 9)
                || (thousands != null && thousands.Any(value => value < 0 || value > 9)))
            {
                error = "X coordinate headers contain a non-decimal digit.";
                return false;
            }
            coordinates = Enumerable.Range(0, ones.Length)
                .Select(i => (thousands != null ? thousands[i] * 1000 : 0) + hundreds[i] * 100 + tens[i] * 10 + ones[i])
                .ToArray();
            if (coordinates.Distinct().Count() != coordinates.Length)
            {
                error = "X coordinate headers contain duplicate coordinates.";
                coordinates = null;
                return false;
            }
            return true;
        }
    }
}
