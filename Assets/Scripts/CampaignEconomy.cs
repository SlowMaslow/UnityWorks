using UnityEngine;

[CreateAssetMenu(menuName = "ClimbUp/Campaign Economy")]
public sealed class CampaignEconomy : ScriptableObject
{
    [Min(0)] public int firstFinish = 50;
    [Min(0)] public int extraStar = 15;

    public static CampaignEconomy Config => Resources.Load<CampaignEconomy>("CampaignEconomy");

    public void Apply(ref LevelResult result)
    {
        const int finish = 1 << (int)LevelConfig.StarTaskType.Complete;
        result.finishBonus = (result.newTasksMask & finish) != 0 ? Mathf.Max(0, firstFinish) : 0;
        result.starBonus = SaveSystem.CountBits(result.newTasksMask & ~finish) * Mathf.Max(0, extraStar);
    }
}
