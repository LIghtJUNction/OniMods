using System.Collections.Generic;
using OniOnline.Gameplay;
using OniOnline.Sdk;

namespace PlanetSignals
{
    internal sealed class SignalRules : IGameplayRules, IGameplayCapabilityContract
    {
        internal const string GameplayId = "example.planet-signals";
        private readonly OnePlanetPerPlayer defaults = new OnePlanetPerPlayer();
        public string Id { get { return GameplayId; } }
        public string Version { get { return "1"; } }
        public IEnumerable<string> Capabilities { get { return new[] { "example.planet-signals.state.v1", GameplayFramework.WorldsCapability }; } }
        public IEnumerable<string> RequiredCapabilities { get { return new[] { "example.planet-signals.state.v1", GameplayFramework.WorldsCapability }; } }
        public string ValidatePlanetAdmission(PlanetClaim candidate, IReadOnlyList<PlanetClaim> current)
        { return defaults.ValidatePlanetAdmission(candidate, current); }
    }
}
