using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Outfit;

// 囚犯没有 outfit tracker；这里补挂原版 tracker 并立刻指定方案，避免原版懒加载取殖民者默认方案。
public static class OutfitTrackerUtils
{
    public static bool OutfitManagementEnabled =>
        PrisonerManagementPanelMod.Settings?.enableOutfitManagement == true;

    // 给尚无 outfit tracker 的囚犯补挂原版 tracker 并套用 PMP 默认方案；已有 tracker、非囚犯或变异体禁用时跳过。
    public static void EnsureOutfitTracker(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || pawn.Destroyed || pawn.outfits != null)
        {
            return;
        }

        if (pawn.guest == null || !pawn.IsPrisonerOfColony || pawn.IsQuestLodger())
        {
            return;
        }

        // 变异体禁用着装或方案时不建 tracker。
        if (pawn.IsMutant && (pawn.mutant.Def.disableApparel || pawn.mutant.Def.disablePolicies))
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
            OutfitDatabase db = Current.Game?.outfitDatabase;
            if (db == null)
            {
                return;
            }

            policy = db.DefaultOutfit();
            SetDefaultOutfitPolicy(policy);
        }

        pawn.outfits.CurrentApparelPolicy = policy;
    }
}
