using PrisonerManagementPanel.Utils;
using Verse;
using UnityEngine;
using RimWorld;

namespace PrisonerManagementPanel.ColumnWorker
{
    // 在押时长
    public class PawnColumnWorker_DaysImprisoned : PawnColumnWorker_Text
    {
        protected override TextAnchor Anchor => TextAnchor.MiddleCenter;

        public override int GetMinWidth(PawnTable table)
        {
            return Mathf.Max(base.GetMinWidth(table), PawnColumnWorkerUtils.CalculateMinWidth("DaysImprisoned"));
        }

        protected override string GetTextFor(Pawn pawn)
        {
            if (pawn == null || !pawn.IsPrisoner)
            {
                return "";
            }

            return GetTimeAsPrisonerTicks(pawn).ToStringTicksToPeriod();
        }

        public override int Compare(Pawn a, Pawn b)
        {
            return GetSortValue(a).CompareTo(GetSortValue(b));
        }

        private static int GetSortValue(Pawn pawn)
        {
            return pawn == null || !pawn.IsPrisoner ? int.MaxValue : GetTimeAsPrisonerTicks(pawn);
        }

        private static int GetTimeAsPrisonerTicks(Pawn pawn)
        {
            return pawn.records?.GetAsInt(RecordDefOf.TimeAsPrisoner) ?? 0;
        }
    }
}
