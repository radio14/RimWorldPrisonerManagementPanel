using HarmonyLib;
using PrisonerManagementPanel.ColumnWorker;
using PrisonerManagementPanel.GeneExtraction;
using PrisonerManagementPanel.Outfit;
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
    // 来源：原版 Pawn_GuestTracker.SetGuestStatus 的 Prisoner 早退判断（newHost == HostFaction && IsPrisoner）
    static void Prefix(
        Pawn_GuestTracker __instance,
        Faction newHost,
        out bool __state)
    {
        Pawn pawn = Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
        __state = pawn?.guest != null && newHost == pawn.guest.HostFaction && pawn.guest.IsPrisoner;
    }

    static void Postfix(
        Pawn_GuestTracker __instance,
        Faction newHost,
        GuestStatus guestStatus,
        bool __state)
    {
        // 调用前已是该宿主囚犯时原版直接返回，重复重申不再重应用默认
        if (__state)
        {
            return;
        }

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
                ApplyPrisonerDefaults(pawnField, applySurgeryDefault: true);
            }
        }
    }

    internal static void ApplyPrisonerDefaults(Pawn pawn, bool applySurgeryDefault)
    {
        if (pawn == null || !HarmonyUtils.HarmonyDetected())
        {
            return;
        }

        if (applySurgeryDefault)
        {
            PawnSurgeryPolicyStorage.Instance?.ApplyDefaultSurgeryPolicy(pawn);
        }

        // Bloodfeed defualt setting
        var settings = PrisonerManagementPanelMod.Settings;
        if (settings != null && settings.defaultBloodfeed)
        {
            PawnColumnWorker_Bloodfeed.SetAllowBloodfeed(pawn, true);
        }

        // HemogenFarm default setting
        if (settings != null && settings.defaultHemogenFarm)
        {
            PawnColumnWorker_HemogenFarm.SetAllowHemogenHarvest(pawn, true);
        }

        // Strip default setting
        if (settings != null && settings.defaultStrip)
        {
            PawnColumnWorker_Strip.ApplyStripDefault(pawn);
        }

        // 设置默认互动模式
        PrisonerInteractionSettingStorage.Instance?.SetPrisonerInteractionModeForPawn(pawn);

        // 新囚犯成为囚犯时补上着装记录并套用默认方案（开关关闭时跳过）。
        if (OutfitTrackerUtils.OutfitManagementEnabled)
        {
            OutfitTrackerUtils.EnsureOutfitTracker(pawn);
        }

        // 重置基因提取时间
        GeneExtractionScheduler_CheckInterval.Reset();
    }
}
