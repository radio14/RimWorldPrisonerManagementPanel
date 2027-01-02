using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace PrisonerManagementPanel.Outfit;

// 先脱不合规件，无冲突时再生成穿衣 Job。
// 牢房内有散落衣物时延后复查；候选与已穿衣冲突时不替换合规旧件，也不生成 Job。
public class WorkGiver_DressPrisoner : WorkGiver_Warden
{
    private Pawn cachePawn;
    private Pawn cachePrisoner;
    private bool cacheForced;
    private int cacheTick = -1;
    private Job cacheJob;

    public override Danger MaxPathDanger(Pawn pawn)
    {
        return Danger.Deadly;
    }

    public override bool ShouldSkip(Pawn pawn, bool forced = false)
    {
        return !OutfitTrackerUtils.OutfitManagementEnabled
            || pawn?.Map == null
            || pawn.Map.mapPawns.PrisonersOfColonySpawnedCount == 0;
    }

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not Pawn prisoner)
        {
            return false;
        }

        Job job = PlanJob(pawn, prisoner, forced);
        cachePawn = pawn;
        cachePrisoner = prisoner;
        cacheForced = forced;
        cacheTick = Find.TickManager.TicksGame;
        cacheJob = job;
        return job != null;
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not Pawn prisoner)
        {
            return null;
        }

        if (cachePawn == pawn && cachePrisoner == prisoner && cacheForced == forced && cacheTick == Find.TickManager.TicksGame)
        {
            Job job = cacheJob;
            cacheJob = null;
            return job;
        }

        return PlanJob(pawn, prisoner, forced);
    }

    private Job PlanJob(Pawn pawn, Pawn prisoner, bool forced)
    {
        if (!OutfitTrackerUtils.OutfitManagementEnabled || prisoner.IsQuestLodger())
        {
            return null;
        }

        OutfitTrackerUtils.EnsureOutfitTracker(prisoner);
        if (prisoner.outfits?.CurrentApparelPolicy == null)
        {
            return null;
        }

        if (!ShouldTakeCareOfPrisoner(pawn, prisoner, forced))
        {
            return null;
        }

        if (prisoner.MapHeld.designationManager.DesignationOn(prisoner, DesignationDefOf.Strip) != null)
        {
            return null;
        }

        if (!forced && Find.TickManager.TicksGame < prisoner.mindState.nextApparelOptimizeTick)
        {
            return null;
        }

        Apparel undressTarget = SelectUndressTarget(pawn, prisoner, out IntVec3 storeCell);
        if (undressTarget != null)
        {
            JobDef undressDef = DefDatabase<JobDef>.GetNamedSilentFail("PMPUndressPrisoner");
            if (undressDef == null)
            {
                return null;
            }

            Job undressJob = JobMaker.MakeJob(undressDef, prisoner, undressTarget);
            undressJob.targetC = storeCell;
            undressJob.count = 1;
            undressJob.haulDroppedApparel = true;
            undressJob.haulMode = HaulMode.ToCellStorage;
            return undressJob;
        }

        if (Pawn_OutfitChecker.HasLooseApparelInPrisonRoom(prisoner))
        {
            // 牢房内散落衣物可能被囚犯兜底穿回，延后片刻再复查。
            prisoner.mindState.nextApparelOptimizeTick = Find.TickManager.TicksGame + Rand.Range(600, 1200);
            return null;
        }

        Apparel candidate = Pawn_OutfitChecker.FindBestCandidate(prisoner, prisoner.outfits.CurrentApparelPolicy, pawn);
        if (candidate == null)
        {
            // 忽略本狱卒的携带/可达限制仍无候选，才写长节流。
            if (Pawn_OutfitChecker.FindBestCandidate(prisoner, prisoner.outfits.CurrentApparelPolicy, pawn, ignoreWardenLimits: true) == null)
            {
                prisoner.mindState.nextApparelOptimizeTick = Find.TickManager.TicksGame + Rand.Range(6000, 9000);
            }

            return null;
        }

        if (Pawn_OutfitChecker.GetConflictingWorn(prisoner, candidate).Count > 0)
        {
            return null;
        }

        JobDef dressDef = DefDatabase<JobDef>.GetNamedSilentFail("PMPDressPrisoner");
        if (dressDef == null)
        {
            return null;
        }

        Job dressJob = JobMaker.MakeJob(dressDef, prisoner, candidate);
        dressJob.count = 1;
        return dressJob;
    }

    private static Apparel SelectUndressTarget(Pawn warden, Pawn prisoner, out IntVec3 storeCell)
    {
        storeCell = IntVec3.Invalid;
        List<Apparel> candidates = Pawn_OutfitChecker.GetNonConformingWorn(prisoner);

        foreach (Apparel item in candidates)
        {
            if (!Pawn_OutfitChecker.CanWardenCarry(warden, item))
            {
                continue;
            }

            if (!Pawn_OutfitChecker.FindStoreCellForRemoved(warden, item, prisoner, out storeCell))
            {
                continue;
            }

            return item;
        }

        return null;
    }
}
