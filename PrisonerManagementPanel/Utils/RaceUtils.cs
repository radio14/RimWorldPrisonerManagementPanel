using System.Collections.Generic;
using System.Linq;
using Verse;

namespace PrisonerManagementPanel.Utils;

public static class RaceUtils
{
    // 获取游戏中所有可用的种族定义
    // 隐藏的 Human 变体（同 label、同身体，例如 Anomaly 的 CreepJoiner）并入 Human，不单独列出
    public static IEnumerable<ThingDef> GetAllRaces()
    {
        ThingDef human = DefaultRace();
        string humanLabel = human?.label;
        BodyDef humanBody = human?.race?.body;

        return DefDatabase<ThingDef>.AllDefs.Where(def =>
        {
            if (def.race == null || !def.race.Humanlike) return false;
            if (def.category != ThingCategory.Pawn) return false;
            if (def.race.body == null) return false;
            if (def == human) return true;

            if (humanBody != null
                && def.race.body == humanBody
                && !string.IsNullOrEmpty(humanLabel)
                && def.label == humanLabel)
            {
                return false;
            }

            return true;
        });
    }
    
    // 根据Pawn获取其种族定义
    public static ThingDef GetRaceFromPawn(Pawn pawn)
    {
        return pawn?.def;
    }
    
    // 获取人类种族
    public static ThingDef DefaultRace()
    {
        // return ThingDefOf.Human;
        return DefDatabase<ThingDef>.GetNamedSilentFail("Human");
    }
    
    // 比较两个种族是否相同
    public static bool IsRaceMatch(ThingDef race1, ThingDef race2)
    {
        return race1 == race2;
    }
}