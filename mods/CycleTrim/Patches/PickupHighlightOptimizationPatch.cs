using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CycleTrim.Core;
using HarmonyLib;
using Expr = System.Linq.Expressions.Expression;
using UnityEngine;

namespace CycleTrim.Patches
{
    [HarmonyPatch]
    internal static class PickupHighlightOptimizationPatch
    {
        private sealed class ControllerReference { internal KAnimControllerBase Controller; }
        private sealed class HoverState { internal readonly List<KAnimControllerBase> Highlighted = new List<KAnimControllerBase>(); internal bool UseVanilla; }
        private sealed class VisitContext
        {
            internal Tag Tag;
            internal Color Colour;
            internal readonly HashSet<KAnimControllerBase> Seen = new HashSet<KAnimControllerBase>();
            internal readonly List<KAnimControllerBase> Highlighted = new List<KAnimControllerBase>();
        }

        private static readonly ConditionalWeakTable<Pickupable, ControllerReference> Controllers = new ConditionalWeakTable<Pickupable, ControllerReference>();
        private static readonly ConditionalWeakTable<object, HoverState> HoverStates = new ConditionalWeakTable<object, HoverState>();
        // Resolve private UI fields once. The delegates read the live row and
        // its current Image on each event, without boxing Tag or Color.
        private sealed class Panel
        {
            internal readonly Func<object, Tag> ReadTag;
            internal readonly Func<object, Color> ReadColour;
            internal readonly System.Action<object, bool> Paint;

            internal Panel(Type owner, string tag, string colour)
            {
                var instance = Expr.Parameter(typeof(object));
                var row = Expr.Convert(instance, owner);
                ReadTag = Expr.Lambda<Func<object, Tag>>(Expr.Field(row, tag), instance).Compile();
                ReadColour = Expr.Lambda<Func<object, Color>>(Expr.Field(row, colour), instance).Compile();

                var active = Expr.Parameter(typeof(bool));
                var image = Expr.Field(row, "Background");
                var setter = AccessTools.PropertySetter(image.Type, "color");
                var tint = Expr.Condition(active, Expr.Field(row, "BackgroundHoverColor"), Expr.Default(typeof(Color)));
                var paint = Expr.IfThen(Expr.ReferenceNotEqual(image, Expr.Constant(null, image.Type)),
                    Expr.Call(image, setter, tint));
                Paint = Expr.Lambda<System.Action<object, bool>>(paint, instance, active).Compile();
            }
        }

        private static Panel headerPanel, entryPanel;

        private static bool Prepare()
        {
            if (AccessTools.DeclaredMethod(typeof(ResourceCategoryHeader), "Hover", new[] { typeof(bool) }) == null
                || AccessTools.DeclaredMethod(typeof(ResourceEntry), "Hover", new[] { typeof(bool) }) == null)
                return false;
            try
            {
                if (headerPanel == null)
                    headerPanel = new Panel(typeof(ResourceCategoryHeader), "ResourceCategoryTag", "highlightColour");
                if (entryPanel == null)
                    entryPanel = new Panel(typeof(ResourceEntry), "Resource", "HighlightColor");
                return true;
            }
            catch (Exception error)
            {
                Console.WriteLine("[CycleTrim] Resource hover accessors unavailable: " + error.Message);
                return false;
            }
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(ResourceCategoryHeader), "Hover", new[] { typeof(bool) });
            yield return AccessTools.DeclaredMethod(typeof(ResourceEntry), "Hover", new[] { typeof(bool) });
        }

