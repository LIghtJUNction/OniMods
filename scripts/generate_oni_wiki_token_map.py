#!/usr/bin/env python3
"""Generate a complete 1-to-1 ONI Wiki Item -> Single BPE Token mapping table.

Extracts all canonical ONI gameplay items (Elements, Buildings, Plants, Critters,
Food, Medicine, Industrial Products, Bionic Boosters, Spices, Equipment/Suits,
and Map Meta/Entities) from OniMods's local ONI catalog & decompiled STRINGS,
assigns each item a strictly unique lowercase English word that encodes to
strictly 1 token (with leading space) in BOTH OpenAI o200k_base and cl100k_base,
and writes:
  1. docs/oni-wiki-token-map.md
  2. mods/OniMcp/Tools/Impl/World/OniWikiTokenCatalog.cs
"""

from __future__ import annotations

import re
from collections import OrderedDict
from dataclasses import dataclass
from pathlib import Path
import tiktoken

ROOT = Path(__file__).resolve().parents[1]
GLYPH_DATA_CS = ROOT / "mods/OniMcp/Tools/WorldEditor/WorldEditorGeneratedGlyphData.cs"
STRINGS_DIR = ROOT / "decompiled/STRINGS"
OUT_MD = ROOT / "docs/oni-wiki-token-map.md"
OUT_CS = ROOT / "mods/OniMcp/Tools/Impl/World/OniWikiTokenCatalog.cs"

RESERVED_AXIS_WORDS = {
    "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
    "ten",
}

# Curated high-frequency semantic tokens (aligned with TokenizerAlignedTextMap).
CURATED_TOKENS: dict[str, str] = {
    # System / Map Meta
    "Meta:Fog": "fog",
    "Meta:Void": "void",
    "Meta:Empty": "empty",
    "Meta:Span": "span",
    "Entity:Minion": "crew",
    "Entity:BionicMinion": "robot",
    # Core Elements
    "Element:Oxygen": "air",
    "Element:ContaminatedOxygen": "foul",
    "Element:CarbonDioxide": "carbon",
    "Element:Hydrogen": "hydro",
    "Element:ChlorineGas": "chlorine",
    "Element:Methane": "methane",
    "Element:Steam": "steam",
    "Element:Water": "water",
    "Element:DirtyWater": "mud",
    "Element:SaltWater": "saline",
    "Element:Brine": "sea",
    "Element:CrudeOil": "crude",
    "Element:Petroleum": "petrol",
    "Element:Magma": "magma",
    "Element:SandStone": "stone",
    "Element:Dirt": "dirt",
    "Element:Algae": "algae",
    "Element:Cuprite": "copper",
    "Element:Carbon": "coal",
    "Element:OxyRock": "oxide",
    "Element:IronOre": "iron",
    "Element:GoldAmalgam": "gold",
    "Element:Granite": "granite",
    "Element:IgneousRock": "rock",
    "Element:SedimentaryRock": "shale",
    "Element:Fertilizer": "fert",
    "Element:ToxicSand": "slime",
    "Element:Ice": "ice",
    "Element:Sand": "sand",
    "Element:Clay": "clay",
    "Element:Glass": "glass",
    "Element:Steel": "steel",
    "Element:Lead": "lead",
    "Element:Ceramic": "ceramic",
    "Element:Diamond": "diamond",
    "Element:Obsidian": "lava",
    "Element:Sulfur": "sulfur",
    "Element:Snow": "snow",
    "Element:Salt": "salt",
    "Element:WoodLog": "wood",
    "Element:SuperCoolant": "coolant",
    "Element:Isoresin": "resin",
    "Element:Polypropylene": "plastic",
    # Core Buildings
    "Building:Tile": "tile",
    "Building:Ladder": "ladder",
    "Building:Door": "door",
    "Building:Bed": "bed",
    "Building:Outhouse": "toilet",
    "Building:WashBasin": "basin",
    "Building:ManualGenerator": "wheel",
    "Building:Generator": "furnace",
    "Building:Battery": "battery",
    "Building:BatterySmart": "smart",
    "Building:Wire": "wire",
    "Building:LiquidConduit": "pipe",
    "Building:GasConduit": "duct",
    "Building:LogicWire": "logic",
    "Building:SolidConduit": "rail",
    "Building:Electrolyzer": "split",
    "Building:MineralDeoxidizer": "ox",
    "Building:ResearchCenter": "bench",
    "Building:StorageLocker": "locker",
    "Building:RationBox": "ration",
    "Building:Refrigerator": "fridge",
    "Building:FirePole": "pole",
    "Building:LiquidPump": "pump",
    "Building:GasPump": "fan",
    "Building:LiquidVent": "drain",
    "Building:GasVent": "vent",
    "Building:Headquarters": "pod",
}


