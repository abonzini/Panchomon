using Gameplay.GameEngine;
using Gameplay.GameplayElements;

namespace GameSimulator
{
    // This part is the API of the battle sim, hooks that do stuff that alter the battle state in an event stack. Moves, abilities, etc will enter from here when allowed in a potentially controlled manner
    public partial class GameSimulator : IGameSimulatorApi
    {
        public void RequestMoveDamageAtTiles(List<Vector2D> tiles, Move moveUsed, PokemonInstance caster, List<double> bpMods)
        {
            Dictionary<PokemonInstance, double> damagesApplied = new Dictionary<PokemonInstance, double>();
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile affectedTile = GetTileIfValid(tiles[i]);
                if (affectedTile != null) // If tile actually exists
                {
                    if (affectedTile.Occupier != null) // If the tile actually has something on it that may take damage...
                    {
                        // TODO the entity may receive knockback too
                        if (_ingameMonInstances.Contains(affectedTile.Occupier)) // And finally, if such instance is a mon that can actually receive damage
                        {
                            PokemonInstance targetMon = (PokemonInstance)affectedTile.Occupier;
                            damagesApplied[targetMon] = ApplyDamageFormula(moveUsed, caster, targetMon, bpMods[i]);
                        }
                        else
                        {
                            // Nothing yet but can technically hit inanimate objects
                        }
                    }
                }
            }
            // Now that all damages have been calculated, apply them
            foreach (KeyValuePair<PokemonInstance, double> damageInstance in damagesApplied)
            {
                double monHp = GetMonStat(damageInstance.Key, MonStat.HP); // Calculate percentage to be removed
                damageInstance.Key.HpPercent -= damageInstance.Value / monHp; // Apply. Death will be resolved later on but at this stage we know if the move killed or not...
            }
        }
    }
}
