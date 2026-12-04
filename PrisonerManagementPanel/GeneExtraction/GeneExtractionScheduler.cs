using UnityEngine;
using Verse;

namespace PrisonerManagementPanel.GeneExtraction;

public class GeneExtractionScheduler : GameComponent
{
    private static GeneExtractionScheduler _instance ;
    
    private int ticksSinceLastCheck = 0;

    public static GeneExtractionScheduler Instance => _instance;

    public GeneExtractionScheduler(Game game)
    {
        _instance = this;
    }

    public override void GameComponentTick()
    {
        base.GameComponentTick();
        if (GeneExtractionStorage.Instance?.IsOpen() != true)
        {
            return;
        }
        
        ticksSinceLastCheck++;
        // Log.Message($"[PrisonerManagementPanel] Building_GeneExtractor_Tick_Patch Postfix");
        
        if (ticksSinceLastCheck >= GeneExtractionScheduler_CheckInterval.currentCheckInterval)
        {
            // Log.Message($"[PrisonerManagementPanel] Building_GeneExtractor_Tick_Patch Postfix 执行基因提取任务");
            ticksSinceLastCheck = 0;
            // 是否有 prisoner 执行了 GeneExtraction
            bool hasExecuted = GeneAllocator.ExecuteGeneExtractionByPawns();
            if (!hasExecuted)
            {
                GeneExtractionScheduler_CheckInterval.currentCheckInterval = Mathf.Min(GeneExtractionScheduler_CheckInterval.currentCheckInterval * 2, GeneExtractionScheduler_CheckInterval.MaxCheckInterval);
            }
            else
            {
                GeneExtractionScheduler_CheckInterval.currentCheckInterval = GeneExtractionScheduler_CheckInterval.BaseCheckInterval;
            }
        }
    }
}