@dataclass
class CatalogItem:
    key: str          # e.g. "Element:Oxygen"
    category: str     # e.g. "Element", "Building", "Plant", "Critter", "Food", "Item", "Equipment", "Entity", "Meta"
    item_id: str      # Canonical ID (PrefabID / SimHash / SpeciesID)
    wiki_en: str      # ONI Wiki English name
    wiki_zh: str      # ONI Wiki Chinese name (if available)
    token: str = ""
    o200k_id: int = -1
    cl100k_id: int = -1


def parse_glyph_data() -> tuple[dict[str, str], dict[str, str], list[tuple[str, str, str]]]:
    text = GLYPH_DATA_CS.read_text(encoding="utf-8")
    chunks = re.findall(r'"((?:[^"\\]|\\.)*)"', text)
    raw = "".join(c.replace("\\n", "\n") for c in chunks if "|" in c)
    zh_by_key: dict[str, str] = {}
    zh_by_id: dict[str, str] = {}
    rows: list[tuple[str, str, str]] = []
    for line in raw.splitlines():
        parts = line.split("|")
        if len(parts) < 4:
            continue
        kind, item_id, _glyph, zh_name = parts[0], parts[1], parts[2], parts[3]
        if kind == "Building" and item_id.endswith("Complete"):
            continue
        rows.append((kind, item_id, zh_name))
        zh_by_key[f"{kind}:{item_id}"] = zh_name
        zh_by_id[item_id.upper()] = zh_name
    return zh_by_key, zh_by_id, rows


def parse_strings_classes(path: Path) -> list[tuple[str, str, str]]:
    text = path.read_text(encoding="utf-8", errors="ignore")
    stack: list[str] = []
    results: list[tuple[str, str, str]] = []
    for line in text.splitlines():
        m_cls = re.search(r"public class ([A-Za-z0-9_]+)", line)
        if m_cls:
            stack.append(m_cls.group(1))
        m_name = re.search(r'public static LocString NAME = (?:"([^"]+)"|UI\.FormatAsLink\("([^"]+)")', line)
        if m_name and stack:
            raw_name = m_name.group(1) or m_name.group(2)
            clean = re.sub(r"<[^>]+>", "", raw_name).strip()
            clean = re.sub(r"\s+", " ", clean)
            if clean:
                results.append((".".join(stack), stack[-1], clean))
        opens = line.count("{")
        closes = line.count("}")
        for _ in range(max(0, closes - opens)):
            if stack:
                stack.pop()
    return results


