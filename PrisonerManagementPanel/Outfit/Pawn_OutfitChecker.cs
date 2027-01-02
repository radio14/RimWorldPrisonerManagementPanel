using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;
using Verse.AI;

namespace PrisonerManagementPanel.Outfit;

// 脱衣与穿衣判定：合规检查、狱卒携带能力、目标库存格和库存候选。
public static class Pawn_OutfitChecker
{
    // 原版 neededWarmth 为 private static，ApparelScoreRaw 内部读取；缓存 FieldInfo，取不到时跳过写入。
    private static readonly FieldInfo NeededWarmthField =
        typeof(JobGiver_OptimizeApparel).GetField("neededWarmth", BindingFlags.NonPublic | BindingFlags.Static);

    public static List<Apparel> GetNonConformingWorn(Pawn pawn)
    {
        var result = new List<Apparel>();
        if (pawn?.outfits?.CurrentApparelPolicy == null || pawn.apparel == null)
        {
            return result;
        }

        ApparelPolicy policy = pawn.outfits.CurrentApparelPolicy;
        foreach (Apparel item in pawn.apparel.WornApparel)
        {
            if (item == null || pawn.apparel.IsLocked(item))
            {
                continue;
            }

            if (!policy.filter.Allows(item))
            {
                result.Add(item);
            }
        }

        return result;
    }

    public static bool CanWardenCarry(Pawn warden, Apparel apparel)
    {
        if (warden == null || apparel == null || warden.carryTracker == null)
        {
            return false;
        }

        if (warden.carryTracker.CarriedThing != null)
        {
            return false;
        }

        if (!warden.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
        {
            return false;
        }

        if (warden.carryTracker.MaxStackSpaceEver(apparel.def) < 1)
        {
            return false;
        }

        return warden.carryTracker.AvailableStackSpace(apparel.def) >= apparel.stackCount;
    }

    public static bool FindStoreCellForRemoved(Pawn warden, Apparel apparel, Pawn prisoner, out IntVec3 cell)
    {
        cell = IntVec3.Invalid;
        if (warden?.MapHeld == null || apparel == null || prisoner == null)
        {
            return false;
        }

        // 先按原版库存优先级找格，再排除囚犯所在房间，避免脱下后立刻被囚犯穿回。
        if (!StoreUtility.TryFindBestBetterStoreCellFor(apparel, warden, warden.MapHeld, StoragePriority.Unstored, Faction.OfPlayer, out IntVec3 best))
        {
            return false;
        }

        Room prisonerRoom = prisoner.GetRoom();
        Room bestRoom = best.GetRoom(warden.MapHeld);
        if (prisonerRoom != null && bestRoom == prisonerRoom)
        {
            return false;
        }

        cell = best;
        return true;
    }

    public static bool HasLooseApparelInPrisonRoom(Pawn prisoner)
    {
        if (prisoner?.Spawned != true || prisoner.MapHeld == null)
        {
            return false;
        }

        Room room = prisoner.GetRoom();
        if (room == null || room.PsychologicallyOutdoors)
        {
            return false;
        }

        foreach (IntVec3 cell in room.Cells)
        {
            List<Thing> things = cell.GetThingList(prisoner.MapHeld);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Apparel apparel && apparel.Spawned && !apparel.IsInAnyStorage())
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static List<Apparel> GetConflictingWorn(Pawn pawn, Apparel candidate)
    {
        var result = new List<Apparel>();
        if (pawn?.apparel == null || candidate == null)
        {
            return result;
        }

        foreach (Apparel worn in pawn.apparel.WornApparel)
        {
            if (worn != null && !ApparelUtility.CanWearTogether(candidate.def, worn.def, pawn.RaceProps.body))
            {
                result.Add(worn);
            }
        }

        return result;
    }

    // 按原版顺序评分：先写保暖需求，再算已穿裸分，最后逐个库存候选打分。
    public static Apparel FindBestCandidate(Pawn prisoner, ApparelPolicy policy, Pawn warden)
    {
        if (prisoner?.Spawned != true || prisoner.MapHeld == null || policy == null || warden == null)
        {
            return null;
        }

        var tmpApparelList = new List<Thing>();
        prisoner.MapHeld.listerThings.GetAllThings(tmpApparelList, ThingRequestGroup.Apparel, null, lookInHaulSources: true);
        foreach (IHaulSource haulSource in prisoner.MapHeld.haulDestinationManager.AllHaulSourcesListForReading)
        {
            foreach (Thing held in (IEnumerable<Thing>)haulSource.GetDirectlyHeldThings())
            {
                if (held is Apparel)
                {
                    tmpApparelList.Add(held);
                }
            }
        }

        if (tmpApparelList.Count == 0)
        {
            return null;
        }

        NeededWarmth neededWarmth = PawnApparelGenerator.CalculateNeededWarmth(prisoner, prisoner.Map.TileInfo.tile, GenLocalDate.Twelfth(prisoner));
        NeededWarmthField?.SetValue(null, neededWarmth);
        var wornScores = new List<float>(prisoner.apparel.WornApparel.Count);
        foreach (Apparel worn in prisoner.apparel.WornApparel)
        {
            wornScores.Add(JobGiver_OptimizeApparel.ApparelScoreRaw(prisoner, worn));
        }

        Apparel best = null;
        float bestScore = 0f;
        foreach (Thing thing in tmpApparelList)
        {
            if (thing is not Apparel apparel)
            {
                continue;
            }

            if (!policy.filter.Allows(apparel) || !apparel.IsInAnyStorage() || apparel.IsForbidden(warden) || apparel.IsBurning()
                || (apparel.def.apparel.gender != 0 && apparel.def.apparel.gender != prisoner.gender))
            {
                continue;
            }

            if (!ApparelUtility.HasPartsToWear(prisoner, apparel.def))
            {
                continue;
            }

            if (CompBiocodable.IsBiocoded(apparel) && !CompBiocodable.IsBiocodedFor(apparel, prisoner))
            {
                continue;
            }

            if (!apparel.def.apparel.developmentalStageFilter.Has(prisoner.DevelopmentalStage))
            {
                continue;
            }

            if (!CanWardenCarry(warden, apparel))
            {
                continue;
            }

            float score = JobGiver_OptimizeApparel.ApparelScoreGain(prisoner, apparel, wornScores);
            if (score < 0.05f || score <= bestScore)
            {
                continue;
            }

            LocalTargetInfo target = apparel;
            if (apparel.ParentHolder is IApparelSource apparelSource && apparelSource is Thing sourceThing)
            {
                if (!apparelSource.ApparelSourceEnabled)
                {
                    continue;
                }

                target = sourceThing;
            }

            if (!warden.CanReserveAndReach(target, PathEndMode.OnCell, warden.NormalMaxDanger()))
            {
                continue;
            }

            best = apparel;
            bestScore = score;
        }

        return best;
    }
}
