using System;

namespace OniMcp.Tools
{
    internal static class SandboxClearCompatibilityRegression
    {
        internal sealed class TestEvent { }

        internal static class CurrentNative
        {
            internal static int Calls;
            internal static int Cell;
            internal static TestEvent Event;
            internal static bool DeleteMinions;
            internal static bool DestroyBackwall;
            public static void DestroyCell(int cell, TestEvent eventSource,
                bool deleteMinions = true, bool destroyNaturalBackwall = true)
            {
                Calls++; Cell = cell; Event = eventSource;
                DeleteMinions = deleteMinions; DestroyBackwall = destroyNaturalBackwall;
            }
        }

        internal static class LegacyNative
        {
            public static void DestroyCell(int cell, TestEvent eventSource, bool deleteMinions = true)
            { throw new InvalidOperationException("Legacy clear must never be invoked."); }
        }

        internal static class DifferentSemantics
        {
            public static void DestroyCell(int cell, TestEvent eventSource, bool deleteMinions, bool otherFlag)
            { throw new InvalidOperationException("Unknown native flag must never be invoked."); }
        }

        internal static class DifferentReturnType
        {
            public static int DestroyCell(int cell, TestEvent eventSource, bool deleteMinions, bool destroyNaturalBackwall)
            { throw new InvalidOperationException("Unknown native return contract must never be invoked."); }
        }

        internal static int Run()
        {
            var clear = SandboxClearCompatibility.Bind<TestEvent>(typeof(CurrentNative));
            if (clear == null || CurrentNative.Calls != 0)
                throw new InvalidOperationException("Binding current API must not execute it.");
            var source = new TestEvent();
            clear(42, source, false, false);
            if (CurrentNative.Calls != 1 || CurrentNative.Cell != 42
                || !ReferenceEquals(CurrentNative.Event, source)
                || CurrentNative.DeleteMinions || CurrentNative.DestroyBackwall)
                throw new InvalidOperationException("Explicit preservation flags were not passed to native clear.");
            foreach (Type type in new[] { typeof(LegacyNative), typeof(DifferentSemantics), typeof(DifferentReturnType), typeof(object) })
                if (SandboxClearCompatibility.Bind<TestEvent>(type) != null)
                    throw new InvalidOperationException("Unsupported clear API must be unavailable: " + type.Name);
            return 6;
        }
    }
}
