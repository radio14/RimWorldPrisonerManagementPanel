using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerManagementPanel.Patch;

// 齿轮提示在原版 Dialog_ManagePolicies 中写死为 DefaultPolicyTip，子类无法通过普通重写改变。
// 囚犯方案窗口在栈时改用囚犯默认提示键，否则改用殖民者默认提示键（文案仅适用对象不同）。
[HarmonyPatch(typeof(TooltipHandler), nameof(TooltipHandler.TipRegionByKey), new[] { typeof(Rect), typeof(string) })]
public static class TooltipHandler_TipRegionByKey_Patch
{
    static void Prefix(ref string key)
    {
        if (key != "DefaultPolicyTip")
        {
            return;
        }

        bool prisonerContext = Find.WindowStack.WindowOfType<PrisonerManagementPanel.Outfit.Dialog_ManageApparelPolicies_Prisoner>() != null;
        key = prisonerContext ? "PrisonerOutfitDefaultPolicyTip" : "PrisonerOutfitDefaultPolicyTipColonists";
    }
}
