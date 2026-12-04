using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Utils;

public static class PrisonerInteractionUtils
{
    public static bool ColonyHasAnyBloodfeeder(Map map)
    {
        if (!ModsConfig.BiotechActive) return false;
        foreach (var p in map.mapPawns.FreeColonistsSpawned)
            if (p.IsBloodfeeder())
                return true;
        return false;
    }

    public static bool CanUse(Pawn pawn, PrisonerInteractionModeDef mode)
    {
        return (pawn.guest.Recruitable || !mode.hideIfNotRecruitable) &&
               (!pawn.IsWildMan() || mode.allowOnWildMan) &&
               (!mode.hideIfNoBloodfeeders || pawn.MapHeld == null || ColonyHasAnyBloodfeeder(pawn.MapHeld)) &&
               (!mode.hideOnHemogenicPawns || !ModsConfig.BiotechActive || pawn.genes == null ||
                !pawn.genes.HasActiveGene(GeneDefOf.Hemogenic)) &&
               (mode.allowInClassicIdeoMode || !Find.IdeoManager.classicMode) &&
               (!ModsConfig.AnomalyActive ||
                (!mode.hideIfNotStudiableAsPrisoner || IsStudiable(pawn)) &&
                (!mode.hideIfGrayFleshNotAppeared || Find.Anomaly.hasSeenGrayFlesh));
    }
    
    private static bool IsStudiable(Pawn pawn)
    {
        if (!ModsConfig.AnomalyActive)
            return false;

        CompStudiable comp;
        return pawn.TryGetComp<CompStudiable>(out comp) &&
               comp.EverStudiable() &&
               pawn.kindDef != null &&
               pawn.kindDef.studiableAsPrisoner &&
               !pawn.everLostEgo;
    }
    
    // 互动模式切换
    public static void InteractionModeChanged(PrisonerInteractionModeDef newMode, Pawn pawn)
    {
        if (newMode == PrisonerInteractionModeDefOf.Enslave && pawn.MapHeld != null &&
            !ColonyHasAnyWardenCapableOfEnslavement(pawn.MapHeld))
            Messages.Message("MessageNoWardenCapableOfEnslavement".Translate(), pawn,
                MessageTypeDefOf.CautionInput);

        if (newMode == PrisonerInteractionModeDefOf.Convert && pawn.guest.ideoForConversion == null)
            pawn.guest.ideoForConversion = Faction.OfPlayer.ideos?.PrimaryIdeo;

        if (newMode == PrisonerInteractionModeDefOf.Execution && pawn.MapHeld != null &&
            !ColonyHasAnyWardenCapableOfViolence(pawn.MapHeld))
            Messages.Message("MessageCantDoExecutionBecauseNoWardenCapableOfViolence".Translate(), pawn,
                MessageTypeDefOf.CautionInput);
    }
    
    private static bool ColonyHasAnyWardenCapableOfEnslavement(Map map)
    {
        foreach (var p in map.mapPawns.FreeColonistsSpawned)
            if (p.workSettings.WorkIsActive(WorkTypeDefOf.Warden) &&
                new HistoryEvent(HistoryEventDefOf.EnslavedPrisoner, p.Named(HistoryEventArgsNames.Doer))
                    .DoerWillingToDo())
                return true;
        return false;
    }

    private static bool ColonyHasAnyWardenCapableOfViolence(Map map)
    {
        foreach (var p in map.mapPawns.FreeColonistsSpawned)
            if (p.workSettings.WorkIsActive(WorkTypeDefOf.Warden) && !p.WorkTagIsDisabled(WorkTags.Violent))
                return true;
        return false;
    }
    
}