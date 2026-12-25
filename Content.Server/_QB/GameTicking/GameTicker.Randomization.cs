// QB - Restore character randomization for the profile selected by MCQ.
using System.Linq;
using Content.Shared.CCVar;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Content.Shared.Random;
using Content.Shared.Random.Helpers;
using Content.Shared.Traits;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    public static readonly ProtoId<TraitPrototype> RandomCharacterTrait = "RandomCharacter";

    private HumanoidCharacterProfile RandomizeSpawnProfile(HumanoidCharacterProfile profile)
    {
        if (!_randomizeCharacters && !profile.TraitPreferences.Contains(RandomCharacterTrait))
            return profile;

        var randomized = _randomizeCharactersRandomViableSpecies
            ? HumanoidCharacterProfile.Random(false)
            : HumanoidCharacterProfile.RandomWithSpecies(PickRandomSpawnSpecies());

        if (_randomizeCharacters)
            return randomized;

        // The player opted into random appearance and keeps their chosen traits.
        foreach (var trait in profile.TraitPreferences)
            randomized = randomized.WithTraitPreference(trait, _prototypeManager);

        return randomized;
    }

    private string PickRandomSpawnSpecies()
    {
        var weightId = _cfg.GetCVar(CCVars.ICRandomSpeciesWeights);
        if (!string.IsNullOrEmpty(weightId))
            return _prototypeManager.Index<WeightedRandomSpeciesPrototype>(weightId).Pick(_robustRandom);

        var species = _prototypeManager.EnumeratePrototypes<SpeciesPrototype>()
            .Where(proto => proto.RoundStart)
            .Select(proto => proto.ID)
            .ToList();

        return species.Count == 0 ? SharedHumanoidAppearanceSystem.DefaultSpecies : _robustRandom.Pick(species);
    }
}
