using System;

namespace OniMcp.Tools
{
    /// <summary>
    /// Gates cheat domains without depending on Unity or configuration storage.
    /// An enabled flag only passes this gate; existing action and game-state
    /// validation must still run in the caller.
    /// </summary>
    internal static class CheatAccessPolicy
    {
        internal static bool Validate(string domain, string action, bool enabled, out string error)
        {
            error = null;
            if (enabled)
                return true;

            string normalizedDomain = (domain ?? String.Empty).Trim();
            bool sandbox = String.Equals(normalizedDomain, "sandbox", StringComparison.OrdinalIgnoreCase);
            bool achievements = String.Equals(normalizedDomain, "achievements", StringComparison.OrdinalIgnoreCase);
            if (!sandbox && !achievements)
                return true;

            string normalizedAction = (action ?? String.Empty).Trim();
            bool readOnly = String.Equals(normalizedAction, "status", StringComparison.OrdinalIgnoreCase);
            if (sandbox)
            {
                readOnly = readOnly
                    || String.Equals(normalizedAction, "catalog", StringComparison.OrdinalIgnoreCase)
                    || String.Equals(normalizedAction, "rooms", StringComparison.OrdinalIgnoreCase)
                    || String.Equals(normalizedAction, "inspect", StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                readOnly = readOnly
                    || String.Equals(normalizedAction, "refresh", StringComparison.OrdinalIgnoreCase);
            }

            if (readOnly)
                return true;

            error = "Cheat features are disabled. Explicitly enable EnableCheats in local OniMcpConfig.json or Mod Options; confirm=true alone is insufficient.";
            return false;
        }
    }
}
