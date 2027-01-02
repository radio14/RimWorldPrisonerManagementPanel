using System.Collections.Generic;
using System.Linq;
using PrisonerManagementPanel.Surgery;
using RimWorld;
using Verse;

namespace PrisonerManagementPanel;

public class PrisonerManagementPanelSettings : ModSettings
{
    public const string LabelColumnDefName = "LabelWithIcon";
    public const string DaysImprisonedColumnDefName = "DaysImprisoned";
    public const string PregnantColumnDefName = "Pregnant";
    public const string OutfitColumnDefName = "PrisonerOutfit";

    private static readonly HashSet<string> DefaultHiddenColumnDefNames = new HashSet<string>
    {
        DaysImprisonedColumnDefName,
        PregnantColumnDefName,
        OutfitColumnDefName
    };

    // 汲血默认设置
    public bool defaultBloodfeed = false;

    // 收取血原质默认设置
    public bool defaultHemogenFarm = false;

    // 剥光默认设置
    public bool defaultStrip = false;

    // 着装管理总开关。关闭时不给囚犯建着装记录，也不执行任何自动穿脱。
    public bool enableOutfitManagement = false;

    // 全局手术方案模板文件的存储路径（留空使用默认 Config 目录）
    public string templateFilePath = string.Empty;

    // 列配置：可管理列顺序（defName，不含间隔列）
    public List<string> prisonerColumnOrder = new List<string>();

    // 列配置：defName -> 是否显示
    public Dictionary<string, bool> prisonerColumnVisible = new Dictionary<string, bool>();

    private bool _columnsInitialized;
    private static List<PawnColumnDef> _manageableColumnDefsCache;

    private const int ColumnLayoutDataVersionCurrent = 1;
    private int _columnLayoutDataVersion;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref defaultBloodfeed, "defaultBloodfeed", false);
        Scribe_Values.Look(ref defaultHemogenFarm, "defaultHemogenFarm", false);
        Scribe_Values.Look(ref defaultStrip, "defaultStrip", false);
        Scribe_Values.Look(ref enableOutfitManagement, "enableOutfitManagement", false);
        Scribe_Values.Look(ref templateFilePath, "templateFilePath", string.Empty);
        Scribe_Collections.Look(ref prisonerColumnOrder, "prisonerColumnOrder", LookMode.Value);
        Scribe_Collections.Look(ref prisonerColumnVisible, "prisonerColumnVisible", LookMode.Value, LookMode.Value);
        Scribe_Values.Look(ref _columnLayoutDataVersion, "columnLayoutDataVersion", 0);
        prisonerColumnOrder ??= new List<string>();
        prisonerColumnVisible ??= new Dictionary<string, bool>();
    }

    public static bool IsManageableColumn(PawnColumnDef columnDef)
    {
        return columnDef != null && !(columnDef.Worker is PawnColumnWorker_Gap);
    }

    // 可管理列：Prisoners 表 def 中除间隔列外的全部列，按 def 顺序去重
    public static List<PawnColumnDef> GetManageableColumnDefs()
    {
        if (_manageableColumnDefsCache != null)
        {
            return _manageableColumnDefsCache;
        }

        PawnTableDef tableDef = DefDatabase<PawnTableDef>.GetNamedSilentFail("Prisoners");
        if (tableDef?.columns == null)
        {
            return new List<PawnColumnDef>();
        }

        var seen = new HashSet<string>();
        var result = new List<PawnColumnDef>();
        foreach (PawnColumnDef columnDef in tableDef.columns)
        {
            if (IsManageableColumn(columnDef) && seen.Add(columnDef.defName))
            {
                result.Add(columnDef);
            }
        }

        _manageableColumnDefsCache = result;
        return result;
    }

    private static bool DefaultColumnVisible(string defName)
    {
        return !DefaultHiddenColumnDefNames.Contains(defName);
    }

    // 补齐/清理列配置：缺失的列按 def 顺序追加，过期条目剔除，Name 强制显示
    public void EnsureColumnsInitialized()
    {
        if (_columnsInitialized)
        {
            return;
        }

        List<PawnColumnDef> manageable = GetManageableColumnDefs();
        if (manageable.Count == 0)
        {
            return;
        }

        prisonerColumnOrder ??= new List<string>();
        prisonerColumnVisible ??= new Dictionary<string, bool>();

        var manageableNames = new HashSet<string>(manageable.Select(d => d.defName));

        prisonerColumnOrder.RemoveAll(name => !manageableNames.Contains(name));
        var seen = new HashSet<string>();
        prisonerColumnOrder.RemoveAll(name => !seen.Add(name));
        foreach (PawnColumnDef columnDef in manageable)
        {
            if (!prisonerColumnOrder.Contains(columnDef.defName))
            {
                prisonerColumnOrder.Add(columnDef.defName);
            }
        }

        var staleKeys = prisonerColumnVisible.Keys.Where(k => !manageableNames.Contains(k)).ToList();
        foreach (string staleKey in staleKeys)
        {
            prisonerColumnVisible.Remove(staleKey);
        }

        foreach (string defName in manageableNames)
        {
            if (!prisonerColumnVisible.ContainsKey(defName))
            {
                prisonerColumnVisible[defName] = DefaultColumnVisible(defName);
            }
        }

        if (manageableNames.Contains(LabelColumnDefName))
        {
            prisonerColumnVisible[LabelColumnDefName] = true;
        }

        if (_columnLayoutDataVersion < ColumnLayoutDataVersionCurrent)
        {
            // v0 -> v1：首个版本化结构，无需迁移数据，仅标记版本号
            _columnLayoutDataVersion = ColumnLayoutDataVersionCurrent;
            Write();
        }

        _columnsInitialized = true;
    }

    public bool IsColumnVisible(string defName)
    {
        if (defName == LabelColumnDefName)
        {
            return true;
        }

        return prisonerColumnVisible != null
            && prisonerColumnVisible.TryGetValue(defName, out bool visible)
            ? visible
            : DefaultColumnVisible(defName);
    }

    public void SetColumnVisible(string defName, bool visible)
    {
        if (defName == LabelColumnDefName)
        {
            return;
        }

        EnsureColumnsInitialized();
        prisonerColumnVisible[defName] = visible;
        Write();
    }

    public void MoveColumnToEnd(string defName)
    {
        EnsureColumnsInitialized();
        prisonerColumnOrder.Remove(defName);
        prisonerColumnOrder.Add(defName);
    }

    public void ResetColumnLayout()
    {
        prisonerColumnOrder?.Clear();
        prisonerColumnVisible?.Clear();
        _columnsInitialized = false;
        EnsureColumnsInitialized();
        Write();
    }
}
