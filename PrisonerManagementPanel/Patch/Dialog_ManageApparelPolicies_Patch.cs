using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerManagementPanel.Patch;

// 齿轮提示在原版 Dialog_ManagePolicies 中写死为 DefaultPolicyTip，子类无法通过普通重写改变。
// 仅当调用来自着装方案窗口时改用对应提示键，其他方案窗口（如食物/药品）不改。
[HarmonyPatch(typeof(TooltipHandler), nameof(TooltipHandler.TipRegionByKey), new[] { typeof(Rect), typeof(string) })]
public static class TooltipHandler_TipRegionByKey_Patch
{
    static void Prefix(ref string key)
    {
        if (key != "DefaultPolicyTip")
        {
            return;
        }

        for (int i = Find.WindowStack.Count - 1; i >= 0; i--)
        {
            Window window = Find.WindowStack[i];
            if (window is PrisonerManagementPanel.Outfit.Dialog_ManageApparelPolicies_Prisoner)
            {
                key = "PrisonerOutfitDefaultPolicyTip";
                return;
            }

            if (window.GetType() == typeof(Dialog_ManageApparelPolicies))
            {
                key = "PrisonerOutfitDefaultPolicyTipColonists";
                return;
            }

            if (typeof(Dialog_ManagePolicies<>).IsAssignableFrom(window.GetType()))
            {
                return;
            }
        }
    }
}