        private static bool Prefix(object __instance, bool is_hovering)
        {
            if (__instance == null)
                return true;

            HoverState state;
            if (!HoverStates.TryGetValue(__instance, out state))
            {
                state = new HoverState();
                HoverStates.Add(__instance, state);
            }

            // If the previous enter fell back to vanilla, its matching exit
            // must also run vanilla so it can clear every object it touched.
            if (state.UseVanilla)
            {
                if (!is_hovering)
                    state.UseVanilla = false;
                return true;
            }

            // A cached hover owns its exit even after the active world unloads.
            // Release stale controllers on repeated enters before taking a fallback.
            for (int i = 0; i < state.Highlighted.Count; i++)
            {
                var previous = state.Highlighted[i];
                if (previous != null) previous.HighlightColour = Color.black;
            }
            state.Highlighted.Clear();

            if (is_hovering && (ClusterManager.Instance == null || ClusterManager.Instance.activeWorld == null
                || ClusterManager.Instance.activeWorld.worldInventory == null))
            {
                state.UseVanilla = true;
                return true;
            }

            var panel = __instance is ResourceCategoryHeader ? headerPanel : entryPanel;
            panel.Paint(__instance, is_hovering);
            if (!is_hovering) return false;

            var context = ThreadLocalObjectPool<VisitContext>.Rent();
            try
            {
                context.Tag = panel.ReadTag(__instance);
                context.Colour = panel.ReadColour(__instance);
                try
                {
                    // Preserve vanilla's all-world semantics: the resource panel
                    // intentionally highlights matching items even when the camera
                    // is panned later. Cache component resolution, not visibility.
                    ICollection<Pickupable> pickupables =
                        ClusterManager.Instance.activeWorld.worldInventory.GetPickupables(context.Tag);
                    // U60 returns HashSet. Keep struct enumerators unboxed,
                    // but respect custom collections and reimplemented interfaces.
                    var type = pickupables?.GetType();
                    if (type == typeof(HashSet<Pickupable>))
                    {
                        foreach (var pickup in (HashSet<Pickupable>)pickupables) Highlight(pickup, context);
                    }
                    else if (type == typeof(List<Pickupable>))
                    {
                        foreach (var pickup in (List<Pickupable>)pickupables) Highlight(pickup, context);
                    }
                    else if (pickupables != null)
                    {
                        foreach (var pickup in pickupables) Highlight(pickup, context);
                    }
                }
                catch (Exception error)
                {
                    // Roll back a partially completed pass before vanilla takes
                    // over; vanilla must also own the matching pointer-exit event.
                    for (int i = 0; i < context.Highlighted.Count; i++)
                    {
                        var controller = context.Highlighted[i];
                        if (controller != null)
                            controller.HighlightColour = Color.black;
                    }
                    state.UseVanilla = true;
                    Console.WriteLine("[CycleTrim] Pickup hover cache failed; using vanilla: " + error.Message);
                    return true;
                }
                state.Highlighted.AddRange(context.Highlighted);
                return false;
            }
            finally
            {
                // Nested callbacks rent a separate context. Release all object
                // references on success, fallback and even rollback failure.
                context.Tag = default(Tag);
                context.Colour = default(Color);
                context.Seen.Clear();
                context.Highlighted.Clear();
                ThreadLocalObjectPool<VisitContext>.Return(context);
            }
        }

        private static void Highlight(Pickupable pickup, VisitContext context)
        {
            if (pickup == null) return;
            var controller = GetController(pickup);
            if (controller == null || !context.Seen.Add(controller)) return;
            controller.HighlightColour = context.Colour;
            context.Highlighted.Add(controller);
        }

        private static KAnimControllerBase GetController(Pickupable pickupable)
        {
            ControllerReference cached;
            if (Controllers.TryGetValue(pickupable, out cached) && cached.Controller != null)
                return cached.Controller;
            var controller = pickupable.GetComponent<KAnimControllerBase>();
            if (cached == null)
            {
                cached = new ControllerReference { Controller = controller };
                Controllers.Add(pickupable, cached);
            }
            else cached.Controller = controller;
            return controller;
        }
    }

    [HarmonyPatch]
    internal static class OverlayHighlightControllerLookupPatch
    {
        private sealed class ControllerReference { internal KBatchedAnimController Controller; }
        private static readonly ConditionalWeakTable<KMonoBehaviour, ControllerReference> Cache =
            new ConditionalWeakTable<KMonoBehaviour, ControllerReference>();
        private static readonly MethodInfo Lookup = AccessTools.Method(typeof(Component), "GetComponent", Type.EmptyTypes);
        private static readonly MethodInfo Target = AccessTools.Method(typeof(OverlayModes.Mode), "UpdateHighlightTypeOverlay");

        private static bool Prepare()
        {
            // Harmony cannot create a detour for an open generic method. Leave
            // the original overlay path active instead of aborting mod startup.
            return Target != null && !Target.ContainsGenericParameters && Target.ReturnType == typeof(void)
                && Lookup != null && Lookup.IsGenericMethodDefinition;
        }

        private static MethodBase TargetMethod() { return Target; }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var lookup = Lookup.MakeGenericMethod(typeof(KBatchedAnimController));
            var replacement = AccessTools.Method(typeof(OverlayHighlightControllerLookupPatch),
                nameof(GetController), new[] { typeof(KMonoBehaviour) });
            int match = -1, count = 0;
            for (int i = 0; i < code.Count; i++)
                if (Equals(code[i].operand, lookup)) { match = i; count++; }
            if (count != 1 || code[match].opcode != OpCodes.Callvirt || replacement == null)
                return code;
            var call = new CodeInstruction(code[match]);
            call.opcode = OpCodes.Call;
            call.operand = replacement;
            code[match] = call;
            return code;
        }

        private static KBatchedAnimController GetController(KMonoBehaviour target)
        {
            if (target == null) return null;
            ControllerReference cached;
            if (Cache.TryGetValue(target, out cached) && cached.Controller != null)
                return cached.Controller;
            var controller = target.GetComponent<KBatchedAnimController>();
            if (cached == null)
            {
                cached = new ControllerReference { Controller = controller };
                Cache.Add(target, cached);
            }
            else cached.Controller = controller;
            return controller;
        }
    }
}
