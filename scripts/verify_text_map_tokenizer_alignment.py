#!/usr/bin/env python3
"""Verify OniMcp text map vocabulary and row/column alignment against real BPE tokenizers."""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TOKENIZER_CS = ROOT / "mods/OniMcp/Tools/Impl/World/TokenizerAlignedTextMap.cs"
FORMATTING_CS = ROOT / "mods/OniMcp/Tools/Impl/World/WorldTextMapFormatting.cs"
READ_TOOLS_CS = ROOT / "mods/OniMcp/Tools/Impl/World/WorldTextMapReadTools.cs"
AGENT_DASHBOARD_CS = ROOT / "mods/OniMcp/Tools/Entry/AgentControlDashboard.cs"
AGENT_DIG_BUILD_CS = ROOT / "mods/OniMcp/Tools/Entry/AgentControlDigBuild.cs"
FOOTPRINTS_CS = ROOT / "mods/OniMcp/Tools/WorldEditor/WorldEditorMapEditFootprints.cs"
WIKI_CATALOG_CS = ROOT / "mods/OniMcp/Tools/Impl/World/OniWikiTokenCatalog.cs"

ENCODINGS = ("o200k_base", "cl100k_base")


def extract_string_array(source: str, field_name: str) -> list[str]:
    pattern = rf"{re.escape(field_name)}\s*=\s*\{{(.*?)\}};"
    match = re.search(pattern, source, re.DOTALL)
    if not match:
        raise AssertionError(f"Could not locate {field_name} in {TOKENIZER_CS}")
    words = re.findall(r'"([a-z]+)"', match.group(1))
    if not words:
        raise AssertionError(f"No words extracted for {field_name}")
    return words


def verify_source_contracts(axis_words: list[str], cell_words: list[str]) -> None:
    if len(axis_words) != 10:
        raise AssertionError(f"AxisDigitWords must have 10 entries, got {len(axis_words)}")
    if len(set(axis_words)) != 10:
        raise AssertionError("AxisDigitWords contains duplicates")
    if len(set(cell_words)) != len(cell_words):
        raise AssertionError("AllCellWords contains duplicates")
    if "span" not in cell_words:
        raise AssertionError("AllCellWords must include 'span' for multi-cell footprints")

    for w in axis_words + cell_words:
        if not re.fullmatch(r"[a-z]+", w):
            raise AssertionError(f"Word {w!r} must be lowercase ASCII letters only")

    fmt_src = FORMATTING_CS.read_text(encoding="utf-8")
    read_src = READ_TOOLS_CS.read_text(encoding="utf-8")
    dash_src = AGENT_DASHBOARD_CS.read_text(encoding="utf-8")
    dig_src = AGENT_DIG_BUILD_CS.read_text(encoding="utf-8")
    fp_src = FOOTPRINTS_CS.read_text(encoding="utf-8")

    # Verify WorldTextMapFormatting & WorldTextMapReadTools dropped monospace padding and support transpose
    if "PadToken" in fmt_src or "PadLeft(4)" in fmt_src or "PadRight(4)" in fmt_src:
        raise AssertionError("WorldTextMapFormatting.cs still contains human monospace padding")
    if "TokenizerAlignedTextMap.AppendColumnGuide" not in fmt_src:
        raise AssertionError("WorldTextMapFormatting.cs must delegate column guide to TokenizerAlignedTextMap")
    if "TokenizerAlignedTextMap.FormatRow" not in read_src:
        raise AssertionError("WorldTextMapReadTools.cs must format plain rows via TokenizerAlignedTextMap.FormatRow")
    if "AppendTransposedColumnGuide" not in read_src or "FormatTransposedRow" not in read_src:
        raise AssertionError("WorldTextMapReadTools.cs must support transpose=true via TokenizerAlignedTextMap")

    # Verify AgentControlDashboard uses TokenizerAlignedTextMap, transpose, and span
    if "TokenizerAlignedTextMap.AppendColumnGuide" not in dash_src or "TokenizerAlignedTextMap.FormatRow" not in dash_src:
        raise AssertionError("AgentControlDashboard.cs must render map via TokenizerAlignedTextMap")
    if "AppendTransposedColumnGuide" not in dash_src or "FormatTransposedRow" not in dash_src:
        raise AssertionError("AgentControlDashboard.cs must support transpose=true via TokenizerAlignedTextMap")
    if "private static char CellChar(" in dash_src:
        raise AssertionError("AgentControlDashboard.cs still contains legacy dense-ASCII CellChar")
    returned_words = set(re.findall(r'return\s+"([a-z]+)"\s*;', dash_src.split("private static string CellWord", 1)[1]))
    if not returned_words:
        raise AssertionError("No cell words found in AgentControlDashboard.CellWord")
    if "span" not in returned_words:
        raise AssertionError("AgentControlDashboard.CellWord must emit 'span' for multi-cell footprints")
    unknown = sorted(returned_words - set(cell_words))
    if unknown:
        raise AssertionError(f"AgentControlDashboard.CellWord returns unregistered words: {unknown}")

    # Verify AgentControlDigBuild supports 1D/2D geometry expansion for vertical/horizontal/path builds
    if "TokenizerAlignedTextMap.ExpandGridPath" not in dig_src or "TokenizerAlignedTextMap.ExpandGridRect" not in dig_src:
        raise AssertionError("AgentControlDigBuild.cs must expand line/rect/path build targets via TokenizerAlignedTextMap")

    # Verify WorldEditorMapEditFootprints delegates multi-cell anchor resolution to TokenizerAlignedTextMap
    if "TokenizerAlignedTextMap.ResolveFootprintAnchors" not in fp_src:
        raise AssertionError("WorldEditorMapEditFootprints.cs must delegate to TokenizerAlignedTextMap.ResolveFootprintAnchors")
    if "token_lookup" not in (ROOT / "mods/OniMcp/Tools/Entry/AgentControlTools.cs").read_text(encoding="utf-8"):
        raise AssertionError("AgentControlTools.cs must expose token_lookup")
    if "token_lookup" not in (ROOT / "mods/OniMcp/Tools/Entry/ReadTools.cs").read_text(encoding="utf-8"):
        raise AssertionError("ReadTools.cs must expose token_lookup")


