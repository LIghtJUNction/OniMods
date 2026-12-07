using System;
using System.Collections.Generic;

namespace OniMcp.Tools
{
    // Deliberately narrow: arbitrary component fields can bypass native lifecycle
    // and topology updates even when their CLR type looks like a harmless scalar.
    internal static class SandboxPropertyPolicy
    {
        private static readonly HashSet<string> Allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "Valve.CurrentFlow",
            "LogicTemperatureSensor.Threshold", "LogicTemperatureSensor.ActivateAboveThreshold",
            "LogicPressureSensor.Threshold", "LogicPressureSensor.ActivateAboveThreshold",
            "BatterySmart.ActivateValue", "BatterySmart.DeactivateValue",
            "SmartReservoir.ActivateValue", "SmartReservoir.DeactivateValue",
            "Filterable.SelectedTag"
        };

        internal static bool IsAllowed(string component, string member) =>
            Allowed.Contains((component ?? string.Empty) + "." + (member ?? string.Empty));
    }
}
