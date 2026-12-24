using Gameplay.GameEngine;
using Gameplay.GameplayElements;

namespace GameSimulator
{
    public partial class GameSimulator
    {
        bool _debugPathfinding = false;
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
                if (tileToCheck != null && tileToCheck.Occupier == null) isValidTile = true;
            }
            return isValidTile;
        }
        /// <summary>
        /// Returns whether, even if a tile is occupied,this can still be used for pathplanning (i.e. that it's an actual movable element like a mon or a flying thing) 
        /// </summary>
        /// <param name="coord">Which coord</param>
        /// <returns>Whether can eb planned over</returns>
        bool CanPlanPathOverTile(Vector2D coord)
        {
            Tile tileToCheck = GetTileIfValid(coord); // Get the tile
            // Basically, can path over IF its a pokemon or object with an active situation (i.e. things that can and will move)
            return tileToCheck != null && (tileToCheck.Occupier == null || _ingameMonInstances.Contains(tileToCheck.Occupier) || _otherInstances.Where(o => o.Sm.State != InstanceState.NONE).Contains(tileToCheck.Occupier));
        }
        /// <summary>
        /// Gets adjacent neighbors that can be reached from a source tile. Doesn't check if destination is safe to land, since path planners need to do extra checks
        /// </summary>
        /// <param name="source">Tile to start from</param>
        /// <param name="canSqueezeThrough">If the entity who moves can squeeze through orthogonal tiles in order to reach a diagonal</param>
        /// <returns>All tiles an agent can potentially walk to from source, but doesn't verify if the tile is actuallyt safe to (i.e. if has occupier)</returns>
        IEnumerable<Vector2D> GetAdjacentCoords(Vector2D source, bool canSqueezeThrough)
        {
            List<Vector2D> verticalOffsets = [(0, 1), (0, -1)];
            List<Vector2D> horizontaOffsets = [(1, 0), (-1, 0)];
            List<Vector2D> validDiags = [];
            foreach (Vector2D vOffset in verticalOffsets) // The sum of all combos
            {
                bool vCheck = GetTileIfValid(source + vOffset)?.CanSqueezeAround() ?? false;
                foreach (Vector2D hOffset in horizontaOffsets)
                {
                    // Will ad diag if movement user is limber or if the orthogonal tiles are clear
                    bool hCheck = GetTileIfValid(source + hOffset)?.CanSqueezeAround() ?? false;
                    if (canSqueezeThrough || (vCheck && hCheck))
                    {
                        validDiags.Add(source + vOffset + hOffset); // Adds the diag
                    }
                }
            }
            // Add the remaining tiles
            return [.. verticalOffsets.Select(o => source + o), .. horizontaOffsets.Select(o => source + o), .. validDiags]; // Return the ones that can be reached
        }
        /// <summary>
        /// Gets all coords in a square area around a center, dictated by a move's range
        /// </summary>
        /// <param name="move">Which move</param>
        /// <param name="center">Center of the area</param>
        /// <returns>Iteratable coords one by one</returns>
        IEnumerable<Vector2D> GetCoordsAroundMoveRange(Move move, Vector2D center)
        {
            bool rangeCheck = (move.TargetingMode.MaxRange != int.MaxValue); // Whether we need to check range
            int begX = rangeCheck ? (center.X - move.TargetingMode.MaxRange) : 0;
            int endX = rangeCheck ? (center.X + move.TargetingMode.MaxRange) : _grid.GetLength(0) - 1;
            int begY = rangeCheck ? (center.Y - move.TargetingMode.MaxRange) : 0;
            int endY = rangeCheck ? (center.Y + move.TargetingMode.MaxRange) : _grid.GetLength(1) - 1;
            for (int x = begX; x <= endX; x++) // Check tiles within max range
            {
                for (int y = begY; y <= endY; y++)
                {
                    yield return (x, y);
                }
            }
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
                // Mon prefers to move to a tile where it charges faster ig
                foreach (Vector2D potentialTile in _namedPartitions.Values.SelectMany(p => p.GetAllTileCoords()).Where(c => CoordIsUsable(c, casterTile)))
                {
                    // Hack: GetSpeedMultiplier is used directly because coord is not null (coordisusable). Can use the multiplier value directly since more mult implies more speed and vice versa
                    double tileBasedSpeedImprovement = GetTileStatMultiplier(caster, GetTileIfValid(potentialTile), MonStat.SPEED);
                    if (tileBasedSpeedImprovement > 1)
                    {
                        result[new TargetingContext(potentialTile, Direction.NONE, null)] = tileBasedSpeedImprovement;
                    }
                }
                if (result.Count <= 0) // If no tiles presented an improvement for charging, then the mon will just stay in place
                {
                    result[new TargetingContext(casterTile, Direction.NONE, null)] = 1; // Caster does not need to move so it's the only option
                }
            }
            else // If targeting, need to get proper targets and tile locations
            {
                HashSet<PhysicalInstance> enemies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team != caster.AssociatedTrainer.Team)]; // All the mons not from team. Save here so that knockback effects can add up even if throwing object/ally
                HashSet<PhysicalInstance> allies = [.. _ingameMonInstances.Where(m => m.AssociatedTrainer.Team == caster.AssociatedTrainer.Team)]; // All allied mons
                HashSet<PhysicalInstance> objects = [];
                if (move.TargetingMode.KnockBackDirection != null && move.TargetingMode.KnockBackDirection.Any(kb => kb != Direction.NONE)) // For moves that can have a knockback, will consider movable objects also a valid target to calculate them
                {
                    objects.UnionWith([.. _otherInstances.Where(o => !o.Immovable)]);
                }
                if (move.TargetingMode.Mode != TargetingLocation.CASTER_REF && move.TargetingMode.TilesAffected.Any(t => t != (0, 0))) // If move is not caster-ref (which always will manage to hit enemies from all angles, but this is also AOE stuff, there may be some targeting that may result from hitting an object and hurting enemy as part of AOE, which may be optimal
                {
                    objects.UnionWith([.. _otherInstances]); // Bit intensive but AOE ranged should not be that common
                }
                HashSet<PhysicalInstance> targets = [.. enemies, .. allies.Where(m => m != caster), .. objects]; // Will try to target all except self, objects too if they're useful
                List<Direction> directionsToCheck = move.TargetingMode.Mode switch // Check nothing or all dirs depending on wtf the move does
                {
                    TargetingLocation.ARC or TargetingLocation.RANGED_LINE => [Direction.NONE], // These ones have smart targeting and are symmetrical in area
                    _ => _allDirections, // These ones are coded only for foward and then the target is "rotated" to check
                };
                double GetMoveAreaEffectEstimation(Vector2D tile, Direction dir) // Gets the cummulative damage applied to all entities when move is used on a specific tile. Tile means the place where move starts (not the target/projectile)
                {
                    double CalculateEffectOnInstance(PhysicalInstance instance, double bpApplied)
                    {
                        double dmg = 0;
                        if (enemies.Contains(instance))
                        {
                            dmg += bpApplied;
                        }
                        else if (allies.Contains(instance) && instance != caster)
                        {
                            if (bpApplied < 0) // meaning it's healing?! Heal my mon friend, but calculate effectiveness as the % of BP added (e.g. to make pollen puff competitive)
                            {
                                PokemonInstance mon = (PokemonInstance)instance;
                                bpApplied = (1 - mon.HpPercent) / bpApplied; // E.g. a mon at 25% HP will receive a good amount of healing from this
                                bpApplied = Math.Clamp(bpApplied, -1, 0); // Can't overheal or heal full life unfort
                            }
                            dmg -= bpApplied;
                        }
                        else { } // Objects don't count for damage. Caster can't damage itself with a move
                        return dmg;
                    }
                    double cummulativeBp = 0;
                    foreach ((Vector2D nextAffectedTile, double bp, Direction kbDir) in move.TargetingMode.GetAffectedTileEffects(tile, dir))
                    {
                        // Check who or what is here
                        Tile nextTile = GetTileIfValid(nextAffectedTile);
                        if (nextTile != null && (nextTile.Occupier != null || nextAffectedTile == casterTile)) // If can hit something or it's where I am standing if casted here
                        {
                            PhysicalInstance hitInstance = (nextAffectedTile == casterTile) ? caster : nextTile.Occupier; // Check who just was hit here, add the corresponding Bp to it, negative if it harms allies
                            cummulativeBp += CalculateEffectOnInstance(hitInstance, bp);
                            if (kbDir != Direction.NONE)
                            {
                                // Move also contains knockback, so estimate this
                                if (objects.Contains(hitInstance) && hitInstance.Immovable) // If it's an object, make sure is movable in order to consider KB
                                {
                                    continue; // No need to estimate KB for immovables
                                }
                                RaycastParams raycastParams = new RaycastParams()
                                {
                                    Limited = objects.Contains(hitInstance) // Objects can go through diagonals, but not all mons TODO: Implement limber effect
                                };
                                foreach (Tile kbTile in RaycastDirection(nextAffectedTile, kbDir, raycastParams)) // This will essentially make the collision happen if entering non-null tile
                                {
                                    // Next tile, check if there's someone
                                    PhysicalInstance colliderInstance = kbTile.Occupier;
                                    if (colliderInstance != null)
                                    {
                                        // Meaning that the entities hit will receive damage
                                        cummulativeBp += CalculateEffectOnInstance(hitInstance, KNOCKBACK_BONUS_DAMAGE_ESTIMATION);
                                        cummulativeBp += CalculateEffectOnInstance(colliderInstance, KNOCKBACK_BONUS_DAMAGE_ESTIMATION);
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
                                    Vector2D longDelta = Vector2D.GetLongDelta(direction);
                                    Vector2D latDelta = Vector2D.GetLatDelta(direction);
                                    foreach (Vector2D nextAffectedDirection in move.TargetingMode.TilesAffected)
                                    {
                                        (int forwardOffset, int latOffset) = (nextAffectedDirection.X, nextAffectedDirection.Y);
                                        // Create delta X and Y relative of how much forward and lateral displacement
                                        Vector2D nextCasterTile = target.AssociatedTile.Coord + (longDelta * forwardOffset) + (latDelta * latOffset);
                                        // Now I know where caster would be standing, so use this as the basis for calculating damage
                                        if (CoordIsUsable(nextCasterTile, casterTile)) // Check if caster can actually go here
                                        {
                                            Direction casterDirection = Vector2D.GetOppositeDirection(direction);
                                            double resultingDamage = GetMoveAreaEffectEstimation(nextCasterTile, casterDirection);
                                            if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                            {
                                                result.Add(new TargetingContext(nextCasterTile, casterDirection, target), resultingDamage);
                                            }
                                        }
                                    }
                                }
                                break;
                            case TargetingLocation.ARC: // In this case a square within enemy area is valid
                                {
                                    // Finds location of target, calculates the relative direction then for each tile and then elaborates damage
                                    Vector2D targetCoord = target.AssociatedTile.Coord;
                                    foreach (Vector2D nextStandingTile in GetCoordsAroundMoveRange(move, targetCoord))
                                    {
                                        if (CoordIsUsable(nextStandingTile, casterTile) && (nextStandingTile - casterTile).LinfModule >= move.TargetingMode.MinRange) // If tile is valid and respects min distance, we move on
                                        {
                                            Vector2D arrow = targetCoord - nextStandingTile;
                                            Direction arrowDirection = Vector2D.GetFacingDirection(arrow);
                                            // Have the tile location as well as it's direction w.r.t. target, now apply move effect to check
                                            double resultingDamage = GetMoveAreaEffectEstimation(targetCoord, arrowDirection);
                                            if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                            {
                                                result.Add(new TargetingContext(nextStandingTile, arrowDirection, target), resultingDamage);
                                            }
                                        }
                                    }
                                }
                                break;
                            case TargetingLocation.STRAIGHT_LINE: // For this one, it's a raycast forward, every line is valid with a opposite direction
                            case TargetingLocation.DOUBLE_LINE:
                            case TargetingLocation.TRIPLE_LINE:
                                {
                                    Vector2D targetTile = target.AssociatedTile.Coord;
                                    Vector2D latDelta = Vector2D.GetLatDelta(direction);
                                    List<List<Vector2D>> targetTileSets = move.TargetingMode.Mode switch // The sets of damage depending each variation of the location of the beams (?!?!)
                                    {
                                        TargetingLocation.STRAIGHT_LINE => [[targetTile]],
                                        TargetingLocation.DOUBLE_LINE => [[targetTile, targetTile + 2 * latDelta], [targetTile, targetTile - 2 * latDelta]],
                                        TargetingLocation.TRIPLE_LINE => [[targetTile, targetTile + latDelta, targetTile - latDelta], [targetTile, targetTile + latDelta, targetTile + 2 * latDelta], [targetTile, targetTile - latDelta, targetTile - 2 * latDelta]],
                                        _ => throw new Exception("Unreachable")
                                    };
                                    RaycastParams rParams = new RaycastParams()
                                    {
                                        minL = move.TargetingMode.MinRange,
                                        maxL = move.TargetingMode.MaxRange // Raycast has a limit range equal to max range
                                    };
                                    foreach (Tile tile in RaycastDirection(targetTile, direction, rParams)) // Begin the most basic generic raycast forward
                                    {
                                        bool lineInterrupted = (tile.Occupier != null); // Meaning there's an obstacle in pathing, and this will be the last tile to check for this raycast
                                        List<Vector2D> standingTiles = move.TargetingMode.Mode switch // Which tiles associated with this beam are OK
                                        {
                                            TargetingLocation.STRAIGHT_LINE => [tile.Coord],
                                            TargetingLocation.DOUBLE_LINE => [tile.Coord + latDelta, tile.Coord - latDelta],
                                            TargetingLocation.TRIPLE_LINE => [tile.Coord, tile.Coord + latDelta, tile.Coord - latDelta],
                                            _ => throw new Exception("Unreachable")
                                        };
                                        for (int tileIdx = 0; tileIdx < standingTiles.Count; tileIdx++)
                                        {
                                            Vector2D standingTile = standingTiles[tileIdx];
                                            if (CoordIsUsable(standingTile, casterTile)) // If coord valid move on
                                            {
                                                // Move CAN be casted here and will hit opp with such direction
                                                Direction targetingDir = Vector2D.GetOppositeDirection(direction);
                                                double resultingDamage = 0;
                                                foreach (Vector2D damagedTile in targetTileSets[tileIdx])
                                                {
                                                    resultingDamage += GetMoveAreaEffectEstimation(damagedTile, targetingDir);
                                                }
                                                if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                                {
                                                    result.Add(new TargetingContext(standingTile, targetingDir, target), resultingDamage);
                                                }
                                            }
                                        }
                                        if (lineInterrupted) // Afterwards all beams will collide on this tile (or reached the caster) so there's no point in continuing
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
                                    // Finds location of target, calculates the relative direction then for each tile and then elaborates damage
                                    Vector2D targetCoord = target.AssociatedTile.Coord;
                                    foreach (Vector2D standingTile in GetCoordsAroundMoveRange(move, targetCoord))
                                    {
                                        if (CoordIsUsable(standingTile, casterTile)) // If caster is allowed to stand in this tile?
                                        {
                                            Direction dir = Vector2D.GetFacingDirection(target.AssociatedTile.Coord - standingTile); // This is where caster will be facing
                                            foreach (Tile tile in RaycastLine(standingTile, target.AssociatedTile.Coord, rParams)) // See if caster can cast to target
                                            {
                                                if (tile.Occupier != null && tile.Occupier == target) // If raycast results in finding the desired target, then means this coord where standing is a good one (dw as projs with AOE damage will use objects as targets too)
                                                {
                                                    double resultingDamage = GetMoveAreaEffectEstimation(tile.Coord, dir);
                                                    if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies
                                                    {
                                                        result.Add(new TargetingContext(standingTile, dir, target), resultingDamage);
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
                                break;
                            case TargetingLocation.RIPPLE_FROM_CASTER: // In this case a square within enemy area is valid, but also, adds them tiles as ripples instead of assuming target is hit (like some sort of raycast
                                {
                                    RaycastParams rParams = new RaycastParams()
                                    {
                                        minL = move.TargetingMode.MinRange,
                                        maxL = move.TargetingMode.MaxRange, // Raycast has a limit range equal to max range
                                        Limited = true // These effects are limited (wind)
                                    };
                                    // Finds location of target, calculates the relative direction then for each tile and then elaborates damage
                                    Vector2D targetCoord = target.AssociatedTile.Coord;
                                    foreach (Vector2D nextStandingTile in GetCoordsAroundMoveRange(move, targetCoord))
                                    {
                                        if (CoordIsUsable(nextStandingTile, casterTile) && (nextStandingTile - casterTile).LinfModule >= move.TargetingMode.MinRange) // If tile is valid and respects min distance, we move on
                                        {
                                            foreach (Tile tile in CircularRaycast(nextStandingTile, rParams))
                                            {
                                                Vector2D arrow = tile.Coord - nextStandingTile; // Check this tile and how much damage it'll recieve
                                                Direction arrowDirection = Vector2D.GetFacingDirection(arrow);
                                                // Each part of the wind will test the whole thing so it may get quite intensive but most of them tiles are empty and most winds won't have AOE I hope
                                                double resultingDamage = GetMoveAreaEffectEstimation(tile.Coord, arrowDirection);
                                                if (resultingDamage >= 0) // Add only positive outcomes, no point in planning to hit allies or duds
                                                {
                                                    result.Add(new TargetingContext(nextStandingTile, arrowDirection, target), resultingDamage);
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
            double baseMovSpeed = GetMonMvtSpeed(mon, false); // Mov speed in tile/s. Won't use tile-based multipliers because these'll be surface dependent
            double baseChargeSpeed = GetMonMoveChargeSpeed(mon, false); // Mov charging speed in bars/s (read above)
            // Dijkstra and actual search and determining winner
            Dictionary<Vector2D, double> tileTotalTime = [];
            PriorityQueue<Vector2D, double> frontier = new PriorityQueue<Vector2D, double>(); // Frontier for this particular goal
            Dictionary<Vector2D, Vector2D> tileBestConnection = [];
            Dictionary<Vector2D, Vector2D> tileBestNextStep = [];
            tileTotalTime[startCoord] = 0;
            frontier.Enqueue(startCoord, 0);
            tileBestConnection[startCoord] = startCoord;
            tileBestNextStep[startCoord] = startCoord;
            // Some extra things to calculate context of when a move is ready, etc
            Dictionary<Vector2D, double> tileChargeLeft = [];
            double moveBarsLeft = (mon.Sm.State == InstanceState.PREPARATION) ? mon.Sm.StateCounter : 0;
            tileChargeLeft[startCoord] = moveBarsLeft;
            // To determine choice between multiple goals
            TargetingContext bestTargetingContext = new TargetingContext(startCoord, facingDir, null); // If no good options, mon will just stay sill, better than hitting friends
            double bestScore = -double.Epsilon; // A path of 0 is still the best path even if mon won't be able to succeed
            Vector2D bestNextTile = startCoord;
            // Now begin search for best goal candidate
            foreach (KeyValuePair<TargetingContext, double> goalKvp in tileCandidatesEffect.OrderBy(t => (t.Key.Coord - startCoord).LinfModule)) // Check each candidate. Frontier is shared between all. Start with closest one to avoid redundancies or weird mvts
            {
                TargetingContext goal = goalKvp.Key;
                double effectScore = goalKvp.Value;
                // Do Dijkstra stuff
                while (!tileTotalTime.ContainsKey(goal.Coord) && frontier.Count > 0) // Continue until goal is found or frontier ran out (strange combo, would ony happen if goal unaccesible)
                {
                    if (_debugPathfinding) DebugDrawGrid("Explored tiles", [.. tileTotalTime.Keys]);
                    Vector2D nextTile = frontier.Dequeue();
                    double accumulatedCost = tileTotalTime[nextTile];
                    // Also check the cost to leave this tile, knowing the tile exists
                    double speedMultiplier = GetTileStatMultiplier(mon, GetTileIfValid(nextTile), MonStat.SPEED);
                    double leaveTileTime = 1 / GetNewMovementSpeed(baseMovSpeed, speedMultiplier);
                    // Also check how much the load bar moved while leaving this tile
                    moveBarsLeft = tileChargeLeft[nextTile];
                    if (moveBarsLeft > 0) // If still charging, continue updating
                    {
                        moveBarsLeft -= leaveTileTime * GetNewChargeSpeed(baseChargeSpeed, speedMultiplier); // In the time the movement happened the move bar charged somewhat, add this value
                        if (moveBarsLeft < 0) moveBarsLeft = 0;
                    }
                    // Now check neigbors, add to queue
                    foreach (Vector2D adjCoord in GetAdjacentCoords(nextTile, false)) // Get all neighbors. TODO: Add limber option for some mons to be able to squeeze better
                    {
                        if (tileTotalTime.ContainsKey(adjCoord)) continue; // Skip tile if already explored as Dijkstra guarantees first instance is min cost
                        double candidateCost = 1;
                        if (!CoordIsUsable(adjCoord, startCoord))
                        {
                            if (CanPlanPathOverTile(adjCoord))
                            {
                                candidateCost *= PLAN_OVER_INSTANCE_PENALTY; // Basically, try your best to path somewhere else but if not possible can continue here. Penalize time by say 10
                            }
                            else // If tile unusable, just move to the next, won't add here as this can't be reached this way
                            {
                                continue;
                            }
                        }
                        if (Vector2D.GetFacingDirection(adjCoord - nextTile) != facingDir) // TODO: This depends on nature
                        {
                            candidateCost *= 1.01; // Increase cost slightly to nudge movement plan to always try to move straight
                        }
                        candidateCost *= leaveTileTime; // The actual time cost to move from into a desired tile (travel time to adjCoord)
                        // Ok time to add the new tile into the fray
                        double newCost = accumulatedCost + candidateCost;
                        tileTotalTime[adjCoord] = newCost;
                        frontier.Enqueue(adjCoord, newCost);
                        tileBestConnection[adjCoord] = nextTile; // Best way is where i came from
                        tileBestNextStep[adjCoord] = (nextTile == startCoord) ? adjCoord : tileBestNextStep[nextTile]; // propagate best origin to decide single step
                        tileChargeLeft[adjCoord] = moveBarsLeft; // This is how much charged the move is at this stage
                    }
                }
                if (_debugPathfinding)
                {
                    if (tileTotalTime.ContainsKey(goal.Coord)) // Print path to goal
                    {
                        HashSet<Vector2D> bestpathTiles = [];
                        Vector2D checkedTile = goal.Coord;
                        do
                        {
                            bestpathTiles.Add(checkedTile);
                            checkedTile = tileBestConnection[checkedTile];
                        } while (checkedTile != startCoord);
                        DebugDrawGrid($"Best path to goal {goal.Coord}", bestpathTiles);
                    }
                    else // Not found?1 just pritn explored and error message
                    {
                        DebugDrawGrid($"Path to goal {goal.Coord} not found!", [.. tileTotalTime.Keys]);
                    }
                }
                // Now the goal with its total time cost is known
                if (tileTotalTime.TryGetValue(goal.Coord, out double pathCost)) // In case the goal is reachable, then check if it's best option (unreachable goals are not even considered)
                {
                    // Path cost contains the time at the tile, and then needs to (potentially) wait until preparation time
                    double remainingTime = tileChargeLeft[goal.Coord]; // This is how much bar left to charge (if any)
                    double speedMultiplier = GetTileStatMultiplier(mon, GetTileIfValid(goal.Coord), MonStat.SPEED);
                    remainingTime /= GetNewChargeSpeed(baseChargeSpeed, speedMultiplier); // How much time remaining would it take to charge the bar
                    remainingTime += pathCost;
                    double timeout = (mon.Sm.State == InstanceState.TARGETING) ? mon.Sm.StateCounter : double.PositiveInfinity;
                    if (remainingTime < timeout) // No point in planning if going to timeout
                    {
                        if (remainingTime == 0) // This is specifically in the case where mon is already standing in the exact place it'd need to be (e.g standing in a valid target)
                        {
                            remainingTime = 0.99 / GetNewMovementSpeed(baseMovSpeed, speedMultiplier); // In this case, give the mon the chance to consider moving 1 more time (or more) if this provides notable improvements
                            // If this would time out however, do not do this
                            if (remainingTime > timeout)
                            {
                                remainingTime = 0;
                            }
                        }
                        double resultingScore = effectScore / remainingTime; // Calculate the goal in essentially dps (or actually, effect per second)
                        // TODO: Mult here if target needs to be prioritized (ability, nature, etc)
                        bool betterGoal = resultingScore > bestScore;
                        if (resultingScore == bestScore) // If identical (very rare, involves still-charging states in the same direction, and then basically just pick the closest
                        {
                            int distToTarget = (goal.Coord - goal.Target.AssociatedTile.Coord).LinfModule;
                            int oldDistToTarget = (bestTargetingContext.Coord - bestTargetingContext.Target.AssociatedTile.Coord).LinfModule;
                            // Basically, if conditions are very equal, then choose the closest distance since it'll look better and means there's better aiming of proj
                            betterGoal = distToTarget < oldDistToTarget;
                        }
                        if (betterGoal) // This will only happen if goal is reachable
                        {
                            bestTargetingContext = goal;
                            bestScore = resultingScore;
                            bestNextTile = tileBestNextStep[goal.Coord];
                        }
                    }
                }
            }
            // Finally, explored all possible goals
            Direction directionToFace = (bestNextTile == startCoord) ? bestTargetingContext.Dir : Vector2D.GetFacingDirection(bestNextTile - startCoord); // If mon already in best location, copy the location of target, otherwise face for movement
            if (directionToFace == Direction.NONE) directionToFace = facingDir; // Make the mon face somewhere damn it
            return new TargetingContext(bestNextTile, directionToFace, bestTargetingContext.Target); // Return both the best next step for a mon, as well as the target we're aiming for and the dir to lock in to, bestStartingTile will tell us where we need to be
        }
    }
}
