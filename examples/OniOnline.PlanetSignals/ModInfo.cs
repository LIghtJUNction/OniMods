using System;
using System.Collections.Generic;
using HarmonyLib;
using OniOnline.Sdk;

namespace PlanetSignals
{
    // Compile this separate assembly against the installed SDK. It is not auto-installed.
    public sealed class ModInfo : KMod.UserMod2
    {
        public static StateExample State { get; private set; }
        // Optional gameplay UI/action integration; this example adds no game UI.
        public static bool SendSignal() { return State?.SendSignal() == true; }
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            GameplayFramework.Register(new SignalRules());
        }
        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<KMod.Mod> mods)
        {
            base.OnAllModsLoaded(harmony, mods);
            if (GameplayFramework.IsEnabled(SignalRules.GameplayId))
                GameplayFramework.Select(SignalRules.GameplayId);
            GameplayFramework.SessionChanged += Attach;
            Attach();
        }
        private static void Attach()
        {
            State?.Dispose(); State = null;
            var session = GameplayFramework.Current;
            if (session == null || session.GameplayId != SignalRules.GameplayId) return;
            State = new StateExample(session);
        }
    }
}
