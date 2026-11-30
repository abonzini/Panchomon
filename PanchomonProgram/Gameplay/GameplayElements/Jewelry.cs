using Gameplay.GameEngine;
using Utilities;

namespace Gameplay.GameplayElements
{
    public class Jewelry : GameplayElement
    {
        PokemonType _jewelryAssociatedType = PokemonType.NONE;
        // Some effects
        public Func<int> GetImpMultiplier { get; set; } = delegate () { return 1; }; // Implementation for get weekly stat boosts (jewelry)
        Action<Jewelry, TrainerInstance> _applyStatBoostsHook { get; set; } = delegate (Jewelry jewelry, TrainerInstance trainer) { }; // Implementation for Jewelry to apply the stat boosts
        public void ApplyStatBoosts(TrainerInstance trainer)
        {
            _applyStatBoostsHook(this, trainer);
        }

        // Massive list of all of them and their effects (less friendly than storing in Json but allow for complex behaviours)
        public static IEnumerable<Jewelry> GetAllJewelry()
        {
            Console.WriteLine("Getting all Jewelries");
            // Amulet coin, while equipped, all IMP gains are doubled
            yield return new Jewelry()
            {
                Name = "Amulet Coin",
                _description = "All IMP gains are doubled as long as this is equipped.",
                GetImpMultiplier = () => { return GameplayElementsContainer.GameplayElementsContainer.AMULET_COIN_IMP_MULT; }
            };
            // Also the basic pendants, boost stats by 10% of all X-type mons for each X-type mon in lineup
            foreach (PokemonType type in Enum.GetValues<PokemonType>())
            {
                string typeString = (type == PokemonType.NONE) ? GameplayElementsContainer.GameplayElementsContainer.GENERIC_TYPE_STRING : GeneralUtilities.ApaCapitalize(type.ToString());
                yield return new Jewelry()
                {
                    Name = $"{typeString} Pendant",
                    _description = $"This week, all {typeString}-type Pokemon in your party gain a 5% boost to their stats per each {typeString}-type Pokemon in the party.",
                    _jewelryAssociatedType = type,
                    _applyStatBoostsHook = (jewelry, trainer) =>
                    {
                        PokemonType type = jewelry._jewelryAssociatedType;
                        int monNumber = trainer.PokemonInTeam.Where(p => p.AssociatedEntity.Species.Types.Contains(type)).Count(); // How many mons in the whole party, don't check living or dead
                        foreach (PokemonInstance mon in trainer.PokemonInTeam.Where(p => p.AssociatedEntity.Species.Types.Contains(type)))
                        {
                            for (int i = 0; i < mon.FixedStatMult.Length; i++)
                            {
                                mon.FixedStatMult[i] *= 1 + (0.05 * monNumber); // 5% per, total of 50% in extreme monotypes
                            }
                        }
                    }
                };
                yield return new Jewelry()
                {
                    Name = $"{typeString} Earrings",
                    _jewelryAssociatedType = type,
                    _description = $"This week, all {typeString}-type Pokemon in your party gain a 15% boost to their Defense and Special Defense.",
                    _applyStatBoostsHook = (jewelry, trainer) =>
                    {
                        foreach (PokemonInstance mon in trainer.PokemonInTeam.Where(p => p.AssociatedEntity.Species.Types.Contains(jewelry._jewelryAssociatedType)))
                        {
                            for (int i = 0; i < mon.FixedStatMult.Length; i++)
                            {
                                // Give 15% boosts
                                mon.FixedStatMult[(int)MonStat.DEF] *= 1.15;
                                mon.FixedStatMult[(int)MonStat.SPDEF] *= 1.15;
                            }
                        }
                    }
                };
                yield return new Jewelry()
                {
                    Name = $"{typeString} Ring",
                    _jewelryAssociatedType = type,
                    _description = $"This week, all {typeString}-type Pokemon in your party gain a 15% boost to their Attack and Special Attack.",
                    _applyStatBoostsHook = (jewelry, trainer) =>
                    {
                        foreach (PokemonInstance mon in trainer.PokemonInTeam.Where(p => p.AssociatedEntity.Species.Types.Contains(jewelry._jewelryAssociatedType)))
                        {
                            for (int i = 0; i < mon.FixedStatMult.Length; i++)
                            {
                                // Give 15% boosts
                                mon.FixedStatMult[(int)MonStat.ATK] *= 1.15;
                                mon.FixedStatMult[(int)MonStat.SPATK] *= 1.15;
                            }
                        }
                    }
                };
            }
        }
    }
}
