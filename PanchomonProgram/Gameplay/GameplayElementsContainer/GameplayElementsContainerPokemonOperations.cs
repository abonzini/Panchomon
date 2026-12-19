using Gameplay.GameEngine;
using Gameplay.GameplayElements;
using Utilities;

namespace Gameplay.GameplayElementsContainer
{
    public partial class GameplayElementsContainer
    {
        /// <summary>
        /// Generates a random blank pokemon that can be later used as a template
        /// </summary>
        /// <param name="Species"></param>
        /// <returns></returns>
        PokemonEntity GenerateBlankPokemon(string Species)
        {
            bool isShiny = false;
            PokemonSpecies species;
            if (Species.Contains('★'))
            {
                isShiny = true;
                Species = Species.Split('★')[0].Trim(); // Get the actual species then
            }
            species = Dex[Species];
            return GenerateBlankPokemon(species, isShiny);
        }
        /// <summary>
        /// Generates a blank Pokemon template given a species and if it's shiny
        /// </summary>
        /// <param name="species">Species</param>
        /// <param name="isShiny">If shiny</param>
        /// <returns>A generated Pokemon Entity</returns>
        PokemonEntity GenerateBlankPokemon(PokemonSpecies species, bool isShiny)
        {
            PokemonEntity newPokemon = new PokemonEntity()
            {
                IsShiny = isShiny,
                Species = species,
                PokeBall = PokeBalls["Poke Ball"] // Use a default ball to avoid trouble
            };
            return newPokemon;
        }
        /// <summary>
        /// Full randomization of a Pokemon's battle stats and the sort, for the beginning of new games or when catching/fighting npcs
        /// </summary>
        /// <param name="mon">Mon to fully randomize (only battle stuff!)</param>
        /// <param name="rng">Rng to use</param>
        public void RandomizePokemon(PokemonEntity mon, Random rng)
        {
            // Naturally, some aspects like speices, nickname, pokeball are not changed here
            mon.Nature = GeneralUtilities.GetRandomPick([.. Natures.Values], rng);
            // Then moves, it's own moster
            RollPokemonMoves(mon, rng);
            // Then abilities, simpler
            List<Ability> availableAbilities = [.. mon.Species.Abilities];
            GeneralUtilities.ShuffleList(availableAbilities, rng); // Shuffle it
            for (int i = 0; i < mon.Abilities.Length; i++) // Add as many as possible
            {
                if (i < availableAbilities.Count)
                {
                    mon.Abilities[i] = availableAbilities[i];
                }
                else
                {
                    mon.Abilities[i] = null;
                }
            }
        }
        /// <summary>
        /// (Re)Rolls Pokemon moves so they always contain a stab and signatures, rest random, if any
        /// </summary>
        /// <param name="mon">Pokemon whose moves to reroll</param>
        /// <param name="rng">Rng to use</param>
        /// <param name="tryEnforceMoves">Moves that will try to enforce into the mon unless there's absolutely better option, in that order exactly</param>
        public static void RollPokemonMoves(PokemonEntity mon, Random rng, Move[] tryEnforceMoves = null)
        {
            double monHighestStat = Math.Max(mon.Species.Stats[(int)MonStat.ATK], mon.Species.Stats[(int)MonStat.SPATK]); // Get whichever is the highest atk
            tryEnforceMoves ??= [null, null, null]; // No enforced moves
            mon.Moves = [null, null, null]; // Clear the mon's move list
            double GetMoveChooseWeight(PokemonEntity mon, Move move)
            {
                double moveScore = 1; // By default all good
                // Gets a weight, nothing fancy just penalizes moves of weaker attacking stat and forbids boosting moves that are not useful at all (even if this reduces likelyness of self boosting somewhat)
                if (move.Category != MoveCategory.STATUS && move.EffectType == EffectType.DAMAGE_FORMULA)
                {
                    double moveStat = (move.Category == MoveCategory.PHYSICAL) ? mon.Species.Stats[(int)MonStat.ATK] : mon.Species.Stats[(int)MonStat.SPATK];
                    moveScore *= moveStat / monHighestStat;
                }
                if (move.SelfBoostOffStat != null) // A self boosting move e.g. swords dance, need to only allow these if useful...
                {
                    // Logic is, if moves self boost is ATK/SPATK but then I have no damage-formula based attack that uses, this boosting move is useless
                    if (move.SelfBoostOffStat == MonStat.ATK && !mon.Moves.Any(m => m != null && m.Category == MoveCategory.PHYSICAL && m.EffectType == EffectType.DAMAGE_FORMULA)) moveScore *= 0;
                    if (move.SelfBoostOffStat == MonStat.SPATK && !mon.Moves.Any(m => m != null && m.Category == MoveCategory.SPECIAL && m.EffectType == EffectType.DAMAGE_FORMULA)) moveScore *= 0;
                }
                return moveScore;
            }
            List<Move> availableMoves = [.. mon.Species.Moveset];
            // Move 1 is always a stab (if available), a damaging move if unavailable, and any move otherwise
            List<Move> filteredMoves = [.. availableMoves.Where(m => m.Category != MoveCategory.STATUS && m.EffectType == EffectType.DAMAGE_FORMULA && mon.Species.Types.Contains(m.Type))]; // Try get good old stab
            if (filteredMoves.Count == 0) filteredMoves = [.. availableMoves.Where(m => m.Category != MoveCategory.STATUS)]; // ok then narrow the search to any damaging move
            if (filteredMoves.Count == 0) filteredMoves = availableMoves; // Ok whatever give me anything then
            if (filteredMoves.Any(m => m.SpeciesLearned == 1)) // Filter to look for signature moves (moves that are learned by a single species, will add here)
            {
                filteredMoves = [.. filteredMoves.Where(m => m.SpeciesLearned == 1)];
            }
            if (tryEnforceMoves[0] != null && filteredMoves.Contains(tryEnforceMoves[0])) // Check if move enforced in this slot is still usable and there's no priority elsewhere
            {
                filteredMoves = [tryEnforceMoves[0]];
            }
            // Finally, roll move 1
            filteredMoves = [.. filteredMoves.OrderBy(m => GeneralUtilities.GetSortableRandomWeight(GetMoveChooseWeight(mon, m), rng))]; // Sort moves by weight
            mon.Moves[0] = filteredMoves[0];
            availableMoves.Remove(mon.Moves[0]); // Remove from list, to reroll other moves
            // Reroll rest of moves
            for (int i = 1; i < mon.Moves.Length; i++)
            {
                List<Move> nextMoveSet = [.. availableMoves];
                if (nextMoveSet.Any(m => m.SpeciesLearned == 1)) // Continue searching for signature moves
                {
                    nextMoveSet = [.. nextMoveSet.Where(m => m.SpeciesLearned == 1)];
                }
                if (tryEnforceMoves[i] != null && nextMoveSet.Contains(tryEnforceMoves[i])) // Check if move enforced in this slot is still usable and there's no priority elsewhere
                {
                    nextMoveSet = [tryEnforceMoves[i]];
                }
                nextMoveSet = [.. nextMoveSet.OrderBy(m => GeneralUtilities.GetSortableRandomWeight(GetMoveChooseWeight(mon, m), rng))]; // Sort by utility
                mon.Moves[i] = nextMoveSet[0];
                availableMoves.Remove(mon.Moves[i]); // Remove from list, to reroll other moves
            }
        }
        /// <summary>
        /// Updates a specific pokemon, to add adittional moves/abilities when possible if new ones added
        /// </summary>
        /// <param name="mon">Mon to update</param>
        /// <param name="rng">Rng to use when shuffling</param>
        public static void UpdatePokemon(PokemonEntity mon, Random rng)
        {
            List<Move> availableMoves = [.. mon.Species.Moveset];
            // Move 1 is always a stab (if available)
            if (mon.Moves[0] == null) // If mon has no move 0 yet, add a stab if possible
            {
                // Move 1 is always a stab (if available), a damaging move if unavailable, and any move otherwise
                List<Move> filteredMoves = [.. availableMoves.Where(m => m.Category != MoveCategory.STATUS && m.EffectType == EffectType.DAMAGE_FORMULA && mon.Species.Types.Contains(m.Type))]; // Try get good old stab
                if (filteredMoves.Count == 0) filteredMoves = [.. availableMoves.Where(m => m.Category != MoveCategory.STATUS)]; // ok then narrow the search to any damaging move
                if (filteredMoves.Count == 0) filteredMoves = availableMoves; // Ok whatever give me anything then
                if (mon.Moves[1] != null) filteredMoves.Remove(mon.Moves[1]); // Avoid repeating move 2
                // Ok assignt the stab
                mon.Moves[0] = GeneralUtilities.GetRandomPick(filteredMoves, rng);
                if (mon.Moves[0] != null) availableMoves.Remove(mon.Moves[0]); // Remove from list, to reroll move 2
            }
            // Reroll move 2
            if (mon.Moves[1] == null)
            {
                if (availableMoves.Count > 0) mon.Moves[1] = GeneralUtilities.GetRandomPick(availableMoves, rng);
            }
            // Then abilities, simpler
            List<Ability> availableAbilities = [.. mon.Species.Abilities.Except(mon.Abilities)];
            GeneralUtilities.ShuffleList(availableAbilities, rng); // Shuffle it
            for (int i = 0; i < mon.Abilities.Length && i < availableAbilities.Count; i++) // Add as many as possible into null slots
            {
                if (mon.Abilities[i] == null)
                {
                    mon.Abilities[i] = availableAbilities[i];
                }
            }
        }
        /// <summary>
        /// Adds a pokemon entity to the box system for temporary or permanent storage
        /// </summary>
        /// <param name="mon">Which mon to add</param>
        /// <param name="id">Id of mon to add</param>
        public void AddMonToBox(PokemonEntity mon, string id)
        {
            string newId = $"{mon.Name}-{id}"; // Uses this mon ID
            int idOffset = 0;
            while (!BoxedMons.ContainsKey(newId))
            {
                newId = $"{mon.Name}-{id}{++idOffset}"; // Add more and more until there's an index I can use
            }
            BoxedMons.Add(newId, mon);
        }
    }
}

