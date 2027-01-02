using RimWorld;
using UnityEngine;
using Verse;

namespace PrisonerManagementPanel.Outfit;

// 囚犯面板用的着装方案窗口：“设为默认方案”只改囚犯默认值，不影响原版殖民者默认。
[StaticConstructorOnStartup]
public class Dialog_ManageApparelPolicies_Prisoner : Dialog_ManageApparelPolicies
{
    private static Texture2D InfoIcon;

    static Dialog_ManageApparelPolicies_Prisoner()
    {
        InfoIcon = TexButton.Info;
    }
    protected override string TitleKey => "PrisonerApparelPolicyTitle";

    protected override string TipKey => "PrisonerApparelPolicyTip";

    public Dialog_ManageApparelPolicies_Prisoner(ApparelPolicy policy) : base(policy)
    {
    }

    public override void DoWindowContents(Rect inRect)
    {
        base.DoWindowContents(inRect);
        AddInfoButton(new Rect(inRect.x, inRect.y, inRect.width, 32f));
    }

    private void AddInfoButton(Rect titleRect)
    {
        string titleText = TitleKey.Translate();
        Vector2 titleSize = Text.CalcSize(titleText);
        Rect infoButtonRect = new Rect(
            titleRect.x + titleSize.x + 5f + 48f,
            titleRect.y + (titleRect.height - 24f) / 2f,
            24f,
            24f
        );

        if (infoButtonRect.xMax > titleRect.xMax)
        {
            infoButtonRect.x = titleRect.xMax - 24f;
        }

        if (Widgets.ButtonImage(infoButtonRect, InfoIcon))
        {
            Find.WindowStack.Add(new Dialog_MessageBox(
                "PrisonerOutfitPolicy_Info".Translate(),
                "OK".Translate(),
                null,
                null,
                null,
                TitleKey.Translate()
            ));
        }
    }

    protected override ApparelPolicy GetDefaultPolicy()
    {
        return OutfitTrackerUtils.GetDefaultOutfitPolicy();
    }

    protected override void SetDefaultPolicy(ApparelPolicy policy)
    {
        OutfitTrackerUtils.SetDefaultOutfitPolicy(policy);
    }
}
