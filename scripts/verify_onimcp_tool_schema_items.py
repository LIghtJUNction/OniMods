#!/usr/bin/env python3
"""Verify public ONI MCP array parameters advertise JSON Schema items."""

from __future__ import annotations

from pathlib import Path

from onimcp_verify_parsing import fail, matching_delimiter


PUBLIC_ARRAY_PARAMETERS = {
    "mods/OniMcp/Tools/Entry/BuildingControlTools.cs": ("items", "tags", "pendingBuildIds"),
    "mods/OniMcp/Tools/Impl/Core/GameControlTools.cs": ("targetCells",),
    "mods/OniMcp/Tools/Impl/Server/ServerTools.cs": ("calls", "items"),
    "mods/OniMcp/Tools/WorldEditor/WorldEditorTools.cs": (
        "queries",
        "pendingBuildIds",
        "steps",
        "items",
        "views",
    ),
}


def parameter_initializer(text: str, name: str) -> str:
    needle = f'["{name}"] = new McpToolParameter'
    index = text.find(needle)
    if index < 0:
        fail(f"missing parameter initializer: {name}")
    brace = text.find("{", index + len(needle))
    if brace < 0:
        fail(f"missing initializer body for parameter: {name}")
    end = matching_delimiter(text, brace, "{", "}")
    return text[brace : end + 1]


def verify(root: Path) -> None:
    for relative, names in PUBLIC_ARRAY_PARAMETERS.items():
        path = root / relative
        if not path.is_file():
            fail(f"required tool source not found: {relative}")
        text = path.read_text(encoding="utf-8")
        for name in names:
            body = parameter_initializer(text, name)
            if 'Type = "array"' not in body:
                fail(f"{relative}: {name} is no longer an array parameter")
            if "Items = new SchemaProperty" not in body:
                fail(f"{relative}: array parameter {name} must declare Items")

    mcp_types = (root / "mods/OniMcp/Core/McpTypes.cs").read_text(encoding="utf-8")
    if '[JsonProperty("items", NullValueHandling = NullValueHandling.Ignore)]' not in mcp_types:
        fail("SchemaProperty must serialize items with null omission")
    registry = (root / "mods/OniMcp/Tools/Core/OniToolRegistry.cs").read_text(encoding="utf-8")
    if "public SchemaProperty Items { get; set; }" not in registry:
        fail("McpToolParameter must expose an items schema")
    if "BuildSchemaProperty(param.Value)" not in registry:
        fail("tool registry must build schemas through BuildSchemaProperty")


def main() -> None:
    root = Path(__file__).resolve().parents[1]
    verify(root)
    print("OK: public ONI MCP array parameters declare JSON Schema items")


if __name__ == "__main__":
    main()