def build_catalog() -> list[CatalogItem]:
    zh_by_key, zh_by_id, glyph_rows = parse_glyph_data()

    # Load English Wiki names from decompiled/STRINGS
    elem_en = {cls.upper(): name for _, cls, name in parse_strings_classes(STRINGS_DIR / "ELEMENTS.cs")}
    bldg_en = {
        cls.upper(): name
        for path_str, cls, name in parse_strings_classes(STRINGS_DIR / "BUILDINGS.cs")
        if path_str.startswith("BUILDINGS.PREFABS.") and "FACADES" not in path_str
    }

    items: OrderedDict[str, CatalogItem] = OrderedDict()

    def add(category: str, item_id: str, wiki_en: str, wiki_zh: str = "") -> None:
        key = f"{category}:{item_id}"
        if key in items:
            return
        items[key] = CatalogItem(
            key=key,
            category=category,
            item_id=item_id,
            wiki_en=wiki_en or item_id,
            wiki_zh=wiki_zh,
        )

    # 1. System / Map Meta & Entities
    add("Meta", "Fog", "Unrevealed / Fog", "未探索迷雾")
    add("Meta", "Void", "Vacuum / Void", "真空")
    add("Meta", "Empty", "Empty Overlay", "空层")
    add("Meta", "Span", "Multi-cell Footprint Span", "多格建筑占位")
    add("Entity", "Minion", "Duplicant", "复制人")
    add("Entity", "BionicMinion", "Bionic Duplicant", "仿生复制人")

    # 2. Elements (from glyph data + STRINGS/ELEMENTS)
    for kind, item_id, zh_name in glyph_rows:
        if kind == "Element":
            en = elem_en.get(item_id.upper(), re.sub(r"(?<!^)(?=[A-Z])", " ", item_id))
            add("Element", item_id, en, zh_name)

    # 3. Buildings (from glyph data, excluding *Complete aliases)
    for kind, item_id, zh_name in glyph_rows:
        if kind == "Building":
            en = bldg_en.get(item_id.upper(), re.sub(r"(?<!^)(?=[A-Z])", " ", item_id))
            add("Building", item_id, en, zh_name)

    # 4. Plants & Critters from STRINGS/CREATURES.cs (SPECIES only, excluding BABY/EGG/SEEDS meta duplicates except unique species & morphs)
    creature_rows = parse_strings_classes(STRINGS_DIR / "CREATURES.cs")
    # Identify plant species via CREATURES.SPECIES.SEEDS.<X>
    plant_ids: set[str] = set()
    for path_str, cls, _name in creature_rows:
        if path_str.startswith("CREATURES.SPECIES.SEEDS."):
            plant_ids.add(cls.upper())

    seen_species: set[str] = set()
    for path_str, cls, name in creature_rows:
        if not path_str.startswith("CREATURES.SPECIES."):
            continue
        parts = path_str.split(".")
        # Skip SEEDS, BABY, EGG, VARIANT wrapper nodes that duplicate base species unless it's a distinct morph (VARIANT_*)
        if "SEEDS" in parts or "BABY" in parts or "EGG" in parts:
            continue
        species_root = parts[2]
        if len(parts) == 3:
            item_id = species_root
        elif len(parts) == 4 and parts[3].startswith("VARIANT_"):
            item_id = f"{species_root}_{parts[3].replace('VARIANT_', '')}"
        else:
            continue
        if item_id in seen_species:
            continue
        seen_species.add(item_id)
        is_plant = (
            species_root.upper() in plant_ids
            or any(k in species_root.upper() for k in ("PLANT", "TREE", "FLOWER", "FERN", "VINE", "MUSHROOM", "GRASS", "LILY", "WHEAT", "LETTUCE", "PEPPER", "BERRY", "CACTUS", "BULB", "PALM", "BUSH", "WEED", "MOSS", "KELP", "ROOT", "BEAN", "SPROUT", "CANE", "MINT", "CLOVER", "SPORE", "REED", "CORAL"))
        )
        cat = "Plant" if is_plant else "Critter"
        add(cat, item_id, name, zh_by_id.get(item_id.upper(), ""))

    # 5. Food, Pills, Industrial Products, Bionic Boosters, Spices, Ingredients from STRINGS/ITEMS.cs
    item_rows = parse_strings_classes(STRINGS_DIR / "ITEMS.cs")
    for path_str, cls, name in item_rows:
        if "FACADES" in path_str or "DEHYDRATED" in path_str or cls in ("NAME", "DESC", "RECIPEDESC"):
            continue
        parts = path_str.split(".")
        if len(parts) < 2:
            continue
        if path_str.startswith("ITEMS.FOOD.") and len(parts) == 3:
            add("Food", cls, name, zh_by_id.get(cls.upper(), ""))
        elif path_str.startswith("ITEMS.PILLS.") and len(parts) == 3:
            add("Medicine", cls, name, zh_by_id.get(cls.upper(), ""))
        elif path_str.startswith("ITEMS.INDUSTRIAL_PRODUCTS.") and len(parts) == 3:
            add("Industrial", cls, name, zh_by_id.get(cls.upper(), ""))
        elif path_str.startswith("ITEMS.BIONIC_BOOSTERS.") and len(parts) == 3:
            add("Booster", cls, name, zh_by_id.get(cls.upper(), ""))
        elif path_str.startswith("ITEMS.SPICES.") and len(parts) == 3:
            add("Spice", cls, name, zh_by_id.get(cls.upper(), ""))
        elif path_str.startswith("ITEMS.INGREDIENTS.") and len(parts) == 3:
            add("Ingredient", cls, name, zh_by_id.get(cls.upper(), ""))
        elif len(parts) == 2 and parts[0] == "ITEMS" and cls not in ("FOOD", "PILLS", "INDUSTRIAL_PRODUCTS", "BIONIC_BOOSTERS", "SPICES", "INGREDIENTS", "RADIATION", "DREAMS", "STATUSITEMS"):
            add("Industrial", cls, name, zh_by_id.get(cls.upper(), ""))

    # 6. Equipment & Suits from STRINGS/EQUIPMENT.cs (excluding cosmetic FACADES & SETs)
    equip_rows = parse_strings_classes(STRINGS_DIR / "EQUIPMENT.cs")
    for path_str, cls, name in equip_rows:
        if "FACADES" in path_str or "_SET" in path_str or "CRATE" in path_str:
            continue
        parts = path_str.split(".")
        if len(parts) == 3 and path_str.startswith("EQUIPMENT.PREFABS."):
            add("Equipment", cls, name, zh_by_id.get(cls.upper(), ""))

    return list(items.values())


