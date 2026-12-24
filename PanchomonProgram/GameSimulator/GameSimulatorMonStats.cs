using Gameplay.GameEngine;
using Gameplay.GameplayElements;

namespace GameSimulator
{
    public partial class GameSimulator
    {
        /// <summary>
        /// Gets the index of a stat
        /// </summary>
        /// <param name="stat">Which stat</param>
        /// <returns>The index to help find elements in array</returns>
        int GetStatIndex(MonStat stat)
        {
            return (int)stat;
        }
        /// <summary>
        /// Gets the stat of a mon instance, gets mults and whatnot
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="which">Which Stat</param>
        /// <param name="includeTileMults">Whether to also check the tile-based multipliers (which are used in battle but not in pathplanning)</param>
        /// <returns>The mon's stat</returns>
        double GetMonStat(PokemonInstance mon, MonStat which, bool includeTileMults)
        {
            int idx = GetStatIndex(which);
            PokemonSpecies speciesToCheck = mon.GetRealSpecies();
            double baseStat = speciesToCheck.Stats[idx];
            double statMult = mon.StatMult[idx];
            statMult *= GetStatMultiplier(mon, which, includeTileMults);
            double result = which switch
            {
                MonStat.HP => 2 * baseStat + 110, // This is so stupid
                MonStat.ATK => baseStat, // Damage calc ones are just the normal ones
                MonStat.DEF => baseStat,
                MonStat.SPATK => baseStat,
                MonStat.SPDEF => baseStat,
                MonStat.SPEED => baseStat, // Speed is also the normal one because it means nothing and I can use it as damage calc in future or just operate with base
                _ => throw new Exception("Not a valid stat")
            };
            return result * statMult; // Multiply by mult and return
        }
        /// <summary>
        /// Returns the mon weight in Kg
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <returns>Weight in kg</returns>
        double GetMonWeight(PokemonInstance mon)
        {
            return mon.GetRealSpecies().Weight;
        }
        /// <summary>
        /// Get all mon's stats multipliers for a stat
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="stat">Which stat</param>
        /// <param name="includeTileMults">Whether to also check the tile-based multipliers (which are used in battle but not in pathplanning)</param>
        /// <returns>All the stat multipliers to apply to a stat</returns>
        double GetStatMultiplier(PokemonInstance mon, MonStat stat, bool includeTileMults)
        {
            double multiplier = 1;
            // Add all the stat multipliers caused by status
            foreach (StatusCondition status in mon.StatusConditions.Keys)
            {
                multiplier *= status.GetStatMultiplier(mon, stat);
            }
            // Add tile-based ones where mon is currently standing (if req!)
            if (includeTileMults && mon.AssociatedTile != null)
            {
                multiplier *= GetTileStatMultiplier(mon, mon.AssociatedTile, stat);
            }
            return multiplier;
        }
        /// <summary>
        /// Returns the mult for a stat for a mon considering the mon was standing on a tile
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="tile">Tile to check</param>
        /// <param name="stat">Stat to check</param>
        /// <returns>The stat multiplier for that tile</returns>
        double GetTileStatMultiplier(PokemonInstance mon, Tile tile, MonStat stat)
        {
            return tile.Surface.GetStatMultiplier(mon, stat);
        }
        /// <summary>
        /// Gets the mon mvt speed in tile/s
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="includeTileMults">Whether to also check the tile-based multipliers (which are used in battle but not in pathplanning)</param>
        /// <returns>Mvt Speed</returns>
        double GetMonMvtSpeed(PokemonInstance mon, bool includeTileMults)
        {
            return Math.Sqrt(GetMonStat(mon, MonStat.SPEED, includeTileMults) / (GetMonWeight(mon) + EXTRA_MON_WEIGHT));
        }
        /// <summary>
        /// Returns a new movement speed obtained if there was a new multiplier
        /// </summary>
        /// <param name="oldMvtSpeed">The old/base movement speed without multiplier</param>
        /// <param name="multiplier">Speed multiplier applied</param>
        /// <returns>The newly modified movement speed</returns>
        double GetNewMovementSpeed(double oldMvtSpeed, double multiplier)
        {
            return oldMvtSpeed * Math.Sqrt(multiplier);
        }
        /// <summary>
        /// Returns the move charging speed in bars/s
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="includeTileMults">Whether to also check the tile-based multipliers (which are used in battle but not in pathplanning)</param>
        /// <returns>Charge speed</returns>
        double GetMonMoveChargeSpeed(PokemonInstance mon, bool includeTileMults)
        {
            return (GetMonStat(mon, MonStat.SPEED, includeTileMults) / MOVE_CHARGE_CONSTANT) + MIN_MOVE_CHARGE_SPEED;
        }
        /// <summary>
        /// Returns a new charge speed obtained if there was a new multiplier
        /// </summary>
        /// <param name="oldChargeSpeed">The old/base charge speed without multiplier</param>
        /// <param name="multiplier">Speed multiplier applied</param>
        /// <returns>The newly modified charge speed</returns>
        double GetNewChargeSpeed(double oldChargeSpeed, double multiplier)
        {
            return (multiplier * (oldChargeSpeed - MIN_MOVE_CHARGE_SPEED)) + MIN_MOVE_CHARGE_SPEED;
        }
    }
}
