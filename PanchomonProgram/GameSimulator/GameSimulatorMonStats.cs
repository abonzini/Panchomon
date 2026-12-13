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
        /// <returns>The mon's stat</returns>
        double GetMonStat(PokemonInstance mon, MonStat which)
        {
            int idx = GetStatIndex(which);
            PokemonSpecies speciesToCheck = mon.GetRealSpecies();
            double baseStat = speciesToCheck.Stats[idx];
            double statMult = mon.StatMult[idx];
            // Todo other potential mults here due to status etc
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
        /// Gets the mon mvt speed in tile/s
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="speedMultipliers">Speed multipliers applied to this mon (default 1)</param>
        /// <returns>Mvt Speed</returns>
        double GetMonMvtSpeed(PokemonInstance mon, double speedMultipliers = 1)
        {
            return Math.Sqrt(speedMultipliers * GetMonStat(mon, MonStat.SPEED) / (GetMonWeight(mon) + EXTRA_MON_WEIGHT));
        }
        /// <summary>
        /// Since Mvt speed is not proportional to speed, need to obtain the multiplier that makes the speed boost resonable w.r.t mvt speed
        /// </summary>
        /// <param name="baseSpeedMultiplier">Base speed multiplier applied</param>
        /// <returns>The value of how much mvt speed will need to be affected by</returns>
        double GetMvtSpeedMultiplier(double baseSpeedMultiplier)
        {
            return Math.Sqrt(baseSpeedMultiplier); // For now just a sqrt lol
        }
        /// <summary>
        /// Returns the move charging speed in bars/s
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="speedMultipliers">Speed multipliers applied to this mon (default 1)</param>
        /// <returns>Charge speed</returns>
        double GetMonMoveChargeSpeed(PokemonInstance mon, double speedMultipliers = 1)
        {
            return (speedMultipliers * GetMonStat(mon, MonStat.SPEED) / MOVE_CHARGE_CONSTANT) + MIN_MOVE_CHARGE_SPEED;
        }
    }
}
