using System.Collections.Generic;
using System.Linq;
using PrisonerManagementPanel.Structure;
using PrisonerManagementPanel.Utils;
using UnityEngine;
using Verse;
using RimWorld;
using Verse.Sound;

namespace PrisonerManagementPanel.Surgery
{
    // 移植自独立 SurgeryPolicy mod 的配方列表 UI：
    // 右侧列表改为平铺展示（身体部位配方逐行展开），搜索同时匹配配方名与部位名，
    // 整行点击添加；左侧已选列表带悬停高亮与删除图标。
    public static class RecipeFilterUI
    {
        public class UIState
        {
            public Vector2 leftScrollPosition;
            public Vector2 rightScrollPosition;
            public readonly QuickSearchWidget quickSearch = new QuickSearchWidget();
        }

        // 已选择的配方
        public static void DoSelectedRecipesList(
            Rect rect,
            RecipeFilterUI.UIState state,
            RecipeFilter filter)
        {
            Widgets.DrawMenuSection(rect);

            // 标题
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, 30f),
                "SurgeryPolicy_Selected".Translate());
            Text.Font = GameFont.Small;

            // 列表区域
            Rect listRect = new Rect(rect.x + 5f, rect.y + 35f, rect.width - 10f, rect.height - 40f);

            // 计算内容高度（只计算普通配方和具体部位操作）
            float contentHeight = filter.AllowedItems
                .Where(item =>
                    item.Recipe.defName != "RemoveBodyPart" || item.GetSelectedPartsWithRace(filter.Race).Count > 0)
                .Sum(item => 28f);

            Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, contentHeight);

            Widgets.BeginScrollView(listRect, ref state.leftScrollPosition, viewRect);
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(viewRect);

            // 创建要删除项的临时列表
            List<RecipeFilterItem> itemsToRemove = new List<RecipeFilterItem>();

            foreach (var item in filter.AllowedItems.ToList()) // 使用 ToList() 创建副本避免枚举时修改
            {
                // 添加null检查
                if (item == null || item.Recipe == null)
                {
                    // 如果配方项或配方为null，标记为待删除
                    itemsToRemove.Add(item);
                    continue;
                }

                // 跳过未选择具体部位的"移除身体部位"项
                if (item.Recipe.defName == "RemoveBodyPart" && item.GetSelectedPartsWithRace(filter.Race).Count == 0)
                    continue;

                listing.Gap(4f);
                Rect rowRect = listing.GetRect(24f);

                string displayLabel = GetDisplayLabel(item, filter.Race);

                if (displayLabel != null)
                {
                    // 绘制带有删除图标的配方项
                    DrawSelectedRecipeWithIcon(rowRect, displayLabel, item, itemsToRemove);
                }
            }

            listing.End();
            Widgets.EndScrollView();

            // 在枚举结束后删除项
            foreach (var item in itemsToRemove)
            {
                filter.RemoveItem(item);
            }
        }

        private static void DrawSelectedRecipeWithIcon(Rect rect, string label, RecipeFilterItem item,
            List<RecipeFilterItem> itemsToRemove)
        {
            // 绘制高亮效果
            Widgets.DrawHighlightIfMouseover(rect);

            // 绘制标签
            Rect labelRect = new Rect(
                rect.x + 10f,
                rect.y,
                rect.width - 44f,
                rect.height
            );

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, label);
            Text.Anchor = TextAnchor.UpperLeft;

            // 绘制删除图标
            Rect deleteIconRect = new Rect(
                rect.x + rect.width - 24f,
                rect.y + (rect.height - 24f) / 2f,
                24f,
                24f
            );

            if (Widgets.ButtonImage(deleteIconRect, TexButton.Delete))
            {
                itemsToRemove.Add(item);
                SoundDefOf.Click.PlayOneShotOnCamera();
            }

            // 整行点击无操作（避免意外删除）
            Widgets.ButtonInvisible(rect, false);
        }

        // 全部
        public static void DoAllRecipesList(
            Rect rect,
            RecipeFilterUI.UIState state,
            RecipeFilter filter,
            SurgeryPolicy policy,
            RecipeFilter globalFilter = null,
            IEnumerable<RecipeDef> forceHiddenDefs = null)
        {
            Widgets.DrawMenuSection(rect);

            // 搜索框
            Rect searchRect = new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, 24f);
            state.quickSearch.OnGUI(searchRect);

            // 列表区域
            Rect listRect = new Rect(rect.x + 5f, rect.y + 30f, rect.width - 10f, rect.height - 35f);

            // 计算内容高度
            float contentHeight = CalculateAllRecipesHeight(state.quickSearch.filter, forceHiddenDefs, filter);
            Log.Message($"[PMP-DEBUG] contentHeight={contentHeight} searchActive={state.quickSearch.filter.Active} recipeCount={PawnSurgeryPolicyStorage.AllRecipes.Count()}");
            Rect viewRect = new Rect(0f, 0f, listRect.width - 16f, contentHeight);

            Widgets.BeginScrollView(listRect, ref state.rightScrollPosition, viewRect);

            Listing_Standard listing = new Listing_Standard();
            listing.Begin(viewRect);

            DrawFlatRecipeList(listing, state, filter, policy, forceHiddenDefs);

            listing.End();
            Widgets.EndScrollView();
        }

        private static void DrawFlatRecipeList(Listing_Standard listing, UIState state, RecipeFilter filter,
            SurgeryPolicy policy, IEnumerable<RecipeDef> forceHiddenDefs)
        {
            int normalRows = 0;
            int partRows = 0;

            foreach (RecipeDef recipe in PawnSurgeryPolicyStorage.AllRecipes)
            {
                // 过滤隐藏项
                if (forceHiddenDefs != null && forceHiddenDefs.Contains(recipe))
                    continue;

                if (recipe.defName == "RemoveBodyPart" ||
                    recipe.targetsBodyPart && recipe.appliedOnFixedBodyParts.Count != 0)
                {
                    // 对于需要选择身体部位的配方，显示所有可能的身体部位选项
                    partRows += DrawBodyPartOptions(listing, recipe, filter, policy, state.quickSearch.filter);
                }
                else
                {
                    // 搜索过滤（普通配方）
                    if (state.quickSearch.filter.Active && !state.quickSearch.filter.Matches(recipe.LabelCap))
                        continue;

                    // 普通配方直接添加
                    listing.Gap(4f);
                    Rect rowRect = listing.GetRect(24f);
                    normalRows++;

                    // 绘制带有图标的配方项
                    DrawRecipeWithIcon(rowRect, recipe, filter, policy);
                }
            }

            Log.Message($"[PMP-DEBUG] drawnRows normal={normalRows} parts={partRows} total={normalRows + partRows}");
        }

        private static void DrawRecipeWithIcon(Rect rect, RecipeDef recipe, RecipeFilter filter, SurgeryPolicy policy)
        {
            // 绘制高亮效果
            Widgets.DrawHighlightIfMouseover(rect);

            // 绘制标签
            Rect labelRect = new Rect(
                10,
                rect.y,
                rect.width - 60f,
                rect.height
            );

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, recipe.LabelCap);
            Text.Anchor = TextAnchor.UpperLeft;

            // 处理点击事件
            if (Widgets.ButtonInvisible(rect, false))
            {
                filter.AddItem(new RecipeFilterItem { Recipe = recipe });
                policy.MarkDirty();
                SoundDefOf.Click.PlayOneShotOnCamera();
            }
        }

        private static int DrawBodyPartOptions(Listing_Standard listing, RecipeDef recipe, RecipeFilter filter,
            SurgeryPolicy policy, QuickSearchFilter searchFilter)
        {
            int rows = 0;
            ThingDef selectedRace = filter.Race;
            IEnumerable<BodyPartRecord> bodyParts = BodyPartUtils.GetAllBodyPartsForRace(selectedRace);

            if (recipe.defName == "RemoveBodyPart")
            {
                foreach (BodyPartRecord part in bodyParts)
                {
                    // 过滤不可移除的部位
                    if (BodyPartUtils.IsUnremovable(part))
                    {
                        continue;
                    }

                    // 搜索过滤（包含身体部位名称）
                    string combinedLabel = $"{recipe.LabelCap}({part.LabelCap})";
                    if (searchFilter.Active && !searchFilter.Matches(combinedLabel))
                        continue;

                    listing.Gap(4f);
                    Rect partRect = listing.GetRect(24f);
                    rows++;

                    // 显示配方名称+身体部位名称
                    DrawBodyPartRecipeWithIcon(partRect, recipe, part, combinedLabel, filter, policy);
                }

                return rows;
            }

            foreach (BodyPartRecord part in bodyParts)
            {
                // 检查部位是否适用当前配方
                if (IsPartValidForRecipe(recipe, part))
                {
                    // 搜索过滤（包含身体部位名称）
                    string combinedLabel = $"{recipe.LabelCap}({part.LabelCap})";
                    if (searchFilter.Active && !searchFilter.Matches(combinedLabel))
                        continue;

                    listing.Gap(4f);
                    Rect partRect = listing.GetRect(24f);
                    rows++;

                    DrawBodyPartRecipeWithIcon(partRect, recipe, part, combinedLabel, filter, policy);
                }
            }

            return rows;
        }

        private static void DrawBodyPartRecipeWithIcon(Rect rect, RecipeDef recipe, BodyPartRecord part, string label,
            RecipeFilter filter, SurgeryPolicy policy)
        {
            // 绘制高亮效果
            Widgets.DrawHighlightIfMouseover(rect);

            // 绘制标签
            Rect labelRect = new Rect(
                10,
                rect.y,
                rect.width,
                rect.height
            );

            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, label);
            Text.Anchor = TextAnchor.UpperLeft;

            // 处理点击事件
            if (Widgets.ButtonInvisible(rect, false))
            {
                // 创建新的配方项（每个部位单独添加）
                RecipeFilterItem addItem = new RecipeFilterItem();
                addItem.Recipe = recipe;
                addItem.SetSelectedParts(new List<BodyPartRecord> { part });
                filter.AddItem(addItem);
                policy.MarkDirty();
                SoundDefOf.Click.PlayOneShotOnCamera();
            }
        }

        private static float CalculateAllRecipesHeight(
            QuickSearchFilter searchFilter,
            IEnumerable<RecipeDef> forceHiddenDefs,
            RecipeFilter filter)
        {
            HashSet<RecipeDef> hiddenDefsSet = forceHiddenDefs?.ToHashSet();

            float height = 0f;

            foreach (RecipeDef recipe in PawnSurgeryPolicyStorage.AllRecipes)
            {
                if (hiddenDefsSet != null && hiddenDefsSet.Contains(recipe))
                    continue;

                // 计算普通配方行高
                if (recipe.defName != "RemoveBodyPart" &&
                    (!recipe.targetsBodyPart || recipe.appliedOnFixedBodyParts.Count == 0))
                {
                    // 搜索过滤（普通配方）
                    if (searchFilter.Active && !searchFilter.Matches(recipe.LabelCap))
                        continue;

                    height += 28f; // 每行高度
                }
                else
                {
                    // 计算需要选择身体部位的配方高度
                    ThingDef selectedRace = filter.Race;
                    IEnumerable<BodyPartRecord> bodyParts = BodyPartUtils.GetAllBodyPartsForRace(selectedRace);

                    int validPartCount = 0;
                    if (recipe.defName == "RemoveBodyPart")
                    {
                        foreach (BodyPartRecord part in bodyParts)
                        {
                            // 过滤不可移除的部位
                            if (BodyPartUtils.IsUnremovable(part))
                                continue;

                            // 搜索过滤（包含身体部位名称）
                            string combinedLabel = $"{recipe.LabelCap}({part.LabelCap})";
                            if (searchFilter.Active && !searchFilter.Matches(combinedLabel))
                                continue;

                            validPartCount++;
                        }
                    }
                    else
                    {
                        foreach (BodyPartRecord part in bodyParts)
                        {
                            // 检查部位是否适用当前配方
                            if (!IsPartValidForRecipe(recipe, part))
                                continue;

                            // 搜索过滤（包含身体部位名称）
                            string combinedLabel = $"{recipe.LabelCap}({part.LabelCap})";
                            if (searchFilter.Active && !searchFilter.Matches(combinedLabel))
                                continue;

                            validPartCount++;
                        }
                    }

                    // 每个有效身体部位一行
                    height += 28f * validPartCount;
                }
            }

            return height;
        }

        // 检查身体部位是否适用于配方
        private static bool IsPartValidForRecipe(RecipeDef recipe, BodyPartRecord part)
        {
            // 1. 检查配方直接指定的部位
            if (recipe.appliedOnFixedBodyParts.Contains(part.def))
                return true;

            // 2. 检查部位分组
            foreach (BodyPartGroupDef group in recipe.appliedOnFixedBodyPartGroups)
            {
                if (part.groups.Contains(group))
                    return true;
            }

            return false;
        }

        // 名称显示
        private static string GetDisplayLabel(RecipeFilterItem item, ThingDef race)
        {
            if (item == null || item.Recipe == null)
            {
                return null;
            }

            // 使用GetSelectedPartsWithRace方法获取特定种族的身体部位
            var selectedParts = item.GetSelectedPartsWithRace(race);
            if (item.Recipe.targetsBodyPart && selectedParts != null && selectedParts.Count > 0)
            {
                var firstPart = selectedParts.First();
                if (firstPart != null)
                {
                    return
                        $"{item.Recipe.LabelCap}({firstPart.customLabel ?? firstPart.def?.label ?? "Unknown"})";
                }
            }

            return item.Recipe.LabelCap;
        }
    }
}