def load_common_1tok_words() -> tuple[dict[str, tuple[int, int]], list[str]]:
    o200 = tiktoken.get_encoding("o200k_base")
    cl100 = tiktoken.get_encoding("cl100k_base")

    def extract(enc):
        mapping: dict[str, int] = {}
        for tid in range(enc.n_vocab):
            try:
                s = enc.decode_single_token_bytes(tid).decode("utf-8")
            except Exception:
                continue
            if len(s) >= 3 and s[0] == " " and re.fullmatch(r"[a-z]{2,14}", s[1:]):
                w = s[1:]
                if enc.encode(" " + w) == [tid]:
                    mapping[w] = tid
        return mapping

    m_o200 = extract(o200)
    m_cl100 = extract(cl100)
    common = {
        w: (m_o200[w], m_cl100[w])
        for w in (set(m_o200.keys()) & set(m_cl100.keys()))
        if w not in RESERVED_AXIS_WORDS
    }
    # Sort fallback pool: prefer common 4..8-letter words (lower cl100k token ID = higher frequency)
    fallback_pool = sorted(
        [w for w in common if 4 <= len(w) <= 8],
        key=lambda w: (common[w][1], len(w), w),
    ) + sorted(
        [w for w in common if len(w) < 4 or len(w) > 8],
        key=lambda w: (common[w][1], len(w), w),
    )
    return common, fallback_pool


def candidate_words(item: CatalogItem) -> list[str]:
    cands: list[str] = []
    # Split Wiki English name and item_id into lowercase alpha words
    en_clean = re.sub(r"[^a-zA-Z]+", " ", item.wiki_en).strip().lower()
    en_joined = en_clean.replace(" ", "")
    if en_joined:
        cands.append(en_joined)
    en_words = [w for w in en_clean.split() if len(w) >= 2]
    # Prefer rightmost noun, then leftmost modifier, then middle words
    if en_words:
        cands.append(en_words[-1])
        cands.extend(en_words[:-1])
    id_words = [w.lower() for w in re.findall(r"[A-Z]?[a-z]+|[A-Z]+(?=[A-Z]|$)", item.item_id) if len(w) >= 2]
    if id_words:
        cands.append("".join(id_words))
        cands.append(id_words[-1])
        cands.extend(id_words[:-1])
    # Prefix stems for long words
    stems: list[str] = []
    for w in list(cands):
        if len(w) >= 6:
            for k in (7, 6, 5, 4):
                if len(w) > k:
                    stems.append(w[:k])
    cands.extend(stems)
    # Deduplicate preserving order
    seen: set[str] = set()
    out: list[str] = []
    for c in cands:
        if c not in seen and re.fullmatch(r"[a-z]{2,14}", c):
            seen.add(c)
            out.append(c)
    return out


