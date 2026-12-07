#!/usr/bin/env python3
"""Check normal gameplay routes while isolating explicitly authorized sandbox mutations.

This source check supplements the executable public-router regression. It does
not establish native gameplay or Unity runtime correctness.
"""

from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MOD = ROOT / "mods/OniMcp"


def main() -> int:
    failures: list[str] = []
    forbidden = (
        "SandboxTools.",
        "class SandboxTools",
        "SandboxDryRunRoutingPolicy",
        "game_sandbox_mode_set",
        "SandboxModeActive =",
        "TryBuildVirtualFileInstantBuild",
        "TryCompleteExistingVirtualFileBlueprint",
        "CanBypassUtilityResearch",
        "IsFreeBuildContext",
        "def.Build(",
    )
    for path in MOD.rglob("*.cs"):
        text = path.read_text(encoding="utf-8")
        for marker in forbidden:
            if marker in text and not (path.name == "SandboxControlTools.cs" and marker in ("SandboxModeActive =", "def.Build(")):
                failures.append(f"{path.relative_to(ROOT)}: removed implementation {marker!r}")
    explicit = (MOD / "Tools/Impl/Core/SandboxControlTools.cs").read_text(encoding="utf-8")
    for guard in ('JTokenType.Boolean', 'IsPaused', '!Game.Instance.SandboxModeActive', 'current asteroid', 'deleteMinions: false'):
        if guard not in explicit:
            failures.append("Explicit sandbox guard missing: " + guard)
    clear_guard = explicit.find("DestroyCellPreservingBackwall == null")
    batch_writes = explicit.find("var receipts = new JArray()")
    if not (0 <= clear_guard < batch_writes):
        failures.append("Native clear capability must be checked before any batch operation")
    if "GameUtil.DestroyCell(" in explicit:
        failures.append("Version-specific clear call bypasses capability binding")
    if "DestroyCellPreservingBackwall(cell, CellEventLogger.Instance.SandBoxTool, false, false)" not in explicit:
        failures.append("Native clear must explicitly preserve duplicants and natural backwalls")
    sandbox = MOD / "Tools/Impl/Sandbox"
    if sandbox.exists() and any(sandbox.glob("*.cs")):
        failures.append("The direct-world mutation implementation directory must be removed")
    project = (ROOT / "tests/OniMcp.Tools.Tests/OniMcp.Tools.Tests.csproj").read_text(encoding="utf-8")
    if "Tools/Impl/Sandbox/" in project or "SandboxDryRunRoutingPolicy" in project:
        failures.append("Host tests still compile a removed sandbox implementation")
    options = (MOD / "Config/OniMcpOptions.cs").read_text(encoding="utf-8")
    if "EnableCheats { get; set; } = false;" not in options:
        failures.append("Cheat features must be disabled by default")
    for filename in ("GameControlTools.cs", "SandboxControlTools.cs", "AchievementControlTools.cs"):
        handler = (MOD / "Tools/Impl/Core" / filename).read_text(encoding="utf-8")
        if "CheatAccessPolicy.Validate(" not in handler or "OniMcpOptions.Current.EnableCheats" not in handler:
            failures.append(filename + ": local cheat configuration gate missing")
    adapter = (MOD / "Tools/Impl/Core/SandboxUtilityConnections.cs").read_text(encoding="utf-8")
    for marker in ("Visual.UpdateConnections(", "ValidateWriteBoundary(", "Visual.Connections"):
        if marker not in adapter:
            failures.append("Persistent reciprocal utility update contract missing: " + marker)
    if ".SetConnections(" in adapter or "ConnectNeighbours(" in explicit:
        failures.append("Sandbox utilities bypass persistent component setters")
    if failures:
        raise SystemExit("\n".join(failures))
    print("OniMcp normal-gameplay isolation and explicit sandbox guard contract verified")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
