using MegaCrit.Sts2.Core.Models;
using shadowversebydmod.Scripts.Characters;
using SpireAdvisor.Forestcraft.Policy;

namespace SpireAdvisor.Advisor;

internal static class ModelManager
{
    internal static ModelProfile? For(CharacterModel hero) => hero switch
    {
        ForestcraftCharacterBase => ModelProfile.Forest,
        RunecraftCharacterBase => ModelProfile.Rune,
        _ => null
    };

    // Read just the active slot. The other model may be absent or broken.
    internal static IModelBackend Load(ModelProfile profile) =>
        profile.Load(Entry.Storage.ReadModFolderText("models.json")
            ?? throw new InvalidDataException("Missing models.json"), Entry.Storage.ReadModFolderBytes, Log.Warn);
}
