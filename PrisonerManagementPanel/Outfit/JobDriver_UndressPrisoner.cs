using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace PrisonerManagementPanel.Outfit;

// 狱卒脱下囚犯的一件不合规衣物：转入携带后送到牢房外库存；一次 Job 只处理一件。
public class JobDriver_UndressPrisoner : JobDriver
{
    private int duration;

    private const TargetIndex PrisonerInd = TargetIndex.A;
    private const TargetIndex ApparelInd = TargetIndex.B;
    private const TargetIndex StoreCellInd = TargetIndex.C;

    private Pawn Prisoner => job.GetTarget(PrisonerInd).Pawn;
    private Apparel Apparel => (Apparel)job.GetTarget(ApparelInd).Thing;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref duration, "duration", 0);
    }

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (Prisoner == null || Apparel == null || !Prisoner.Spawned || Prisoner.apparel == null || !Prisoner.apparel.WornApparel.Contains(Apparel))
        {
            return false;
        }

        return pawn.Reserve(Prisoner, job, 1, -1, null, errorOnFailed);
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

        yield return Toils_Goto.GotoThing(PrisonerInd, PathEndMode.Touch)
            .FailOnDespawnedNullOrForbidden(PrisonerInd)
            .FailOn(() => Apparel == null || Prisoner?.apparel == null || !Prisoner.apparel.WornApparel.Contains(Apparel));

        yield return Toils_General.Wait(duration)
            .PlaySustainerOrSound(Apparel.def.apparel.soundRemove)
            .WithProgressBarToilDelay(ApparelInd)
            .FailOn(() => Apparel == null || Prisoner?.apparel == null || !Prisoner.apparel.WornApparel.Contains(Apparel));

        yield return Toils_General.Do(TransferApparelToCarry);

        Toil carryToCell = Toils_Haul.CarryHauledThingToCell(StoreCellInd);
        yield return carryToCell;
        yield return Toils_Haul.PlaceHauledThingInCell(StoreCellInd, carryToCell, storageMode: true);
    }

    private void TransferApparelToCarry()
    {
        Apparel item = Apparel;
        Pawn prisoner = Prisoner;
        if (item == null || prisoner?.apparel == null || !prisoner.apparel.WornApparel.Contains(item))
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        if (prisoner.apparel.IsLocked(item))
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        ApparelPolicy policy = prisoner.outfits?.CurrentApparelPolicy;
        if (policy == null || policy.filter.Allows(item))
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        if (!Pawn_OutfitChecker.CanWardenCarry(pawn, item))
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        if (!Pawn_OutfitChecker.FindStoreCellForRemoved(pawn, item, prisoner, out IntVec3 cell))
        {
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        job.targetC = cell;
        prisoner.apparel.Remove(item);
        // 刚脱下的衣物未生成在地图上，用单参数版本直接写入携带容器。
        if (!pawn.carryTracker.TryStartCarry(item))
        {
            prisoner.apparel.Wear(item, dropReplacedApparel: false);
            EndJobWith(JobCondition.Incompletable);
            return;
        }

        pawn.Reserve(pawn.carryTracker.CarriedThing, job);
    }
}
