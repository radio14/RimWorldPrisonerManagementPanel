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
        
        if (GeneExtractionStorage.Instance?.IsOpen() != true || !CanStart())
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
            // 查找第一个符合条件的囚犯，以下条件全部满足才会被分配：
            // 1. availableExtractor.CanAcceptPawn(pawn)：提取器本身能接受该囚犯，
            //    包含游戏原生的校验（设备状态、囚犯是否可用、基因是否可提取等）；
            // 2. IsEligibleForExtraction(pawn)：当前适合被提取基因，内部要求：
            //    - 囚犯存活且持有配置中选中的目标基因（HasGene）；
            //    - 不处于「基因重构」状态（XenogermReplicating）——此时提取会直接杀死囚犯；
            //    - 不处于「基因缺失休克」状态（XenogermLossShock）——提取后的 2 天虚弱期，
            //      避免对同一囚犯连续提取导致虚弱效果叠加、伤亡率上升；
            // 3. !IsPawnSelectedByOtherExtractor(...)：没有被其他提取器选中，
            //    避免同一个囚犯被多个提取器重复分配。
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
        
        if (GeneExtractionStorage.Instance?.IsOpen() != true || !CanStart())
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