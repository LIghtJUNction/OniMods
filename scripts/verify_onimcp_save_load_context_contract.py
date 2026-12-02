#!/usr/bin/env python3
"""Keep save-load invalidation and request admission tied to current resource routes."""

from pathlib import Path
import re
import sys

from verify_restart_load_contract import body, ordered


ROOT = Path(__file__).resolve().parents[1]


def main() -> int:
    source = (ROOT / "mods/OniMcp/Tools/Impl/Core/GameSaveTools.cs").read_text(encoding="utf-8")
    load_save = body(source, "public static McpTool LoadSave()")
    ordered(
        load_save,
        'if (!ToolUtil.GetBool(args, "confirm", false))',
        "ResolveLoadTarget(args, out error)",
        "if (target == null)",
        "GameContextLifecycle.BeginSaveLoad()",
        "LoadScreen.DoLoad(target)",
        "GameContextLifecycle.SaveLoadFailed(contextGeneration)",
    )

    lifecycle = (ROOT / "mods/OniMcp/Server/GameContextLifecycle.cs").read_text(encoding="utf-8")
    begin = body(lifecycle, "internal static int BeginSaveLoad()")
    ordered(begin, "_generation++", "_saveLoadPending = true", "return _generation")
    rejection = body(lifecycle, "internal static string RejectionReason")
    ordered(rejection, "capturedGeneration != _generation", 'return "stale_game_context"',
            "loading || (_saveLoadPending && !gameReady)", 'return "game_loading"')
    failed = body(lifecycle, "internal static void SaveLoadFailed")
    assert "game != null && !game.IsLoading() && Grid.CellCount > 0" in failed
    ordered(failed, "_generation == generation", "_saveLoadPending = false")

    admission = (ROOT / "mods/OniMcp/Server/McpHttpServerAdmission.cs").read_text(encoding="utf-8")
    routes = (ROOT / "mods/OniMcp/Tools/Core/OniResourceRegistryWorldAndColonyRoutes.cs").read_text(encoding="utf-8")
    registry = (ROOT / "mods/OniMcp/Tools/Core/OniResourceRegistry.cs").read_text(encoding="utf-8")
    policy = body(admission, "private static bool IsGameContextBoundResourceRead")
    tools_policy = body(policy, 'if (string.Equals(uri.Host, "tools", StringComparison.OrdinalIgnoreCase))')
    exempt_paths = set(re.findall(r'case "(/[^\"]+)":', tools_policy))
    assert re.search(r"\breturn\s+false\s*;", tools_policy), "catalog exemptions must stay inside the tools host guard"
    assert len(re.findall(r"\breturn\s+false\s*;", policy)) == 1, "unexpected resource-context exemption"
    fallback = re.sub(r"\s+", " ", policy).strip()
    assert fallback.endswith(
        'return !(string.Equals(uri.Host, "mcp", StringComparison.OrdinalIgnoreCase) '
        '&& string.Equals(path, "/sessions", StringComparison.Ordinal));'
    ), "unknown resource routes must remain game-context bound"

    # A single branch may serve several catalog paths. Every exemption must still
    # resolve to a real server-only catalog route; retired routes are not exceptions.
    catalog_paths = set()
    for branch in re.finditer(r'if\s*\(\s*parsed\.Host\s*==\s*"tools"\s*&&(?P<condition>.*?)\)\s*\{', routes, re.S):
        paths = set(re.findall(r'parsed\.AbsolutePath\s*==\s*"([^\"]+)"', branch.group("condition")))
        if not paths:
            continue
        route = body(routes, branch.group(0))
        ordered(route, "ParseQuery(parsed.Query)", 'query["domain"] = "catalog"',
                'query["action"] = parsed.AbsolutePath.TrimStart', 'ReadToolResource(uri, "server_control"')
        catalog_paths.update(paths)
    assert catalog_paths == {"/manifest", "/search"}, f"unexpected catalog routes: {sorted(catalog_paths)}"
    assert exempt_paths == catalog_paths, (
        "game-context exemptions differ from live catalog routes: "
        f"exempt={sorted(exempt_paths)}, routes={sorted(catalog_paths)}"
    )
    assert not any(path.startswith("/read/") for path in exempt_paths)
    ordered(policy, 'string.Equals(uri.Host, "mcp"', 'string.Equals(path, "/sessions"')
    sessions = registry.index('Resource("oni://mcp/sessions", "server_control"')
    assert '["domain"] = "diagnostics", ["action"] = "capabilities"' in registry[sessions:sessions + 280]

    bound = body(admission, "private static bool IsGameContextBoundLegacyRequest")
    ordered(bound, '"tools/call"', '"resources/read"', "IsGameContextBoundResourceRead(parameters)")
    assert "GameContextGeneration = GameContextLifecycle.CaptureGeneration()" in admission
    post = (ROOT / "mods/OniMcp/Server/McpHttpServerPostTransport.cs").read_text(encoding="utf-8")
    dispatch = body(post, "private void DispatchPostResponse")
    ordered(dispatch, "EnqueueAdmittedMainThread", "IsGameContextBoundLegacyRequest",
            "GameContextError(rpcRequest.Id, admission.GameContextGeneration)",
            "if (result == null)", "ProcessMethod(rpcRequest, sessionId)")
    tasks = (ROOT / "mods/OniMcp/Server/McpHttpServerProtocolTasks.cs").read_text(encoding="utf-8")
    execute = body(tasks, "private void ExecuteToolTask")
    ordered(execute, "GameContextLifecycle.CaptureGeneration()", "MainThreadBridge.EnqueueDeferred",
            "GameContextLifecycle.RejectionReason(contextGeneration)", "OniToolRegistry.CallTool(toolName, arguments)")
    rejected_task = body(execute, "if (contextError != null)")
    assert 'task.Status = "failed"' in rejected_task and "return;" in rejected_task

    print("PASS OniMcp save-load context invalidation, current catalog routes and queued request isolation")
    return 0


if __name__ == "__main__":
    sys.exit(main())
