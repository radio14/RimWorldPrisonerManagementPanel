using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Patch;

[HarmonyPatch(typeof(PawnTable), nameof(PawnTable.Columns), MethodType.Getter)]
public static class PawnTable_Columns_Patch
{
    static void Postfix(PawnTable __instance, List<PawnColumnDef> __result)
    {
        if (__instance is not PawnTable_Prisoners || __result == null)
        {
            return;
        }

        PrisonerManagementPanelSettings settings = PrisonerManagementPanelMod.Settings;
        if (settings == null)
        {
            return;
        }

        settings.EnsureColumnsInitialized();

        List<PawnColumnDef> manageable = PrisonerManagementPanelSettings.GetManageableColumnDefs();
        if (manageable.Count == 0)
        {
            return;
        }

        var manageableNames = new HashSet<string>(manageable.Select(d => d.defName));

        var orderIndex = new Dictionary<string, int>();
        for (int i = 0; i < settings.prisonerColumnOrder.Count; i++)
        {
            orderIndex[settings.prisonerColumnOrder[i]] = i;
        }

        // 可见可管理列按配置顺序排列
        List<PawnColumnDef> visibleManageable = __result
            .Where(c => manageableNames.Contains(c.defName) && settings.IsColumnVisible(c.defName))
            .GroupBy(c => c.defName)
            .Select(g => g.First())
            .OrderBy(c => orderIndex.TryGetValue(c.defName, out int index) ? index : int.MaxValue)
            .ToList();

        EnsureGapFlags(manageable);
        PawnColumnDef gapDef = DefDatabase<PawnColumnDef>.GetNamedSilentFail("GapTiny");

        var output = new List<PawnColumnDef>();
        bool previousIsGapColumn = false;
        bool hasPrevious = false;
        foreach (PawnColumnDef columnDef in visibleManageable)
        {
            // 带标记的列前后插入间隔
            bool isGapColumn = IsGapColumn(columnDef.defName);
            if (gapDef != null && hasPrevious && (isGapColumn || previousIsGapColumn))
            {
                output.Add(gapDef);
            }

            output.Add(columnDef);
            previousIsGapColumn = isGapColumn;
            hasPrevious = true;
        }

        // 非管理列保持原相对顺序跟在末尾
        var outputNames = new HashSet<string>(output.Select(c => c.defName));
        foreach (PawnColumnDef columnDef in __result)
        {
            if (!manageableNames.Contains(columnDef.defName)
                && !(columnDef.Worker is PawnColumnWorker_Gap)
                && outputNames.Add(columnDef.defName))
            {
                output.Add(columnDef);
            }
        }

        __result.Clear();
        __result.AddRange(output);
    }

    private static Dictionary<string, bool> _gapColumnsByDefName;

    private static void EnsureGapFlags(List<PawnColumnDef> manageable)
    {
        if (_gapColumnsByDefName != null)
        {
            return;
        }

        _gapColumnsByDefName = new Dictionary<string, bool>();
        foreach (PawnColumnDef columnDef in manageable)
        {
            _gapColumnsByDefName[columnDef.defName] =
                columnDef.GetModExtension<ColumnGroupDefModExtension>()?.gapAround == true;
        }
    }

    private static bool IsGapColumn(string defName)
    {
        return _gapColumnsByDefName != null
            && _gapColumnsByDefName.TryGetValue(defName, out bool isGapColumn)
            && isGapColumn;
    }
}
