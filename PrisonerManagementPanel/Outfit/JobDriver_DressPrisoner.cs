using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace PrisonerManagementPanel.Outfit;

// 狱卒从库存取一件合规衣物穿到囚犯身上；冲突须在生成 Job 前已清除，一次只穿一件。
public class JobDriver_DressPrisoner : JobDriver
{
    private int duration;

    private const TargetIndex PrisonerInd = TargetIndex.A;
    private const TargetIndex ApparelInd = TargetIndex.B;

    private Pawn Prisoner => job.GetTarget(PrisonerInd).Pawn;
    private Apparel Apparel => (Apparel)job.GetTarget(ApparelInd).Thing;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref duration, "duration", 0);
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (Prisoner == null || Apparel == null || !Prisoner.Spawned || !Apparel.Spawned)
        {
            return false;
        }

        if (!pawn.Reserve(Prisoner, job, 1, -1, null, errorOnFailed))
        {
            return false;
        }

        return pawn.Reserve(Apparel, job, 1, -1, null, errorOnFailed);
    }

    public override void Notify_Starting()
    {
        base.Notify_Starting();
        if (Apparel != null)
        {
            duration = (int)(Apparel.GetStatValue(StatDefOf.EquipDelay) * 60f);
        }
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(PrisonerInd);
        this.FailOn(() => Prisoner == null || !Prisoner.Spawned || Prisoner.Dead);
        this.FailOn(() => pawn.carryTracker.CarriedThing == null && Apparel == null);

        yield return Toils_Goto.GotoThing(ApparelInd, PathEndMode.ClosestTouch)
            .FailOnDespawnedNullOrForbidden(ApparelInd);

        yield return Toils_Haul.StartCarryThing(ApparelInd)
            .FailOn(() => !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation));

        yield return Toils_Goto.GotoThing(PrisonerInd, PathEndMode.Touch)
            .FailOnDespawnedNullOrForbidden(PrisonerInd);

        yield return Toils_General.Wait(duration)
            .PlaySustainerOrSound(Apparel.def.apparel.soundWear)
            .WithProgressBarToilDelay(ApparelInd);

        yield return Toils_General.Do(PutApparelOnPrisoner);
    }

    private void PutApparelOnPrisoner()
    {
        Apparel item = pawn.carryTracker.CarriedThing as Apparel;
        Pawn prisoner = Prisoner;
        if (item == null || prisoner?.apparel == null)
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        ApparelPolicy policy = prisoner.outfits?.CurrentApparelPolicy;
        if (policy == null || !policy.filter.Allows(item))
        {
            ReturnCandidateToStorage(item);
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        List<Apparel> conflicts = Pawn_OutfitChecker.GetConflictingWorn(prisoner, item);
        if (conflicts.Count > 0)
        {
            ReturnCandidateToStorage(item);
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        if (!pawn.carryTracker.innerContainer.Remove(item))
        {
            ReturnCandidateToStorage(item);
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        prisoner.apparel.Wear(item, dropReplacedApparel: false);
        if (!prisoner.apparel.WornApparel.Contains(item))
        {
            ReturnCandidateToStorage(item);
            EndJobWith(JobCondition.Incompletable);
        }
    }

    private void ReturnCandidateToStorage(Apparel item)
    {
        if (item == null)
        {
            return;
        }

        if (pawn.carryTracker.CarriedThing == item)
        {
            IntVec3 cell = pawn.PositionHeld;
            if (StoreUtility.TryFindBestBetterStoreCellFor(item, pawn, pawn.MapHeld, StoragePriority.Unstored, Faction.OfPlayer, out IntVec3 found))
            {
                cell = found;
            }

            pawn.carryTracker.TryDropCarriedThing(cell.IsValid ? cell : pawn.PositionHeld, ThingPlaceMode.Direct, out var _);
        }
    }
}
