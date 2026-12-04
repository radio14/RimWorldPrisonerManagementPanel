using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PrisonerManagementPanel.Surgery;

// 全局手术方案模板库弹窗
public class Dialog_SurgeryTemplates : Window
{
    private readonly SurgeryPolicy _currentPolicy;
    private readonly Action<SurgeryPolicy> _onLoad;
    private readonly bool _saveMode;

    private readonly QuickSearchWidget _search = new QuickSearchWidget();
    private string _saveName = string.Empty;
    private Vector2 _scrollPosition;

    private const float EntryHeight = 40f;
    private const float FileNameLeftMargin = 8f;
    private const float FileNameRightMargin = 4f;
    private const float InteractButWidth = 100f;
    private const float InteractButHeight = 36f;
    private const float DeleteButSize = 36f;
    private const float NameTextFieldWidth = 400f;
    private const float NameTextFieldHeight = 35f;
    private const float NameTextFieldButtonSpace = 20f;

    public override Vector2 InitialSize => new Vector2(620f, 700f);

    public Dialog_SurgeryTemplates(SurgeryPolicy currentPolicy, Action<SurgeryPolicy> onLoad, bool saveMode)
    {
        _currentPolicy = currentPolicy;
        _onLoad = onLoad;
        _saveMode = saveMode;
        _saveName = saveMode ? (currentPolicy?.label ?? string.Empty) : string.Empty;

        doCloseButton = true;
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
        closeOnAccept = false;
        closeOnClickedOutside = true;
    }

    public override void DoWindowContents(Rect inRect)
    {
        List<SurgeryPolicy> templates = SurgeryTemplateLibrary.Templates
            .Where(t => !_search.filter.Active || _search.filter.Matches(t.label))
            .ToList();

        // 列表内容区域
        Rect viewRect = new Rect(0f, 0f, inRect.width - 16f, templates.Count * EntryHeight);

        // 搜索框
        Rect searchRect = inRect.LeftHalf();
        searchRect.height = 24f;
        _search.OnGUI(searchRect);

        Rect outRect = inRect;
        outRect.yMin = searchRect.yMax + 10f;
        outRect.yMax -= Window.CloseButSize.y + (_saveMode ? 53f : 0f) + 10f;

        if (templates.Count == 0)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(outRect, "SurgeryPolicy_Templates_Empty".Translate());
            Text.Anchor = TextAnchor.UpperLeft;
        }
        else
        {
            Widgets.BeginScrollView(outRect, ref _scrollPosition, viewRect);
            float num = 0f;
            int index = 0;
            foreach (SurgeryPolicy template in templates)
            {
                if (num + EntryHeight >= _scrollPosition.y && num <= _scrollPosition.y + outRect.height)
                {
                    DrawRow(template, num, viewRect.width, index % 2 == 1);
                }

                num += EntryHeight;
                index++;
            }

            Widgets.EndScrollView();
        }

        // 保存模式
        if (_saveMode)
        {
            DoTypeInField(inRect.TopPartPixels(inRect.height - Window.CloseButSize.y - 18f));
        }
    }

    private void DrawRow(SurgeryPolicy template, float y, float width, bool alt)
    {
        Rect row = new Rect(0f, y, width, EntryHeight);
        if (alt)
        {
            Widgets.DrawAltRect(row);
        }

        Widgets.BeginGroup(row);

        // 删除按钮
        Rect deleteRect = new Rect(row.width - DeleteButSize, (row.height - DeleteButSize) / 2f, DeleteButSize,
            DeleteButSize);
        if (Widgets.ButtonImage(deleteRect, TexButton.Delete, Color.white, GenUI.SubtleMouseoverColor))
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "ConfirmDelete".Translate(template.label),
                () => SurgeryTemplateLibrary.Remove(template),
                true));
        }

        TooltipHandler.TipRegion(deleteRect, "Delete".Translate());

        // 交互按钮：保存模式为「覆盖」，载入模式为「载入」
        Text.Font = GameFont.Small;
        Rect interactRect = new Rect(deleteRect.x - InteractButWidth, (row.height - InteractButHeight) / 2f,
            InteractButWidth, InteractButHeight);
        string interactLabel = _saveMode ? "OverwriteButton".Translate() : "SurgeryPolicy_Load".Translate();
        if (Widgets.ButtonText(interactRect, interactLabel))
        {
            if (_saveMode)
            {
                OverwriteTemplate(template);
            }
            else
            {
                LoadTemplate(template);
            }
        }

        // 名称
        GUI.color = new Color(1f, 1f, 0.6f);
        Rect nameRect = new Rect(FileNameLeftMargin, 0f, interactRect.x - FileNameLeftMargin - FileNameRightMargin,
            row.height);
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(nameRect, template.label.Truncate(nameRect.width * 1.8f));
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.UpperLeft;

        Widgets.EndGroup();
    }

    private void DoTypeInField(Rect rect)
    {
        Widgets.BeginGroup(rect);
        bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return;
        float y = rect.height - NameTextFieldHeight;
        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.MiddleLeft;
        GUI.SetNextControlName("SurgeryTemplateNameField");
        string name = Widgets.TextField(new Rect(5f, y, NameTextFieldWidth, NameTextFieldHeight), _saveName);
        if (GenText.IsValidFilename(name))
        {
            _saveName = name;
        }

        Rect saveRect = new Rect(NameTextFieldWidth + NameTextFieldButtonSpace, y,
            rect.width - NameTextFieldWidth - NameTextFieldButtonSpace, NameTextFieldHeight);
        if (Widgets.ButtonText(saveRect, "SurgeryPolicy_Save".Translate()) || enter)
        {
            if (_saveName.NullOrEmpty())
            {
                Messages.Message("NeedAName".Translate(), MessageTypeDefOf.RejectInput, false);
            }
            else
            {
                SaveCurrent();
            }
        }

        Text.Anchor = TextAnchor.UpperLeft;
        Widgets.EndGroup();
    }

    private void SaveCurrent()
    {
        if (_currentPolicy == null)
        {
            return;
        }

        SurgeryTemplateLibrary.AddFrom(_currentPolicy, _saveName);
        _saveName = string.Empty;
        SoundDefOf.Click.PlayOneShotOnCamera();
        Messages.Message("SurgeryPolicy_Templates_Saved".Translate(), MessageTypeDefOf.PositiveEvent, false);
    }

    private void LoadTemplate(SurgeryPolicy template)
    {
        if (_onLoad == null)
        {
            return;
        }

        SoundDefOf.Click.PlayOneShotOnCamera();
        _onLoad.Invoke(template);
        Close();
    }

    private void OverwriteTemplate(SurgeryPolicy template)
    {
        if (_currentPolicy == null)
        {
            return;
        }

        SurgeryTemplateLibrary.Overwrite(template, _currentPolicy);
        SoundDefOf.Click.PlayOneShotOnCamera();
        Messages.Message("SurgeryPolicy_Templates_Saved".Translate(), MessageTypeDefOf.PositiveEvent, false);
    }
}
