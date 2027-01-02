using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Outfit;

// 囚犯面板用的着装方案窗口：“设为默认方案”只改囚犯默认值，不影响原版殖民者默认。
public class Dialog_ManageApparelPolicies_Prisoner : Dialog_ManageApparelPolicies
{
    protected override string TitleKey => "PrisonerApparelPolicyTitle";

    protected override string TipKey => "PrisonerApparelPolicyTip";

    public Dialog_ManageApparelPolicies_Prisoner(ApparelPolicy policy) : base(policy)
    {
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
