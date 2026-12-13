// QB - Profile Traits
using Content.Shared.Hands.Components;
using Content.Shared.Traits;
using Robust.Shared.Prototypes;
using Content.Shared.Body;
using Content.Shared.Preferences;

namespace Content.Server.Traits;

public sealed partial class TraitSystem
{
    /// <summary>
    /// Applies the traits selected in a character profile to a spawned humanoid.
    /// </summary>
    public void ApplyTraits(EntityUid mob, HumanoidCharacterProfile profile)
    {
        foreach (var traitId in profile.TraitPreferences)
        {
            if (!_prototypeManager.TryIndex<TraitPrototype>(traitId, out var traitPrototype))
            {
                Log.Error($"No trait found with ID {traitId}!");
                continue;
            }

            if (_whitelistSystem.IsWhitelistFail(traitPrototype.Whitelist, mob) ||
                _whitelistSystem.IsWhitelistPass(traitPrototype.Blacklist, mob))
                continue;

            // Skip traits if the player's mind has a blacklisted antagonist role. - QB
            if (traitPrototype.MindRoleBlacklist != null &&
                _mindSystem.TryGetMind(mob, out var mindId, out var mind) &&
                _roleSystem.MindHasRole((mindId, mind), traitPrototype.MindRoleBlacklist))
            {
                continue;
            }

            // Add components to the body or specified organ.
            if (traitPrototype.Organ != null)
            {
                if (TryComp<BodyComponent>(mob, out var body))
                {
                    foreach (var organ in body.Organs?.ContainedEntities ?? [])
                    {
                        if (_tagSystem.HasTag(organ, traitPrototype.Organ.Value))
                        {
                            EntityManager.AddComponents(organ, traitPrototype.Components);
                        }
                    }
                }
            }
            else if (traitPrototype.Components.Count > 0)
            {
                EntityManager.AddComponents(mob, traitPrototype.Components, false);
            }

            // Apply trait specials.
            foreach (var special in traitPrototype.Specials)
            {
                special.AfterEquip(mob);
            }

            // Give trait gear.
            if (traitPrototype.TraitGear == null)
                continue;

            if (!TryComp(mob, out HandsComponent? handsComponent))
                continue;

            var coords = Transform(mob).Coordinates;
            var inhandEntity = Spawn(traitPrototype.TraitGear, coords);

            _sharedHandsSystem.TryPickup(mob,
                inhandEntity,
                checkActionBlocker: false,
                handsComp: handsComponent);
        }
    }
}