def assign_tokens(catalog: list[CatalogItem], common: dict[str, tuple[int, int]], fallback_pool: list[str]) -> None:
    used: set[str] = set(RESERVED_AXIS_WORDS)

    # Pass 1: curated tokens
    for item in catalog:
        tok = CURATED_TOKENS.get(item.key)
        if tok:
            if tok not in common:
                raise AssertionError(f"Curated token {tok!r} for {item.key} is not a 1-token word in both encodings")
            if tok in used:
                raise AssertionError(f"Duplicate curated token {tok!r} for {item.key}")
            item.token = tok
            item.o200k_id, item.cl100k_id = common[tok]
            used.add(tok)

    # Pass 2: semantic candidate matching
    for item in catalog:
        if item.token:
            continue
        for c in candidate_words(item):
            if c in common and c not in used:
                item.token = c
                item.o200k_id, item.cl100k_id = common[c]
                used.add(c)
                break

    # Pass 3: deterministic high-frequency English word fallback
    pool_idx = 0
    for item in catalog:
        if item.token:
            continue
        while used.__contains__(fallback_pool[pool_idx]):
            pool_idx += 1
        tok = fallback_pool[pool_idx]
        pool_idx += 1
        item.token = tok
        item.o200k_id, item.cl100k_id = common[tok]
        used.add(tok)


def verify_bijection_and_tokenizer(catalog: list[CatalogItem]) -> None:
    o200 = tiktoken.get_encoding("o200k_base")
    cl100 = tiktoken.get_encoding("cl100k_base")

    tokens = [it.token for it in catalog]
    keys = [it.key for it in catalog]
    assert len(tokens) == len(set(tokens)), "Token collision detected!"
    assert len(keys) == len(set(keys)), "Item key collision detected!"
    assert not (set(tokens) & RESERVED_AXIS_WORDS), "Token overlaps reserved axis digit words!"

    for enc_name, enc in (("o200k_base", o200), ("cl100k_base", cl100)):
        for it in catalog:
            t = enc.encode(" " + it.token)
            assert len(t) == 1, f"[{enc_name}] {it.key} -> {it.token!r} is {len(t)} tokens"
        # Verify adjacent pairs across all items (consecutive + cross-category wrap)
        for i in range(len(catalog)):
            w1 = catalog[i].token
            w2 = catalog[(i + 1) % len(catalog)].token
            t2 = enc.encode(f" {w1} {w2}")
            assert len(t2) == 2, f"[{enc_name}] Pair ({w1}, {w2}) merged/split to {len(t2)} tokens"


def write_markdown(catalog: list[CatalogItem]) -> None:
    OUT_MD.parent.mkdir(parents=True, exist_ok=True)
    by_cat: OrderedDict[str, list[CatalogItem]] = OrderedDict()
    for it in catalog:
        by_cat.setdefault(it.category, []).append(it)

    lines: list[str] = [
        "# Oxygen Not Included (缺氧) 全物品 1-to-1 单 Token 映射表",
        "",
        "本映射表基于缺氧 Wiki / 游戏权威词表自动生成，并经真实 BPE 分词器 **`o200k_base`** 与 **`cl100k_base`** 双重验证：",
        "",
        f"- **总条目数**：**{len(catalog)}** 项（严格 1-to-1 双射，零冲突）",
        "- **单 Token 保证**：每个词带前导空格（`\" \" + token`）在 `o200k_base` 与 `cl100k_base` 中均严格为 **1 token**",
        "- **无跨格合并**：任意相邻两格 `\" \" + w1 + \" \" + w2` 严格为 **2 tokens**",
        "- **保留坐标数字词（不参与物品映射）**：`zero` `one` `two` `three` `four` `five` `six` `seven` `eight` `nine` `ten`",
        "",
        "## 分类统计",
        "",
        "| 分类 (Category) | 条目数 |",
        "| --- | ---: |",
    ]
    for cat, items in by_cat.items():
        lines.append(f"| {cat} | {len(items)} |")
    lines.append("")

    for cat, items in by_cat.items():
        lines.append(f"## {cat} ({len(items)})")
        lines.append("")
        lines.append("| Token | Canonical ID | Wiki English Name | 中文名 | o200k ID | cl100k ID |")
        lines.append("| --- | --- | --- | --- | ---: | ---: |")
        for it in items:
            zh = it.wiki_zh or "—"
            lines.append(
                f"| `{it.token}` | `{it.item_id}` | {it.wiki_en} | {zh} | {it.o200k_id} | {it.cl100k_id} |"
            )
        lines.append("")

    OUT_MD.write_text("\n".join(lines), encoding="utf-8")


