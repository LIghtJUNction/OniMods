#!/usr/bin/env python3
import base64
import json
import sys
import time
import urllib.error
import urllib.request

from loopback_http import open_url

URL = "http://127.0.0.1:8788/mcp/"
PROTOCOL = "2025-11-25"
MODERN_PROTOCOL = "2026-07-28"
MODERN_SAFE_TOOLS = {"benchmark"}
# Legacy surface exposed when ONIMCP_LEGACY_TOOLS=1. The default surface is
# search + code_mode and is validated by the documented public tool reference.
DEFAULT_PUBLIC_TOOLS = {
    "agent_control",
    "benchmark",
    "building_control",
    "navigation_control",
    "game_control",
    "orders_control",
    "server_control",
    "world_editor",
}
FULL_PUBLIC_TOOLS = DEFAULT_PUBLIC_TOOLS | {
    "colony_control",
    "dupes_control",
    "read_control",
    "search_control",
}


class McpClient:
    def __init__(self, url):
        self.url = url
        self.session_id = None
        self.next_id = 1

    def post(self, payload, parse=True, timeout=20):
        headers = {
            "Content-Type": "application/json",
            "Accept": "application/json, text/event-stream",
            "Mcp-Protocol-Version": PROTOCOL,
        }
        if self.session_id:
            headers["Mcp-Session-Id"] = self.session_id

        req = urllib.request.Request(
            self.url,
            data=json.dumps(payload).encode(),
            headers=headers,
        )
        with open_url(req, timeout=timeout) as response:
            session_id = response.headers.get("Mcp-Session-Id")
            if session_id:
                self.session_id = session_id
            body = response.read().decode()

        if not parse:
            return None
        return parse_jsonrpc_body(body)

    def request(self, method, params=None, timeout=20):
        payload = {"jsonrpc": "2.0", "id": self.next_id, "method": method}
        self.next_id += 1
        if params is not None:
            payload["params"] = params
        result = self.post(payload, timeout=timeout)
        if not result:
            raise RuntimeError(f"{method} returned empty response")
        if "error" in result:
            raise RuntimeError(f"{method} rpc error: {result['error']}")
        return result["result"]

    def notify(self, method, params=None):
        payload = {"jsonrpc": "2.0", "method": method}
        if params is not None:
            payload["params"] = params
        self.post(payload, parse=False)

    def call_tool(self, name, arguments, timeout=30):
        arguments = dict(arguments)
        arguments.setdefault("task", f"runtime smoke: {name}")
        return self.request(
            "tools/call",
            {"name": name, "arguments": arguments},
            timeout=timeout,
        )


class ModernMcpClient:
    def __init__(self, url):
        self.url = url
        self.next_id = 2000

    def request(self, method, params=None, timeout=20):
        params = dict(params or {})
        params["_meta"] = {
            "io.modelcontextprotocol/protocolVersion": MODERN_PROTOCOL,
            "io.modelcontextprotocol/clientCapabilities": {},
            "io.modelcontextprotocol/clientInfo": {
                "name": "oni-runtime-smoke",
                "version": "1",
            },
        }
        payload = {
            "jsonrpc": "2.0",
            "id": self.next_id,
            "method": method,
            "params": params,
        }
        self.next_id += 1
        headers = {
            "Content-Type": "application/json",
            "Accept": "application/json, text/event-stream",
            "Mcp-Protocol-Version": MODERN_PROTOCOL,
            "Mcp-Method": method,
        }
        principal = modern_principal_name(method, params)
        if principal is not None:
            headers["Mcp-Name"] = modern_header_value(principal)

        req = urllib.request.Request(
            self.url,
            data=json.dumps(payload).encode(),
            headers=headers,
        )
        with open_url(req, timeout=timeout) as response:
            assert_true(
                response.headers.get("Mcp-Session-Id") is None,
                f"modern {method} unexpectedly received Mcp-Session-Id",
            )
            assert_true(
                response.headers.get("Mcp-Protocol-Version") == MODERN_PROTOCOL,
                f"modern {method} response omitted protocol version",
            )
            body = response.read().decode()

        result = parse_jsonrpc_body(body)
        if not result:
            raise RuntimeError(f"modern {method} returned empty response")
        if "error" in result:
            raise RuntimeError(f"modern {method} rpc error: {result['error']}")
        return result["result"]

    def call_tool(self, name, arguments, timeout=30):
        arguments = dict(arguments)
        arguments.setdefault("task", f"runtime smoke: modern {name}")
        return self.request(
            "tools/call",
            {"name": name, "arguments": arguments},
            timeout=timeout,
        )


def modern_principal_name(method, params):
    if method in ("tools/call", "prompts/get"):
        return params.get("name")
    if method == "resources/read":
        return params.get("uri")
    return None


