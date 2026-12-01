using Gameplay.GameEngine;
using Gameplay.GameplayElements;
using Utilities;

namespace GameSimulator
{
    /// <summary>
    /// Class to use as a location target for planning movement
    /// </summary>
    internal class TargetingContext : IEquatable<TargetingContext>
    {
        public readonly int X;
        public readonly int Y;
        public readonly Direction Dir;
        public readonly PhysicalInstance Target;
        public TargetingContext(int x, int y, Direction dir, PhysicalInstance target)
        {
            X = x;
            Y = y;
            Dir = dir;
            Target = target;
        }
        public bool Equals(TargetingContext other)
        {
            return X == other.X && Y == other.Y && Dir == other.Dir && Target == other.Target;
        }
        public override bool Equals(object obj)
        {
            return Equals(obj as TargetingContext);
        }
        public override int GetHashCode()
        {
            HashCode code = new HashCode();
            code.Add(X);
            code.Add(Y);
            code.Add(Dir);
            code.Add(Target);
            return code.ToHashCode();
        }
    }
    public partial class GameSimulator
    {
        /// <summary>
        /// Returns chebyshev distance between coordinates
        /// </summary>
        /// <param name="c1">Coord 1</param>
        /// <param name="c2">Coord 2</param>
        /// <returns>Chebyshev ditance</returns>
        int GetCoordDistances((int, int) c1, (int, int) c2)
        {
            int x = Math.Abs(c1.Item1 - c2.Item1);
            int y = Math.Abs(c1.Item2 - c2.Item2);
            return Math.Max(x, y); // King's move distance
        }
        /// <summary>
        /// Returns if a coord is usable by entity doing the targeting
        /// </summary>
        /// <param name="coord">Which coord</param>
        /// <param name="validTile">This one will always be valid</param>
        /// <returns>Whether this one is usable or not</returns>
        bool CoordIsUsable((int, int) coord, (int, int) validTile)
        {
            bool isValidTile = (coord == validTile); // Tile will be valid if standing on it
            // But also if its any other tile that is unnocupied (and valid)
            if (!isValidTile)
            {
                Tile tileToCheck = GetTileIfValid(coord.Item1, coord.Item2); // Get the tile
                if (tileToCheck != null && (tileToCheck.Occupier == null || !tileToCheck.Occupier.IsSolid)) isValidTile = true;
            }
            return isValidTile;
        }
        /// <summary>
        /// Gets an enumerable of all valid coords in the field where mons with no targeting can do whatever they want
        /// </summary>
        /// <param name="validTile">Tile where caster is standing, since this style is also usable even if technically occupied</param>
        /// <returns></returns>
        IEnumerable<(int, int)> GetAllUsableCoordsInField((int, int) validTile)
        {
            return _namedPartitions.Values.SelectMany(p => p.GetAllTileCoords()).Where(c => CoordIsUsable(c, validTile));
        }
        /// <summary>
        /// Gets a dictionary of tile+orientations with the "score" for a move's best possible targeting mode
        /// </summary>
        /// <param name="targetingMode">Which targeting mode to check</param>
        /// <param name="caster">Pokemon who'll execute the move</param>
        /// <returns>Dictionary with the expected damage score for each place</returns>
        Dictionary<TargetingContext, double> GetMoveTargetingValues(MoveTargetingMode targetingMode, PokemonInstance caster)
        {
            Dictionary<TargetingContext, double> result = [];
            (int, int) casterTile = (caster.AssociatedTile.X, caster.AssociatedTile.Y);
            if (targetingMode.Target == MoveTarget.SELF) // Moves that have no targets can be done wherever tf they want
            {
                foreach ((int, int) coord in GetAllUsableCoordsInField(casterTile))
                {
                    GeneralUtilities.AddtemToCountDictionary(result, new TargetingContext(coord.Item1, coord.Item2, Direction.NONE, null), 1); // Adds the tile with a random meaningless BP to the options
                }
            }
            else // If targets, need to get proper targets
            {
                HashSet<PhysicalInstance> enemies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team != caster.AssociatedTrainer.Team)]; // All the mons not from team. Save here so that knockback effects can add up even if throwing object/ally
                HashSet<PhysicalInstance> allies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team != caster.AssociatedTrainer.Team && m != caster)]; // All non-caster mons
                HashSet<PhysicalInstance> targets = targetingMode.Target switch
                {
                    MoveTarget.ENEMIES => enemies,
                    MoveTarget.ALLIES => allies,
                    MoveTarget.OBJECTS => [.. _otherInstances.Where(o => !o.Immovable)], // All immovable objects could participate
                    _ => throw new Exception("Not implemented here"),
                };
                List<Direction> directionsToCheck = targetingMode.Mode switch // Check nothing or all dirs depending on wtf the move does
                {
                    TargetingLocation.ANYWHERE or TargetingLocation.RANGED_LINE => [Direction.NONE], // These ones have smart targeting and are symmetrical in area
                    _ => [Direction.N, Direction.NE, Direction.E, Direction.SE, Direction.S, Direction.SW, Direction.W, Direction.NW], // These ones are coded only for foward and then the target is "rotated" to check
                };
                // Hitting a move is symmetrical, so we check the target and their orientations to see where we could stand to hit
                foreach (PhysicalInstance target in targets) // Check tiles that would be viable for each target
                {
                    HashSet<TargetingContext> validCastingLocations = []; // TODO: Remove this and actually calculate the result
                    foreach (Direction direction in directionsToCheck) // Check each direction where target would be facing
                    {
                        // First, find where the caster can be standing, before we check the effects
                        switch (targetingMode.Mode)
                        {
                            case TargetingLocation.ANYWHERE: // In this case a square within area is valid
                                {
                                    // Todo calc damage for a direction, after that, all 8 are identical. Damage (aoe) plus kb if applies
                                    int begX = casterTile.Item1 - targetingMode.MaxRange;
                                    int endX = casterTile.Item1 + targetingMode.MaxRange;
                                    int begY = casterTile.Item2 - targetingMode.MaxRange;
                                    int endY = casterTile.Item2 + targetingMode.MaxRange;
                                    for (int x = begX; x <= endX; x++) // Check tiles within max range
                                    {
                                        for (int y = begY; y <= endY; y++)
                                        {
                                            if (CoordIsUsable((x, y), casterTile) && GetCoordDistances((x, y), casterTile) >= targetingMode.MinRange) // If tile is valid and respects min distance, we move on
                                            {
                                                validCastingLocations.Add(new TargetingContext(x, y, GetViewDirection(target.AssociatedTile.X - x, target.AssociatedTile.Y - y), target));
                                            }
                                        }
                                    }
                                }
                                break;
                            case TargetingLocation.CASTER_ORIGIN: // In this case, there needs to be a quick reflection to find where the caster can be hitting depending on its aoe
                                {
                                    // This ignores range, caster origin is absolute always and tiles are always fixed to them
                                    (int, int) longDelta = GetLongDelta(direction);
                                    (int, int) latDelta = GetLatDelta(direction);
                                    for (int i = 0; i < targetingMode.TilesAffected.Count; i++)
                                    {
                                        (int forwardOffset, int latOffset) = targetingMode.TilesAffected[i];
                                        // Create delta X and Y relative of how much forward and lateral displacement
                                        int deltaX = (forwardOffset * longDelta.Item1) + (latOffset * latDelta.Item1);
                                        int deltaY = (forwardOffset * longDelta.Item2) + (latOffset * latDelta.Item2);
                                        (int, int) tileCoord = (target.AssociatedTile.X + deltaX, target.AssociatedTile.Y + deltaY);
                                        // Todo calc for each, and add properly already (kb dict)
                                        validCastingLocations.Add(new TargetingContext(tileCoord.Item1, tileCoord.Item2, GetOppositeDirection(direction), target));
                                    }
                                }
                                break;
                            case TargetingLocation.STRAIGHT_LINE: // For this one, it's a raycast forward, every line is valid with a opposite direction
                                {
                                    // todo The simplest case the damage is identical in all cases
                                    RaycastParams rParams = new RaycastParams()
                                    {
                                        L = targetingMode.MaxRange // Raycast has a limit range equal to max range
                                    };
                                    foreach (Tile tile in RaycastDirection(target.AssociatedTile.X, target.AssociatedTile.Y, direction, rParams)) // Begin the most basic generic raycast forward
                                    {
                                        int x = tile.X;
                                        int y = tile.Y;
                                        if (CoordIsUsable((x, y), casterTile) && GetCoordDistances((x, y), casterTile) >= targetingMode.MinRange) // If coord valid and within range, move on
                                        {
                                            validCastingLocations.Add(new TargetingContext(x, y, GetOppositeDirection(direction), target));
                                        }
                                        else // Otherwise there's no point in continuing the raycast as we won't go through these things anyway
                                        {
                                            break;
                                        }
                                    }
                                }
                                break;
                            case TargetingLocation.RANGED_LINE:
                                {
                                    // Similar but need to raycast all over a square
                                    HashSet<Tile> checkedTiles = [];
                                    int begX = target.AssociatedTile.X - targetingMode.MaxRange;
                                    int endX = target.AssociatedTile.X + targetingMode.MaxRange;
                                    int begY = target.AssociatedTile.Y - targetingMode.MaxRange;
                                    int endY = target.AssociatedTile.Y + targetingMode.MaxRange;
                                    for (int targetX = begX; targetX <= endX; targetX++) // Check tiles within max range
                                    {
                                        for (int targetY = begY; targetY <= endY; targetY++)
                                        {
                                            // Will need to raycast from target to here
                                            RaycastParams rParams = new RaycastParams()
                                            {
                                                L = targetingMode.MaxRange // Raycast has a limit range equal to max range
                                            };
                                            foreach (Tile tile in RaycastLine(target.AssociatedTile.X, target.AssociatedTile.Y, targetX, targetY, rParams)) // See if I can reach the target tile
                                            {
                                                if (!checkedTiles.Contains(tile)) // Tile not checked yet
                                                {
                                                    int x = tile.X;
                                                    int y = tile.Y;
                                                    if (CoordIsUsable((x, y), casterTile) && GetCoordDistances((x, y), casterTile) >= targetingMode.MinRange) // If coord valid and within range, move on
                                                    {
                                                        Direction dir = GetViewDirection(x - target.AssociatedTile.X, y - target.AssociatedTile.Y); // Where would the target be looking?
                                                        // todo once calcd for a dir we're done (8 max)
                                                        validCastingLocations.Add(new TargetingContext(x, y, GetOppositeDirection(dir), target));
                                                    }
                                                    else // Otherwise there's no point in continuing the raycast as we won't go through these things anyway
                                                    {
                                                        break;
                                                    }
                                                    checkedTiles.Add(tile);
                                                }
                                            }
                                        }
                                    }
                                }
                                break;
                            default:
                                throw new Exception("Not an implemented targeting mode");
                        }
                    }
                }
            }
            return result;
        }
    }
}