def verify_real_tokenizers(axis_words: list[str], cell_words: list[str]) -> None:
    try:
        import tiktoken
    except ImportError as exc:
        raise AssertionError(
            "Real BPE tokenizer package 'tiktoken' is required for text-map tokenizer alignment verification. "
            "Install with: python3 -m pip install tiktoken"
        ) from exc

    all_words = sorted(set(axis_words + cell_words))
    sample_row_cells = ["stone", "air", "build", "span", "crew", "water"]
    sample_tens = [axis_words[(x // 10) % 10] for x in range(98, 104)]
    sample_ones = [axis_words[x % 10] for x in range(98, 104)]

    for enc_name in ENCODINGS:
        enc = tiktoken.get_encoding(enc_name)

        # 1. Every word with leading space must be strictly 1 token.
        bad_single = []
        for w in all_words:
            toks = enc.encode(" " + w)
            if len(toks) != 1:
                bad_single.append((w, len(toks), toks))
        if bad_single:
            raise AssertionError(f"[{enc_name}] Words not strictly 1 token with leading space: {bad_single}")

        # 2. Every adjacent pair in the full Cartesian product must stay strictly 2 tokens (zero BPE merges/splits).
        bad_pairs = []
        for w1 in all_words:
            for w2 in all_words:
                toks = enc.encode(f" {w1} {w2}")
                if len(toks) != 2:
                    bad_pairs.append((w1, w2, len(toks)))
        if bad_pairs:
            raise AssertionError(f"[{enc_name}] Adjacent word pairs violated 1-cell=1-token ({len(bad_pairs)} pairs, first 5: {bad_pairs[:5]})")

        # 3. Guide prefixes and numeric row prefixes (0..999) for both normal and transposed rows must be strictly 2 tokens.
        for prefix in ("ten |", "one |"):
            toks = enc.encode(prefix)
            if len(toks) != 2:
                raise AssertionError(f"[{enc_name}] Guide prefix {prefix!r} is {len(toks)} tokens (expected 2)")
        for coord in range(0, 1000):
            toks = enc.encode(f"{coord} |")
            if len(toks) != 2:
                raise AssertionError(f"[{enc_name}] Row prefix '{coord} |' is {len(toks)} tokens (expected 2)")

        # 4. Full grid check: normal & transposed header + data rows across 1/2/3-digit boundaries have exact 2 + width tokens,
        #    and token index (2 + i) decodes to " " + word[i].
        grid_lines = [
            ("ten", sample_tens),
            ("one", sample_ones),
        ] + [(str(c), sample_row_cells) for c in (0, 9, 10, 99, 100, 120, 999)]

        for label, words in grid_lines:
            line = f"{label} | " + " ".join(words)
            toks = enc.encode(line)
            expected_len = 2 + len(words)
            if len(toks) != expected_len:
                raise AssertionError(f"[{enc_name}] Line {line!r} encoded to {len(toks)} tokens, expected {expected_len}")
            for i, word in enumerate(words):
                decoded = enc.decode([toks[2 + i]])
                if decoded != " " + word:
                    raise AssertionError(
                        f"[{enc_name}] Column alignment mismatch on {line!r} col {i}: "
                        f"token[{2 + i}] decoded to {decoded!r}, expected {' ' + word!r}"
                    )

        print(
            f"OK: {enc_name} verified {len(all_words)} words (incl. span), "
            f"{len(all_words) ** 2} adjacent pairs, 1000 normal/transposed row prefixes, "
            f"and exact 1-cell=1-token column alignment"
        )




def verify_wiki_catalog_bijection() -> None:
    import tiktoken

    src = WIKI_CATALOG_CS.read_text(encoding="utf-8")
    entries = re.findall(
        r'new OniWikiTokenEntry\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)",\s*"([^"]*)",\s*"([^"]*)",',
        src,
    )
    if len(entries) < 900:
        raise AssertionError(f"Expected >=900 entries in OniWikiTokenCatalog.cs, got {len(entries)}")

    reserved = {"zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten"}
    keys = [f"{cat}:{item_id}" for cat, item_id, _tok, _en, _zh in entries]
    tokens = [tok for _cat, _item_id, tok, _en, _zh in entries]
    if len(keys) != len(set(keys)):
        raise AssertionError("Duplicate Category:Id key in OniWikiTokenCatalog.cs")
    if len(tokens) != len(set(tokens)):
        raise AssertionError("Duplicate token in OniWikiTokenCatalog.cs (must be 1-to-1 bijection)")
    if set(tokens) & reserved:
        raise AssertionError(f"OniWikiTokenCatalog tokens collide with reserved axis words: {set(tokens) & reserved}")

    for enc_name in ENCODINGS:
        enc = tiktoken.get_encoding(enc_name)
        for tok in tokens:
            t = enc.encode(" " + tok)
            if len(t) != 1:
                raise AssertionError(f"[{enc_name}] Wiki catalog token {tok!r} is {len(t)} tokens (expected 1)")
        for i in range(len(tokens)):
            w1 = tokens[i]
            w2 = tokens[(i + 1) % len(tokens)]
            if len(enc.encode(f" {w1} {w2}")) != 2:
                raise AssertionError(f"[{enc_name}] Wiki catalog pair ({w1}, {w2}) merged/split")
        print(f"OK: {enc_name} verified 1-to-1 ONI Wiki catalog ({len(entries)} items, zero collisions, all strictly 1 token)")


def main() -> int:
    src = TOKENIZER_CS.read_text(encoding="utf-8")
    axis_words = extract_string_array(src, "AxisDigitWords")
    cell_words = extract_string_array(src, "AllCellWords")
    verify_source_contracts(axis_words, cell_words)
    verify_real_tokenizers(axis_words, cell_words)
    verify_wiki_catalog_bijection()
    return 0


if __name__ == "__main__":
    sys.exit(main())
