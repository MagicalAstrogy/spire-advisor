// Adapted from AlphaDefect-Public v0.115.0 (MIT). See LICENSE.AlphaDefect.txt.
using MegaCrit.Sts2.Core.Models;

namespace SpireAdvisor.Forestcraft.Obs;

/// <summary>
/// 全局词表：字符串键 → 整数 ID。0 为填充，1 为未知。词表文件只追加、不重排，
/// 旧检查点里的 ID 永远指向同一个内容（版本更新时用于“手术”式扩展）。
/// 键的形式：模型为“类别.条目”（如 CARD.STRIKE_IRONCLAD），其他为“前缀:名字”（如 EVENTOPT:NEOW.pages.INITIAL.options.X）。
/// </summary>
internal static class Vocab
{
    public const int Pad = 0, Unknown = 1;
    private sealed class Table(Policy.ModelProfile profile)
    {
        internal readonly Dictionary<string,int> Ids = new(StringComparer.Ordinal);
        internal readonly Dictionary<string,int> Missing = new(StringComparer.Ordinal);
        internal Table Read()
        {
            using var file = Resource(profile.Vocabulary);
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(file));
            if (hash != profile.VocabHash) throw new InvalidDataException($"{profile.Title} vocabulary checksum mismatch");
            file.Position = 0;
            using var reader = new StreamReader(file);
            while (reader.ReadLine() is { } key) Ids.Add(key, Ids.Count);
            if (Ids.Count != profile.Size || Ids["<pad>"] != Pad || Ids["<unk>"] != Unknown)
                throw new InvalidDataException($"Invalid {profile.Title} vocabulary");
            if (profile == Policy.ModelProfile.Rune)
            {
                using var aliases = new StreamReader(Resource("Runecraft.aliases.txt"));
                while (aliases.ReadLine() is { } line)
                {
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
                    var pair = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    if (pair.Length != 2) throw new InvalidDataException("Invalid alias");
                    Ids[pair[0]] = Ids[pair[1]];
                }
            }
            return this;
        }

        private static Stream Resource(string name) => typeof(Vocab).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Missing {name}");
    }
    private static readonly Lazy<Table> Forest = new(() => new Table(Policy.ModelProfile.Forest).Read());
    private static readonly Lazy<Table> Rune = new(() => new Table(Policy.ModelProfile.Rune).Read());
    [ThreadStatic] private static bool _runecraft;
    internal static bool IsRune => _runecraft;
    internal readonly struct Scope(bool previous) : IDisposable
    {
        public void Dispose() => _runecraft = previous;
    }
    internal static Scope Use(Policy.ModelProfile profile)
    {
        var old = new Scope(_runecraft);
        _runecraft = profile == Policy.ModelProfile.Rune;
        return old;
    }
    private static Table Current => IsRune ? Rune.Value : Forest.Value;
    private static Dictionary<string,int> Ids => Current.Ids;
    internal static Dictionary<string,int> Missing => Current.Missing;
    public static void Load() { _ = Forest.Value; _ = Rune.Value; }

    public static int Id(string? key)
    {
        if (key == null) return Pad;
        if (Ids.TryGetValue(key, out int id)) return id;
        Missing[key] = Missing.GetValueOrDefault(key) + 1;
        return Unknown;
    }

    /// <summary>同 Id，但词表里没有时只返回 Unknown、不记进 Missing（头部 14）：给明知不在词表里、信息另有记录的键用
    /// （古神的遗物选项、建筑师对话、人偶房第二页、通用眩晕招式，见 Obs/Events.cs、Obs/Creatures.cs 的 F113）。</summary>
    public static int IdQuiet(string? key)
    {
        if (key == null) return Pad;
        return Ids.TryGetValue(key, out int id) ? id : Unknown;
    }

    public static string Model(AbstractModel m) => $"{m.Id.Category}.{m.Id.Entry}";
    // The rotation checkpoint was trained with the base Forestcraft entry. Leader
    // variants keep their actual card, relic, power, archetype and deck records.
    public static int Id(AbstractModel? m) => m switch
    {
        null => Pad,
        shadowversebydmod.Scripts.Characters.ForestcraftCharacterBase => Id("CHARACTER." + Policy.Weights.Character),
        shadowversebydmod.Scripts.Characters.RunecraftCharacterBase => Id("CHARACTER." + Policy.ModelProfile.Rune.Character),
        _ => Id(Model(m))
    };

    public static string EventOption(string textKey) => "EVENTOPT:" + textKey;
    public static string Rest(string optionId) => "REST:" + optionId;
    public static string Alt(string optionId) => "ALT:" + optionId.ToUpperInvariant();
    public static string Reward(string typeName) => "REWARD:" + typeName;
    public static string MapNode(string pointType) => "MAPNODE:" + pointType;
    public static string Intent(string intentType) => "INTENT:" + intentType;
    /// <summary>怪物招式：MOVE:怪物.招式状态 ID（招式 ID 只在同一个怪物内唯一）。</summary>
    public static string Move(AbstractModel monster, string stateId) => $"MOVE:{monster.Id.Entry}.{stateId}";
    public const string ShopRemoval = "SHOP:CARD_REMOVAL";
}
