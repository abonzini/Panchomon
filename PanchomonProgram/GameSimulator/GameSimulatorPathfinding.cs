using Gameplay.GameEngine;
using Gameplay.GameplayElements;

namespace GameSimulator
{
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
        bool CanPlanPathOverTile(Vector2D coord)
        {
            Tile tileToCheck = GetTileIfValid(coord); // Get the tile
            // Basically, can path over IF its a pokemon or object with an active situation (i.e. things that can and will move)
            return tileToCheck != null && (tileToCheck.Occupier == null || _ingameMonInstances.Contains(tileToCheck.Occupier) || _otherInstances.Where(o => o.Sm.State != InstanceState.NONE).Contains(tileToCheck.Occupier));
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
        readonly List<Direction> _allDirections = [Direction.N, Direction.NE, Direction.E, Direction.SE, Direction.S, Direction.SW, Direction.W, Direction.NW];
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
                result[new TargetingContext(casterTile, Direction.NONE, null)] = 1; // Caster does not need to move so it's the only option
                // TODO foreach (Vector2D coord in GetAllUsableCoordsInField(casterTile)) and judge all tiles, see if any is "nice" for the mon e.g. any that increases charge speed, in that case these will be better, and will be the place where caster goes to kill time
            }
            else // If targeting, need to get proper targets and tile locations
            {
                HashSet<PhysicalInstance> enemies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team != caster.AssociatedTrainer.Team)]; // All the mons not from team. Save here so that knockback effects can add up even if throwing object/ally
                HashSet<PhysicalInstance> allies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team == caster.AssociatedTrainer.Team)]; // All allied  including meself mons
                HashSet<PhysicalInstance> movableObjects = (move.TargetingMode.KnockBackDirection != null && move.TargetingMode.KnockBackDirection.Any(kb => kb != Direction.NONE)) ? [.. _otherInstances.Where(o => !o.Immovable)] : []; // For moves that can have a knockback, will consider movable objects also a valid target to calculate them
                HashSet<PhysicalInstance> targets = [.. enemies, .. allies.Where(m => m != caster), .. movableObjects]; // Will try to target all except self, objects too if they're useful
                List<Direction> directionsToCheck = move.TargetingMode.Mode switch // Check nothing or all dirs depending on wtf the move does
                {
                    TargetingLocation.ARC or TargetingLocation.RANGED_LINE => [Direction.NONE], // These ones have smart targeting and are symmetrical in area
                    _ => _allDirections, // These ones are coded only for foward and then the target is "rotated" to check
                };
                double GetMoveAreaDamage(Vector2D tile, Direction dir) // Gets the cummulative damage applied to all entities when move is used on a specific tile. Tile means the place where move starts (not the target/projectile)
                {
                    double CalculateInstanceDamage(PhysicalInstance instance, double bpApplied)
                    {
                        double dmg = 0;
                        if (enemies.Contains(instance))
                        {
                            dmg += bpApplied;
                        }
                        else if (allies.Contains(instance))
                        {
                            if (bpApplied < 0) // meaning it's healing?! Heal my mon friend
                            {
                                PokemonInstance mon = (PokemonInstance)instance;
                                bpApplied = Math.Clamp(bpApplied, -mon.HpPercent, 0); // Since healing is good, want to maximize actual healing to allies
                            }
                            dmg -= bpApplied;
                        }
                        else { }
                        return dmg;
                    }
                    double cummulativeBp = 0;
                    for (int i = 0; i < move.TargetingMode.TilesAffected.Count; i++) // Check each affected tile
                    {
                        // For this tile, check the BP and knockback
                        double bp = move.TargetingMode.BpApplied?.Count switch
                        {
                            null or 0 => 1,
                            1 => move.TargetingMode.BpApplied[0],
                            _ => move.TargetingMode.BpApplied[i],
                        };
                        Direction kb = move.TargetingMode.KnockBackDirection?.Count switch
                        {
                            null or 0 => Direction.NONE,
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
                                    LimitedDiagonal = movableObjects.Contains(hitInstance) // Objects can go through diagonals, but not all mons TODO: Implement limber effect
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
                                        double resultingDamage = GetMoveAreaDamage(nextCasterTile, casterDirection);
                                        if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                        {
                                            result.Add(new TargetingContext(nextCasterTile, casterDirection, target), resultingDamage);
                                        }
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
                                                Direction arrowDirection = GetFacingDirection(arrow);
                                                // Have the tile location as well as it's direction w.r.t. target, now apply move effect to check
                                                double resultingDamage = GetMoveAreaDamage(target.AssociatedTile.Coord, arrowDirection);
                                                if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                                {
                                                    result.Add(new TargetingContext(nextStandingTile, arrowDirection, target), resultingDamage);
                                                }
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
                                            double resultingDamage = GetMoveAreaDamage(target.AssociatedTile.Coord, targetingDir);
                                            if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                            {
                                                result.Add(new TargetingContext(tileCoord, targetingDir, target), resultingDamage);
                                            }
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
                                                Direction dir = GetFacingDirection(target.AssociatedTile.Coord - casterCoord); // This is where caster will be facing
                                                foreach (Tile tile in RaycastLine(casterCoord, target.AssociatedTile.Coord, rParams)) // See if caster can cast to target
                                                {
                                                    if (tile.Occupier != null && tile.Occupier == target) // If raycast results in finding the desired target, then means this coord where standing is a good one
                                                    {
                                                        double resultingDamage = GetMoveAreaDamage(target.AssociatedTile.Coord, dir);
                                                        if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                                        {
                                                            result.Add(new TargetingContext(casterCoord, dir, target), resultingDamage);
                                                        }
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
        /// <summary>
        /// Plans the next best move, given a mon that tries to optimise its dps
        /// </summary>
        /// <param name="mon">Who casts a move</param>
        /// <param name="tileCandidatesEffect">Candidate tiles that will be checked</param>
        /// <returns></returns>
        TargetingContext PlanMoveOptimiseEffect(PokemonInstance mon, Dictionary<TargetingContext, double> tileCandidatesEffect)
        {
            // Things about the mon attempting to move
            Vector2D startCoord = mon.AssociatedTile.Coord;
            Direction facingDir = mon.Sm.Facing; // Where the mon is facing, prioritize this by a little bit to avoid zigzag stuff
            double bestStepCost = mon.Sm.StepParam; // Mov speed in tile/s
            bestStepCost *= GetMonMvtSpeedBoost(2); // This would be the max possible speed this mon could have, thanks to terrain modifiers, normally 2 (swift swim etc), there probably won't be higher terrain-based speed multipliers than this
            bestStepCost = 1 / bestStepCost; // Finally, cost in seconds per tile
            RaycastParams moveParams = new RaycastParams()
            {
                maxL = 1,
                LimitedDiagonal = true // Mons can't squeeze through things most cases like in PMD
            };
            double remainingMoveChargeTime = (mon.Sm.State == InstanceState.PREPARATION) ? mon.Sm.StateCounter / mon.Sm.StateParam : 0; // How much more time this mon has to go to charge their moves
            double remainingTimeOut = (mon.Sm.State == InstanceState.TARGETING) ? mon.Sm.StateCounter : double.PositiveInfinity; // How much time I have before I can't use the move at all
            if (remainingTimeOut > bestStepCost && remainingMoveChargeTime < bestStepCost) remainingMoveChargeTime = bestStepCost * 0.99; // This is to avoid moves with 0 cost (i.e. already in the tile) to have infinite dps, or so high that it favors it to doing a couple extra steps to align to right place. This will depend on the remaining time the mon has, and the actual improvement. It is essentially adding a fake "step" time to moves exectured where caster is standing
            // A* and actual search and determining winner
            Dictionary<Vector2D, double> tileStats = [];
            tileStats[startCoord] = 0;
            TargetingContext bestTargetingContext = new TargetingContext(startCoord, facingDir, null); // If no good options, mon will just stay sill, better than hitting friends
            double bestScore = -double.Epsilon; // A path of 0 is still the best path even if mon won't be able to succeed
            Vector2D bestNextTile = startCoord;
            foreach (KeyValuePair<TargetingContext, double> goalKvp in tileCandidatesEffect) // Check each candidate
            {
                TargetingContext goal = goalKvp.Key;
                double effectScore = goalKvp.Value;
                double goalTotalCost = double.PositiveInfinity; // If unreachable, unfortunately will have inf cost
                // Do a* stuff
                PriorityQueue<Vector2D, double> frontier = new PriorityQueue<Vector2D, double>(); // Frontier for this particular goal
                double heuristic;
                foreach (Vector2D exploredNode in tileStats.Keys) // Regenerate frontier so the next goals are a bit better
                {
                    heuristic = bestStepCost * (exploredNode - goal.Coord).LinfModule;
                    frontier.Enqueue(startCoord, heuristic + tileStats[exploredNode]);
                }
                Dictionary<Vector2D, Vector2D> pathTrackingHelper = [];
                pathTrackingHelper.Add(startCoord, startCoord);
                while (frontier.TryDequeue(out Vector2D nextTile, out _)) // Infinite loop unless the frontier doesn't contain any more candidates?!
                {
                    DebugDrawGrid("A*", [.. tileStats.Keys]);
                    double nextCost = tileStats[nextTile];
                    if (nextTile == goal.Coord) // If the system arrived to goal, i finished
                    {
                        goalTotalCost = nextCost;
                        break;
                    }
                    double tileCost = mon.Sm.StepParam; // Mov speed in tile/s
                    // TODO: check speed modifiers for this tile
                    tileCost = 1 / tileCost;

                    foreach (Direction nextDir in _allDirections) // Check all movements to next tiles
                    {
                        foreach (Tile adjTile in RaycastDirection(nextTile, nextDir, moveParams)) // It says foreach but it's actually a l=1 raycast for adjacency
                        {
                            double candidateCost = tileCost;
                            if (!CoordIsUsable(adjTile.Coord, startCoord))
                            {
                                if (CanPlanPathOverTile(adjTile.Coord))
                                {
                                    candidateCost *= PLAN_OVER_INSTANCE_PENALTY; // Basically, try your best to path somewhere else but if not possible can continue here. Penalize time by say 10
                                }
                                else // If tile unusable, just move to the next, won't add here
                                {
                                    continue;
                                }
                            }
                            if (nextDir != facingDir) // TODO: This depends on nature
                            {
                                candidateCost *= 1.01; // Increase cost slightly to nudge movement plan to always try to move straight
                            }
                            double newCost = nextCost + candidateCost;

                            if (!tileStats.TryGetValue(adjTile.Coord, out double bestCost) || newCost < bestCost) // Add if tile unexplored yet or this one better
                            {
                                pathTrackingHelper[adjTile.Coord] = (nextTile == startCoord) ? adjTile.Coord : pathTrackingHelper[nextTile];
                                tileStats[adjTile.Coord] = newCost;
                                heuristic = bestStepCost * (adjTile.Coord - goal.Coord).LinfModule;
                                frontier.Enqueue(adjTile.Coord, newCost + heuristic);
                            }
                        }
                    }
                }
                // Now the goal with its total time cost is known
                if (goalTotalCost < remainingMoveChargeTime) goalTotalCost = remainingMoveChargeTime; // This is to deprioritize the shortest path when mon will take a while to charge anyway
                if (goalTotalCost > remainingTimeOut) goalTotalCost = double.PositiveInfinity; // If move will time out before I can go there, essentially same as nothing possible
                goalTotalCost = effectScore / goalTotalCost; // Calculate the goal in essentially dps (or actually, effect per second)
                // TODO: Mult here if target needs to be prioritized (ability, nature, etc)
                if (goalTotalCost > bestScore)
                {
                    bestTargetingContext = goal;
                    bestScore = goalTotalCost;
                    bestNextTile = pathTrackingHelper.TryGetValue(goal.Coord, out Vector2D bestTile) ? bestTile : startCoord; // Choose the best posible, but if non-possible, try to keep in place ig
                }
            }
            // Finally, explored all possible goals
            Direction directionToFace = (bestNextTile == startCoord) ? bestTargetingContext.Dir : GetFacingDirection(bestNextTile - startCoord); // If mon already in best location, copy the location of target, otherwise face for movement
            if (directionToFace == Direction.NONE) directionToFace = facingDir; // Make the mon face somewhere damn it
            return new TargetingContext(bestNextTile, directionToFace, bestTargetingContext.Target); // Return both the best next step for a mon, as well as the target we're aiming for and the dir to lock in to, bestStartingTile will tell us where we need to be
        }
    }
}