def modern_header_value(value):
    safe_plain = (
        bool(value)
        and not value[0].isspace()
        and not value[-1].isspace()
        and all(0x20 <= ord(ch) <= 0x7E for ch in value)
        and not (value.startswith("=?base64?") and value.endswith("?="))
    )
    if safe_plain:
        return value
    encoded = base64.b64encode(value.encode("utf-8")).decode("ascii")
    return f"=?base64?{encoded}?="


def run_modern_smoke(url):
    client = ModernMcpClient(url)
    discover = client.request("server/discover")
    supported = set(discover.get("supportedVersions", []))
    assert_true(supported == {MODERN_PROTOCOL},
                f"modern discovery advertised unexpected versions: {sorted(supported)}")
    capabilities = discover.get("capabilities") or {}
    assert_true("resources" in capabilities, "modern discovery omitted resources capability")
    assert_true("tools" in capabilities, "modern discovery omitted tools capability")

    tools_result = client.request("tools/list")
    tools = tools_result.get("tools", [])
    tool_names = [tool.get("name") for tool in tools if tool.get("name")]
    assert_true(tool_names == sorted(tool_names), f"modern tools/list order is unstable: {tool_names}")
    assert_true(set(tool_names) == MODERN_SAFE_TOOLS,
                f"unexpected modern tool surface: {tool_names}")

    result = client.call_tool("benchmark", {"iterations": 1, "cases": "toolList"})
    payload = result_json(result)
    assert_tool_success(result, payload, "modern benchmark")
    return {
        "protocol": MODERN_PROTOCOL,
        "toolCount": len(tools),
        "tools": tool_names,
        "benchmark": payload,
    }


def parse_jsonrpc_body(body):
    if not body:
        return None
    data_lines = [line[6:] for line in body.splitlines() if line.startswith("data: ")]
    if data_lines:
        body = "\n".join(data_lines).strip()
    if not body:
        return None
    return json.loads(body)


def result_text(result):
    return "".join(
        part.get("text", "")
        for part in result.get("content", [])
        if part.get("type") == "text"
    )


def result_json(result):
    text = result_text(result)
    if not text:
        return {}
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return {"text": text}


def assert_true(condition, message):
    if not condition:
        raise AssertionError(message)


def is_error_payload(payload):
    if not isinstance(payload, dict):
        return False
    if payload.get("ok") is False:
        return True
    text = payload.get("text")
    if not isinstance(text, str):
        return False
    error_markers = (
        "task is required",
        "Tool execution error:",
        "Tool call error:",
    )
    return any(marker in text for marker in error_markers)


def call_result_with_retry(client, name, args, attempts=3, delay=1.0):
    last = None
    for attempt in range(attempts):
        result = client.call_tool(name, args)
        payload = result_json(result)
        text = payload.get("text") if isinstance(payload, dict) else None
        if not text or "Sequence contains no elements" not in text:
            return result, payload
        last = (result, payload)
        if attempt + 1 < attempts:
            time.sleep(delay)
    return last


def assert_tool_success(result, payload, label):
    assert_true(not result.get("isError", False), f"{label} failed: {payload}")
    assert_true(not is_error_payload(payload), f"{label} failed: {payload}")


def core_state_calls():
    """Read both colony and spatial state through the advertised world_editor."""
    return [
        ("colony", {"command": "read", "path": "/active/colony/status.oni", "profile": "minimal",
                    "syncView": False, "focusCamera": False}),
        ("map", {"command": "read", "path": "/active/map/viewport.md", "compact": True,
                 "view": "default", "syncView": False, "focusCamera": False}),
    ]


def run_core_state_checks(client):
    """Verify real live reads, not just existence or success of a batch preflight."""
    glyph_args = {
        "command": "symbols", "queries": ["?"], "direction": "code_to_meaning",
    }
    glyph_result, glyph_payload = call_result_with_retry(client, "world_editor", glyph_args)
    assert_tool_success(glyph_result, glyph_payload, "public glyph lookup")
    assert_true(
        glyph_payload.get("resultContract", {}).get("style") == "authoritative_glyph_mapping"
        and len(glyph_payload.get("results", [])) == 1,
        f"public glyph lookup returned no authoritative mapping: {glyph_payload}",
    )
    results = [{"tool": "world_editor", "kind": "glyphs", "payload": glyph_payload}]
    snapshot = None
    for kind, args in core_state_calls():
        result, payload = call_result_with_retry(client, "world_editor", args)
        assert_tool_success(result, payload, f"public {kind} read")
        if kind == "colony":
            assert_true(
                payload.get("profile") == "minimal"
                and isinstance(payload.get("worldId"), int)
                and isinstance(payload.get("cycle"), (int, float))
                and isinstance(payload.get("paused"), bool)
                and isinstance(payload.get("metrics"), dict),
                f"colony status virtual file is not a live minimal snapshot: {payload}",
            )
            snapshot = payload
        else:
            map_text = payload.get("text", "")
            assert_true(
                isinstance(map_text, str) and map_text.startswith("#")
                and "X:" in map_text and "Y:" in map_text,
                f"map virtual file did not return a coordinate-framed map: {payload}",
            )
        results.append({"tool": "world_editor", "kind": kind, "payload": payload})
    return snapshot, results


