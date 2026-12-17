using Gameplay.GameEngine;
using Gameplay.GameplayElements;

namespace GameSimulator
{
    // This part is the API of the battle sim, hooks that do stuff that alter the battle state in an event stack. Moves, abilities, etc will enter from here when allowed in a potentially controlled manner
    public partial class GameSimulator : IGameSimulatorApi
    {
        public bool RequestMoveDamageAtTile(Vector2D tile, Move moveUsed, PokemonInstance caster, double bpMod, Direction kbDirection)
        {
            bool killedOccupier = false;
            Tile affectedTile = GetTileIfValid(tile);
            if (affectedTile != null) // If tile actually exists
            {
                if (affectedTile.Occupier != null && affectedTile.Occupier != caster) // If the tile actually has something on it that may take damage (a move can never damage the caster...
                {
                    if (_ingameMonInstances.Contains(affectedTile.Occupier)) // And finally, if such instance is a mon that can actually receive damage
                    {
                        PokemonInstance targetMon = (PokemonInstance)affectedTile.Occupier;
                        double monHp = GetMonStat(targetMon, MonStat.HP); // Calculate percentage to be removed
                        double damage = ApplyDamageFormula(moveUsed, caster, targetMon, bpMod);
                        targetMon.HpPercent -= damage / monHp; // Apply. Death will be resolved later on by SM but at this stage we know if the move killed or not if needed...
                        killedOccupier = targetMon.HpPercent <= 0;
                        if (kbDirection != Direction.NONE)
                        {
                            // Todo create knockback handling
                        }
                        else if (moveUsed.FlinchOnHitDuration > 0) // If no KB, but if move's hit applies flinch, then do it now
                        {
                            ApplyFlinch(targetMon, moveUsed.FlinchOnHitDuration * BASE_FLINCH_DURATION, Vector2D.GetOppositeDirection(caster.Sm.Facing)); // Flinch opp looking at where dmg came from (casters pov)
                        }
                        else
                        {
                            // No Kb no flinch, nothing else to do
                        }
                    }
                    else
                    {
                        // Nothing yet but can technically hit inanimate objects for KB and other effects
                    }
                }
            }
            return killedOccupier;
        }
    }
}
