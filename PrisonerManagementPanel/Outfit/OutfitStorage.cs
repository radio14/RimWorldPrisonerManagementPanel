using System.Linq;
using RimWorld;
using Verse;

namespace PrisonerManagementPanel.Outfit;

// 只保存当前存档的新囚犯默认着装方案 id；方案本身仍由原版 outfitDatabase 保存。
[StaticConstructorOnStartup]
public class OutfitStorage : GameComponent
{
    public static OutfitStorage Instance { get; private set; }

    private int _dataVersion = 1;
    private int _defaultOutfitId = -1;

    public OutfitStorage()
    {
    }

    public OutfitStorage(Game game) : base()
    {
        Instance = this;
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref _dataVersion, "dataVersion", 1);
        Scribe_Values.Look(ref _defaultOutfitId, "defaultOutfitId", -1);
        _dataVersion = 1;
    }

    public int DefaultOutfitId => _defaultOutfitId;

    public ApparelPolicy GetDefaultOutfit()
    {
        OutfitDatabase db = Current.Game?.outfitDatabase;
        if (db == null || db.AllOutfits == null)
        {
            return null;
        }

        if (db.AllOutfits.Count == 0)
        {
            ApparelPolicy created = db.DefaultOutfit();
            _defaultOutfitId = created.id;
            return created;
        }

        ApparelPolicy existing = _defaultOutfitId >= 0
            ? db.AllOutfits.FirstOrDefault(o => o.id == _defaultOutfitId)
            : null;
        if (existing != null)
        {
            return existing;
        }

        ApparelPolicy fallback = db.AllOutfits[0];
        _defaultOutfitId = fallback.id;
        return fallback;
    }

    public void SetDefaultOutfit(ApparelPolicy policy)
    {
        if (policy == null)
        {
            return;
        }

        _defaultOutfitId = policy.id;
    }
}