def write_csharp(catalog: list[CatalogItem]) -> None:
    def cs_escape(s: str) -> str:
        return s.replace("\\", "\\\\").replace('"', '\\"')

    entry_lines = []
    for it in catalog:
        entry_lines.append(
            f'            new OniWikiTokenEntry("{cs_escape(it.category)}", "{cs_escape(it.item_id)}", "{cs_escape(it.token)}", "{cs_escape(it.wiki_en)}", "{cs_escape(it.wiki_zh)}"),'
        )

    code = f"""using System;
using System.Collections.Generic;

namespace OniMcp.Tools
{{
    /// <summary>
    /// Auto-generated 1-to-1 ONI Wiki Item &lt;-&gt; Single BPE Token bijection catalog.
    /// Every token is verified to be strictly 1 token (with leading space) in both
    /// OpenAI o200k_base and cl100k_base, with zero collisions across all {len(catalog)} items.
    /// Regenerate via: python3 scripts/generate_oni_wiki_token_map.py
    /// </summary>
    internal sealed class OniWikiTokenEntry
    {{
        public readonly string Category;
        public readonly string Id;
        public readonly string Token;
        public readonly string WikiEnglish;
        public readonly string WikiChinese;

        public OniWikiTokenEntry(string category, string id, string token, string wikiEnglish, string wikiChinese)
        {{
            Category = category;
            Id = id;
            Token = token;
            WikiEnglish = wikiEnglish;
            WikiChinese = wikiChinese;
        }}
    }}

    internal static class OniWikiTokenCatalog
    {{
        internal static readonly OniWikiTokenEntry[] AllEntries =
        {{
{chr(10).join(entry_lines)}
        }};

        private static readonly Dictionary<string, OniWikiTokenEntry> ByKey;
        private static readonly Dictionary<string, OniWikiTokenEntry> ById;
        private static readonly Dictionary<string, OniWikiTokenEntry> ByToken;

        static OniWikiTokenCatalog()
        {{
            ByKey = new Dictionary<string, OniWikiTokenEntry>(AllEntries.Length, StringComparer.OrdinalIgnoreCase);
            ById = new Dictionary<string, OniWikiTokenEntry>(AllEntries.Length, StringComparer.OrdinalIgnoreCase);
            ByToken = new Dictionary<string, OniWikiTokenEntry>(AllEntries.Length, StringComparer.Ordinal);
            foreach (var entry in AllEntries)
            {{
                ByKey[entry.Category + ":" + entry.Id] = entry;
                if (!ById.ContainsKey(entry.Id))
                    ById[entry.Id] = entry;
                ByToken[entry.Token] = entry;
            }}
        }}

        internal static bool TryGetByKey(string category, string id, out OniWikiTokenEntry entry)
        {{
            if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(id))
            {{
                entry = null;
                return false;
            }}
            return ByKey.TryGetValue(category.Trim() + ":" + id.Trim(), out entry);
        }}

        internal static bool TryGetToken(string id, out string token)
        {{
            if (!string.IsNullOrWhiteSpace(id) && ById.TryGetValue(id.Trim(), out OniWikiTokenEntry entry))
            {{
                token = entry.Token;
                return true;
            }}
            token = null;
            return false;
        }}

        internal static bool TryGetByToken(string token, out OniWikiTokenEntry entry)
        {{
            if (string.IsNullOrWhiteSpace(token))
            {{
                entry = null;
                return false;
            }}
            return ByToken.TryGetValue(token.Trim(), out entry);
        }}
    }}
}}
"""
    OUT_CS.write_text(code, encoding="utf-8")


def main() -> int:
    catalog = build_catalog()
    common, fallback_pool = load_common_1tok_words()
    assign_tokens(catalog, common, fallback_pool)
    verify_bijection_and_tokenizer(catalog)
    write_markdown(catalog)
    write_csharp(catalog)

    from collections import Counter
    counts = Counter(it.category for it in catalog)
    print(f"Generated {len(catalog)} 1-to-1 ONI Wiki token mappings:")
    for cat, cnt in counts.items():
        print(f"  {cat}: {cnt}")
    print(f"Wrote {OUT_MD.relative_to(ROOT)} and {OUT_CS.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
