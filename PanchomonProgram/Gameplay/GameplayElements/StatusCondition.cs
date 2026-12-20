using Gameplay.GameEngine;

namespace Gameplay.GameplayElements
{
    public class StatusCondition : GameplayElement
    {
        // Massive list of all of them and their effects (less friendly than storing in Json but allow for complex behaviours)
        public bool Persists = false; /// Whether they persist post-battle
        // Hooks
        #region STAT MOD HOOKS
        /// <summary>
        /// Returns the stat multiplier of a mon with this status
        /// </summary>
        /// <param name="mon">Mon to check (in case it's relevant or need to look for extra data in here</param>
        /// <param name="stat">Stat mult to fetch</param>
        /// <returns>The stat multiplier</returns>
        public double GetStatMultiplier(PokemonInstance mon, MonStat stat)
        {
            return _statMultHook(this, mon, stat);
        }
        Func<StatusCondition, PokemonInstance, MonStat, double> _statMultHook { get; set; } = delegate (StatusCondition sc, PokemonInstance mon, MonStat stat) { return 1; }; // Implementation for a status to return stat mod
        #endregion
        public static IEnumerable<StatusCondition> GetAllNonVolatileStatus()
        {
            Console.WriteLine("Getting all Status");
            yield return new StatusCondition()
            {
                Name = "Paralysis",
                _description = "This Pokemon is Paralyzed, it's speed is 25% of its maximum.",
                Persists = true,
                _statMultHook = delegate (StatusCondition sc, PokemonInstance mon, MonStat stat) // Paralysis reduces speed by 25%
                {
                    double result = 1; // By default doesn't affect
                    if (stat == MonStat.SPEED)
                    {
                        result = 0.25;
                    }
                    return result;
                }
            };
            yield return new StatusCondition()
            {
                Name = "Sleep",
                _description = "This Pokemon is asleep. It will remain inactive and sleeping until it wakes up.",
                Persists = true
            };
        }
    }
}