using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OniMcp.Tools
{
    /// <summary>
    /// Tokenizer-aligned text map formatting where every cell is one lowercase ASCII word
    /// that encodes to strictly one BPE token with its leading space (verified across
    /// o200k_base and cl100k_base), without human monospace padding.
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
            // Structures / overlays / entities
            "tile", "ladder", "door", "build", "base", "plan", "mark", "plant", "crew", "item",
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

        internal static string FormatRow(int y, IEnumerable<string> cellWords)
        {
            return y.ToString(CultureInfo.InvariantCulture)
                + " | "
                + string.Join(" ", cellWords.Select(NormalizeCellWord).ToArray());
        }

        internal static string NormalizeCellWord(string word)
        {
            string trimmed = string.IsNullOrWhiteSpace(word) ? "fog" : word.Trim().ToLowerInvariant();
            return KnownCellWords.Contains(trimmed) ? trimmed : "fog";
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
                case '@': return "mark";
                case 'b': return "plan";
                case 'A': return "base";
                case 'B': return "build";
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
            if (view == "power")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unknown/unrevealed/outside-world",
                    ["empty"] = "no power overlay object",
                    ["wire"] = "wire/conductive wire",
                    ["power"] = "power device"
                };
            }
            if (view == "gas_conduits")
                return OverlayTokenLegend("duct", "gas conduit");
            if (view == "liquid_conduits")
                return OverlayTokenLegend("pipe", "liquid conduit");
            if (view == "solid_conveyor")
                return OverlayTokenLegend("rail", "solid conveyor rail");
            if (view == "logic")
                return OverlayTokenLegend("logic", "automation wire");
            if (view == "temperature")
            {
                return new Dictionary<string, string>
                {
                    ["fog"] = "unknown/unrevealed/outside-world",
                    ["freeze"] = "freezing < -20C",
                    ["cold"] = "cold -20..5C",
                    ["mild"] = "mild 5..35C",
                    ["hot"] = "hot 35..75C",
                    ["burn"] = "extreme >= 75C"
                };
            }

            return new Dictionary<string, string>
            {
                ["fog"] = "unknown/unrevealed/outside-world",
                ["void"] = "vacuum",
                ["air"] = "oxygen",
                ["foul"] = "polluted oxygen",
                ["carbon"] = "carbon dioxide gas",
                ["hydro"] = "hydrogen",
                ["liquid"] = "liquid",
                ["solid"] = "solid natural tile",
                ["tile"] = "constructed tile/foundation",
                ["mark"] = "construction blueprint anchor/lower-left footprint cell",
                ["plan"] = "construction blueprint footprint overlay",
                ["base"] = "building anchor/lower-left footprint cell",
                ["build"] = "building footprint overlay",
                ["crew"] = "duplicant overlay",
                ["item"] = "loose item/debris overlay"
            };
        }

        private static Dictionary<string, string> OverlayTokenLegend(string word, string name)
        {
            return new Dictionary<string, string>
            {
                ["fog"] = "unknown/unrevealed/outside-world",
                ["empty"] = "no overlay object",
                [word] = name
            };
        }

        internal static string[] AgentMapLegendLines()
        {
            return new[]
            {
                "legend (1 word = 1 cell = 1 token): crew dupe | tile tile | ladder ladder | door door | build building | plan planned/under construction | plant plant | wire wire | pipe liquid pipe | duct gas pipe | logic logic wire (utilities shown only where no building/tile covers them)",
                "solids: stone sandstone, dirt dirt, algae algae, copper copper ore, coal coal, oxide oxylite, iron iron ore, gold gold amalgam, granite granite, rock igneous, shale sedimentary, fert fertilizer, slime polluted dirt, ice ice, solid other solid, sand FALLING solid (never dig below)",
                "liquids: water water, mud polluted water, salt brine/salt water, liquid other liquid",
                "gases: air oxygen, thin thin oxygen (<0.5kg), foul polluted oxygen, carbon CO2, hydro hydrogen, chlorine chlorine, methane natural gas, gas other gas, void vacuum, fog unknown/unrevealed"
            };
        }
    }
}
