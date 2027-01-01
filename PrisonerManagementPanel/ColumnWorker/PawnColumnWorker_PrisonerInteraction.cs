using System.Collections.Generic;
using System.Linq;
using PrisonerManagementPanel.GeneExtraction;
using PrisonerManagementPanel.PrisonerInteraction;
using PrisonerManagementPanel.Utils;
using Verse;
using UnityEngine;
using RimWorld;
using Verse.Sound;

namespace PrisonerManagementPanel.ColumnWorker
{
    // 囚犯互动
    public class PawnColumnWorker_PrisonerInteraction : PawnColumnWorker
    {
        public override int GetMinWidth(PawnTable table) 
        {
            return Mathf.Max(base.GetMinWidth(table), PawnColumnWorkerUtils.CalculateMinWidth("PrisonerInteraction_DefaultSettings"));
        }

        public override void DoHeader(Rect rect, PawnTable table)
        {
            base.DoHeader(rect, table);
            MouseoverSounds.DoRegion(rect);

            if (Widgets.ButtonText(
                new Rect(rect.x, rect.y + (rect.height - 65f), Mathf.Min(rect.width, 360f), 32f),
                "PrisonerInteraction_DefaultSettings".Translate()))
            {
                Find.WindowStack.Add(new Dialog_ManagePrisonerInteraction());
            }
        }

        public override int GetMinHeaderHeight(PawnTable table)
        {
            return Mathf.Max(base.GetMinHeaderHeight(table), 65);
        }
        
        public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
        {
            if (pawn.guest == null) return;

            // 获取当前互动模式
            PrisonerInteractionModeDef currentMode = pawn.guest.ExclusiveInteractionMode;

            // 获取所有可用的排他性互动模式
            List<PrisonerInteractionModeDef> modes = DefDatabase<PrisonerInteractionModeDef>.AllDefsListForReading
                .Where(d => !d.isNonExclusiveInteraction && PrisonerInteractionUtils.CanUse(pawn, d))
                .OrderBy(d => d.listOrder)
                .ToList();

            // 如果没有可选项则不绘制
            if (modes.Count == 0) return;

            string label = currentMode?.LabelCap ?? "None".Translate();

            Rect contractedRect = rect.ContractedBy(0.0f, 2f);
            Widgets.Dropdown<Pawn, PrisonerInteractionModeDef>(
                contractedRect,
                pawn,
                GetCurrentMode,
                p => GenerateMenu(p, modes),
                label,
                dragLabel: label,
                paintable: true
            );
        }

        public override int Compare(Pawn a, Pawn b)
        {
            int orderA = a?.guest?.ExclusiveInteractionMode?.listOrder ?? int.MaxValue;
            int orderB = b?.guest?.ExclusiveInteractionMode?.listOrder ?? int.MaxValue;
            return orderA.CompareTo(orderB);
        }

        private PrisonerInteractionModeDef GetCurrentMode(Pawn pawn)
        {
            return pawn.guest.ExclusiveInteractionMode;
        }

        private IEnumerable<Widgets.DropdownMenuElement<PrisonerInteractionModeDef>> GenerateMenu(Pawn pawn,
            List<PrisonerInteractionModeDef> modes)
        {
            foreach (PrisonerInteractionModeDef mode in modes)
            {
                yield return new Widgets.DropdownMenuElement<PrisonerInteractionModeDef>()
                {
                    option = new FloatMenuOption(mode.LabelCap, () =>
                    {
                        pawn.guest.SetExclusiveInteraction(mode);
                        PrisonerInteractionUtils.InteractionModeChanged(mode, pawn);
                    }),
                    payload = mode
                };
            }
        }
    }
}