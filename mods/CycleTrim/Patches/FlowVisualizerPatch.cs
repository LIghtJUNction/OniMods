using System;
using HarmonyLib;
using UnityEngine;

namespace CycleTrim.Patches
{
    /// <summary>
    /// 流体流动方向强化可视化补丁：
    /// 1. 增强 WaterCubes 液体流速贴图（_TextureScrollSpeeds）使得岩浆、水、石油等流速清晰可见；
    /// 2. 增强 FlowOffsetRenderer 流速矢量场推动速度与波纹扰动；
    /// 3. 让气体与液体流动方向在视口中拥有清晰的动态流线感。
    /// </summary>
    public static class FlowVisualizerPatch
    {
        [HarmonyPatch(typeof(LiquidShaderProperties), nameof(LiquidShaderProperties.ApplyToMaterial))]
        public static class LiquidScrollSpeedBoost
        {
            // WaterCubes reapplies its material every LateUpdate. Unity copies
            // these floats at upload, so every material can share one fixed table.
            private static readonly float[] Speeds = CreateSpeeds();

            private static float[] CreateSpeeds()
            {
                var speeds = new float[Enum.GetValues(typeof(Substance.SubstanceTexture)).Length];
                for (int i = 0; i < speeds.Length; i++) speeds[i] = 0.09f;
                Set(speeds, Substance.SubstanceTexture.Magma, 0.12f);
                Set(speeds, Substance.SubstanceTexture.MoltenMetal, 0.12f);
                Set(speeds, Substance.SubstanceTexture.Oil, 0.10f);
                return speeds;
            }

            private static void Set(float[] speeds, Substance.SubstanceTexture texture, float value)
            {
                int index = (int)texture - 1;
                if ((uint)index < (uint)speeds.Length) speeds[index] = value;
            }

            [HarmonyPostfix]
            public static void Postfix(Material material)
            {
                if (material != null) material.SetFloatArray("_TextureScrollSpeeds", Speeds);
            }
        }

        [HarmonyPatch(typeof(FlowOffsetRenderer), "OnSpawn")]
        public static class FlowOffsetSpeedBoost
        {
            [HarmonyPostfix]
            public static void Postfix(FlowOffsetRenderer __instance)
            {
                if (__instance != null)
                {
                    // 放大流场扰动速度与相位推进频率，让流线动态明显可见
                    __instance.OffsetSpeed = Mathf.Max(__instance.OffsetSpeed * 2.5f, 0.25f);
                    __instance.NoiseInfluence = Mathf.Max(__instance.NoiseInfluence * 1.6f, 0.35f);
                    __instance.PhaseMultiplier = Mathf.Max(__instance.PhaseMultiplier * 2.0f, 1.2f);
                }
            }
        }
    }
}
