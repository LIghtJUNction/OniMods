#!/usr/bin/env python3
"""Verify OniMcp runtime helpers ignore ambient proxies only for loopback URLs."""

from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import sys
import threading


ROOT = Path(__file__).resolve().parents[1]
HELPER_DIR = ROOT / ".agents/skills/oni-mcp-autonomous-iteration/scripts"
sys.path.insert(0, str(HELPER_DIR))

import loopback_http  # noqa: E402
import runtime_smoke  # noqa: E402
import survival_watch  # noqa: E402


class FixtureHandler(BaseHTTPRequestHandler):
    def log_message(self, *_args):
        pass

    def do_GET(self):
        if self.path == "/http-error":
            self.send_response(503)
            self.end_headers()
            return
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b"ready")

    def do_POST(self):
        length = int(self.headers.get("Content-Length", "0"))
        body = self.rfile.read(length)
        request = json.loads(body.decode())
        self.server.requests.append(
            {
                "path": self.path,
                "headers": dict(self.headers.items()),
                "body": request,
            }
        )

        protocol = self.headers.get("Mcp-Protocol-Version")
        method = request.get("method")
        if method == "notifications/initialized":
            self.send_response(202)
            self.send_header("Content-Length", "0")
            self.end_headers()
            return

        response = {"jsonrpc": "2.0", "id": request.get("id", 1)}
        if method == "server/discover":
            response["error"] = {"code": -32601, "message": "Unknown method: server/discover"}
        else:
            response["result"] = self._result(request, protocol)
        payload = json.dumps(response).encode()
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(payload)))
        if method == "initialize":
            self.send_header("Mcp-Session-Id", f"fixture-{protocol}")
        self.end_headers()
        self.wfile.write(payload)

    def _result(self, request, protocol):
        method = request.get("method")
        if method == "initialize":
            capabilities = {"resources": {}, "tools": {}}
            if protocol == runtime_smoke.PROTOCOL:
                capabilities["tasks"] = {}
            return {"protocolVersion": protocol, "capabilities": capabilities}
        if method == "tools/list":
            names = (runtime_smoke.LEGACY_PUBLIC_TOOLS if self.path == "/legacy-mcp/"
                     else runtime_smoke.DEFAULT_PUBLIC_TOOLS)
            return {"tools": [
                {"name": name, "inputSchema": {"type": "object",
                 "properties": {"task": {"type": "string"}}, "required": ["task"]}}
                for name in sorted(names)
            ]}
        if method == "tools/call":
            value = {"ok": True, "status": "passed"}
            if request.get("params", {}).get("name") == "code_mode":
                # Model the printed operation envelope; JavaScript execution has its own gate.
                value = {"ok": True, "value": value}
            return {"content": [{"type": "text", "text": json.dumps(value)}], "isError": False}
        return {"ok": True}


class ProxyHandler(BaseHTTPRequestHandler):
    def log_message(self, *_args):
        pass

    def do_GET(self):
        self.server.requests.append(self.path)
        self.send_response(418, "proxy reached")
        self.end_headers()


@contextmanager
def running_server(handler):
    server = ThreadingHTTPServer(("127.0.0.1", 0), handler)
    server.requests = []
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    try:
        yield server
    finally:
        server.shutdown()
        server.server_close()
        thread.join(timeout=2)


@contextmanager
def hostile_proxy_environment(proxy_url):
    names = ("HTTP_PROXY", "http_proxy", "NO_PROXY", "no_proxy")
    previous = {name: os.environ.get(name) for name in names}
    os.environ["HTTP_PROXY"] = proxy_url
    os.environ["http_proxy"] = proxy_url
    os.environ.pop("NO_PROXY", None)
    os.environ.pop("no_proxy", None)
    try:
        yield
    finally:
        for name, value in previous.items():
            if value is None:
                os.environ.pop(name, None)
            else:
                os.environ[name] = value


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def header_value(headers, name):
    for key, value in headers.items():
        if key.lower() == name.lower():
            return value
    return None


def check_runtime_session(url, protocol, fixture, expected_tools, expected_surface):
    start = len(fixture.requests)
    client = runtime_smoke.McpClient(url, protocol)
    runtime_smoke.initialize_session(client)
    require(client.session_id == f"fixture-{protocol}", "runtime_smoke session header regressed")
    runtime_smoke.assert_retired_method_rejected(client)
    tools = client.request("tools/list").get("tools", [])
    names = [tool.get("name") for tool in tools]
    require(names == sorted(expected_tools), f"unexpected fixture catalog: {names}")
    require(runtime_smoke.classify_tool_surface(set(names)) == expected_surface,
            "runtime_smoke catalog classification regressed")

    result = client.call_tool("search", {"query": "benchmark"})
    runtime_smoke.assert_tool_success(result, runtime_smoke.result_json(result), "search")
    result = runtime_smoke.call_operation(client, "benchmark", {"iterations": 1, "cases": "toolList"})
    payload = runtime_smoke.result_json(result)
    runtime_smoke.assert_tool_success(result, payload, "benchmark through code_mode")
    require(payload.get("status") == "passed", "code_mode operation envelope was not decoded")

    requests = fixture.requests[start:]
    require([item["body"].get("method") for item in requests] == [
        "initialize", "notifications/initialized", "server/discover",
        "tools/list", "tools/call", "tools/call",
    ], "runtime_smoke session request sequence regressed")
    require(all(header_value(item["headers"], "Mcp-Protocol-Version") == protocol
                for item in requests), "MCP protocol header changed while fixing transport")
    require(requests[0]["body"].get("params", {}).get("protocolVersion") == protocol,
            "initialize protocol body and header disagree")
    require(header_value(requests[0]["headers"], "Mcp-Session-Id") is None,
            "initialize sent a stale MCP session id")
    require(all(header_value(item["headers"], "Mcp-Session-Id") == client.session_id
                for item in requests[1:]), "runtime_smoke omitted the negotiated session id")
    require(all(header_value(item["headers"], name) is None
                for item in requests for name in ("Mcp-Method", "Mcp-Name")),
            "runtime_smoke sent retired routing headers")
    calls = [item["body"]["params"] for item in requests if item["body"].get("method") == "tools/call"]
    require([call.get("name") for call in calls] == ["search", "code_mode"],
            "runtime_smoke bypassed the default public tool surface")
    require(all(call.get("arguments", {}).get("task") for call in calls),
            "runtime_smoke omitted a tool task")
    code = calls[1]["arguments"].get("code", "")
    first_line = code.split("\n", 1)[0]
    require(first_line.startswith("const request = ") and first_line.endswith(";"),
            "code_mode operation request is missing")
    operation = json.loads(first_line[len("const request = "):-1])
    require(operation == {"name": "benchmark", "arguments": {"iterations": 1, "cases": "toolList"}},
            "code_mode lost the benchmark operation arguments")


