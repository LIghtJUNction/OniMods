using System;

namespace OniMcp.Tools
{
    /// <summary>
    /// Dependency-free regression checks for the existing host test Program.
    /// Throws on failure and returns the number of checked decisions.
    /// </summary>
    internal static class CheatAccessPolicyRegression
    {
        internal static int Run()
        {
            int checks = 0;
            bool defaultEnabled = default(bool);

            foreach (string action in new[] { "status", "catalog", "rooms", "inspect" })
                Check(ref checks, "sandbox", action, defaultEnabled, true, "sandbox read-only default");
            foreach (string action in new[] { "status", "refresh" })
                Check(ref checks, "achievements", action, defaultEnabled, true, "achievement read-only default");

            // Unknown, missing, and blank actions stay blocked in cheat domains.
            // A read-only action from the other domain must not leak across.
            foreach (string action in new[] { "enable", "batch", "future_action", "refresh", null, "", " \t" })
                Check(ref checks, "sandbox", action, defaultEnabled, false, "sandbox default deny");
            foreach (string action in new[] { "unlock_all", "victory", "future_action", "inspect", null, "", " \t" })
                Check(ref checks, "achievements", action, defaultEnabled, false, "achievements default deny");

            Check(ref checks, " SANDBOX ", "\tStAtUs\n", false, true, "normalized sandbox read");
            Check(ref checks, "\tAchIEVEMENTS\r\n", " ReFrEsH ", false, true, "normalized achievement read");
            Check(ref checks, " SANDBOX ", " BaTcH ", false, false, "normalized sandbox mutation");
            Check(ref checks, " ACHIEVEMENTS ", " UnLoCk_All ", false, false, "normalized unlock");
            Check(ref checks, "AcHiEvEmEnTs", " ViCtOrY ", false, false, "normalized victory");
            Check(ref checks, "sandbox", " CATalog ", false, true, "normalized catalog");

            // Opt-in passes this gate only. The normal handler still rejects
            // invalid actions, absent confirmation, or invalid game state.
            foreach (string action in new[] { "enable", "batch", "future_action", null })
                Check(ref checks, "sandbox", action, true, true, "enabled sandbox passthrough");
            foreach (string action in new[] { "unlock_all", "victory", "future_action", null })
                Check(ref checks, "achievements", action, true, true, "enabled achievements passthrough");

            foreach (string domain in new[] { null, "", " \t\r\n", "world", "game_control", "ui" })
            {
                Check(ref checks, domain, "unlock_all", false, true, "unrelated domain while disabled");
                Check(ref checks, domain, "batch", true, true, "unrelated domain while enabled");
            }

            return checks;
        }

        private static void Check(ref int checks, string domain, string action, bool enabled,
            bool expected, string label)
        {
            string error;
            bool actual = CheatAccessPolicy.Validate(domain, action, enabled, out error);
            if (actual != expected)
            {
                throw new InvalidOperationException("CheatAccessPolicy regression failed: " + label
                    + "; domain=" + (domain ?? "<null>") + "; action=" + (action ?? "<null>")
                    + "; enabled=" + enabled + "; expected=" + expected + "; actual=" + actual);
            }

            if (actual && error != null)
                throw new InvalidOperationException("CheatAccessPolicy returned an error on success: " + label);
            if (!actual && String.IsNullOrWhiteSpace(error))
                throw new InvalidOperationException("CheatAccessPolicy rejected without an error: " + label);

            checks++;
        }
    }
}
