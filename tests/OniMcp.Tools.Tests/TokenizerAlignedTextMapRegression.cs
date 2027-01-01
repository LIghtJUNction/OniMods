using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OniMcp.Tools;

internal static class TokenizerAlignedTextMapRegression
{
    public static void Run()
    {
        int checks = 0;

        // 1. Vocabulary hygiene: every axis digit word and cell word is lowercase ASCII letters only (no spaces, digits, punctuation).
        checks += AssertVocabHygiene();

        // 2. Column guide aligns 1-to-1 with data row cell indices (col i -> x1 + i).
        checks += AssertColumnGuideAlignment();

        // 3. Row formatting uses uniform "<y> | <w0> <w1> ..." without human monospace PadLeft/PadRight padding.
        checks += AssertRowFormattingNoHumanPadding();

        // 4. WorldTextMap symbol mapping (including multi-cell anchor vs span) produces only known 1-token words.
        checks += AssertWorldTextMapSymbolMapping();

        // 5. Transposed view (rows=X, cols=Y) aligns 1-to-1 along Y for vertical shafts.
        checks += AssertTransposedViewAlignment();

        // 6. 1D/2D geometry expansion (vertical line, horizontal stride, L-path dedup, rect tiling, diagonal rejection).
        checks += AssertGeometryExpansion();

        // 8. Complete 1-to-1 ONI Wiki token catalog bijection & round-trip.
        checks += AssertWikiTokenCatalogBijection();

        // 7. Multi-cell footprint anchor resolution (1-cell anchor, side-by-side 1-cell anchors, tiled WxH, hole/partial rejection).
        checks += AssertMultiCellFootprintAnchors();

        Console.WriteLine($"PASS: {checks} tokenizer-aligned text map assertions");
    }

    private static int AssertVocabHygiene()
    {
        int checks = 0;
        if (TokenizerAlignedTextMap.AxisDigitWords.Length != 10)
            throw new Exception("AxisDigitWords must contain exactly 10 digit words.");
        checks++;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string w in TokenizerAlignedTextMap.AxisDigitWords)
        {
            AssertCleanSingleWord(w, "AxisDigitWords");
            if (!seen.Add(w))
                throw new Exception("Duplicate AxisDigitWord: " + w);
            checks++;
        }

        if (!TokenizerAlignedTextMap.IsKnownCellWord("span"))
            throw new Exception("AllCellWords must include 'span' for multi-cell footprint cells.");
        checks++;

        var seenCells = new HashSet<string>(StringComparer.Ordinal);
        foreach (string w in TokenizerAlignedTextMap.AllCellWords)
        {
            AssertCleanSingleWord(w, "AllCellWords");
            if (!seenCells.Add(w))
                throw new Exception("Duplicate AllCellWord: " + w);
            if (!TokenizerAlignedTextMap.IsKnownCellWord(w))
                throw new Exception("IsKnownCellWord returned false for: " + w);
            checks += 2;
        }

        if (TokenizerAlignedTextMap.NormalizeCellWord("  water  ") != "water")
            throw new Exception("NormalizeCellWord should trim known words.");
        if (TokenizerAlignedTextMap.NormalizeCellWord("unknown_multi_token") != "fog")
            throw new Exception("NormalizeCellWord should fall back to fog for unknown tokens.");
        checks += 2;

