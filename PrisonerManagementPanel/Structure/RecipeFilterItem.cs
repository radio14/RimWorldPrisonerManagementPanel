using System.Collections.Generic;
using System.Linq;
using Verse;
using PrisonerManagementPanel.Utils;

namespace PrisonerManagementPanel.Structure;

public class RecipeFilterItem : IExposable
{
    private RecipeDef _recipe;

    // Def 缺失时保留原始 defName，保证全局模板只读、不被修复，环境恢复后可复原
    public string recipeDefName;

    private List<BodyPartDef> _selectedPartDefs;

    // 部位 Def 缺失时的 defName 兜底
    private List<string> _selectedPartDefNames;
    private List<string> _selectedPartLabels;

    public RecipeDef Recipe
    {
        get => _recipe;
        set => _recipe = value;
    }

    public List<BodyPartDef> SelectedPartDefs
    {
        get => _selectedPartDefs;
        set => _selectedPartDefs = value;
    }

    public List<string> SelectedPartDefNames => _selectedPartDefNames;

    public List<string> SelectedPartLabels => _selectedPartLabels;

    // 供全局模板库按 defName 直接设置部位数据（Def 缺失时允许为 null）
    public void SetSelectedPartData(List<BodyPartDef> defs, List<string> defNames, List<string> labels)
    {
        _selectedPartDefs = defs;
        _selectedPartDefNames = defNames;
        _selectedPartLabels = labels;
    }

    // 根据特定种族获取SelectedParts
    public List<BodyPartRecord> GetSelectedPartsWithRace(ThingDef race)
    {
        if (_selectedPartDefs == null || _selectedPartDefs.Count == 0)
            return new List<BodyPartRecord>();

        // 兼容旧版本没有_selectedPartLabels的情况
        if (_selectedPartLabels == null)
        {
            // 使用旧的匹配方式，只根据BodyPartDef匹配
            return _selectedPartDefs
                .Where(def => def != null)
                .Select(def => BodyPartUtils.GetAllBodyPartsForRace(race)
                    .FirstOrDefault(record => record.def == def))
                .Where(record => record != null)
                .ToList();
        }

        // 将 BodyPartDef 和标签 转换为 BodyPartRecord
        var result = new List<BodyPartRecord>();
        for (int i = 0; i < _selectedPartDefs.Count; i++)
        {
            if (_selectedPartDefs[i] != null && i < _selectedPartLabels.Count)
            {
                var partDef = _selectedPartDefs[i];
                var partLabel = _selectedPartLabels[i];

                // 根据标签查找确切的身体部位记录
                var partRecord = BodyPartUtils.GetAllBodyPartsForRace(race)
                    .FirstOrDefault(record => record.def == partDef && record.LabelCap == partLabel);

                // 如果找不到确切匹配的部位，退回到只匹配BodyPartDef
                if (partRecord == null)
                {
                    partRecord = BodyPartUtils.GetAllBodyPartsForRace(race)
                        .FirstOrDefault(record => record.def == partDef);
                }

                if (partRecord != null)
                {
                    result.Add(partRecord);
                }
            }
        }

        return result;
    }

    public void SetSelectedParts(List<BodyPartRecord> parts)
    {
        if (parts == null)
        {
            _selectedPartDefs = new List<BodyPartDef>();
            _selectedPartDefNames = new List<string>();
            _selectedPartLabels = new List<string>();
        }
        else
        {
            _selectedPartDefs = parts.Select(record => record.def).ToList();
            _selectedPartDefNames = parts.Select(record => record.def?.defName).ToList();
            _selectedPartLabels = parts.Select(record => record.LabelCap).ToList();
        }
    }

    // 载入拷贝时修复：按 defName 重新解析缺失的 Def
    public void RepairDefs()
    {
        if (_recipe == null && !recipeDefName.NullOrEmpty())
        {
            _recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(recipeDefName);
        }

        if (_selectedPartDefs == null && _selectedPartDefNames != null)
        {
            _selectedPartDefs = _selectedPartDefNames
                .Select(name => name.NullOrEmpty() ? null : DefDatabase<BodyPartDef>.GetNamedSilentFail(name))
                .ToList();
        }
        else if (_selectedPartDefs != null && _selectedPartDefNames != null
                                            && _selectedPartDefs.Any(d => d == null))
        {
            for (int i = 0; i < _selectedPartDefs.Count && i < _selectedPartDefNames.Count; i++)
            {
                if (_selectedPartDefs[i] == null && !_selectedPartDefNames[i].NullOrEmpty())
                {
                    _selectedPartDefs[i] = DefDatabase<BodyPartDef>.GetNamedSilentFail(_selectedPartDefNames[i]);
                }
            }
        }
    }

    public bool IsBodyPartOperation => Recipe.defName == "RemoveBodyPart";

    public RecipeFilterItem Clone()
    {
        return new RecipeFilterItem
        {
            Recipe = _recipe,
            recipeDefName = recipeDefName,
            _selectedPartDefs = _selectedPartDefs != null ? new List<BodyPartDef>(_selectedPartDefs) : null,
            _selectedPartDefNames = _selectedPartDefNames != null
                ? new List<string>(_selectedPartDefNames)
                : null,
            _selectedPartLabels = _selectedPartLabels != null ? new List<string>(_selectedPartLabels) : null
        };
    }

    public void ExposeData()
    {
        Scribe_Defs.Look(ref _recipe, "Recipe");
        Scribe_Values.Look(ref recipeDefName, "recipeDefName");
        Scribe_Collections.Look(ref _selectedPartDefs, "SelectedPartDefs", LookMode.Def);
        Scribe_Collections.Look(ref _selectedPartDefNames, "SelectedPartDefNames", LookMode.Value);
        Scribe_Collections.Look(ref _selectedPartLabels, "SelectedPartLabels", LookMode.Value);

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            // 保存时记录当前 Def 名，供缺失环境下恢复
            if (_recipe != null)
            {
                recipeDefName = _recipe.defName;
            }

            if (_selectedPartDefs != null)
            {
                _selectedPartDefNames = _selectedPartDefs
                    .Select(d => d?.defName)
                    .ToList();
            }
        }
    }
}
