using Gameplay.GameplayElements;

namespace Gameplay.GameEngine
{
    /// <summary>
    /// What a tile is made of, will do stuff depending on who enters, who leaves, etc
    /// </summary>
    public class Surface : GameplayElement
    {
        public bool HindersMovement = false; // Defines whether this surface impedes or is harmful to _some_ mons, in order to be treated as a wall
        public ConsoleColor DebugColor = ConsoleColor.White;
        // Hooks
        #region STAT MOD HOOKS
        /// <summary>
        /// Returns the stat multiplier of a mon that would stand on this tile
        /// </summary>
        /// <param name="mon">Mon standing on this tile</param>
        /// <param name="stat">Stat mult to fetch</param>
        /// <returns>The stat multiplier</returns>
        public double GetStatMultiplier(PokemonInstance mon, MonStat stat)
        {
            return _statMultHook(this, mon, stat);
        }
        Func<Surface, PokemonInstance, MonStat, double> _statMultHook { get; set; } = delegate (Surface surf, PokemonInstance mon, MonStat stat) { return 1; }; // Implementation for a surf to get the speed multiplier
        #endregion
        /// <summary>
        /// Get all so they can be fetched by name
        /// </summary>
        /// <returns>Surfaces, one by one</returns>
        public static IEnumerable<Surface> GetAllSurfaces()
        {
            Console.WriteLine("Getting all Surfaces");
            yield return new Surface()
            {
                Name = "Grass",
                _description = "Grassy stuff.",
                HindersMovement = false,
                DebugColor = ConsoleColor.Green
            };
            yield return new Surface()
            {
                Name = "Dirt",
                _description = "Dirt as commonly seen in reg Pokemon battles.",
                HindersMovement = false,
                DebugColor = ConsoleColor.Yellow
            };
            yield return new Surface()
            {
                Name = "White Paint",
                _description = "White Paint markings, normally used to delimit regulatory boundaries.",
                HindersMovement = false,
                DebugColor = ConsoleColor.White
            };
            yield return new Surface()
            {
                Name = "Water",
                _description = "Standard water tile.",
                HindersMovement = true,
                DebugColor = ConsoleColor.Cyan,
                _statMultHook = delegate (Surface item, PokemonInstance mon, MonStat stat) // Water tiles reduce speed by 50% if grounded mon standing on it
                {
                    double result = 1; // By default doesn't affect
                    if (stat == MonStat.SPEED)
                    {
                        if (mon.IsGrounded())
                        {
                            PokemonSpecies monSpecies = mon.GetRealSpecies();
                            if (monSpecies.Types.Contains(PokemonType.WATER) || monSpecies.Types.Contains(PokemonType.GRASS) || monSpecies.Types.Contains(PokemonType.ICE))
                            {
                                result = 1; // No change
                            }
                            else
                            {
                                result = 0.5; // Halves speed otherwise
                            }
                        }
                    }
                    return result;
                }
            };
            yield return new Surface()
            {
                Name = "Conductive Grid",
                _description = "Grid-like cables on the floor.",
                HindersMovement = false,
                DebugColor = ConsoleColor.DarkGray
            };
            yield return new Surface()
            {
                Name = "Purple Tile",
                _description = "Paradox tile floor used for the paradox venue.",
                HindersMovement = false,
                DebugColor = ConsoleColor.DarkMagenta
            };
            yield return new Surface()
            {
                Name = "Clean Tile",
                _description = "Clean Tile as seen in laboratory settings.",
                HindersMovement = false,
                DebugColor = ConsoleColor.Gray
            };
            yield return new Surface()
            {
                Name = "Wood Floor",
                _description = "Multi-purpose wood floor.",
                HindersMovement = false,
                DebugColor = ConsoleColor.DarkYellow
            };
        }
    }
}
