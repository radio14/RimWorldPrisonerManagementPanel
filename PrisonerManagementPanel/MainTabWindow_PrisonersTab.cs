using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using UnityEngine;
using RimWorld;
using PrisonerManagementPanel.Patch;

namespace PrisonerManagementPanel
{
    public class MainTabWindow_PrisonersTab : MainTabWindow_PawnTable
    {
        protected override PawnTableDef PawnTableDef
        {
            get { return DefDatabase<PawnTableDef>.GetNamed("Prisoners"); }
        }

        protected override IEnumerable<Pawn> Pawns
        {
            get => GetAllPrisoners();
        }

        protected override float ExtraTopSpace => 28f;

        public override void DoWindowContents(Rect inRect)
        {
            PrisonerColumnDragState.ProcessEvents(this);
            if (Widgets.ButtonText(new Rect(inRect.x, inRect.y, 130f, 24f), "PrisonerColumns_Add".Translate()))
            {
                OpenAddColumnMenu();
            }

            base.DoWindowContents(inRect);
            PrisonerColumnDragState.DrawFeedback();
        }

        private void OpenAddColumnMenu()
        {
            PrisonerManagementPanelSettings settings = PrisonerManagementPanelMod.Settings;
            if (settings == null)
            {
                return;
            }

            settings.EnsureColumnsInitialized();

            var options = new List<FloatMenuOption>();
            List<PawnColumnDef> hiddenColumns = PrisonerManagementPanelSettings.GetManageableColumnDefs()
                .Where(d => !settings.IsColumnVisible(d.defName))
                .OrderBy(d => settings.prisonerColumnOrder.IndexOf(d.defName))
                .ToList();
            foreach (PawnColumnDef columnDef in hiddenColumns)
            {
                string defName = columnDef.defName;
                options.Add(new FloatMenuOption(GetColumnMenuLabel(columnDef), () =>
                {
                    settings.MoveColumnToEnd(defName);
                    settings.SetColumnVisible(defName, true);
                    Notify_PawnsChanged();
                }));
            }

            options.Add(new FloatMenuOption("PrisonerColumns_ResetLayout".Translate(), () =>
            {
                settings.ResetColumnLayout();
                Notify_PawnsChanged();
            }));

            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static string GetColumnMenuLabel(PawnColumnDef def)
        {
            if (!def.LabelCap.NullOrEmpty())
            {
                return def.LabelCap;
            }

            if (!def.headerTip.NullOrEmpty())
            {
                return def.headerTip;
            }

            if (def.defName == "Gender")
            {
                return "PrisonerColumns_Gender".Translate();
            }

            if (def.defName == PrisonerManagementPanelSettings.PregnantColumnDefName)
            {
                return "PrisonerColumns_Pregnant".Translate();
            }

            return def.defName;
        }

        private List<Pawn> GetAllPrisoners()
        {
            Map currentMap = Find.CurrentMap;
            if (currentMap == null)
            {
                return new List<Pawn>();
            }

            // 排除 Anomaly 异常实体，避免它们混入囚犯面板：
            // - IsShambler：蹒跚怪（Hediff_Shambler），被玩家捕获后 Faction 变为玩家派系，
            //   此时 IsEntity 会因 Faction 条件返回 false，所以必须单独判断；
            // - IsEntity：收容平台上的其他异常实体（仍属于实体阵营）。
            return currentMap.mapPawns.PrisonersOfColony
                .Where(pawn => !pawn.IsShambler && !pawn.IsEntity)
                .ToList();
        }

        public override void PostOpen()
        {
            base.PostOpen();
            // 打开面板时，给已经在牢里的囚犯补上着装记录；新抓到的囚犯在成为囚犯时处理。
            if (Outfit.OutfitTrackerUtils.OutfitManagementEnabled)
            {
                foreach (Pawn pawn in GetAllPrisoners())
                {
                    Outfit.OutfitTrackerUtils.EnsureOutfitTracker(pawn);
                }
            }
        }
    }

    public class PawnTable_Prisoners(
        PawnTableDef def,
        Func<IEnumerable<Pawn>> pawnsGetter,
        int uiWidth,
        int uiHeight) : PawnTable(def, pawnsGetter, uiWidth, uiHeight)
    {
    }
}