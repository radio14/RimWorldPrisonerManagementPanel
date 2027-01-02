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

        // 按库存优先级逐组找格并排除囚犯所在房间，避免脱下后立刻被囚犯穿回。
        Map map = warden.MapHeld;
        Room prisonerRoom = prisoner.GetRoom();
        foreach (SlotGroup group in map.haulDestinationManager.AllGroupsListInPriorityOrder)
        {
            if ((int)group.Settings.Priority <= (int)StoragePriority.Unstored)
            {
                break;
            }

            if ((group.parent is Thing thing && thing.Faction != Faction.OfPlayer) || !group.parent.HaulDestinationEnabled)
            {
                continue;
            }

            if (!StoreUtility.TryFindBestBetterStoreCellForIn(apparel, warden, map, StoragePriority.Unstored, Faction.OfPlayer, group, out IntVec3 best))
            {
                continue;
            }

            if (prisonerRoom == null || best.GetRoom(map) != prisonerRoom)
            {
                cell = best;
                return true;
            }

            // 该组最佳格在囚犯房间内时，再在本组里找牢房外的可用格。
            if (TryFindOutsideRoomCellInGroup(group, apparel, warden, prisonerRoom, out cell))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindOutsideRoomCellInGroup(SlotGroup group, Apparel apparel, Pawn warden, Room prisonerRoom, out IntVec3 cell)
    {
        cell = IntVec3.Invalid;
        Map map = warden.MapHeld;
        IntVec3 origin = apparel.SpawnedOrAnyParentSpawned ? apparel.PositionHeld : warden.PositionHeld;
        float closestDistSquared = float.MaxValue;
        foreach (IntVec3 c in group.CellsList)
        {
            if (c.GetRoom(map) == prisonerRoom)
            {
                continue;
            }

            float dist = (origin - c).LengthHorizontalSquared;
            if (dist > closestDistSquared)
            {
                continue;
            }

            if (!StoreUtility.IsGoodStoreCell(c, map, apparel, warden, Faction.OfPlayer))
            {
                continue;
            }

            cell = c;
            closestDistSquared = dist;
        }

        return cell.IsValid;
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
    public static Apparel FindBestCandidate(Pawn prisoner, ApparelPolicy policy, Pawn warden, bool ignoreWardenLimits = false)
    {
        if (prisoner?.Spawned != true || prisoner.MapHeld == null || policy == null || warden == null || prisoner.apparel == null)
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
        var seenApparel = new HashSet<Apparel>();
        foreach (Thing thing in tmpApparelList)
        {
            if (thing is not Apparel apparel || !seenApparel.Add(apparel))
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

            if (!ignoreWardenLimits && !CanWardenCarry(warden, apparel))
            {
                continue;
            }

            if (GetConflictingWorn(prisoner, apparel).Count > 0)
            {
                continue;
            }

            float score = JobGiver_OptimizeApparel.ApparelScoreGain(prisoner, apparel, wornScores);
            if (score < 0.05f || score <= bestScore)
            {
                continue;
            }

            LocalTargetInfo target = apparel;
            if (!apparel.Spawned && apparel.ParentHolder is Thing holderThing && holderThing is not Pawn)
            {
                if (apparel.ParentHolder is IApparelSource apparelSource && !apparelSource.ApparelSourceEnabled)
                {
                    continue;
                }

                target = holderThing;
            }

            if (!ignoreWardenLimits && !warden.CanReserveAndReach(target, PathEndMode.OnCell, warden.NormalMaxDanger()))
            {
                continue;
            }

            best = apparel;
            bestScore = score;
        }

        return best;
    }
}
