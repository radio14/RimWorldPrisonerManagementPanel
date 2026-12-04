using System;
using System.Collections.Generic;
using System.Linq;
using PrisonerManagementPanel.Structure;
using Verse;
using RimWorld;
using System.Reflection;
using System.IO;
using PrisonerManagementPanel.Utils;
using UnityEngine;

namespace PrisonerManagementPanel.Surgery
{
    [StaticConstructorOnStartup]
    public class PawnSurgeryPolicyStorage : GameComponent
    {
        public static PawnSurgeryPolicyStorage Instance { get; private set; }

        public static readonly IEnumerable<RecipeDef> AllRecipes =
            DefDatabase<RecipeDef>.AllDefs.Where(r => r.IsSurgery);

        public SurgeryPolicy NonePolicy = new SurgeryPolicy(1, "None".Translate());
        public SurgeryPolicy ClearPolicy = new SurgeryPolicy(2, "SurgeryPolicy_ClearPolicy".Translate());
        private SurgeryPolicy _defaultPolicy;

        // 存储所有 Pawn Id 和 SurgeryPolicy 对应关系
        private List<PawnSurgeryPolicyPair> _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();

        // 所有 SurgeryPolicy
        private List<SurgeryPolicy> _allSurgeryPolicy = new List<SurgeryPolicy>();

        // 记录每个 Policy => Pawn 列表
        [Unsaved] private Dictionary<SurgeryPolicy, HashSet<Pawn>> _policyToPawnsMap =
            new Dictionary<SurgeryPolicy, HashSet<Pawn>>();

        // 存储所有 Pawn => SurgeryPolicy 对应关系
        [Unsaved] private static Dictionary<Pawn, SurgeryPolicy> _pawnPolicies = new Dictionary<Pawn, SurgeryPolicy>();

        // 数据版本 2025/07/21: 1
        // 数据版本 2025/10/19：2 添加种族
        // 数据版本 2026/12/04：3 策略改为按 id 存储，修复读档后策略引用失效变 null
        private int _dataVersion = 3;

        // 默认策略按 id 保存（Scribe_References 对普通对象无效）
        private int _defaultPolicyID = -1;


        public PawnSurgeryPolicyStorage()
        {
        }

        public PawnSurgeryPolicyStorage(Game game) : base()
        {
            Instance = this;
            InitializeDefaultPolicies();
        }

        private void InitializeDefaultPolicies()
        {
            if (_allSurgeryPolicy.Count == 0)
            {
                _defaultPolicy = NonePolicy;
                _allSurgeryPolicy.Clear();
                _allSurgeryPolicy.Add(NonePolicy);
                _allSurgeryPolicy.Add(ClearPolicy);
            }
        }

        public override void FinalizeInit()
        {
            _pawnPolicies.Clear();
            _policyToPawnsMap.Clear();

            NormalizeBasePolicies();
            ResolvePoliciesAfterLoad();

            // 获取所有囚犯
            List<Pawn> allPrisoners = Find.Maps
                .SelectMany(map => map.mapPawns.PrisonersOfColony)
                .ToList();

            // 创建一个字典用于快速查找（同一 pawn 重复出现时取第一条）
            Dictionary<int, SurgeryPolicy> pawnPolicyDict = _pawnPolicyPairs
                .GroupBy(pair => pair.pawnID)
                .ToDictionary(group => group.Key, group => group.First().SurgeryPolicy ?? NonePolicy);

            // 遍历所有囚犯
            foreach (Pawn pawn in allPrisoners)
            {
                if (!ShouldApplyPolicy(pawn))
                {
                    continue;
                }

                if (pawnPolicyDict.TryGetValue(pawn.thingIDNumber, out SurgeryPolicy policy) && policy != null)
                {
                    // 如果有对应的策略，使用它
                    // Log.Message($"为 Pawn {pawn.thingIDNumber} 加载策略: {policy.label}");
                    _pawnPolicies[pawn] = policy;
                }
                else
                {
                    // 否则使用 NonePolicy
                    // Log.Message($"为 Pawn {pawn.thingIDNumber} 使用默认策略: None");
                    _pawnPolicies[pawn] = NonePolicy;
                }
            }

            RebuildPolicyToPawnsMap();

            // Log.Message("加载完成");
            // Log.Message($"共有 {_pawnPolicies.Count} 个 Pawn，共有 {_allSurgeryPolicy.Count} 个手术策略");
            // Log.Message("policy*---------");
            // foreach (var policy in _allSurgeryPolicy)
            // {
            //     Log.Message($"共有 {policy.label}");
            // }
            // Log.Message("policy*---------");
            // Log.Message("policy*--pawn-------");
            // foreach (var pawn in _pawnPolicies)
            // {
            //     Log.Message($"pawn --- {pawn.Key.Name.ToStringFull} -- policy {pawn.Value.label}");
            // }
            // Log.Message("policy*--pawn-------");
            // foreach (var policyToPawn in _policyToPawnsMap)
            // {
            //     Log.Message($" policy {policyToPawn.Key.label} -- pawns {policyToPawn.Value.Count} ");
            //     foreach (var pawn in policyToPawn.Value)
            //     {
            //         Log.Message($"pawn --- {pawn.Name.ToStringFull}");
            //     }
            // }
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                _pawnPolicyPairs.Clear();
                foreach (var pair in _pawnPolicies)
                {
                    _pawnPolicyPairs.Add(new PawnSurgeryPolicyPair
                    {
                        pawnID = pair.Key.thingIDNumber,
                        policyID = pair.Value?.id ?? NonePolicy.id
                    });
                }

                _defaultPolicyID = _defaultPolicy?.id ?? NonePolicy.id;
            }

