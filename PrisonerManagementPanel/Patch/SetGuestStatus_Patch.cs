using HarmonyLib;
using PrisonerManagementPanel.ColumnWorker;
using PrisonerManagementPanel.GeneExtraction;
using PrisonerManagementPanel.PrisonerInteraction;
using PrisonerManagementPanel.Surgery;
using PrisonerManagementPanel.Utils;
using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Patch;

// [HarmonyPatch(typeof(Pawn_GuestTracker))]
// [HarmonyPatch(nameof(Pawn_GuestTracker.SetGuestStatus))]
// [HarmonyPatch(typeof(Pawn_GuestTracker), "SetGuestStatus")]
[HarmonyPatch(typeof(Pawn_GuestTracker), "SetGuestStatus")]
public static class SetGuestStatus_Patch
{
    static void Postfix(
        Pawn_GuestTracker __instance,
        Faction newHost,
        GuestStatus guestStatus)
    {
        if (guestStatus == GuestStatus.Prisoner &&
            newHost != null &&
            newHost.IsPlayer)
        {
            if (!HarmonyUtils.HarmonyDetected())
            {
                return;
            }

            Pawn pawnField = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
            if (pawnField != null)
            {
                PawnSurgeryPolicyStorage.Instance?.ApplyDefaultSurgeryPolicy(pawnField);
                
                // Bloodfeed defualt setting
                var settings = PrisonerManagementPanelMod.Settings;
                if (settings != null && settings.defaultBloodfeed)
                {
                    PawnColumnWorker_Bloodfeed.SetAllowBloodfeed(pawnField, true);
                }
                
                // HemogenFarm default setting
                if (settings != null && settings.defaultHemogenFarm)
                {
                    PawnColumnWorker_HemogenFarm.SetAllowHemogenHarvest(pawnField, true);
                }

                // 设置默认互动模式
                PrisonerInteractionSettingStorage.Instance?.SetPrisonerInteractionModeForPawn(pawnField);
                
                // 重置基因提取时间
                GeneExtractionScheduler_CheckInterval.Reset();
            }
        }
    }
}