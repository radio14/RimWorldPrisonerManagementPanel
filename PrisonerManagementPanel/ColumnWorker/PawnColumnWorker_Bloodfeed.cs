using PrisonerManagementPanel.Utils;
using Verse;
using RimWorld;
using UnityEngine;
using Verse.Sound;

namespace PrisonerManagementPanel.ColumnWorker
{
    // 汲血
    public class PawnColumnWorker_Bloodfeed : PawnColumnWorker_Checkbox
    {
        public override int GetMinWidth(PawnTable table)
        {
            return Mathf.Max(base.GetMinWidth(table), PawnColumnWorkerUtils.CalculateMinWidthForText(def.LabelCap, 30));
        }

        public override int GetMinHeaderHeight(PawnTable table)
        {
            return Mathf.Max(base.GetMinHeaderHeight(table), 65);
        }
        
        public override void DoHeader(Rect rect, PawnTable table)
        {
            base.DoHeader(rect, table);
            MouseoverSounds.DoRegion(rect);
            
            // 计算居中位置，与其它标题按钮对齐
            float checkboxSize = 24f;
            Rect toggleRect = new Rect(
                rect.x + (rect.width - checkboxSize) / 2f,
                rect.y + (rect.height - 65f) + (32f - checkboxSize) / 2f, // 与其它按钮垂直对齐
                checkboxSize,
                checkboxSize
            );
            
            bool defaultValue = PrisonerManagementPanelMod.Settings.defaultBloodfeed;
            Widgets.Checkbox(toggleRect.x, toggleRect.y, ref defaultValue, checkboxSize);
            
            if (defaultValue != PrisonerManagementPanelMod.Settings.defaultBloodfeed)
            {
                PrisonerManagementPanelMod.Settings.defaultBloodfeed = defaultValue;
                PrisonerManagementPanelMod.Settings.Write();
            }
            
            TooltipHandler.TipRegion(toggleRect, "BloodfeedDefaultSettingTooltip".Translate());
        }
        
        // 是否显示复选框
        protected override bool HasCheckbox(Pawn pawn)
        {
            return pawn.IsPrisoner && ModsConfig.BiotechActive;
        }

        // 获取当前状态
        protected override bool GetValue(Pawn pawn)
        {
            return HasInteractionWithHemogenFarm(pawn);
        }

        // 点击复选框时调用
        protected override void SetValue(Pawn pawn, bool value, PawnTable table)
        {
            SetAllowBloodfeed(pawn, value);
        }

        // 查询当前是否已经设置了提取任务
        public static bool HasInteractionWithHemogenFarm(Pawn pawn)
        {
            if (!ModsConfig.BiotechActive || pawn.BillStack == null)
                return false;
            return pawn.IsPrisoner &&
                   pawn.guest.HasInteractionWith(mode => mode == PrisonerInteractionModeDefOf.Bloodfeed);
        }


        // 设置是否允许提取
        public static void SetAllowBloodfeed(Pawn pawn, bool enabled)
        {
            if (!ModsConfig.BiotechActive || !pawn.IsPrisoner)
                return;
            pawn.guest.ToggleNonExclusiveInteraction(PrisonerInteractionModeDefOf.Bloodfeed, enabled);
        }
    }
}