            Scribe_Values.Look(ref _dataVersion, "dataVersion", 1);
            Scribe_Collections.Look(ref _pawnPolicyPairs, "pawnPolicyPairs", LookMode.Deep);
            Scribe_Collections.Look(ref _allSurgeryPolicy, "allSurgeryPolicy", LookMode.Deep);
            Scribe_Values.Look(ref _defaultPolicyID, "defaultPolicyID", -1);

            // Log.Message($"PrisonerManagementPanel version {_dataVersion}");

            // 低版本数据修复
            if (Scribe.mode == LoadSaveMode.LoadingVars && _dataVersion < 2)
            {
                // 修复旧版本数据
                FixLegacyData();
            }

            _dataVersion = 3;
        }

        // 确保 None/Clear 两个基础策略始终是全局实例（读档后列表里是反序列化出的副本，
        // 需要替换回字段实例，否则依赖引用相等的判断会失效）
        private void NormalizeBasePolicies()
        {
            if (_allSurgeryPolicy == null)
            {
                _allSurgeryPolicy = new List<SurgeryPolicy>();
            }

            for (int i = 0; i < _allSurgeryPolicy.Count; i++)
            {
                SurgeryPolicy policy = _allSurgeryPolicy[i];
                if (policy == null)
                {
                    continue;
                }

                if (policy.id == NonePolicy.id)
                {
                    _allSurgeryPolicy[i] = NonePolicy;
                }
                else if (policy.id == ClearPolicy.id)
                {
                    _allSurgeryPolicy[i] = ClearPolicy;
                }
            }

            if (!_allSurgeryPolicy.Any(p => p != null && p.id == NonePolicy.id))
            {
                _allSurgeryPolicy.Insert(0, NonePolicy);
            }

            if (!_allSurgeryPolicy.Any(p => p != null && p.id == ClearPolicy.id))
            {
                _allSurgeryPolicy.Add(ClearPolicy);
            }
        }

        // 读档后按 id 把策略解析回实例（旧档无法解析的引用一律回退 NonePolicy）
        private void ResolvePoliciesAfterLoad()
        {
            _defaultPolicy = FindPolicyById(_defaultPolicyID) ?? NonePolicy;

            if (_pawnPolicyPairs == null)
            {
                _pawnPolicyPairs = new List<PawnSurgeryPolicyPair>();
                return;
            }

            foreach (PawnSurgeryPolicyPair pair in _pawnPolicyPairs)
            {
                if (pair == null)
                {
                    continue;
                }

                pair.SurgeryPolicy = FindPolicyById(pair.policyID) ?? NonePolicy;
            }
        }

