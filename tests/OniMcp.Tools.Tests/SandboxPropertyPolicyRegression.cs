using System;
using OniMcp.Tools;

internal static class SandboxPropertyPolicyRegression
{
    internal static void Run()
    {
        foreach (var pair in new[] {
            new[] { "Conduit", "connections" }, new[] { "KAnimGraphTileVisualizer", "Connections" },
            new[] { "Transform", "enabled" }, new[] { "BatterySmart", "joulesAvailable" } })
            if (SandboxPropertyPolicy.IsAllowed(pair[0], pair[1]))
                throw new InvalidOperationException("Generic properties must not bypass native topology or lifecycle APIs.");
        if (!SandboxPropertyPolicy.IsAllowed("Valve", "CurrentFlow")
            || !SandboxPropertyPolicy.IsAllowed("Filterable", "SelectedTag"))
            throw new InvalidOperationException("Supported native configuration setters remain available.");
        Console.WriteLine("Sandbox public-property boundary checks passed");
    }
}
