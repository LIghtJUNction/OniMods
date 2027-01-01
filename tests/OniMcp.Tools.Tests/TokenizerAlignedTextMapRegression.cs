using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OniMcp.Tools;

internal static class TokenizerAlignedTextMapRegression
{
    public static void Run()
    {
        int assertions = 0;
        Action<bool, string> check = (condition, message) =>
        {
            if (!condition)
                throw new InvalidOperationException("TokenizerAlignedTextMap: " + message);
            assertions++;
        };

        // 1. Vocabulary invariants: lowercase ASCII letters only, no duplicates, no whitespace.
        check(TokenizerAlignedTextMap.AxisDigitWords.Length == 10, "axis digit words must cover 0..9");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string word in TokenizerAlignedTextMap.AxisDigitWords.Concat(TokenizerAlignedTextMap.AllCellWords))
        {
            check(!string.IsNullOrEmpty(word), "vocabulary word must not be empty");
            check(word.All(c => c >= 'a' && c <= 'z'), "vocabulary word must be pure lowercase ASCII: " + word);
            check(seen.Add(word), "vocabulary word must be unique: " + word);
        }

        // 2. Column guide & row alignment across 1-, 2-, and 3-digit coordinates without monospace padding.
        var sb = new StringBuilder();
        TokenizerAlignedTextMap.AppendColumnGuide(sb, 95, 106);
        string[] headerLines = sb.ToString().Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        check(headerLines.Length == 3, "column guide must emit metadata + ten + one rows");
        check(headerLines[0].Contains("x: 95..106") && headerLines[0].Contains("1 word = 1 cell = 1 token"),
            "column guide metadata must document 1-word=1-cell=1-token invariant");
        check(headerLines[1] == "ten | nine nine nine nine nine zero zero zero zero zero zero zero",
            "ten header must align 1 word per column: " + headerLines[1]);
        check(headerLines[2] == "one | five six seven eight nine zero one two three four five six",
            "one header must align 1 word per column: " + headerLines[2]);

        string[] sampleCells = { "stone", "air", "air", "tile", "ladder", "door", "crew", "water", "sand", "coal", "gold", "fog" };
        foreach (int y in new[] { 0, 9, 10, 99, 100, 999 })
        {
            string row = TokenizerAlignedTextMap.FormatRow(y, sampleCells);
            check(row.StartsWith(y + " | ", StringComparison.Ordinal), "row prefix must not add monospace padding: " + row);
            check(!row.Contains("  "), "row must never contain double spaces: " + row);
            string[] parts = row.Split(new[] { " | " }, StringSplitOptions.None);
            check(parts.Length == 2, "row must contain single pipe delimiter");
            string[] cells = parts[1].Split(' ');
            check(cells.Length == sampleCells.Length, "row cell count must equal width");
        }

        // 3. Unknown / malformed cell words normalize safely to "fog".
        check(TokenizerAlignedTextMap.NormalizeCellWord("  AIR ") == "air", "known words normalize cleanly");
        check(TokenizerAlignedTextMap.NormalizeCellWord("po2") == "fog", "multi-token abbreviations must not pass through");
        check(TokenizerAlignedTextMap.NormalizeCellWord("") == "fog", "empty cell word normalizes to fog");

        // 4. Every WorldTextMap symbol maps to a known single-token word and every view legend uses known words.
        char[] allSymbols = { '?', '.', 'O', 'P', 'C', 'H', 'L', 'S', 'T', '@', 'b', 'A', 'B', 'D', 'i', 'w', 'g', 'l', 's', 'a', 'p', 'F', 'c', 'm', 'h', 'X' };
        foreach (char sym in allSymbols)
        {
            string baseWord = TokenizerAlignedTextMap.WordForWorldTextMapSymbol(sym, false);
            string overlayWord = TokenizerAlignedTextMap.WordForWorldTextMapSymbol(sym, true);
            check(TokenizerAlignedTextMap.IsKnownCellWord(baseWord), "base symbol mapped to unknown word: " + sym + "->" + baseWord);
            check(TokenizerAlignedTextMap.IsKnownCellWord(overlayWord), "overlay symbol mapped to unknown word: " + sym + "->" + overlayWord);
        }
        check(TokenizerAlignedTextMap.WordForWorldTextMapSymbol('.', false) == "void", "base '.' must map to void");
        check(TokenizerAlignedTextMap.WordForWorldTextMapSymbol('.', true) == "empty", "overlay '.' must map to empty");

        foreach (string view in new[] { "base", "power", "gas_conduits", "liquid_conduits", "solid_conveyor", "logic", "temperature" })
        {
            var legend = TokenizerAlignedTextMap.BuildWorldTextMapTokenLegend(view);
            check(legend.Count >= 3, "legend must be populated for view: " + view);
            foreach (string key in legend.Keys)
                check(TokenizerAlignedTextMap.IsKnownCellWord(key), "legend key must be a verified single-token word: " + view + ":" + key);
        }

        Console.WriteLine("PASS: " + assertions + " tokenizer-aligned text map assertions");
    }
}
