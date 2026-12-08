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
        /// Gets a dictionary of tile+orientations with the "score" for a move
        /// </summary>
        /// <param name="caster">Pokemon who'll execute the move</param>
        /// <param name="move">Move to check targeting</param>
        /// <returns>Dictionary with the expected damage score for each place</returns>
        Dictionary<TargetingContext, double> GetMoveTargetingValues(PokemonInstance caster, Move move)
        {
            Dictionary<TargetingContext, double> result = [];
            Vector2D casterTile = caster.AssociatedTile.Coord;
            if (move.TargetingMode == null) // Moves that have no targets can be done wherever tf they want
            {
                foreach (Vector2D coord in GetAllUsableCoordsInField(casterTile))
                {
                    GeneralUtilities.AddtemToCountDictionary(result, new TargetingContext(coord, Direction.NONE, null), 1); // Adds the tile with a random meaningless BP to the options
                }
            }
            else // If targeting, need to get proper targets and tile locations
            {
                HashSet<PhysicalInstance> enemies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team != caster.AssociatedTrainer.Team)]; // All the mons not from team. Save here so that knockback effects can add up even if throwing object/ally
                HashSet<PhysicalInstance> allies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team != caster.AssociatedTrainer.Team)]; // All allied  including meself mons
                HashSet<PhysicalInstance> movableObjects = move.TargetingMode.KnockBackDirection.Any(kb => kb != Direction.NONE) ? [.. _otherInstances.Where(o => !o.Immovable)] : []; // For moves that can have a knockback, will consider movable objects also a valid target to calculate them
                HashSet<PhysicalInstance> targets = [.. enemies, .. allies.Where(m => m != caster), .. movableObjects]; // Will try to target all except self, objects too if they're useful
                List<Direction> directionsToCheck = move.TargetingMode.Mode switch // Check nothing or all dirs depending on wtf the move does
                {
                    TargetingLocation.ARC or TargetingLocation.RANGED_LINE => [Direction.NONE], // These ones have smart targeting and are symmetrical in area
                    _ => [Direction.N, Direction.NE, Direction.E, Direction.SE, Direction.S, Direction.SW, Direction.W, Direction.NW], // These ones are coded only for foward and then the target is "rotated" to check
                };
                double GetMoveAreaDamage(Vector2D tile, Direction dir) // Gets the cummulative damage applied to all entities when move is used on a specific tile. Tile means the place where move starts (not the target/projectile)
                {
                    double CalculateInstanceDamage(PhysicalInstance instance, double bpApplied)
                    {
                        double dmg = 0;
                        if (enemies.Contains(instance)) dmg += bpApplied;
                        else if (allies.Contains(instance)) dmg -= bpApplied;
                        else { }
                        return dmg;
                    }
                    double cummulativeBp = 0;
                    for (int i = 0; i < move.TargetingMode.TilesAffected.Count; i++) // Check each affected tile
                    {
                        // For this tile, check the BP and knockback
                        double bp = move.TargetingMode.BpApplied.Count switch
                        {
                            0 => 1,
                            1 => move.TargetingMode.BpApplied[0],
                            _ => move.TargetingMode.BpApplied[i],
                        };
                        Direction kb = move.TargetingMode.KnockBackDirection.Count switch
                        {
                            0 => Direction.NONE,
                            1 => move.TargetingMode.KnockBackDirection[0],
                            _ => move.TargetingMode.KnockBackDirection[i],
                        };
                        // Now examine the tile itself, who gets hit
                        Vector2D nextAffectedDirection = move.TargetingMode.TilesAffected[i];
                        (int forwardOffset, int latOffset) = (nextAffectedDirection.X, nextAffectedDirection.Y);
                        // Create delta X and Y relative to reference tile
                        Vector2D longDelta = GetLongDelta(dir);
                        Vector2D latDelta = GetLatDelta(dir);
                        Vector2D nextAffectedTile = tile + (longDelta * forwardOffset) + (latDelta * latOffset);
                        // Check who or what is here
                        Tile nextTile = GetTileIfValid(nextAffectedTile);
                        if (nextTile != null && nextTile.Occupier != null)
                        {
                            PhysicalInstance hitInstance = nextTile.Occupier; // Check who just was hit here, add the corresponding Bp to it, negative if it harms allies
                            cummulativeBp += CalculateInstanceDamage(hitInstance, bp);
                            if (kb != Direction.NONE)
                            {
                                // Move also contains knockback, so estimate this
                                Direction kbDir = RotateClockwise(dir, GetRotationSteps(dir, kb)); // This is the KB dir where the entity will be launched, assume infinite dist
                                RaycastParams raycastParams = new RaycastParams()
                                {
                                    LimitedDiagonal = hitInstance.CanSqueezeAround
                                };
                                foreach (Tile kbTile in RaycastDirection(nextAffectedTile, kbDir, raycastParams)) // This will essentially make the collision happen if entering non-null tile
                                {
                                    // Next tile, check if there's someone
                                    PhysicalInstance colliderInstance = kbTile.Occupier;
                                    if (colliderInstance != null)
                                    {
                                        // Meaning that the entities hit will receive damage
                                        cummulativeBp += CalculateInstanceDamage(hitInstance, KNOCKBACK_BONUS_DAMAGE_ESTIMATION);
                                        cummulativeBp += CalculateInstanceDamage(colliderInstance, KNOCKBACK_BONUS_DAMAGE_ESTIMATION);
                                        break; // End of this
                                    }
                                }
                            }
                        }
                    }
                    return cummulativeBp;
                }
                // Hitting a move is symmetrical, so we check the target and their orientations to see where we could stand to hit
                foreach (PhysicalInstance target in targets) // Check tiles that would be viable for each target
                {
                    foreach (Direction direction in directionsToCheck) // Check each direction where target would be facing
                    {
                        switch (move.TargetingMode.Mode)
                        {
                            case TargetingLocation.CASTER_REF: // In this case, there needs to be a quick reflection to find where the caster can be hitting depending on its aoe
                                {
                                    // This ignores range, caster origin is absolute always and tiles are always fixed to them
                                    // This will be resolved by doing this from target's POV, rotating it, and then each result, have the tile used as the direction where caster is standing
                                    Vector2D longDelta = GetLongDelta(direction);
                                    Vector2D latDelta = GetLatDelta(direction);
                                    foreach (Vector2D nextAffectedDirection in move.TargetingMode.TilesAffected)
                                    {
                                        (int forwardOffset, int latOffset) = (nextAffectedDirection.X, nextAffectedDirection.Y);
                                        // Create delta X and Y relative of how much forward and lateral displacement
                                        Vector2D nextCasterTile = target.AssociatedTile.Coord + (longDelta * forwardOffset) + (latDelta * latOffset);
                                        // Now I know where caster would be standing, so use this as the basis for calculating damage
                                        Direction casterDirection = GetOppositeDirection(direction);
                                        result.Add(
                                            new TargetingContext(nextCasterTile, casterDirection, target), // This is where the caster will be targeting
                                            GetMoveAreaDamage(nextCasterTile, casterDirection) // And this is the value of dealt damage
                                            );
                                    }
                                }
                                break;
                            case TargetingLocation.ARC: // In this case a square within area is valid
                                {
                                    // Finds location of target, calculates the relative direction then for each tile and then elaborates damage
                                    bool rangeCheck = (move.TargetingMode.MaxRange != int.MaxValue); // Whether we need to check range
                                    int begX = rangeCheck ? (casterTile.X - move.TargetingMode.MaxRange) : 0;
                                    int endX = rangeCheck ? (casterTile.X + move.TargetingMode.MaxRange) : _grid.GetLength(0);
                                    int begY = rangeCheck ? (casterTile.Y - move.TargetingMode.MaxRange) : 0;
                                    int endY = rangeCheck ? (casterTile.Y + move.TargetingMode.MaxRange) : _grid.GetLength(1);
                                    for (int x = begX; x <= endX; x++) // Check tiles within max range
                                    {
                                        for (int y = begY; y <= endY; y++)
                                        {
                                            Vector2D nextStandingTile = (x, y);
                                            if (CoordIsUsable(nextStandingTile, casterTile) && (nextStandingTile - casterTile).LinfModule >= move.TargetingMode.MinRange) // If tile is valid and respects min distance, we move on
                                            {
                                                Vector2D arrow = target.AssociatedTile.Coord - nextStandingTile;
                                                Direction arrowDirection = GetViewDirection(arrow);
                                                // Have the tile location as well as it's direction w.r.t. target, now apply move effect to check
                                                result.Add(new TargetingContext(nextStandingTile, arrowDirection, target),
                                                    GetMoveAreaDamage(target.AssociatedTile.Coord, arrowDirection));
                                            }
                                        }
                                    }
                                }
                                break;
                            case TargetingLocation.STRAIGHT_LINE: // For this one, it's a raycast forward, every line is valid with a opposite direction
                                {
                                    RaycastParams rParams = new RaycastParams()
                                    {
                                        minL = move.TargetingMode.MinRange,
                                        maxL = move.TargetingMode.MaxRange // Raycast has a limit range equal to max range
                                    };
                                    foreach (Tile tile in RaycastDirection(target.AssociatedTile.Coord, direction, rParams)) // Begin the most basic generic raycast forward
                                    {
                                        Vector2D tileCoord = tile.Coord;
                                        if (CoordIsUsable(tileCoord, casterTile)) // If coord valid move on
                                        {
                                            // Move CAN be casted here and will hit opp with such direction
                                            Direction targetingDir = GetOppositeDirection(direction);
                                            result.Add(new TargetingContext(tileCoord, targetingDir, target),
                                                    GetMoveAreaDamage(target.AssociatedTile.Coord, targetingDir));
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
                                    RaycastParams rParams = new RaycastParams()
                                    {
                                        minL = move.TargetingMode.MinRange,
                                        maxL = move.TargetingMode.MaxRange // Raycast has a limit range equal to max range
                                    };
                                    Vector2D targetCoord = target.AssociatedTile.Coord;
                                    bool rangeCheck = (move.TargetingMode.MaxRange != int.MaxValue); // Whether we need to check range
                                    int begX = rangeCheck ? (targetCoord.X - move.TargetingMode.MaxRange) : 0;
                                    int endX = rangeCheck ? (targetCoord.X + move.TargetingMode.MaxRange) : _grid.GetLength(0);
                                    int begY = rangeCheck ? (targetCoord.Y - move.TargetingMode.MaxRange) : 0;
                                    int endY = rangeCheck ? (targetCoord.Y + move.TargetingMode.MaxRange) : _grid.GetLength(1);
                                    for (int standingX = begX; standingX <= endX; standingX++) // Check tiles within max range
                                    {
                                        for (int standingY = begY; standingY <= endY; standingY++)
                                        {
                                            Vector2D casterCoord = (standingX, standingY);
                                            if (CoordIsUsable(casterCoord, casterTile)) // If caster is allowed to stand in this tile?
                                            {
                                                Direction dir = GetViewDirection(target.AssociatedTile.Coord - casterCoord); // This is where caster will be facing
                                                foreach (Tile tile in RaycastLine(casterCoord, target.AssociatedTile.Coord, rParams)) // See if caster can cast to target
                                                {
                                                    if (tile.Occupier != null && tile.Occupier == target) // If raycast results in finding the desired target, then means this coord where standing is a good one
                                                    {
                                                        result.Add(new TargetingContext(casterCoord, dir, target), // Add damage calc assuming I hit target
                                                            GetMoveAreaDamage(target.AssociatedTile.Coord, dir));
                                                    }
                                                    else // Otherwise there's no point in continuing the raycast as the projectile won't reach the target (maybe some other target, calculated elsewhere
                                                    {
                                                        break;
                                                    }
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