def optional_full_state_calls():
    """Only call these when tools/list explicitly advertises the full surface."""
    return [
        {
            "name": "colony_control",
            "arguments": {"domain": "snapshot", "action": "get", "profile": "minimal"},
        },
        {
            "name": "read_control",
            "arguments": {
                "domain": "world", "action": "search", "pattern": "粉砂岩-泥土-氧气",
                "direction": "both", "matchMode": "smart", "worldId": 0, "limit": 3,
            },
        },
    ]


def main():
    open_url(URL, timeout=3).read()
    modern = run_modern_smoke(URL)

    client = McpClient(URL)
    init = client.request(
        "initialize",
        {
            "protocolVersion": PROTOCOL,
            "capabilities": {},
            "clientInfo": {"name": "oni-runtime-smoke", "version": "1"},
        },
    )
    assert_true(init.get("protocolVersion") == PROTOCOL, "protocol mismatch")
    assert_true(client.session_id, "missing MCP session id")
    client.notify("notifications/initialized")

    tools = client.request("tools/list").get("tools", [])
    tool_names = {tool.get("name") for tool in tools if tool.get("name")}
    if tool_names == DEFAULT_PUBLIC_TOOLS:
        surface = "default_public"
    elif tool_names == FULL_PUBLIC_TOOLS:
        surface = "authenticated_full"
    else:
        assert_true(
            False,
            "unexpected tools/list surface: "
            f"missing_default={sorted(DEFAULT_PUBLIC_TOOLS - tool_names)}, "
            f"unexpected={sorted(tool_names - FULL_PUBLIC_TOOLS)}, "
            f"actual={sorted(tool_names)}",
        )

    checks = [
        (
            "server_control",
            {"domain": "diagnostics", "action": "status", "detail": "brief"},
        ),
        ("game_control", {"domain": "launch", "action": "status", "limit": 5}),
        (
            "building_control",
            {"domain": "planning", "action": "parse_plan", "plan": "粉砂岩砖@氧气", "worldId": 0},
        ),
        (
            "building_control",
            {
                "domain": "planning",
                "action": "parse_plan",
                "plan": "Build two sandstone tiles near base",
                "worldId": 0,
            },
        ),
    ]

    results = []
    for name, args in checks:
        result, payload = call_result_with_retry(client, name, args)
        assert_tool_success(result, payload, name)
        results.append({"tool": name, "args": args, "payload": payload})

    launch = next(
        item["payload"]
        for item in results
        if item["tool"] == "game_control" and item["args"].get("action") == "status"
    )
    game_loaded = bool(launch.get("loaded") or launch.get("gameInitialized"))

    active_result, active_payload = call_result_with_retry(
        client,
        "world_editor",
        {
            "command": "read",
            "path": "/active/index.md",
            "compact": True,
            "syncView": False,
            "focusCamera": False,
        },
    )
    active_text = result_text(active_result)
    assert_true("Object reference not set" not in active_text, "world_editor leaked a null-reference error")
    if game_loaded:
        assert_tool_success(active_result, active_payload, "world_editor active index")
        assert_true("# Active World" in active_payload.get("text", ""), "active index markdown missing")
    else:
        assert_true(active_result.get("isError", False), "main-menu active read must be an MCP error")
        assert_true(active_payload.get("reasonCode") == "game_not_loaded", f"unexpected active read: {active_payload}")
        assert_true(bool(active_payload.get("next")), "game_not_loaded response must be actionable")
    results.append({"tool": "world_editor", "payload": active_payload})

    if not game_loaded:
        state_mode = "main_menu_game_not_loaded"
        snapshot = None
    else:
        snapshot, core_results = run_core_state_checks(client)
        results.extend(core_results)
        state_mode = "public_virtual_files"
        if surface == "authenticated_full":
            for call in optional_full_state_calls():
                state_result, state_payload = call_result_with_retry(
                    client, call["name"], call["arguments"]
                )
                assert_tool_success(state_result, state_payload, call["name"])
                results.append({"tool": call["name"], "payload": state_payload})
            state_mode = "public_virtual_files_and_direct_full_surface"

    if snapshot is not None:
        assert_true(snapshot.get("ok", True), "snapshot reported failure")
        assert_true("Sequence contains no elements" not in snapshot.get("text", ""), "snapshot transient persisted")

    print(json.dumps({
        "ok": True,
        "modern": modern,
        "surface": surface,
        "toolCount": len(tools),
        "gameLoaded": game_loaded,
        "stateChecks": state_mode,
        "checks": results,
    }, ensure_ascii=False))


if __name__ == "__main__":
    try:
        main()
    except (AssertionError, RuntimeError, urllib.error.URLError, TimeoutError, json.JSONDecodeError) as exc:
        print(json.dumps({"ok": False, "error": str(exc)}, ensure_ascii=False), file=sys.stderr)
        sys.exit(1)
