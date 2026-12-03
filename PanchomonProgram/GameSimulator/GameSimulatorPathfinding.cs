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
        public readonly Vector2D Coord;
        public readonly Direction Dir;
        public readonly PhysicalInstance Target;
        public TargetingContext(Vector2D coord, Direction dir, PhysicalInstance target)
        {
            Coord = coord;
            Dir = dir;
            Target = target;
        }
        public bool Equals(TargetingContext other)
        {
            return (Coord == other.Coord) && (Dir == other.Dir) && (Target == other.Target);
        }
        public override bool Equals(object obj)
        {
            return Equals(obj as TargetingContext);
        }
        public override int GetHashCode()
        {
            HashCode code = new HashCode();
            code.Add(Coord);
            code.Add(Dir);
            code.Add(Target);
            return code.ToHashCode();
        }
    }
    public partial class GameSimulator
    {
        /// <summary>
        /// Returns if a coord is usable by entity doing the targeting
        /// </summary>
        /// <param name="coord">Which coord</param>
        /// <param name="validTile">This one will always be valid</param>
        /// <returns>Whether this one is usable or not</returns>
        bool CoordIsUsable(Vector2D coord, Vector2D validTile)
        {
            bool isValidTile = (coord == validTile); // Tile will be valid if standing on it
            // But also if its any other tile that is unnocupied (and valid)
            if (!isValidTile)
            {
                Tile tileToCheck = GetTileIfValid(coord); // Get the tile
                if (tileToCheck != null && (tileToCheck.Occupier == null || !tileToCheck.Occupier.IsSolid)) isValidTile = true;
            }
            return isValidTile;
        }
        /// <summary>
        /// Gets an enumerable of all valid coords in the field where mons with no targeting can do whatever they want
        /// </summary>
        /// <param name="validTile">Coord of tile where caster is standing, since this style is also usable even if technically occupied</param>
        /// <returns></returns>
        IEnumerable<Vector2D> GetAllUsableCoordsInField(Vector2D validTile)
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
            Vector2D casterTile = caster.AssociatedTile.Coord;
            if (targetingMode.Target == MoveTarget.SELF) // Moves that have no targets can be done wherever tf they want
            {
                foreach (Vector2D coord in GetAllUsableCoordsInField(casterTile))
                {
                    GeneralUtilities.AddtemToCountDictionary(result, new TargetingContext(coord, Direction.NONE, null), 1); // Adds the tile with a random meaningless BP to the options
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
                                    int begX = casterTile.X - targetingMode.MaxRange;
                                    int endX = casterTile.X + targetingMode.MaxRange;
                                    int begY = casterTile.Y - targetingMode.MaxRange;
                                    int endY = casterTile.Y + targetingMode.MaxRange;
                                    for (int x = begX; x <= endX; x++) // Check tiles within max range
                                    {
                                        for (int y = begY; y <= endY; y++)
                                        {
                                            Vector2D nextTile = (x, y);
                                            if (CoordIsUsable(nextTile, casterTile) && (nextTile - casterTile).LinfModule >= targetingMode.MinRange) // If tile is valid and respects min distance, we move on
                                            {
                                                Vector2D arrow = target.AssociatedTile.Coord - nextTile;
                                                validCastingLocations.Add(new TargetingContext(nextTile, GetViewDirection(arrow), target));
                                            }
                                        }
                                    }
                                }
                                break;
                            case TargetingLocation.CASTER_ORIGIN: // In this case, there needs to be a quick reflection to find where the caster can be hitting depending on its aoe
                                {
                                    // This ignores range, caster origin is absolute always and tiles are always fixed to them
                                    Vector2D longDelta = GetLongDelta(direction);
                                    Vector2D latDelta = GetLatDelta(direction);
                                    for (int i = 0; i < targetingMode.TilesAffected.Count; i++)
                                    {
                                        Vector2D nextAffectedDirection = targetingMode.TilesAffected[i];
                                        (int forwardOffset, int latOffset) = (nextAffectedDirection.X, nextAffectedDirection.Y);
                                        // Create delta X and Y relative of how much forward and lateral displacement
                                        Vector2D nextAffectedTile = target.AssociatedTile.Coord + (longDelta * forwardOffset) + (latDelta * latOffset);
                                        // Todo calc for each, and add properly already (kb dict)
                                        validCastingLocations.Add(new TargetingContext(nextAffectedTile, GetOppositeDirection(direction), target));
                                    }
                                }
                                break;
                            case TargetingLocation.STRAIGHT_LINE: // For this one, it's a raycast forward, every line is valid with a opposite direction
                                {
                                    // todo The simplest case the damage is identical in all cases
                                    RaycastParams rParams = new RaycastParams()
                                    {
                                        minL = targetingMode.MinRange,
                                        maxL = targetingMode.MaxRange // Raycast has a limit range equal to max range
                                    };
                                    foreach (Tile tile in RaycastDirection(target.AssociatedTile.Coord, direction, rParams)) // Begin the most basic generic raycast forward
                                    {
                                        Vector2D tileCoord = tile.Coord;
                                        if (CoordIsUsable(tileCoord, casterTile)) // If coord valid move on
                                        {
                                            validCastingLocations.Add(new TargetingContext(tileCoord, GetOppositeDirection(direction), target));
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
                                    HashSet<Vector2D> checkedCoords = [];
                                    Vector2D targetCoord = target.AssociatedTile.Coord;
                                    int begX = targetCoord.X - targetingMode.MaxRange;
                                    int endX = targetCoord.X + targetingMode.MaxRange;
                                    int begY = targetCoord.Y - targetingMode.MaxRange;
                                    int endY = targetCoord.Y + targetingMode.MaxRange;
                                    for (int targetX = begX; targetX <= endX; targetX++) // Check tiles within max range
                                    {
                                        for (int targetY = begY; targetY <= endY; targetY++)
                                        {
                                            Vector2D nextCoord = (targetX, targetY);
                                            // Will need to raycast from target to here
                                            RaycastParams rParams = new RaycastParams()
                                            {
                                                minL = targetingMode.MinRange,
                                                maxL = targetingMode.MaxRange // Raycast has a limit range equal to max range
                                            };
                                            foreach (Tile tile in RaycastLine(target.AssociatedTile.Coord, nextCoord, rParams)) // See if I can reach the target tile
                                            {
                                                Vector2D tileCoord = tile.Coord;
                                                if (!checkedCoords.Contains(tileCoord)) // Target coord not checked yet
                                                {
                                                    if (CoordIsUsable(tileCoord, casterTile)) // If coord valid move on
                                                    {
                                                        Direction dir = GetViewDirection(tileCoord - target.AssociatedTile.Coord); // Where would the target be looking?
                                                        // todo once calcd for a dir we're done (8 max)
                                                        validCastingLocations.Add(new TargetingContext(tileCoord, GetOppositeDirection(dir), target));
                                                    }
                                                    else // Otherwise there's no point in continuing the raycast as we won't go through these things anyway
                                                    {
                                                        break;
                                                    }
                                                    checkedCoords.Add(tileCoord);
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