        return checks;
    }

    private static int AssertColumnGuideAlignment()
    {
        int checks = 0;
        var sb = new StringBuilder();
        TokenizerAlignedTextMap.AppendColumnGuide(sb, 98, 103);
        string[] lines = sb.ToString().Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        if (lines.Length != 3)
            throw new Exception($"Expected 3 guide lines (header, ten, one), got {lines.Length}");
        checks++;

        string[] tenTokens = SplitGridLine(lines[1], out string tenPrefix);
        string[] oneTokens = SplitGridLine(lines[2], out string onePrefix);
        if (tenPrefix != "ten" || onePrefix != "one")
            throw new Exception($"Unexpected guide prefixes: '{tenPrefix}', '{onePrefix}'");
        if (tenTokens.Length != 6 || oneTokens.Length != 6)
            throw new Exception($"Expected 6 column guide words for 98..103, got {tenTokens.Length}/{oneTokens.Length}");
        checks += 2;

        string[] expectedTens = { "nine", "nine", "zero", "zero", "zero", "zero" };
        string[] expectedOnes = { "eight", "nine", "zero", "one", "two", "three" };
        for (int i = 0; i < 6; i++)
        {
            if (tenTokens[i] != expectedTens[i] || oneTokens[i] != expectedOnes[i])
                throw new Exception($"Column {i} mismatch: got ({tenTokens[i]},{oneTokens[i]}), expected ({expectedTens[i]},{expectedOnes[i]})");
            checks++;
        }

        return checks;
    }

    private static int AssertRowFormattingNoHumanPadding()
    {
        int checks = 0;
        int[] ys = { 0, 9, 10, 99, 100, 120, 999 };
        string[] rowWords = { "stone", "air", "build", "span", "crew", "water" };
        foreach (int y in ys)
        {
            string line = TokenizerAlignedTextMap.FormatRow(y, rowWords);
            if (line.StartsWith(" ", StringComparison.Ordinal))
                throw new Exception($"Row must not have leading monospace padding: '{line}'");
            if (line.Contains("  "))
                throw new Exception($"Row must not contain double-space padding: '{line}'");
            string[] cells = SplitGridLine(line, out string prefix);
            if (prefix != y.ToString())
                throw new Exception($"Row prefix mismatch: got '{prefix}', expected '{y}'");
            if (!cells.SequenceEqual(rowWords))
                throw new Exception($"Row cells mismatch for y={y}: '{line}'");
            checks += 4;
        }
        return checks;
    }

    private static int AssertWorldTextMapSymbolMapping()
    {
        int checks = 0;
        char[] symbols = { '?', '.', 'O', 'P', 'C', 'H', 'L', 'S', 'T', '@', 'b', 'A', 'B', 'D', 'i', 'w', 'g', 'l', 's', 'a', 'p', 'F', 'c', 'm', 'h', 'X' };
        foreach (char sym in symbols)
        {
            string wBase = TokenizerAlignedTextMap.WordForWorldTextMapSymbol(sym, false);
            string wOverlay = TokenizerAlignedTextMap.WordForWorldTextMapSymbol(sym, true);
            if (!TokenizerAlignedTextMap.IsKnownCellWord(wBase))
                throw new Exception($"Unknown base word '{wBase}' for symbol '{sym}'");
            if (!TokenizerAlignedTextMap.IsKnownCellWord(wOverlay))
                throw new Exception($"Unknown overlay word '{wOverlay}' for symbol '{sym}'");
            checks += 2;
        }

        // Verify multi-cell anchor vs span distinction
        if (TokenizerAlignedTextMap.WordForWorldTextMapSymbol('A', false) != "build")
            throw new Exception("Completed building anchor 'A' must map to 'build'.");
        if (TokenizerAlignedTextMap.WordForWorldTextMapSymbol('B', false) != "span")
            throw new Exception("Completed multi-cell building footprint 'B' must map to 'span'.");
        if (TokenizerAlignedTextMap.WordForWorldTextMapSymbol('@', false) != "plan")
            throw new Exception("Planned blueprint anchor '@' must map to 'plan'.");
        if (TokenizerAlignedTextMap.WordForWorldTextMapSymbol('b', false) != "span")
            throw new Exception("Planned multi-cell blueprint footprint 'b' must map to 'span'.");
        checks += 4;

        string[] views = { "base", "temperature", "power", "gas_conduits", "liquid_conduits", "solid_conveyor", "logic" };
        foreach (string view in views)
        {
            var legend = TokenizerAlignedTextMap.BuildWorldTextMapTokenLegend(view);
            if (legend.Count == 0)
                throw new Exception($"Empty legend for view '{view}'");
            foreach (string key in legend.Keys)
            {
                if (!TokenizerAlignedTextMap.IsKnownCellWord(key))
                    throw new Exception($"Legend key '{key}' in view '{view}' is not in AllCellWords.");
                checks++;
            }
        }
        return checks;
    }

    private static int AssertTransposedViewAlignment()
    {
        int checks = 0;
        var sb = new StringBuilder();
        TokenizerAlignedTextMap.AppendTransposedColumnGuide(sb, 98, 103);
        string[] lines = sb.ToString().Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        if (lines.Length != 3 || !lines[0].Contains("transposed rows=X cols=Y"))
            throw new Exception("Transposed guide must announce rows=X cols=Y and emit 3 lines.");
        checks++;

        string[] tenTokens = SplitGridLine(lines[1], out string tenPrefix);
        string[] oneTokens = SplitGridLine(lines[2], out string onePrefix);
        if (tenPrefix != "ten" || onePrefix != "one" || tenTokens.Length != 6 || oneTokens.Length != 6)
            throw new Exception("Transposed guide prefixes/lengths mismatch.");
        checks++;

        int[] xs = { 0, 9, 10, 99, 100, 120, 999 };
        string[] colWords = { "ladder", "ladder", "ladder", "ladder", "ladder", "ladder" };
        foreach (int x in xs)
        {
            string row = TokenizerAlignedTextMap.FormatTransposedRow(x, colWords);
            if (row.StartsWith(" ", StringComparison.Ordinal) || row.Contains("  "))
                throw new Exception($"Transposed row must not have monospace padding: '{row}'");
            string[] cells = SplitGridLine(row, out string prefix);
            if (prefix != x.ToString() || !cells.SequenceEqual(colWords))
                throw new Exception($"Transposed row mismatch for x={x}: '{row}'");
            checks += 2;
        }
        return checks;
    }

    private static int AssertGeometryExpansion()
    {
        int checks = 0;

        // Vertical ladder shaft (16 cells along Y)
        if (!TokenizerAlignedTextMap.ExpandGridLine(104, 110, 104, 125, 1, 1, out List<System.Tuple<int, int>> shaft, out string err) || err != null)
            throw new Exception("Vertical shaft expansion failed: " + err);
        if (shaft.Count != 16 || shaft[0].Item1 != 104 || shaft[0].Item2 != 110 || shaft[15].Item2 != 125)
            throw new Exception("Unexpected vertical shaft points.");
        checks += 2;

        // Horizontal 2x1 bed row via ExpandGridRect (x=100..105 -> 3 anchors at 100, 102, 104)
        if (!TokenizerAlignedTextMap.ExpandGridRect(100, 120, 105, 120, 2, 1, out List<System.Tuple<int, int>> beds, out err) || err != null)
            throw new Exception("Horizontal strided bed row failed: " + err);
        if (beds.Count != 3 || beds[0].Item1 != 100 || beds[1].Item1 != 102 || beds[2].Item1 != 104)
            throw new Exception("Unexpected strided bed anchors.");
        checks += 2;

        // L-shaped orthogonal path deduplicates shared corner (104, 115)
        var waypoints = new List<System.Tuple<int, int>>
        {
            System.Tuple.Create(104, 110),
            System.Tuple.Create(104, 115),
            System.Tuple.Create(108, 115)
        };
        if (!TokenizerAlignedTextMap.ExpandGridPath(waypoints, 1, 1, out List<System.Tuple<int, int>> path, out err) || err != null)
            throw new Exception("Orthogonal L-path expansion failed: " + err);
        if (path.Count != 10 || path[0].Item2 != 110 || path[9].Item1 != 108 || path[9].Item2 != 115)
            throw new Exception($"Unexpected L-path count/endpoints: {path.Count}");
        checks += 2;

        // Diagonal line must be rejected
        if (TokenizerAlignedTextMap.ExpandGridLine(100, 100, 102, 102, 1, 1, out _, out err))
            throw new Exception("Diagonal line must be rejected.");
        checks++;

        // Misaligned multi-cell rect must be rejected
        if (TokenizerAlignedTextMap.ExpandGridRect(100, 120, 104, 120, 2, 1, out _, out err))
            throw new Exception("Width-5 rect for 2x1 stride must be rejected.");
        checks++;

        return checks;
    }

    private static int AssertMultiCellFootprintAnchors()
    {
        int checks = 0;

        // 1) Single-cell anchor shorthand for 4x3 building
        var single = new List<System.Tuple<int, int>> { System.Tuple.Create(100, 120) };
        if (!TokenizerAlignedTextMap.ResolveFootprintAnchors("Electrolyzer", "Neutral", 4, 3, single, out List<System.Tuple<int, int>> anchors, out string err)
            || anchors.Count != 1 || anchors[0].Item1 != 100 || anchors[0].Item2 != 120)
            throw new Exception("Single-cell anchor resolution failed: " + err);
        checks++;

        // 2) Tiled 4x2 solid rectangle for 2x2 building -> 2 anchors at (100,120) and (102,120)
        var tiled = new List<System.Tuple<int, int>>();
        for (int y = 120; y <= 121; y++)
            for (int x = 100; x <= 103; x++)
                tiled.Add(System.Tuple.Create(x, y));
        if (!TokenizerAlignedTextMap.ResolveFootprintAnchors("Bed", "Neutral", 2, 2, tiled, out anchors, out err)
            || anchors.Count != 2 || anchors[0].Item1 != 100 || anchors[1].Item1 != 102)
            throw new Exception("Tiled 4x2 footprint resolution failed: " + err);
        checks++;

        // 3) Side-by-side 1-cell anchors for 1x2 vertical building at (100,120) and (101,120)
        var sideBySide = new List<System.Tuple<int, int>> { System.Tuple.Create(100, 120), System.Tuple.Create(101, 120) };
        if (!TokenizerAlignedTextMap.ResolveFootprintAnchors("Door", "Neutral", 1, 2, sideBySide, out anchors, out err)
            || anchors.Count != 2 || anchors[0].Item1 != 100 || anchors[1].Item1 != 101)
            throw new Exception("Side-by-side 1-cell anchors for 1x2 building failed: " + err);
        checks++;

        // 4) Stacked 1-cell anchors for 2x1 horizontal building at (100,120) and (100,121)
        var stacked = new List<System.Tuple<int, int>> { System.Tuple.Create(100, 120), System.Tuple.Create(100, 121) };
        if (!TokenizerAlignedTextMap.ResolveFootprintAnchors("Cot", "Neutral", 2, 1, stacked, out anchors, out err)
            || anchors.Count != 2 || anchors[0].Item2 != 120 || anchors[1].Item2 != 121)
            throw new Exception("Stacked 1-cell anchors for 2x1 building failed: " + err);
        checks++;

        // 5) Ambiguous 3x2 rectangle for 2x2 building must be rejected
        var bad = new List<System.Tuple<int, int>>();
        for (int y = 120; y <= 121; y++)
            for (int x = 100; x <= 102; x++)
                bad.Add(System.Tuple.Create(x, y));
        if (TokenizerAlignedTextMap.ResolveFootprintAnchors("Bed", "Neutral", 2, 2, bad, out _, out err))
            throw new Exception("Ambiguous 3x2 footprint for 2x2 building must be rejected.");
        checks++;

        return checks;
    }


    private static int AssertWikiTokenCatalogBijection()
    {
        int checks = 0;
        var entries = OniWikiTokenCatalog.AllEntries;
        if (entries.Length < 900)
            throw new Exception($"Expected full ONI Wiki token catalog (>=900 entries), got {entries.Length}");
        checks++;

        var seenTokens = new HashSet<string>(StringComparer.Ordinal);
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var axisSet = new HashSet<string>(TokenizerAlignedTextMap.AxisDigitWords, StringComparer.Ordinal);
        axisSet.Add("ten");

        foreach (var e in entries)
        {
            AssertCleanSingleWord(e.Token, "OniWikiTokenCatalog:" + e.Category + ":" + e.Id);
            if (axisSet.Contains(e.Token))
                throw new Exception($"Catalog token '{e.Token}' collides with reserved axis word.");
            if (!seenTokens.Add(e.Token))
                throw new Exception($"Duplicate token '{e.Token}' in OniWikiTokenCatalog.");
            string key = e.Category + ":" + e.Id;
            if (!seenKeys.Add(key))
                throw new Exception($"Duplicate key '{key}' in OniWikiTokenCatalog.");
            if (!OniWikiTokenCatalog.TryGetByToken(e.Token, out OniWikiTokenEntry rev) || rev.Id != e.Id || rev.Category != e.Category)
                throw new Exception($"Reverse lookup failed for token '{e.Token}'.");
            if (!OniWikiTokenCatalog.TryGetByKey(e.Category, e.Id, out OniWikiTokenEntry fwd) || fwd.Token != e.Token)
                throw new Exception($"Forward lookup failed for key '{key}'.");
            checks++;
        }

        if (!OniWikiTokenCatalog.TryGetToken("Water", out string waterTok) || waterTok != "water")
            throw new Exception("Water must map to 'water'.");
        if (!OniWikiTokenCatalog.TryGetToken("Oxygen", out string o2Tok) || o2Tok != "air")
            throw new Exception("Oxygen must map to 'air'.");
        if (!OniWikiTokenCatalog.TryGetToken("Ladder", out string ladTok) || ladTok != "ladder")
            throw new Exception("Ladder must map to 'ladder'.");
        if (!OniWikiTokenCatalog.TryGetToken("Bed", out string bedTok) || bedTok != "bed")
            throw new Exception("Bed must map to 'bed'.");
        checks += 4;
        var splitEntry = OniWikiTokenCatalog.Lookup("split");
        if (splitEntry == null || splitEntry.Id != "Electrolyzer" || splitEntry.WikiTips.Length == 0 || string.IsNullOrEmpty(splitEntry.Effect))
            throw new Exception("Lookup('split') must return Electrolyzer with effect and wiki tips.");
        if (OniWikiTokenCatalog.Lookup("电解器")?.Token != "split")
            throw new Exception("Lookup('电解器') must return token 'split'.");
        var spomHits = OniWikiTokenCatalog.Search("SPOM", "Building", 5);
        if (!spomHits.Any(h => h.Id == "Electrolyzer"))
            throw new Exception("Search('SPOM', 'Building') must find Electrolyzer.");
        string formatted = OniWikiTokenCatalog.FormatQueryResponse("split");
        if (!formatted.Contains("oxygennotincluded.wiki.gg/wiki/") || !formatted.Contains("SPOM"))
            throw new Exception("FormatQueryResponse('split') must include Wiki URL and SPOM tip.");
        checks += 4;

        return checks;
    }

    private static void AssertCleanSingleWord(string word, string source)
    {
        if (string.IsNullOrEmpty(word))
            throw new Exception($"{source} contains empty word.");
        foreach (char ch in word)
        {
            if (ch < 'a' || ch > 'z')
                throw new Exception($"{source} word '{word}' contains non-lowercase-ASCII char '{ch}'.");
        }
    }

    private static string[] SplitGridLine(string line, out string prefix)
    {
        int sep = line.IndexOf(" | ", StringComparison.Ordinal);
        if (sep < 0)
            throw new Exception("Missing ' | ' separator in line: " + line);
        prefix = line.Substring(0, sep);
        return line.Substring(sep + 3).Split(' ');
    }
}
