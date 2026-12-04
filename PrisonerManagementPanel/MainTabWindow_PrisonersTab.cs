using System;
using System.Collections.Generic;
using System.Linq;
using Verse;
using UnityEngine;
using RimWorld;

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

        public override void DoWindowContents(Rect inRect)
        {
            base.DoWindowContents(inRect);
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