        private SurgeryPolicy FindPolicyById(int id)
        {
            if (_allSurgeryPolicy == null)
            {
                return null;
            }

            return _allSurgeryPolicy.FirstOrDefault(p => p != null && p.id == id);
        }

        // 修复旧版本数据
        private void FixLegacyData()
        {
            // Log.Message("修复旧版本数据");

            // 检查所有policy是否有种族设置，如果没有则添加默认种族
            if (_allSurgeryPolicy != null)
            {
                foreach (var policy in _allSurgeryPolicy)
                {
                    if (policy != null && policy.RecipeFilter != null && policy.RecipeFilter.Race == null)
                    {
                        policy.RecipeFilter.Race = RaceUtils.DefaultRace();
                        // Log.Message($"为Policy {policy.label} 设置默认种族");
                    }
                }
            }

            // // 检查所有pawn和policy的种族兼容性
            // if (_pawnPolicyPairs == null)
            // {
            //     Log.Message("空的");
            //     return;
            // }
            //
            // var incompatiblePairs = new List<PawnSurgeryPolicyPair>();
            //
            // // 在加载时Find.CurrentMap可能为null，所以我们需要遍历所有地图
            // List<Map> maps = Find.Maps;
            //
            // Log.Message($"{maps.Count}---count");
            //
            // foreach (var pair in _pawnPolicyPairs)
            // {
            //     // 需要通过ID找到对应的Pawn
            //     Pawn pawn = null;
            //     
            //     // 遍历所有地图查找pawn
            //     foreach (var map in maps)
            //     {
            //         if (map.mapPawns != null)
            //         {
            //             pawn = map.mapPawns.AllPawns.FirstOrDefault(p => p.thingIDNumber == pair.pawnID);
            //             if (pawn != null) break;
            //         }
            //     }
            //     
            //     Log.Message($"{pawn?.LabelCap}---");
            //     
            //     // 如果找不到Pawn或者种族不匹配，则记录为不兼容
            //     if (pawn != null && pair.SurgeryPolicy?.RecipeFilter != null && 
            //         !RaceUtils.IsRaceMatch(pawn.def, pair.SurgeryPolicy.RecipeFilter.Race ?? RaceUtils.DefaultRace()))
            //     {
            //         incompatiblePairs.Add(pair);
            //     }
            // }
            //
            // // 移除不兼容的pawn-policy关联
            // foreach (var pair in incompatiblePairs)
            // {
            //     if (_pawnPolicyPairs.Contains(pair))
            //     {
            //         _pawnPolicyPairs.Remove(pair);
            //         Log.Warning($"移除了Pawn ID {pair.pawnID} 与Policy {pair.SurgeryPolicy?.label ?? "Unknown"} 的不兼容关联");
            //     }
            // }
        }

