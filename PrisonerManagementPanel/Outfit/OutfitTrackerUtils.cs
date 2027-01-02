using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Outfit;

// 囚犯没有 outfit tracker；这里补挂原版 tracker 并立刻指定方案，避免原版懒加载取殖民者默认方案。
public static class OutfitTrackerUtils
{
    public static bool OutfitManagementEnabled =>
        PrisonerManagementPanelMod.Settings?.enableOutfitManagement == true;

    // 给还没有 tracker 的囚犯补挂。
    public static void EnsureOutfitTracker(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || pawn.Destroyed || pawn.outfits != null)
        {
            return;
        }

        if (pawn.guest == null || !pawn.IsPrisonerOfColony)
        {
            return;
        }

        // 变异体禁用着装时不建 tracker。
        if (pawn.IsMutant && pawn.mutant.Def.disableApparel)
        {
            return;
        }

        pawn.outfits = new Pawn_OutfitTracker(pawn);
        ApplyDefaultOutfitPolicy(pawn);
    }

    public static ApparelPolicy GetDefaultOutfitPolicy()
    {
        return OutfitStorage.Instance?.GetDefaultOutfit();
    }

    public static void SetDefaultOutfitPolicy(ApparelPolicy policy)
    {
        OutfitStorage.Instance?.SetDefaultOutfit(policy);
    }

    public static void ApplyDefaultOutfitPolicy(Pawn pawn)
    {
        if (pawn?.outfits == null)
        {
            return;
        }

        ApparelPolicy policy = GetDefaultOutfitPolicy();
        if (policy == null)
        {
            return;
        }

        pawn.outfits.CurrentApparelPolicy = policy;
    }
}
