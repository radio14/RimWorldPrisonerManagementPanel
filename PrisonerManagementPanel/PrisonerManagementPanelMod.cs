using PrisonerManagementPanel.Surgery;
using PrisonerManagementPanel.Utils;
using Verse;
using UnityEngine;
using RimWorld;

namespace PrisonerManagementPanel;

// Mod 入口主类
public class PrisonerManagementPanelMod : Mod
{
    public static PrisonerManagementPanelSettings Settings;

    // 路径检查缓存
    private string _lastCheckedPath;
    private string _pathProblem;
    
    public PrisonerManagementPanelMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<PrisonerManagementPanelSettings>();
        Settings?.EnsureColumnsInitialized();
        HarmonyUtils.TryRegisterPatch();
    }
    
    public override void DoSettingsWindowContents(Rect inRect)
    {
        Listing_Standard listing = new Listing_Standard();
        listing.Begin(inRect);
        
        listing.CheckboxLabeled("BloodfeedDefaultSetting_Label".Translate(), 
                               ref Settings.defaultBloodfeed, 
                               "BloodfeedDefaultSettingTooltip".Translate());
        listing.CheckboxLabeled("HemogenFarmDefaultSetting_Label".Translate(), 
                               ref Settings.defaultHemogenFarm, 
                               "HemogenFarmDefaultSettingTooltip".Translate());
        listing.CheckboxLabeled("StripDefaultSetting_Label".Translate(),
                               ref Settings.defaultStrip,
                               "StripDefaultSettingTooltip".Translate());
#if PMP_1_7
        listing.CheckboxLabeled("OutfitManagementSetting_Label".Translate(),
                               ref Settings.enableOutfitManagement,
                               "OutfitManagementSetting_Tooltip".Translate());
#endif
        listing.Gap(12f);

        // 全局模板文件路径
        listing.Label("SurgeryTemplateFilePath_Label".Translate());
        Rect pathRect = listing.GetRect(28f);
        string newPath = Widgets.TextField(pathRect, Settings.templateFilePath ?? string.Empty);
        if (newPath != Settings.templateFilePath)
        {
            Settings.templateFilePath = newPath;
        }

        listing.Gap(2f);
        Text.Font = GameFont.Tiny;
        listing.Label("SurgeryTemplateFilePath_Hint".Translate(SurgeryTemplateLibrary.DefaultFilePath));

        // 路径状态：仅在输入变化时检查一次
        if (_lastCheckedPath != Settings.templateFilePath)
        {
            _lastCheckedPath = Settings.templateFilePath;
            _pathProblem = SurgeryTemplateLibrary.GetPathProblem();
        }

        if (_pathProblem == null)
        {
            listing.Label("SurgeryTemplateFilePath_Resolved".Translate(SurgeryTemplateLibrary.ResolvedFilePath));
        }
        else
        {
            listing.Label(_pathProblem.Translate().Colorize(Color.red));
        }

        Text.Font = GameFont.Small;

        listing.End();
        Settings.Write();
    }

    public override string SettingsCategory()
    {
        return "PrisonerManagementPanel";
    }

    public override void WriteSettings()
    {
        // 关闭设置窗口时：填了路径但不可用，则重置为默认路径（空 = 使用默认 Config 目录）
        if (!string.IsNullOrWhiteSpace(Settings.templateFilePath)
            && SurgeryTemplateLibrary.GetPathProblem() != null)
        {
            Settings.templateFilePath = string.Empty;
            _lastCheckedPath = null;
            _pathProblem = null;
        }

        base.WriteSettings();
    }
}