        private void RebuildPolicyToPawnsMap()
        {
            _policyToPawnsMap.Clear();

            Dictionary<int, SurgeryPolicy> pawnPolicyDict = _pawnPolicyPairs
                .GroupBy(pair => pair.pawnID)
                .ToDictionary(group => group.Key, group => group.First().SurgeryPolicy ?? NonePolicy);

            // 获取所有囚犯
            List<Pawn> allPrisoners = Find.Maps
                .SelectMany(map => map.mapPawns.PrisonersOfColony)
                .ToList();

            foreach (Pawn pawn in allPrisoners)
            {
                SurgeryPolicy policy = NonePolicy;
                if (pawnPolicyDict.TryGetValue(pawn.thingIDNumber, out SurgeryPolicy storedPolicy) &&
                    storedPolicy != null)
                {
                    policy = storedPolicy;
                }

                if (!_policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> pawnsSet))
                {
                    pawnsSet = new HashSet<Pawn>();
                    _policyToPawnsMap[policy] = pawnsSet;
                }

                pawnsSet.Add(pawn);
            }
        }

        public SurgeryPolicy GetDefaultPolicy()
        {
            return _defaultPolicy ?? NonePolicy;
        }

        // 获取所有的 SurgeryPolicy
        public List<SurgeryPolicy> GetAllSurgeryPolicy()
        {
            return _allSurgeryPolicy;
        }

        // 添加 SurgeryPolicy
        public void AddSurgeryPolicy(SurgeryPolicy policy)
        {
            _allSurgeryPolicy.Add(policy);
        }

        // 移除 SurgeryPolicy
        public void RemoveSurgeryPolicy(SurgeryPolicy policy)
        {
            _allSurgeryPolicy.Remove(policy);
        }

        // 设置 Pawn 的手术策略
        public bool SetPolicyForPawn(Pawn pawn, SurgeryPolicy policy)
        {
            SurgeryPolicy selfPolicy = policy;
            if (IsNullPolicy(policy))
            {
                selfPolicy = NonePolicy;
            }

            if (_policyToPawnsMap == null)
            {
                _policyToPawnsMap = new Dictionary<SurgeryPolicy, HashSet<Pawn>>();
            }

            _pawnPolicies.TryGetValue(pawn, out SurgeryPolicy oldPolicy);
            if (oldPolicy != null && _policyToPawnsMap.TryGetValue(oldPolicy, out HashSet<Pawn> oldPawns))
            {
                oldPawns.Remove(pawn);
            }

            _pawnPolicies[pawn] = selfPolicy;

            if (!_policyToPawnsMap.TryGetValue(selfPolicy, out HashSet<Pawn> pawnsSet))
            {
                pawnsSet = new HashSet<Pawn>();
                _policyToPawnsMap[policy] = pawnsSet;
            }

            pawnsSet.Add(pawn);
            return true;
        }

        // 获取 Pawn 的手术策略
        public SurgeryPolicy GetPolicyForPawn(Pawn pawn)
        {
            if (pawn != null && _pawnPolicies.TryGetValue(pawn, out SurgeryPolicy policy) && policy != null)
            {
                if (IsClearPolicy(policy))
                {
                    return ClearPolicy;
                }

                return policy;
            }

            return NonePolicy;
        }

        // 移除方法
        public void RemovePawn(Pawn pawn)
        {
            if (_pawnPolicies.ContainsKey(pawn))
            {
                SurgeryPolicy policy = _pawnPolicies[pawn];
                _pawnPolicies.Remove(pawn);

                if (_policyToPawnsMap != null && policy != null &&
                    _policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> pawnsSet))
                {
                    pawnsSet.Remove(pawn);
                }
            }
        }

        public IEnumerable<Pawn> GetAllPawns()
        {
            return _pawnPolicies.Keys.ToList();
        }

        public void SetDefaultSurgeryPolicy(SurgeryPolicy policy)
        {
            if (IsClearPolicy(policy))
            {
                return;
            }

            _defaultPolicy = policy;
        }

        // 给Pawn 应用默认的手术策略
        public void ApplyDefaultSurgeryPolicy(Pawn pawn)
        {
            SurgeryPolicy policy = _defaultPolicy ?? NonePolicy;
            SetPawnSurgeryPolicy(pawn, policy);
        }

        public SurgeryPolicy GetPawnSurgeryPolicy(Pawn pawn)
        {
            if (pawn == null)
            {
                return NonePolicy;
            }

            return GetPolicyForPawn(pawn);
        }

        public void SetPawnSurgeryPolicy(Pawn pawn, SurgeryPolicy policy)
        {
            // 确保 _policyToPawnsMap 被初始化
            if (_policyToPawnsMap == null)
            {
                _policyToPawnsMap = new Dictionary<SurgeryPolicy, HashSet<Pawn>>();
            }

            // 如果 policy 是 null 则清空该 Pawn 关联的 policy
            if (IsNullPolicy(policy))
            {
                bool ok1 = SetPolicyForPawn(pawn, NonePolicy);
                if (!ok1)
                {
                    return;
                }

                if (_policyToPawnsMap.TryGetValue(NonePolicy, out HashSet<Pawn> pawns))
                {
                    pawns.Add(pawn);
                }

                return;
            }

            // 检查是否已经是相同策略
            SurgeryPolicy currentPolicy = GetPolicyForPawn(pawn);

            if (currentPolicy == policy || (currentPolicy != null && currentPolicy.id == policy.id))
            {
                return;
            }

            if (IsClearPolicy(policy))
            {
                ClearSurgeryPolicyForPawn(pawn);
                return;
            }

            // 旧 Policy
            SurgeryPolicy oldPolicy = GetPolicyForPawn(pawn);
            if (!IsNonePolicy(oldPolicy))
            {
                if (_policyToPawnsMap.TryGetValue(oldPolicy, out HashSet<Pawn> oldPawns))
                {
                    oldPawns.Remove(pawn);
                }
            }

            bool ok2 = SetPolicyForPawn(pawn, policy);

            if (!ok2)
            {
                return;
            }

            if (!IsNonePolicy(policy))
            {
                if (!_policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> pawns))
                {
                    pawns = new HashSet<Pawn>();
                    _policyToPawnsMap[policy] = pawns;
                }

                pawns.Add(pawn);
            }

            // 自动更新手术任务
            UpdatePawnMedicalBills(pawn, policy);
        }

        public AcceptanceReport TryDeleteSurgeryPolicy(SurgeryPolicy policy)
        {
            if (IsNonePolicy(policy) || IsClearPolicy(policy))
            {
                return new AcceptanceReport("SurgeryPolicy_Delete_Report".Translate());
            }

            if (policy == _defaultPolicy)
            {
                return new AcceptanceReport("SurgeryPolicy_Delete_Default_Report".Translate());
            }

            // 检查该策略是否被 Pawn 使用
            if (_policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> pawns))
            {
                // 并且 获取 使用此策略的Pawn, 输出Pawn的名称
                string pawnNames = string.Join(", ", pawns.Select(p => p.Name));
                if (pawns.Count > 0)
                {
                    return new AcceptanceReport("SurgeryPolicy_WhenUseDelete_Report".Translate(pawnNames));
                }
            }

            RemoveSurgeryPolicy(policy);
            return true;
        }

        // 创建
        public SurgeryPolicy CreateSurgeryPolicy()
        {
            var policy = new SurgeryPolicy(GetAllSurgeryPolicy().Count + 1,
                $"{"SurgeryPolicy_TitleKey".Translate()}{GetAllSurgeryPolicy().Count + 1}");
            AddSurgeryPolicy(policy);
            return policy;
        }

        // 从全局模板导入为本地方案（深拷贝，分配新的本地 id，重名自动加序号）
        // 只在拷贝上做缺失 Def 的修复，原始全局模板不被修改
        public SurgeryPolicy ImportPolicy(SurgeryPolicy template)
        {
            if (template == null)
            {
                return null;
            }

            SurgeryPolicy copy = template.Clone();
            int removedRecipes = copy.RecipeFilter.RepairCopy(out bool raceMissing);

            int maxId = GetAllSurgeryPolicy()
                .Where(p => p != null)
                .Select(p => p.id)
                .DefaultIfEmpty(0)
                .Max();
            copy.id = maxId + 1;

            string baseLabel = template.label;
            string label = baseLabel;
            int suffix = 2;
            while (GetAllSurgeryPolicy().Any(p => p != null && p.label == label))
            {
                label = $"{baseLabel} ({suffix++})";
            }

            copy.label = label;
            AddSurgeryPolicy(copy);

            if (raceMissing)
            {
                Messages.Message("SurgeryPolicy_Templates_RaceMissing".Translate(),
                    MessageTypeDefOf.CautionInput, false);
            }

            if (removedRecipes > 0)
            {
                Messages.Message("SurgeryPolicy_Templates_RecipesMissing".Translate(removedRecipes),
                    MessageTypeDefOf.CautionInput, false);
            }

            return copy;
        }

        public void UpdatePawnMedicalBills(Pawn pawn, SurgeryPolicy policy)
        {
            if (policy == null)
            {
                return;
            }

            // 按囚犯自己的种族解析部位/过滤配方（方案可跨种族使用，不适用的内容自动跳过）
            ThingDef race = pawn?.def ?? policy.RecipeFilter.Race ?? RaceUtils.DefaultRace();

            if (!ShouldApplyPolicy(pawn))
            {
                return;
            }

            BillStack billStack = pawn?.health?.surgeryBills;
            if (billStack == null || IsNonePolicy(policy))
            {
                return;
            }

            List<RecipeFilterItem> items = policy.RecipeFilter.AllowedItems.ToList();

            if (policy.RecipeFilter.ApplyMode == SurgeryApplyMode.ReplaceAll)
            {
                // 清空所有现有 Bill
                billStack.Clear();
            }

            // 添加新的 Recipe（根据当前模式）
            foreach (RecipeFilterItem item in items)
            {
                if (policy.RecipeFilter.ApplyMode == SurgeryApplyMode.PartialUpdate &&
                    billStack.Bills.Any(b => b is Bill_Medical med && med.recipe == item.Recipe))
                {
                    continue; // 已存在，跳过
                }

                if (item.Recipe.targetsBodyPart)
                {
                    List<BodyPartRecord> selectedPartsWithRace = item.GetSelectedPartsWithRace(race);

                    if (selectedPartsWithRace != null && selectedPartsWithRace.Count > 0)
                    {
                        foreach (BodyPartRecord part in selectedPartsWithRace)
                        {
                            // 配方对当前囚犯/部位不适用时自动跳过（跨种族使用时过滤）
                            if (item.Recipe.AvailableOnNow((Thing)pawn, part))
                            {
                                HealthCardUtility.CreateSurgeryBill(pawn, item.Recipe, part);
                            }
                        }
                    }
                    else
                    {
                        var parts = item.Recipe.Worker.GetPartsToApplyOn(pawn, item.Recipe);

                        foreach (BodyPartRecord part in parts)
                        {
                            if (item.Recipe.AvailableOnNow((Thing)pawn, part))
                            {
                                HealthCardUtility.CreateSurgeryBill(pawn, item.Recipe, part);
                            }
                        }
                    }
                }
                else
                {
                    HealthCardUtility.CreateSurgeryBill(pawn, item.Recipe, null);
                }
            }
        }

        public void UpdatePawnsWithPolicy(SurgeryPolicy policy)
        {
            if (policy == null || !_policyToPawnsMap.TryGetValue(policy, out HashSet<Pawn> pawns))
                return;

            foreach (Pawn pawn in pawns)
            {
                // 不再按种族阻止：应用时由 UpdatePawnMedicalBills 按囚犯种族自动过滤
                UpdatePawnMedicalBills(pawn, policy);
            }
        }

        public void RefreshDirtyPolicies()
        {
            // 遍历 Pawn 检查是否为 囚犯 且 活着
            foreach (Pawn pawn in GetAllPawns())
            {
                if (!ShouldApplyPolicy(pawn))
                {
                    RemovePawnFromStorage(pawn);
                }
            }

            // 检查 DefaultPolicy 和 ClearPolicy
            NonePolicy.RenamableLabel = "None".Translate();
            ClearPolicy.RenamableLabel = "SurgeryPolicy_ClearPolicy".Translate();

            var changedPolicies = GetAllSurgeryPolicy().Where(p => p.IsDirty).ToList();

            foreach (var policy in changedPolicies)
            {
                UpdatePawnsWithPolicy(policy);
                policy.ClearDirty();
            }
        }

        // 清空某个 Pawn 的手术列表
        public void ClearSurgeryPolicyForPawn(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }

            SetPolicyForPawn(pawn, ClearPolicy);

            pawn.health.surgeryBills?.Clear();
        }


        // 移除 Pawn
        public void RemovePawnFromStorage(Pawn pawn)
        {
            if (pawn == null) return;

            // 1. 从策略存储中移除
            RemovePawn(pawn);

            pawn.health.surgeryBills?.Clear();
        }

        // 是否是 无
        public bool IsNonePolicy(SurgeryPolicy policy)
        {
            return policy == null || policy == NonePolicy || policy.id == NonePolicy.id;
        }

        // 是否是 null
        public bool IsNullPolicy(SurgeryPolicy policy)
        {
            return policy == null || policy.id == NonePolicy.id;
        }

        // 是否是清空所有手术
        public bool IsClearPolicy(SurgeryPolicy policy)
        {
            return policy != null && policy.id == ClearPolicy.id;
        }

        // 是否可以应用
        public bool ShouldApplyPolicy(Pawn pawn)
        {
            if (pawn == null || !Find.Maps.Any(map => map.mapPawns.PrisonersOfColony.Contains(pawn)))
            {
                return false;
            }

            return pawn.IsPrisonerOfColony && !pawn.Dead && !pawn.Destroyed;
        }
    }
}