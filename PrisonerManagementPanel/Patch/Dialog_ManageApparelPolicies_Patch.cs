using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerManagementPanel.Patch;

// 齿轮提示在原版 Dialog_ManagePolicies 中写死为 DefaultPolicyTip，子类无法通过普通重写改变。
// 这里只在囚犯子类窗口处于栈顶时替换该提示键；原版弹窗的殖民者提示不受影响。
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
