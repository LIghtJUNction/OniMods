#!/usr/bin/env python3
"""Verify 1-word = 1-cell = 1-token text map alignment using real BPE tokenizers."""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TOKENIZER_MAP_CS = ROOT / "mods/OniMcp/Tools/Impl/World/TokenizerAlignedTextMap.cs"
FORMATTING_CS = ROOT / "mods/OniMcp/Tools/Impl/World/WorldTextMapFormatting.cs"
READ_TOOLS_CS = ROOT / "mods/OniMcp/Tools/Impl/World/WorldTextMapReadTools.cs"
AGENT_DASHBOARD_CS = ROOT / "mods/OniMcp/Tools/Entry/AgentControlDashboard.cs"

ENCODINGS = ("o200k_base", "cl100k_base")


def extract_string_array(source: str, field_name: str) -> list[str]:
    pattern = rf"{re.escape(field_name)}\s*=\s*\{{(.*?)\}};"
    match = re.search(pattern, source, re.DOTALL)
    if not match:
        raise AssertionError(f"Could not locate string[] {field_name} in {TOKENIZER_MAP_CS}")
    return re.findall(r'"([^"]+)"', match.group(1))


def extract_agent_cell_words(source: str) -> list[str]:
    match = re.search(r"private static string CellWord\(.*?\n        \}", source, re.DOTALL)
    if not match:
        raise AssertionError(f"Could not locate CellWord in {AGENT_DASHBOARD_CS}")
    return re.findall(r'return\s+"([a-z]+)"', match.group(0))


def verify_source_contracts() -> tuple[list[str], list[str]]:
    map_src = TOKENIZER_MAP_CS.read_text(encoding="utf-8")
    fmt_src = FORMATTING_CS.read_text(encoding="utf-8")
    read_src = READ_TOOLS_CS.read_text(encoding="utf-8")
    agent_src = AGENT_DASHBOARD_CS.read_text(encoding="utf-8")

    axis_words = extract_string_array(map_src, "AxisDigitWords")
    cell_words = extract_string_array(map_src, "AllCellWords")

    if len(axis_words) != 10:
        raise AssertionError(f"AxisDigitWords must have 10 items, got {len(axis_words)}")
    if len(cell_words) < 40:
        raise AssertionError(f"AllCellWords unexpectedly small: {len(cell_words)}")

    all_words = axis_words + cell_words
    if len(all_words) != len(set(all_words)):
        raise AssertionError("Duplicate word found across AxisDigitWords and AllCellWords")

    for word in all_words:
        if not re.fullmatch(r"[a-z]+", word):
            raise AssertionError(f"Cell/axis word must be pure lowercase ASCII letters: {word!r}")

    # Verify WorldTextMapFormatting & WorldTextMapReadTools dropped monospace padding
    if "PadToken" in fmt_src or "PadLeft(4)" in fmt_src or "PadRight(4)" in fmt_src:
        raise AssertionError("WorldTextMapFormatting.cs still contains human monospace padding")
    if "TokenizerAlignedTextMap.AppendColumnGuide" not in fmt_src:
        raise AssertionError("WorldTextMapFormatting.cs must delegate column guide to TokenizerAlignedTextMap")
    if "TokenizerAlignedTextMap.FormatRow" not in read_src:
        raise AssertionError("WorldTextMapReadTools.cs must format plain rows via TokenizerAlignedTextMap.FormatRow")

    # Verify AgentControlDashboard uses TokenizerAlignedTextMap and every returned word is registered
    if "TokenizerAlignedTextMap.AppendColumnGuide" not in agent_src or "TokenizerAlignedTextMap.FormatRow" not in agent_src:
        raise AssertionError("AgentControlDashboard.cs must render map via TokenizerAlignedTextMap")
    if "CellChar(" in agent_src:
        raise AssertionError("AgentControlDashboard.cs still contains legacy dense-ASCII CellChar")

    agent_words = extract_agent_cell_words(agent_src)
    if not agent_words:
        raise AssertionError("No cell words found in AgentControlDashboard.CellWord")
    unknown = sorted(set(agent_words) - set(cell_words))
    if unknown:
        raise AssertionError(f"AgentControlDashboard.CellWord returns unregistered words: {unknown}")

    return axis_words, cell_words


def verify_real_tokenizers(axis_words: list[str], cell_words: list[str]) -> None:
    try:
        import tiktoken
    except ImportError as exc:
        raise RuntimeError(
            "tiktoken is required to verify real BPE tokenizer alignment (pip install tiktoken)"
        ) from exc

    all_words = axis_words + cell_words
    for enc_name in ENCODINGS:
        enc = tiktoken.get_encoding(enc_name)

        # 1. Every word with leading space must be strictly 1 token
        bad_single = [w for w in all_words if len(enc.encode(" " + w)) != 1]
        if bad_single:
            raise AssertionError(f"{enc_name}: words not 1 token with leading space: {bad_single}")

        # 2. Full N x N Cartesian pair check: adjacent cells must NEVER merge or split
        bad_pairs = []
        for w1 in all_words:
            for w2 in all_words:
                if len(enc.encode(f" {w1} {w2}")) != 2:
                    bad_pairs.append((w1, w2))
        if bad_pairs:
            raise AssertionError(f"{enc_name}: adjacent cell words merged/split: {bad_pairs[:10]}")

        # 3. Header prefixes and row prefixes (0..999) must all be strictly 2 tokens
        for prefix in ("ten |", "one |"):
            if len(enc.encode(prefix)) != 2:
                raise AssertionError(f"{enc_name}: header prefix {prefix!r} is not 2 tokens")
        bad_y = [y for y in range(1000) if len(enc.encode(f"{y} |")) != 2]
        if bad_y:
            raise AssertionError(f"{enc_name}: row prefixes not 2 tokens: {bad_y[:10]}")

        # 4. Full multi-row grid alignment test across 1->2->3 digit Y and X boundaries
        x1, x2 = 95, 106
        width = x2 - x1 + 1
        sample_row = [cell_words[i % len(cell_words)] for i in range(width)]
        ten_line = "ten | " + " ".join(axis_words[(x // 10) % 10] for x in range(x1, x2 + 1))
        one_line = "one | " + " ".join(axis_words[x % 10] for x in range(x1, x2 + 1))

        expected_tokens = 2 + width
        for label, line in (("ten", ten_line), ("one", one_line)):
            toks = enc.encode(line)
            if len(toks) != expected_tokens:
                raise AssertionError(f"{enc_name}: {label} header token count {len(toks)} != {expected_tokens}")

        for y in (0, 9, 10, 99, 100, 120, 999):
            line = f"{y} | " + " ".join(sample_row)
            toks = enc.encode(line)
            if len(toks) != expected_tokens:
                raise AssertionError(f"{enc_name}: row y={y} token count {len(toks)} != {expected_tokens}")
            for col_i, word in enumerate(sample_row):
                decoded = enc.decode([toks[2 + col_i]])
                if decoded != " " + word:
                    raise AssertionError(
                        f"{enc_name}: row y={y} col {col_i} decoded to {decoded!r}, expected {' ' + word!r}"
                    )

        print(
            f"OK: {enc_name} verified {len(all_words)} words, {len(all_words) ** 2} adjacent pairs, "
            f"1000 row prefixes, and exact 1-cell=1-token column alignment"
        )


def main() -> int:
    axis_words, cell_words = verify_source_contracts()
    verify_real_tokenizers(axis_words, cell_words)
    return 0


if __name__ == "__main__":
    sys.exit(main())
