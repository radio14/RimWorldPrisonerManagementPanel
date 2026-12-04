using System;
using System.Collections.Generic;
using System.Linq;
using PrisonerManagementPanel.Utils;
using RimWorld;
using Verse;
using UnityEngine;
using Verse.Sound;

namespace PrisonerManagementPanel.Surgery;

[StaticConstructorOnStartup]
public class Dialog_ManageSurgeryPolicies(SurgeryPolicy policy) : Dialog_ManagePolicies<SurgeryPolicy>(policy)
{
    private static Texture2D InfoIcon;
    private readonly RecipeFilterUI.UIState _recipeFilterState = new RecipeFilterUI.UIState();

    private static RecipeFilter _surgeryGlobalFilter;

    public static RecipeFilter SurgeryGlobalFilter
    {
        get
        {
            if (_surgeryGlobalFilter == null)
            {
                _surgeryGlobalFilter = new RecipeFilter();
            }

            return _surgeryGlobalFilter;
        }
    }

    static Dialog_ManageSurgeryPolicies()
    {
        InfoIcon = TexButton.Info;
    }

    protected override string TitleKey => "SurgeryPolicy_TitleKey";

    protected override string TipKey => "SurgeryPolicy_TipKey";

    public override Vector2 InitialSize => new Vector2(860f, 700f);

    public override void DoWindowContents(Rect inRect)
    {
        // 先调用基类方法绘制窗口内容
        base.DoWindowContents(inRect);

        // 添加信息按钮在标题旁
        Rect titleRect = new Rect(inRect.x, inRect.y, inRect.width, 32f);
        AddInfoButton(titleRect);

        // 全局模板库相关按钮
        DrawTemplateButtons(inRect, titleRect);
    }

    private const float TemplateButtonWidth = 110f;
    private const float TemplateButtonHeight = 26f;
    private const float TemplateButtonGap = 6f;

    // 绘制全局模板库按钮：
    // - 「载入为新配置」始终显示在右上角
    // - 「载入」「保存」仅在选中玩家自定义方案时出现（无 / 清空所有手术不可替换或修改）
    private void DrawTemplateButtons(Rect inRect, Rect titleRect)
    {
        GameFont prevFont = Text.Font;
        Text.Font = GameFont.Small;

        try
        {
            float y = titleRect.y + (titleRect.height - TemplateButtonHeight) / 2f;
            // 右上角留出关闭按钮（X）的位置
            float right = inRect.xMax - 34f;

            PawnSurgeryPolicyStorage storage = PawnSurgeryPolicyStorage.Instance;
            bool isCustomPolicy = SelectedPolicy != null
                                  && storage != null
                                  && !storage.IsNonePolicy(SelectedPolicy)
                                  && !storage.IsClearPolicy(SelectedPolicy);

            Rect loadAsNewRect = new Rect(right - TemplateButtonWidth, y, TemplateButtonWidth, TemplateButtonHeight);
            if (Widgets.ButtonText(loadAsNewRect, "SurgeryPolicy_LoadAsNew".Translate()))
            {
                // 从全局模板库载入为新方案
                Find.WindowStack.Add(new Dialog_SurgeryTemplates(
                    isCustomPolicy ? SelectedPolicy : null,
                    template =>
                    {
                        if (storage == null)
                        {
                            return;
                        }

                        SurgeryPolicy local = storage.ImportPolicy(template);
                        if (local != null)
                        {
                            SelectedPolicy = local;
                        }
                    },
                    false));
            }

            if (!isCustomPolicy)
            {
                return;
            }

            Rect loadRect = new Rect(loadAsNewRect.x - TemplateButtonGap - TemplateButtonWidth, y,
                TemplateButtonWidth, TemplateButtonHeight);
            if (Widgets.ButtonText(loadRect, "SurgeryPolicy_Load".Translate()))
            {
                // 从全局模板库载入并覆盖当前选中方案
                Find.WindowStack.Add(new Dialog_SurgeryTemplates(
                    SelectedPolicy,
                    template =>
                    {
                        SurgeryPolicy copy = template.Clone();
                        int removedRecipes = copy.RecipeFilter.RepairCopy(out bool raceMissing);

                        SelectedPolicy.RecipeFilter = copy.RecipeFilter;
                        SelectedPolicy.MarkDirty();
                        storage.RefreshDirtyPolicies();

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
                    },
                    false));
            }

            Rect saveRect = new Rect(loadRect.x - TemplateButtonGap - TemplateButtonWidth, y,
                TemplateButtonWidth, TemplateButtonHeight);
            if (Widgets.ButtonText(saveRect, "SurgeryPolicy_Save".Translate()))
            {
                // 打开保存弹窗，把当前方案存入全局模板库
                Find.WindowStack.Add(new Dialog_SurgeryTemplates(SelectedPolicy, null, true));
            }
        }
        finally
        {
            Text.Font = prevFont;
        }
    }

