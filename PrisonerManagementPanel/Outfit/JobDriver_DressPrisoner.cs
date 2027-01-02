using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace PrisonerManagementPanel.Outfit;

// 狱卒从库存取一件合规衣物穿到囚犯身上；冲突须在生成 Job 前已清除，一次只穿一件。
// 衣物在衣物架或其它存储容器里未生成时，先到容器旁取出再携带过去。
public class JobDriver_DressPrisoner : JobDriver
{
    private int duration;

    private const TargetIndex PrisonerInd = TargetIndex.A;
    private const TargetIndex ApparelInd = TargetIndex.B;
    private const TargetIndex HolderInd = TargetIndex.C;

    private Pawn Prisoner => job.GetTarget(PrisonerInd).Pawn;
    private Apparel Apparel => (Apparel)job.GetTarget(ApparelInd).Thing;
    private Thing HolderThing => job.GetTarget(HolderInd).Thing;

    private bool TargetInHolder =>
        Apparel != null && !Apparel.Spawned && Apparel.ParentHolder is Thing holderThing && holderThing is not Pawn;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref duration, "duration", 0);
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (Prisoner == null || Apparel == null || !Prisoner.Spawned)
        {
            return false;
        }

        if (!pawn.Reserve(Prisoner, job, 1, -1, null, errorOnFailed))
        {
            return false;
        }

        if (TargetInHolder)
        {
            return pawn.Reserve((Thing)Apparel.ParentHolder, job, 1, -1, null, errorOnFailed);
        }

        if (!Apparel.Spawned)
        {
            return false;
        }

        return pawn.Reserve(Apparel, job, 1, -1, null, errorOnFailed);
    }

    public override void Notify_Starting()
    {
        base.Notify_Starting();
        if (TargetInHolder)
        {
            job.targetC = (Thing)Apparel.ParentHolder;
        }

        if (Apparel != null)
        {
            duration = (int)(Apparel.GetStatValue(StatDefOf.EquipDelay) * 60f);
        }
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(PrisonerInd);
        this.FailOn(() => Prisoner == null || !Prisoner.Spawned || Prisoner.Dead);
        if (TargetInHolder)
        {
            Thing holder = (Thing)Apparel.ParentHolder;
            PathEndMode holderMode = holder.def.hasInteractionCell ? PathEndMode.InteractionCell : PathEndMode.ClosestTouch;
            yield return Toils_Goto.GotoThing(HolderInd, holderMode)
                .FailOnDespawnedNullOrForbidden(HolderInd)
                .FailOn(() => !TargetInHolder);

            yield return Toils_General.Do(TakeApparelFromHolder);
        }
        else
        {
            yield return Toils_Goto.GotoThing(ApparelInd, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(ApparelInd);

            yield return Toils_Haul.StartCarryThing(ApparelInd)
                .FailOn(() => !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation));
        }

        yield return Toils_Goto.GotoThing(PrisonerInd, PathEndMode.Touch)
            .FailOnDespawnedNullOrForbidden(PrisonerInd);

        yield return Toils_General.Wait(duration)
            .PlaySustainerOrSound(() => Apparel?.def?.apparel?.soundWear)
            .WithProgressBarToilDelay(ApparelInd);

        yield return Toils_General.Do(PutApparelOnPrisoner);
    }

    private void TakeApparelFromHolder()
    {
        Apparel item = Apparel;
        Thing holder = HolderThing;
        if (holder == null && item?.ParentHolder is Thing parentHolder)
        {
            holder = parentHolder;
        }

        if (item == null || holder == null || item.ParentHolder != holder || item.Spawned)
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        if (holder is IApparelSource apparelSource && !apparelSource.ApparelSourceEnabled)
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        if (!Pawn_OutfitChecker.CanWardenCarry(pawn, item))
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        bool removed = holder is IApparelSource source
            ? source.RemoveApparel(item)
            : ((IThingHolder)holder).GetDirectlyHeldThings()?.Remove(item) == true;
        if (!removed)
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        if (pawn.carryTracker.TryStartCarry(item))
        {
            return;
        }

        // 放回原容器，避免衣物失去归属。
        if (holder is Building_OutfitStand stand)
        {
            stand.AddApparel(item);
        }
        else if (((IThingHolder)holder).GetDirectlyHeldThings()?.TryAdd(item) != true)
        {
            GenPlace.TryPlaceThing(item, holder.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near, out _);
        }

        EndJobWith(JobCondition.Incompletable);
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

        // 与原版 Wear 的三项内部检查一致，提前复检避免摘下携带后穿不上而失去归属。
        if (!ApparelUtility.HasPartsToWear(prisoner, item.def)
            || (CompBiocodable.IsBiocoded(item) && !CompBiocodable.IsBiocodedFor(item, prisoner))
            || !item.PawnCanWear(prisoner, ignoreGender: true))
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
            if (!pawn.carryTracker.innerContainer.TryAdd(item))
            {
                GenPlace.TryPlaceThing(item, pawn.PositionHeld, pawn.MapHeld, ThingPlaceMode.Near, out _);
            }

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
            pawn.carryTracker.TryDropCarriedThing(pawn.PositionHeld, ThingPlaceMode.Near, out _);
        }
    }
}
