"""Shared host-test invocation policy, independent of process execution."""

import os
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
LOADER_PROJECT = Path("tests/OniSim.Loader.Tests/OniSim.Loader.Tests.csproj")
PERFORMANCE_PROJECT = Path(
    "tests/CycleTrim.PerformanceProbe.Tests/CycleTrim.PerformanceProbe.Tests.csproj"
)


def _dotnet_run(
    path: Path,
    dotnet: str,
    *,
    import_local_props: bool = False,
    properties: tuple[str, ...] = (),
    arguments: tuple[str, ...] = (),
) -> list[str]:
    command = [
        dotnet,
        "run",
        "--project",
        str(path),
        "--configuration",
        "Release",
        f"-p:ImportDirectoryBuildProps={'true' if import_local_props else 'false'}",
        "-p:TreatWarningsAsErrors=true",
        *properties,
    ]
    if arguments:
        command.extend(("--", *arguments))
    return command


def host_regression_checks(
    dotnet: str,
    skip_synthetic_performance: bool,
    root: Path = ROOT,
) -> list[tuple[str, list[str]]]:
    projects = sorted((root / "tests").glob("*/*.csproj"))
    if not projects:
        return []

    checks = []
    for path in projects:
        arguments = (
            ("--skip-synthetic-performance",)
            if skip_synthetic_performance and path == root / PERFORMANCE_PROJECT
            else ()
        )
        # Only the loader compiles the Jlib project against ONI references.
        # Prefer a caller-supplied reference set over the local onim setup.
        use_local_props = (
            path == root / LOADER_PROJECT
            and not (os.environ.get("ONI_MANAGED_PATH") or os.environ.get("OniManagedPath"))
            and (root / "Directory.Build.props").is_file()
        )
        command = _dotnet_run(path, dotnet, arguments=arguments, import_local_props=use_local_props)
        checks.append((str(path.relative_to(root)), command))
    adapter = root / "tests/OniOnline.Tests/OniOnline.Tests.csproj"
    if adapter in projects:
        checks.append((
            "OniOnline native-origin adapter regressions",
            _dotnet_run(adapter, dotnet, properties=("-p:OriginAdapterTests=true",)),
        ))
    return checks


def build_probe_command(dotnet: str = "dotnet", root: Path = ROOT) -> list[str]:
    return _dotnet_run(
        root / PERFORMANCE_PROJECT,
        dotnet,
        arguments=("--synthetic-performance-only",),
    )
