#!/usr/bin/env python3
"""Host regression: the two-tool smoke must read live state through code_mode."""
from __future__ import annotations

import importlib.util
import json
import sys
from pathlib import Path


def verify_runtime_smoke_module(module) -> None:
    class FakeCoreClient:
        def __init__(self, invalid=None):
            self.calls = []
            self.invalid = invalid

        def call_tool(self, name, arguments):
            if name != "code_mode":
                raise AssertionError("smoke called a hidden MCP tool directly: " + name)
            code = arguments["code"]
            first = code.splitlines()[0]
            assert first.startswith("const request = ") and first.endswith(";")
            request = json.loads(first[len("const request = "):-1])
            assert "await oni.call(request.name, request.arguments)" in code
            assert "print(JSON.stringify(wrapped))" in code
            assert arguments.get("task") and request["name"] == "world_editor"
            args = request["arguments"]
            self.calls.append((name, dict(args)))
            cmd, path_arg = args["command"], args.get("path")
            ok = True
            if cmd == "symbols":
                payload = {"resultContract": {"style": "authoritative_glyph_mapping"},
                           "results": [{"input": "?", "count": 1}]}
                if self.invalid == "glyphs":
                    payload["resultContract"]["style"] = "guessed"
            elif path_arg == "/active/colony/status.oni":
                payload = {"profile": "minimal", "worldId": 0, "cycle": 123,
                           "paused": True, "metrics": {"foodKcal": 8000}}
                if self.invalid == "colony":
                    payload.pop("cycle")
            elif path_arg == "/active/map/viewport.md":
                payload = "# [视图: default] Map (X: 0~3, Y: 0~3)\n...\n"
                if self.invalid == "map":
                    payload = "stale/unframed content"
            elif path_arg == "/active/index.md":
                ok = False
                payload = {"reasonCode": "game_not_loaded", "next": "Load a colony first"}
            else:
                raise AssertionError("unexpected operation read: " + str(args))
            if self.invalid == "outer_error":
                return {"isError": True, "content": [{"type": "text", "text": "script failed"}]}
            if self.invalid == "operation_error":
                ok = False
                payload = {"reasonCode": "operation_failed", "next": "Inspect the failure"}
            if self.invalid == "body_error":
                payload = {"ok": False, "text": "operation rejected"}
            wrapped = {"ok": ok, "value": payload}
            if self.invalid == "envelope":
                wrapped = {"unexpected": payload}
            return {"isError": False, "content": [{
                "type": "text", "text": json.dumps(wrapped, ensure_ascii=False),
            }]}

    client = FakeCoreClient()
    snapshot, results = module.run_core_state_checks(client)
    assert snapshot["cycle"] == 123
    assert [item["kind"] for item in results] == ["glyphs", "colony", "map"]
    assert [name for name, _ in client.calls] == ["code_mode"] * 3
    assert all(call.get("syncView") is False and call.get("focusCamera") is False
               for _, call in client.calls if call["command"] == "read")
    for broken in ("glyphs", "colony", "map", "outer_error", "operation_error", "body_error", "envelope"):
        try:
            module.run_core_state_checks(FakeCoreClient(invalid=broken))
        except AssertionError:
            pass
        else:
            raise AssertionError("broken " + broken + " read passed smoke validation")
    error, payload = module.call_result_with_retry(
        FakeCoreClient(), "world_editor", {"command": "read", "path": "/active/index.md"}
    )
    assert error["isError"] is True
    assert payload["reasonCode"] == "game_not_loaded" and payload["next"]
    assert all(call["name"] not in module.DEFAULT_PUBLIC_TOOLS
               for call in module.additional_state_calls())
    assert module.classify_tool_surface({"search", "code_mode"}) == "default_public"
    assert module.classify_tool_surface(module.LEGACY_PUBLIC_TOOLS) == "legacy_catalog"
    for surface in ({"code_mode"}, module.LEGACY_PUBLIC_TOOLS - module.DEFAULT_PUBLIC_TOOLS,
                    {"search", "code_mode", "unknown"}):
        try:
            module.classify_tool_surface(surface)
        except AssertionError:
            pass
        else:
            raise AssertionError("incorrect public tool surface was accepted")

    class FakeProtocolClient:
        def __init__(self, protocol, wrong_tasks=False, discover=False):
            self.protocol = protocol
            self.session_id = "host-fixture"
            self.next_id = 1
            self.wrong_tasks = wrong_tasks
            self.discover = discover
            self.initialized = False

        def request(self, method, params):
            assert method == "initialize" and params["protocolVersion"] == self.protocol
            capabilities = {"tools": {}, "resources": {}}
            if (self.protocol == module.PROTOCOL) != self.wrong_tasks:
                capabilities["tasks"] = {}
            return {"protocolVersion": self.protocol, "capabilities": capabilities}

        def notify(self, method):
            assert method == "notifications/initialized"
            self.initialized = True

        def post(self, request):
            assert request["method"] == "server/discover"
            return {"result": {}} if self.discover else {"error": {"code": -32601}}

    for protocol in (module.PROTOCOL, module.COMPATIBLE_PROTOCOL):
        protocol_client = FakeProtocolClient(protocol)
        module.initialize_session(protocol_client)
        assert protocol_client.initialized
        module.assert_retired_method_rejected(protocol_client)
        try:
            module.initialize_session(FakeProtocolClient(protocol, wrong_tasks=True))
        except AssertionError:
            pass
        else:
            raise AssertionError("wrong protocol task capability passed smoke validation")
    try:
        module.assert_retired_method_rejected(FakeProtocolClient(module.PROTOCOL, discover=True))
    except AssertionError:
        pass
    else:
        raise AssertionError("retired discovery success passed smoke validation")


def verify_runtime_smoke_surface(root: Path) -> None:
    runtime_dir = root / ".agents/skills/oni-mcp-autonomous-iteration/scripts"
    path = runtime_dir / "runtime_smoke.py"
    source = path.read_text(encoding="utf-8")
    for removed in ("batch_state_checks", "hidden_state_calls", "server_batch_default_surface"):
        if removed in source:
            raise AssertionError("hidden-tool batch dependency survived: " + removed)
    sys.path.insert(0, str(runtime_dir))
    try:
        spec = importlib.util.spec_from_file_location("oni_runtime_smoke_surface_test", path)
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
    finally:
        sys.path.pop(0)
    verify_runtime_smoke_module(module)
    print("OK: two-tool runtime smoke preserves live reads, operation errors and protocol checks")


def main() -> None:
    verify_runtime_smoke_surface(Path(__file__).resolve().parents[1])


if __name__ == "__main__":
    main()
