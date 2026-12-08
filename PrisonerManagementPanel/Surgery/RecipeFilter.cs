using System.Collections.Generic;
using System.Linq;
using PrisonerManagementPanel.Structure;
using PrisonerManagementPanel.Utils;
using Verse;

namespace PrisonerManagementPanel.Surgery
{
    public class RecipeFilter : IExposable
    {
        private List<RecipeFilterItem> _allowedItems = new List<RecipeFilterItem>();

        // Policy 模式 [全部覆盖(删除 Pawn 当前所有 Bill，重新添加 Policy 中的 Recipe) | 追加(在 Bill 列表末尾添加 Policy 中的 Recipe) | 部分覆盖(只添加 Policy 中存在但 Pawn 当前没有的 Recipe)]
        public SurgeryApplyMode ApplyMode = SurgeryApplyMode.ReplaceAll;
        // Policy 种族
        public ThingDef Race;

        // 种族 Def 缺失时的 defName 兜底（全局模板只读冷存储，不做自动修复）
        public string raceDefName;

        public RecipeFilter()
        {
            // 初始化种族为人类
            Race = RaceUtils.DefaultRace();
        }

        public RecipeFilter(List<RecipeFilterItem> allowedItems)
        {
            _allowedItems = allowedItems;
            ApplyMode = SurgeryApplyMode.ReplaceAll;
            // 初始化种族为人类
            Race = RaceUtils.DefaultRace();
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref ApplyMode, "ApplyMode", SurgeryApplyMode.ReplaceAll);
            Scribe_Defs.Look(ref Race, "Race");
            Scribe_Values.Look(ref raceDefName, "raceDefName");

            if (Scribe.mode == LoadSaveMode.Saving)
            {
                // 记录当前 Def 名，供缺失环境下恢复
                if (Race != null)
                {
                    raceDefName = Race.defName;
                }

                // 保存前清理null项
                _allowedItems = _allowedItems.Where(item => item != null && item.Recipe != null).ToList();
                Scribe_Collections.Look(ref _allowedItems, "AllowedItems", LookMode.Deep);
            }
            else
            {
                Scribe_Collections.Look(ref _allowedItems, "AllowedItems", LookMode.Deep);
                if (_allowedItems == null)
                {
                    _allowedItems = new List<RecipeFilterItem>();
                }
                else
                {
                    // 加载后清理null项
                    _allowedItems = _allowedItems.Where(item => item != null && item.Recipe != null).ToList();
                }

                if (Race == null)
                {
                    Race = RaceUtils.DefaultRace();
                }

                // 检查种族是否存在，如果不存在则重置为人类
                if (Race != null && !RaceUtils.GetAllRaces().Contains(Race))
                {
                    Race = RaceUtils.DefaultRace();
                    _allowedItems = new List<RecipeFilterItem>();
                }
            }
        }

        // 供全局模板库使用：直接添加（不访问 Recipe，允许 Recipe 为 null）
        public void AddItemDirect(RecipeFilterItem item)
        {
            if (item != null)
            {
                _allowedItems.Add(item);
            }
        }

        public void AddItem(RecipeFilterItem item)
        {
            // 对于"移除身体部位"操作，确保至少选择一个具体部位
            if (item.Recipe.defName == "RemoveBodyPart")
            {
                _allowedItems.Add(item);
                // Log.Message($"添加的任务 移除身体部位：{item.Recipe.defName} - {item.Recipe.label}");
            }
            else
            {
                // 普通配方直接添加
                _allowedItems.Add(item);
                // Log.Message($"添加的任务：{item.Recipe.defName} - {item.Recipe.label}");
            }
        }

        // 切换种族后：保留仍适用于新种族的项，过滤掉部位不存在的项
        public void FilterItemsForRace(ThingDef race)
        {
            if (_allowedItems == null) return;

            _allowedItems.RemoveAll(item =>
            {
                if (item?.Recipe == null) return true;
                if (!item.Recipe.targetsBodyPart) return false;

                var parts = item.GetSelectedPartsWithRace(race);
                return parts == null || parts.Count == 0;
            });
        }

        public void RemoveItem(RecipeFilterItem item)
        {
            if (item == null) return;
            _allowedItems.Remove(item);
        }

        public void ClearItems()
        {
            _allowedItems.Clear();
        }

        public List<RecipeFilterItem> AllowedItems => _allowedItems;

        public RecipeFilter Clone()
        {
            return new RecipeFilter
            {
                ApplyMode = ApplyMode,
                Race = Race,
                raceDefName = raceDefName,
                _allowedItems = _allowedItems != null
                    ? _allowedItems.Where(i => i != null).Select(i => i.Clone()).ToList()
                    : new List<RecipeFilterItem>()
            };
        }

        // 载入拷贝时修复：按 defName 重新解析缺失的 Def，并移除无法恢复的配方
        // 返回被移除的配方数量；raceMissing 表示种族 Def 无法恢复
        public int RepairCopy(out bool raceMissing)
        {
            raceMissing = false;

            if (Race == null && !raceDefName.NullOrEmpty())
            {
                Race = DefDatabase<ThingDef>.GetNamedSilentFail(raceDefName);
            }

            if (Race == null)
            {
                Race = RaceUtils.DefaultRace();
                raceMissing = true;
            }

            if (_allowedItems == null)
            {
                _allowedItems = new List<RecipeFilterItem>();
                return 0;
            }

            int removed = 0;
            var kept = new List<RecipeFilterItem>();
            foreach (RecipeFilterItem item in _allowedItems)
            {
                if (item == null)
                {
                    removed++;
                    continue;
                }

                item.RepairDefs();
                if (item.Recipe == null)
                {
                    removed++;
                    continue;
                }

                kept.Add(item);
            }

            _allowedItems = kept;
            return removed;
        }
    }
}
