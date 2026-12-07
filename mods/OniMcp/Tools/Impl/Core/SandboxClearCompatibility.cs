using System;
using System.Reflection;

namespace OniMcp.Tools
{
    // Older reference assemblies have a three-argument DestroyCell. They
    // cannot express the natural-backwall preservation required by this tool.
    internal static class SandboxClearCompatibility
    {
        internal static Action<int, TEvent, bool, bool> Bind<TEvent>(Type nativeType)
        {
            if (nativeType == null) throw new ArgumentNullException(nameof(nativeType));
            var method = nativeType.GetMethod("DestroyCell", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(int), typeof(TEvent), typeof(bool), typeof(bool) }, null);
            if (method == null || method.ReturnType != typeof(void)) return null;
            var parameters = method.GetParameters();
            if (parameters[2].Name != "deleteMinions" || parameters[3].Name != "destroyNaturalBackwall")
                return null;
            return (Action<int, TEvent, bool, bool>)Delegate.CreateDelegate(
                typeof(Action<int, TEvent, bool, bool>), method);
        }
    }
}
