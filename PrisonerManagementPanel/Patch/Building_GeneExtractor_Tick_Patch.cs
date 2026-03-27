using HarmonyLib;
using PrisonerManagementPanel.GeneExtraction;
using PrisonerManagementPanel.Utils;
using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Patch;

[HarmonyPatch(typeof(Building_GeneExtractor), "Tick")]
public static class Building_GeneExtractor_Tick_Patch
{
    // private const int CheckInterval = 600;
    //
    // public static void Postfix(Building_GeneExtractor __instance)
    // {
    //     Log.Message($"[PrisonerManagementPanel] Building_GeneExtractor_Tick_Patch Postfix");
    //
    //     if (__instance.IsHashIntervalTick(CheckInterval) && !__instance.Working && __instance.PowerOn && __instance.SelectedPawn == null)
    //     {
    //         Log.Message($"[PrisonerManagementPanel] Building_GeneExtractor_Tick_Patch Postfix 执行基因提取任务");
    //         GeneAllocator.ExecuteGeneExtraction();
    //     }
    // }
}
