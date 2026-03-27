namespace PrisonerManagementPanel.GeneExtraction;

public static class GeneExtractionScheduler_CheckInterval 
{ 
    public static readonly int BaseCheckInterval = 600; // 每 600 tick 检查一次 (10 秒)
    public static readonly int MaxCheckInterval = 2160000 * 12; // 半天 检查一次
    public static int currentCheckInterval = BaseCheckInterval;

    public static void Reset()
    {
        currentCheckInterval = BaseCheckInterval;
    }
}