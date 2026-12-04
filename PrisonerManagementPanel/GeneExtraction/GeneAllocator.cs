using System;
using System.Collections.Generic;
using System.Linq;
using PrisonerManagementPanel.Utils;
using RimWorld;
using Verse;

namespace PrisonerManagementPanel.GeneExtraction;

public static class GeneAllocator
{
    // 执行基因提取任务
    public static void ExecuteGeneExtraction()
    {
        if (Find.CurrentMap == null)
        {
            return;
        }
        
        if (!GeneExtractionStorage.Instance.IsOpen() || !CanStart())
        {
            return;
        }

        // 查找当前地图中的基因提取器
        var geneExtractors = Find.CurrentMap.listerBuildings.AllBuildingsColonistOfClass<Building_GeneExtractor>()
            .ToList();

        // 查找可用的基因提取器（未在工作中 且 有电力 且 没有绑定人的）
        var availableExtractor = geneExtractors.FirstOrDefault(extractor =>
            !extractor.Working && extractor.PowerOn && extractor.SelectedPawn == null);

        if (availableExtractor != null)
        {
            var prisoners = Find.CurrentMap.mapPawns.PrisonersOfColony
                .Where(pawn => pawn.Spawned && pawn.IsPrisonerOfColony)
                .ToList();
            // 查找第一个符合条件的囚犯
            var prisoner = prisoners.FirstOrDefault(pawn =>
                (bool)availableExtractor.CanAcceptPawn(pawn) &&
                IsEligibleForExtraction(pawn) &&
                !IsPawnSelectedByOtherExtractor(pawn, geneExtractors));

            if (prisoner != null)
            {
                // Messages.Message($"{prisoner.LabelCap} 等待提取基因", MessageTypeDefOf.CautionInput);
                availableExtractor.SelectedPawn = prisoner;
            }
        }
    }

    // 指定 基因提取器 执行任务
    public static bool ExecuteGeneExtractionByPawns()
    {
        if (Find.CurrentMap == null)
        {
            return false;
        }
        
        if (!GeneExtractionStorage.Instance.IsOpen() || !CanStart())
        {
            return false;
        }
        
        // 查找当前地图中的基因提取器
        var geneExtractors = Find.CurrentMap.listerBuildings.AllBuildingsColonistOfClass<Building_GeneExtractor>()
            .Where(extractor => !extractor.Working && extractor.PowerOn && extractor.SelectedPawn == null)
            .ToList();

        if (!geneExtractors.Any())
        {
            return false;
        }

        var prisoners = Find.CurrentMap.mapPawns.PrisonersOfColony
            .Where(pawn => pawn.Spawned && pawn.IsPrisonerOfColony);

        if (!prisoners.Any())
        {
            return false;
        }
        
        // 未通过检测的pawns数量
        int pawnIds = 0;

        // 遍历每个囚犯，为囚犯寻找可用的提取器
        foreach (var prisoner in prisoners)
        {
            if (!IsEligibleForExtraction(prisoner))
            {
                pawnIds += 1;
                continue;
            }

            // 查找可以接受这个囚犯的提取器
            foreach (var extractor in geneExtractors)
            {
                if (extractor.CanAcceptPawn(prisoner).Accepted)
                {
                    extractor.SelectedPawn = prisoner;
                    geneExtractors.Remove(extractor); // 已使用的提取器移除，避免重复分配
                    break; // 一个囚犯只使用一个提取器
                }
            }

            // 如果所有提取器都被使用了，提前结束
            if (!geneExtractors.Any())
            {
                break;
            }
        }
        
        // 如果未通过检测的囚犯数量等于 prisoner.Count, 则返回 false
        if (pawnIds == prisoners.ToList().Count)
        {
            return false;
        }

        return true;
    }
    
    private static bool HasGene(Pawn pawn)
    {
        return GeneUtils.HasAnyGeneFromList(pawn, GeneExtractionStorage.Instance.GetSelectedGenes());
    }

    // 判断囚犯当前是否适合被提取基因
    private static bool IsEligibleForExtraction(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || !HasGene(pawn))
        {
            return false;
        }

        var hediffSet = pawn.health.hediffSet;

        // 基因重构中：此时提取基因会直接杀死此人（游戏机制）
        if (hediffSet.HasHediff(HediffDefOf.XenogermReplicating))
        {
            return false;
        }

        // 基因缺失休克：刚被移除基因后的 2 天虚弱期，重复提取会不断叠加导致伤亡
        if (hediffSet.HasHediff(HediffDefOf.XenogermLossShock))
        {
            return false;
        }

        return true;
    }

    private static bool CanStart()
    {
        return GeneExtractionStorage.Instance.GetSelectedGenes().Count > 0 && 
               Find.CurrentMap.mapPawns.PrisonersOfColony.Any(pawn => pawn.Spawned && pawn.IsPrisonerOfColony);
    }

    private static bool IsPawnSelectedByOtherExtractor(Pawn pawn, IReadOnlyList<Building_GeneExtractor> extractors)
    {
        return extractors.Any(extractor => extractor.SelectedPawn == pawn);
    }
}