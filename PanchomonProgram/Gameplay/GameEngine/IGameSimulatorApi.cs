using Gameplay.GameplayElements;

namespace Gameplay.GameEngine
{
    /// <summary>
    /// Here Lie all the game sim API so that moves, ability, etc can communicate and alter game state accordingly if needed
    /// </summary>
    public interface IGameSimulatorApi
    {
        /// <summary>
        /// Requests move damage to a set of tiles, where move is applied to a tile and all the data required for damage calc. All the damage is done simultaneously at this point, the function should be atomic
        /// </summary>
        /// <param name="tile">Which tile to apply damage</param>
        /// <param name="moveUsed">Which move to be used</param>
        /// <param name="caster">Who casted the move (a Pokemon, always, moves casted by environment have this at null and can't access direct damage calc)</param>
        /// <param name="bpMod">How much the move's Bp is modified before damage calc</param>
        /// <param name="kbDirection">Direction of the knockback, if exists source</param>
        /// <returns>If this damage killed the unit hit in the tile</returns>
        public bool RequestMoveDamageAtTile(Vector2D tile, Move moveUsed, PokemonInstance caster, double bpMod, Direction kbDirection);
    }
}