def main():
    require(loopback_http.is_loopback_url("http://localhost:8788/mcp/"), "localhost not recognized")
    require(loopback_http.is_loopback_url("http://127.0.0.1:8788/mcp/"), "IPv4 loopback not recognized")
    require(loopback_http.is_loopback_url("http://[::1]:8788/mcp/"), "IPv6 loopback not recognized")
    require(
        not loopback_http.is_loopback_url("http://127.0.0.1.example.invalid/mcp/"),
        "lookalike hostname incorrectly bypasses proxies",
    )

    closed_fixture_url = None
    with running_server(ProxyHandler) as proxy, running_server(FixtureHandler) as fixture:
        proxy_url = f"http://127.0.0.1:{proxy.server_port}"
        fixture_url = f"http://127.0.0.1:{fixture.server_port}/mcp/"
        closed_fixture_url = fixture_url
        with hostile_proxy_environment(proxy_url):
            with loopback_http.open_url(fixture_url, timeout=2) as response:
                require(response.read() == b"ready", "direct loopback GET failed")
            require(not proxy.requests, "loopback GET leaked through ambient proxy")

            require(runtime_smoke.DEFAULT_PUBLIC_TOOLS == {"search", "code_mode"},
                    "default runtime catalog must contain two public tools")
            require(len(runtime_smoke.LEGACY_PUBLIC_TOOLS) == 10,
                    "legacy runtime catalog must contain ten registered tools")
            for protocol in (runtime_smoke.COMPATIBLE_PROTOCOL, runtime_smoke.PROTOCOL):
                check_runtime_session(fixture_url, protocol, fixture,
                                      runtime_smoke.DEFAULT_PUBLIC_TOOLS, "default_public")
            check_runtime_session(fixture_url.replace("/mcp/", "/legacy-mcp/"),
                                  runtime_smoke.PROTOCOL, fixture,
                                  runtime_smoke.LEGACY_PUBLIC_TOOLS, "legacy_catalog")

            old_url = survival_watch.URL
            survival_watch.URL = fixture_url
            try:
                session_id = survival_watch.open_session()
                _, result = survival_watch.post(
                    {"jsonrpc": "2.0", "id": 2, "method": "fixture"}, session_id=session_id
                )
            finally:
                survival_watch.URL = old_url
            require(result.get("result", {}).get("ok") is True, "survival_watch POST failed")
            require(session_id == f"fixture-{survival_watch.PROTOCOL}",
                    "survival_watch did not read the session header")
            require(header_value(fixture.requests[-1]["headers"], "Mcp-Protocol-Version")
                    == survival_watch.PROTOCOL, "survival_watch protocol header regressed")
            require(header_value(fixture.requests[-1]["headers"], "Mcp-Session-Id")
                    == session_id, "survival_watch omitted the session header")
            require(not proxy.requests, "loopback POST leaked through ambient proxy")

            try:
                loopback_http.open_url("http://example.invalid/proxy-check", timeout=2)
            except RuntimeError as exc:
                require("HTTP 418" in str(exc), f"unexpected remote proxy error: {exc}")
            else:
                raise AssertionError("non-loopback request bypassed ambient proxy")
            require(
                any("example.invalid/proxy-check" in path for path in proxy.requests),
                "non-loopback request did not use ambient proxy",
            )

            try:
                loopback_http.open_url(
                    f"http://127.0.0.1:{fixture.server_port}/http-error", timeout=2
                )
            except RuntimeError as exc:
                require("HTTP 503" in str(exc), f"HTTP response not distinguished: {exc}")
            else:
                raise AssertionError("loopback HTTP 503 unexpectedly succeeded")

    try:
        loopback_http.open_url(closed_fixture_url, timeout=0.5)
    except RuntimeError as exc:
        require("loopback MCP request" in str(exc), f"connection failure not identified: {exc}")
    else:
        raise AssertionError("closed loopback fixture unexpectedly accepted a request")

    print("PASS OniMcp runtime helpers cover both session protocols and default/legacy catalogs over direct loopback without disabling remote proxy policy")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (AssertionError, OSError, RuntimeError) as exc:
        print(f"FAIL {exc}", file=sys.stderr)
        sys.exit(1)