    public override void PreOpen()
    {
        base.PreOpen();
        this._recipeFilterState.quickSearch.Reset();
    }

    public override void PreClose()
    {
        base.PreClose();
        // 确保所有策略变更都同步到管理器
        PawnSurgeryPolicyStorage.Instance.RefreshDirtyPolicies();
    }

    protected override SurgeryPolicy CreateNewPolicy()
    {
        return PawnSurgeryPolicyStorage.Instance.CreateSurgeryPolicy();
    }

    protected override SurgeryPolicy GetDefaultPolicy()
    {
        return PawnSurgeryPolicyStorage.Instance.GetDefaultPolicy();
    }

    protected override void SetDefaultPolicy(SurgeryPolicy policy)
    {
        PawnSurgeryPolicyStorage.Instance.SetDefaultSurgeryPolicy(policy);
    }

    protected override AcceptanceReport TryDeletePolicy(SurgeryPolicy policy)
    {
        return PawnSurgeryPolicyStorage.Instance.TryDeleteSurgeryPolicy(policy);
    }

    protected override List<SurgeryPolicy> GetPolicies()
    {
        return PawnSurgeryPolicyStorage.Instance.GetAllSurgeryPolicy();
    }

    protected override void DoContentsRect(Rect rect)
    {
        if (PawnSurgeryPolicyStorage.Instance.IsNonePolicy(this.SelectedPolicy))
        {
            Text.Font = GameFont.Medium;
            string text = "SurgeryPolicy_NonePolicy_Info".Translate();
            Text.WordWrap = true;
            float textHeight = Text.CalcHeight(text, rect.width - 10f);
            Rect labelRect = new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, textHeight);
            Widgets.Label(labelRect, text);
            Text.Font = GameFont.Small;
            Text.WordWrap = true;
            return;
        }

        if (PawnSurgeryPolicyStorage.Instance.IsClearPolicy(this.SelectedPolicy))
        {
            Text.Font = GameFont.Medium;
            string text = "SurgeryPolicy_ClearPolicy_Info".Translate();
            Text.WordWrap = true;
            float textHeight = Text.CalcHeight(text, rect.width - 10f);
            Rect labelRect = new Rect(rect.x + 5f, rect.y + 5f, rect.width - 10f, textHeight);
            Widgets.Label(labelRect, text);
            Text.Font = GameFont.Small;
            Text.WordWrap = true;
            return;
        }

        // 显示 ApplyMode 设置区域
        Rect modeRect = new Rect(rect.x, rect.y, rect.width, 60f);
        DoApplyModeSelection(modeRect, SelectedPolicy);
        rect.y += 60f;
        rect.height -= 60f;

