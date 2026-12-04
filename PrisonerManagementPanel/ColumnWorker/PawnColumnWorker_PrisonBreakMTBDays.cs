using System.Text;
using PrisonerManagementPanel.Utils;
using Verse;
using UnityEngine;
using RimWorld;

namespace PrisonerManagementPanel.ColumnWorker
{
    // 囚犯越狱间隔天数列
    public class PawnColumnWorker_PrisonBreakMTBDays : PawnColumnWorker_Text
    {
        protected override TextAnchor Anchor => TextAnchor.MiddleCenter;

        public override int GetMinWidth(PawnTable table) 
        {
            return Mathf.Max(base.GetMinWidth(table), PawnColumnWorkerUtils.CalculateMinWidth("PrisonBreakMTBDays"));
        }

        protected override string GetTextFor(Pawn pawn)
        {
            if (pawn == null || !pawn.IsPrisoner)
            {
                return "";
            }

            return GetPrisonBreakMTBDays(pawn);
        }

        // 按数值排序，而不是按显示文本的字符串排序
        public override int Compare(Pawn a, Pawn b)
        {
            return GetSortValue(a).CompareTo(GetSortValue(b));
        }

        private static float GetSortValue(Pawn pawn)
        {
            if (pawn == null || !pawn.IsPrisoner)
            {
                return float.MaxValue;
            }

            // 正在越狱的排最前
            if (PrisonBreakUtility.IsPrisonBreaking(pawn))
            {
                return -1f;
            }

            StringBuilder sb = new StringBuilder();
            float days = PrisonBreakUtility.InitiatePrisonBreakMtbDays(pawn, sb, true);

            // 负数表示永不越狱，排最后
            return days < 0f ? float.MaxValue : days;
        }

        // 获取囚犯越狱间隔天数
        private string GetPrisonBreakMTBDays(Pawn pawn)
        {
            StringBuilder sb = new StringBuilder();
            int num1 = (int)PrisonBreakUtility.InitiatePrisonBreakMtbDays(pawn, sb, true);
            string label1;
            if (PrisonBreakUtility.IsPrisonBreaking(pawn))
            {
                label1 = (string)("CurrentlyPrisonBreaking".Translate());
            }
            else if (num1 < 0)
            {
                label1 = (string)("Never".Translate());
                Gene gene;
                if (PrisonBreakUtility.GenePreventsPrisonBreaking(pawn, out gene))
                {
                    sb.AppendLineIfNotEmpty();
                    sb.AppendTagged((TaggedString)"PrisonBreakingDisabledDueToGene".Translate(gene.def.Named("GENE"))
                        .Colorize(ColorLibrary.RedReadable));
                }
            }
            else
            {
                label1 = "PeriodDays".Translate((NamedArgument)num1).ToString().Colorize(ColoredText.DateTimeColor);
            }

            return label1;
        }
    }
}