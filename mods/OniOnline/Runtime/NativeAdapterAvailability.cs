using System;
using OniOnline.Network;

namespace OniOnline.Runtime
{
    // Keep all native reads inside a guarded adapter entry point. Capability
    // negotiation with a peer cannot authorize this process's local game APIs.
    internal static class NativeAdapterAvailability
    {
        private static string version;
        private static NativeAdapterGuard guard;
        private static NativeAdapterGuard Current
        {
            get
            {
                string current = OnlineRuntime.Instance?.GameVersion;
                if (guard == null || version != current)
                {
                    version = current;
                    guard = new NativeAdapterGuard(current, () => DlcManager.IsExpansion1Active());
                }
                return guard;
            }
        }

        internal static bool Supports(string capability) { return Current.Supports(capability); }
        internal static void Require(string capability) { Current.Require(capability); }
        internal static T Read<T>(string capability, Func<T> readNative) { return Current.Read(capability, readNative); }
    }
}
