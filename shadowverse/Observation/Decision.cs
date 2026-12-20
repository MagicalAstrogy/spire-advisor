// Adapted from AlphaDefect-Public v0.115.0 (MIT). See LICENSE.AlphaDefect.txt.
namespace SpireAdvisor.Forestcraft.Obs;

internal enum DecisionKind
{
    /// <summary>游戏在推进中却没有可做的决策：说明有未接管的选择入口，属于引擎缺陷。</summary>
    Stuck,
    Combat,
    CardSelect,
    CardReward,
    Bundle,
    Rewards,
    Event,
    RestSite,
    Shop,
    Treasure,
    /// <summary>事件里的小游戏（目前只有 Crystal Sphere）。</summary>
    Minigame,
    Map,
    GameOver,
}

/// <summary>候选项的动作类型（导出给训练端，数值只追加不改）。</summary>
internal enum ActionKind
{
    None = 0,
    EndTurn = 1,
    PlayCard = 2,        // A=手牌，B=目标生物（可无）
    UsePotion = 3,       // A=药水，B=目标生物（可无）
    DiscardPotion = 4,   // A=药水
    SelectCard = 5,      // A=卡牌（选牌界面中逐张选择）
    ConfirmSelection = 6,
    PickCardReward = 7,  // A=卡牌
    CardRewardAlt = 8,   // Key=替代项（跳过、重抽等）
    PickBundle = 9,      // A=卡包第一张牌，F0=卡包序号
    TakeReward = 10,     // A=奖励
    Leave = 11,
    EventOption = 12,    // A=事件选项
    RestOption = 13,     // A=休息处选项
    Buy = 14,            // A=商品（卡牌、遗物、药水或删牌），F0=价格
    MapMove = 15,        // A=地图节点
    PickRelic = 16,      // A=遗物
    SkipRelic = 17,
    MinigameCell = 18,   // F0=x，F1=y，F2=工具（0 小 1 大）
    FuseCard = 19,       // A=手牌（融合 / 手牌右键）
    EvolveCard = 20,     // A=手牌，B=进化后预览
    SuperEvolveCard = 21,// A=手牌，B=超进化后预览
    ClickAmulet = 22,    // A=护符球，B=源卡牌
    RightClickRelic = 23,// A=遗物
    RightClickPower = 24,// A=行动生物，B=目标，Key=能力，F0/F1/F2=层数/实例序号/行动者战斗 ID
    RightClickPotion = 25,// A=药水
}

// Observation references only. Actions are never executed by this build.
internal sealed record Choice(ActionKind Kind, object? A = null, object? B = null, string? Key = null,
    float F0 = 0, float F1 = 0, float F2 = 0);

internal sealed class Decision(DecisionKind kind)
{
    internal DecisionKind Kind { get; } = kind;
    internal List<Choice> Choices { get; } = new();
    internal int Selected { get; init; }
    internal List<(object Obj, Zone Zone, float Price)> Shown { get; } = new();
    internal List<(object Obj, float Price)> Locked { get; } = new();
}