        // 显示种族选择区域
        Rect raceRect = new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, 24f);
        DoRaceSelection(raceRect, SelectedPolicy);
        rect.y += 30f;
        rect.height -= 30f;

        Rect left;
        Rect right;
        rect.SplitVerticallyWithMargin(out left, out right, 10f);
        RecipeFilterUI.DoSelectedRecipesList(left, this._recipeFilterState, this.SelectedPolicy.RecipeFilter);
        RecipeFilterUI.DoAllRecipesList(right, this._recipeFilterState, this.SelectedPolicy.RecipeFilter,
            this.SelectedPolicy);
    }

    private void DoApplyModeSelection(Rect rect, SurgeryPolicy policy)
    {
        Rect titleRect = rect.TopPart(0.4f);
        Widgets.Label(titleRect, "SurgeryApplyMode_ApplyModeSelection_Title".Translate());

        Rect buttonsRect = rect.BottomPart(0.6f);
        float buttonWidth = (buttonsRect.width / Enum.GetValues(typeof(SurgeryApplyMode)).Length) - 12f;

        Listing_Standard listing = new Listing_Standard();
        listing.ColumnWidth = buttonWidth;
        listing.Begin(buttonsRect);

        foreach (SurgeryApplyMode mode in Enum.GetValues(typeof(SurgeryApplyMode)))
        {
            string label = mode.GetLabel();
            bool selected = policy.RecipeFilter.ApplyMode == mode;

            listing.Gap(4f);

            Rect optionRect = listing.GetRect(Text.LineHeight);

            TooltipHandler.TipRegion(optionRect, mode.GetTipSignal());

            if (Widgets.RadioButtonLabeled(optionRect, label, selected))
            {
                policy.RecipeFilter.ApplyMode = mode;
            }
        }

        listing.End();
    }

    // 种族选择功能
    private void DoRaceSelection(Rect rect, SurgeryPolicy policy)
    {
        // 获取所有种族
        List<ThingDef> allRaces = RaceUtils.GetAllRaces().ToList();
        ThingDef selectedRace = policy.RecipeFilter.Race;

        // 如果还没有选择种族，选择第一个人类种族或默认人类
        if (selectedRace == null)
        {
            selectedRace = RaceUtils.DefaultRace();
        }

        string selectedRaceLabel = selectedRace?.label ?? "Select Race";

        // 使用原版Dropdown组件
        Widgets.Dropdown<ThingDef, ThingDef>(
            rect,
            selectedRace,
            (race) => race,
            (race) => GenerateRaceMenu(allRaces, policy),
            selectedRaceLabel
        );
    }
    
    // 生成种族选择菜单
    private IEnumerable<Widgets.DropdownMenuElement<ThingDef>> GenerateRaceMenu(List<ThingDef> allRaces, SurgeryPolicy policy)
    {
        foreach (ThingDef race in allRaces)
        {
            yield return new Widgets.DropdownMenuElement<ThingDef>()
            {
                option = new FloatMenuOption(race.label, () =>
                {
                    // 检查选择的种族是否与当前种族不同
                    if (policy.RecipeFilter.Race != race)
                    {
                        // 如果不同，清空之前选择的身体部位
                        policy.RecipeFilter.ClearItems();
                        // 更新选择的种族
                        policy.RecipeFilter.Race = race;
                    }
                    SoundDefOf.Click.PlayOneShotOnCamera();
                }),
                payload = race
            };
        }
    }

    private void AddInfoButton(Rect titleRect)
    {
        // 获取标题文本的实际宽度
        string titleText = TitleKey.Translate();
        Vector2 titleSize = Text.CalcSize(titleText);

        // 计算按钮位置 (紧邻标题文本右侧)
        Rect infoButtonRect = new Rect(
            titleRect.x + titleSize.x + 5f + 48f, // 标题文本右侧5px + 24自身宽度
            titleRect.y + (titleRect.height - 24f) / 2f, // 垂直居中
            24f,
            24f
        );

        // 确保按钮不会超出窗口边界
        if (infoButtonRect.xMax > titleRect.xMax)
        {
            infoButtonRect.x = titleRect.xMax - 24f;
        }

        // 绘制信息按钮
        if (Widgets.ButtonImage(infoButtonRect, InfoIcon))
        {
            // 打开提示弹窗
            Find.WindowStack.Add(new Dialog_MessageBox(
                "SurgeryPolicy_Info".Translate(),
                "OK".Translate(),
                null,
                null,
                null,
                TitleKey.Translate()
            ));
        }
    }
}