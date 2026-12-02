"""Resolve the small C# factory forms used by the ONI MCP registry."""

from __future__ import annotations

import re
from pathlib import Path

from onimcp_verify_parsing import fail, matching_delimiter


_IDENTIFIER = r"[A-Za-z_]\w*"
_REFERENCE = rf"{_IDENTIFIER}(?:\.{_IDENTIFIER})?"
_TRIVIA = re.compile(r"(?:\s+|//[^\n]*(?:\n|$)|/\*.*?\*/)*", re.DOTALL)


def class_bodies(type_name: str, sources: dict[Path, str]) -> list[tuple[Path, str, str]]:
    pattern = re.compile(
        rf"\b(?:public|internal|private)\s+static\s+(?:partial\s+)?class\s+"
        rf"{re.escape(type_name)}\b"
    )
    results = []
    for path, source in sources.items():
        for match in pattern.finditer(source):
            start = source.find("{", match.end())
            end = matching_delimiter(source, start, "{", "}")
            results.append((path, source[start + 1 : end], source))
    return results


def resolve_string_value(
    expression: str,
    owner: str,
    sources: dict[Path, str],
    seen: set[tuple[str, str]] | None = None,
) -> str:
    expression = expression.strip()
    literal = re.fullmatch(r'"([^"\\]*)"', expression)
    if literal is not None:
        return literal.group(1)
    if re.fullmatch(_REFERENCE, expression) is None:
        fail(f"unsupported tool-name expression: {expression}")
    type_name, name = expression.rsplit(".", 1) if "." in expression else (owner, expression)
    seen = set() if seen is None else seen
    key = (type_name, name)
    if key in seen:
        fail(f"tool-name constant cycle at {type_name}.{name}")
    pattern = re.compile(rf"\bconst\s+string\s+{re.escape(name)}\s*=\s*([^;]+);")
    values = [match.group(1) for _, body, _ in class_bodies(type_name, sources)
              for match in pattern.finditer(body)]
    if len(values) != 1:
        fail(f"expected one string constant {type_name}.{name}, got {len(values)}")
    return resolve_string_value(values[0], type_name, sources, seen | {key})


def _factory_body(class_body: str, match: re.Match[str], label: str) -> str:
    opening = class_body.find("(", match.start())
    closing = matching_delimiter(class_body, opening, "(", ")")
    start = _TRIVIA.match(class_body, closing + 1).end()
    if class_body.startswith("{", start):
        end = matching_delimiter(class_body, start, "{", "}")
        return class_body[start + 1 : end]
    if not class_body.startswith("=>", start):
        fail(f"cannot locate factory body: {label}")
    start = _TRIVIA.match(class_body, start + 2).end()
    initializer = re.match(r"new\s+McpTool\s*(?:\(\s*\))?\s*\{", class_body[start:])
    if initializer is not None:
        opening = start + initializer.end() - 1
        closing = matching_delimiter(class_body, opening, "{", "}")
        end = _TRIVIA.match(class_body, closing + 1).end()
        if not class_body.startswith(";", end):
            fail(f"unterminated expression factory: {label}")
        return class_body[start : end + 1]
    forwarded = re.match(rf"{_REFERENCE}\s*\(\s*\)\s*;", class_body[start:])
    if forwarded is None:
        fail(f"unsupported expression factory: {label}")
    return "return " + forwarded.group(0)


def resolve_factory(
    type_name: str,
    method_name: str,
    sources: dict[Path, str],
    seen: set[tuple[str, str]] | None = None,
) -> dict[str, object] | None:
    seen = set() if seen is None else seen
    key = (type_name, method_name)
    if key in seen:
        fail(f"factory forwarding cycle at {type_name}.{method_name}")
    method_pattern = re.compile(
        rf"\b(?:public|internal|private)\s+static\s+McpTool\s+"
        rf"{re.escape(method_name)}\s*\("
    )
    for path, class_body, _ in class_bodies(type_name, sources):
        match = method_pattern.search(class_body)
        if match is None:
            continue
        body = _factory_body(class_body, match, f"{type_name}.{method_name}")
        name_match = re.search(rf'\bName\s*=\s*("[^"\\]*"|{_REFERENCE})\s*[,}}]', body)
        if name_match is not None:
            canonical = resolve_string_value(name_match.group(1), type_name, sources)
            aliases_match = re.search(r"\bAliases\s*=\s*new\s+List<string>\s*\{([^}]*)\}", body)
            aliases = re.findall(r'"([^"]+)"', aliases_match.group(1)) if aliases_match else []
            return {
                "canonical": canonical,
                "aliases": aliases,
                "hidden": re.search(r"\bHidden\s*=\s*true\b", body) is not None,
                "path": path,
                "factory": f"{type_name}.{method_name}",
            }
        forwarded = re.search(rf"\breturn\s+({_REFERENCE})\s*\(\s*\)\s*;", body)
        if forwarded is not None:
            reference = forwarded.group(1)
            target_type, target_method = reference.rsplit(".", 1) if "." in reference else (type_name, reference)
            return resolve_factory(target_type, target_method, sources, seen | {key})
        fail(f"{path}: cannot resolve factory {type_name}.{method_name}")
    return None
