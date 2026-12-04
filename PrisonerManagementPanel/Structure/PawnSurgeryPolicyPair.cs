using System;
using PrisonerManagementPanel.Surgery;
using Verse;

namespace PrisonerManagementPanel.Structure;

[Serializable]
public class PawnSurgeryPolicyPair : IExposable
{
    public int pawnID;

    // 只保存策略 id。SurgeryPolicy 是普通对象（非 Thing/Def），
    // 用 Scribe_References 存引用读档时无法解析，会全部变成 null。
    public int policyID = -1;

    // 运行时从 _allSurgeryPolicy 按 id 解析出的实例，不参与序列化
    public SurgeryPolicy SurgeryPolicy;

    public void ExposeData()
    {
        Scribe_Values.Look(ref pawnID, "pawnID");
        Scribe_Values.Look(ref policyID, "policyID", -1);
    }
}
