using Gameplay.GameEngine;
using Gameplay.GameplayElements;
using Gameplay.GameplayElementsContainer;
using Utilities;

namespace GameSimulator
{
    public partial class GameSimulator
    {
        bool _debugBattleState = true;
        List<PokemonInstance> _ingameMonInstances = [];
        List<PhysicalInstance> _otherInstances = [];
        StatusCondition _sleepStatus = GameplayElementsContainer.GlobalData.StatusConditions["Sleep"];
        bool _forceUpdate = false; // Whether the SM will force update of 0 timedelta, modifiablke by events that will force to recalculcate e.g. speeds and the sort
        /// <summary>
        /// Performs the battle simulation
        /// </summary>
        /// <returns>The winning team</returns>
        Side SimulateBattle()
        {
            // Init all objects
            foreach (Vector2D coord in _namedPartitions.Values.SelectMany(p => p.GetAllTileCoords()))
            {
                Tile tile = GetTileIfValid(coord);
                if (tile != null && tile.Occupier != null) // If there's an object in this tile
                {
                    tile.Occupier.Sm = new InstanceStateMachine() // Init state but in none state since all these objects are not moving or anything
                    {
                        State = InstanceState.NONE
                    };
                    _otherInstances.Add(tile.Occupier);
                }
            }
            // Init all mons in the field
            if (!RefreshAllTrainers()) throw new Exception("Game was over before it even began!");
            bool battleFinished = false;
            double nextTimeDelta = 0;
            while (!battleFinished)
            {
                if (_forceUpdate) // Force update will force delta to 0
                {
                    nextTimeDelta = 0;
                    _forceUpdate = false;
                }
                _ellapsedTime += nextTimeDelta; // Update clock
                if (_debugBattleState) DebugDrawGrid($"[{_ellapsedTime}]");
                // Update all mons
                double thisDelta = nextTimeDelta;
                nextTimeDelta = float.MaxValue;
                foreach (PokemonInstance nextMon in _ingameMonInstances)
                {
                    nextTimeDelta = Math.Min(nextTimeDelta, UpdateState(nextMon, thisDelta)); // Calculate which delta to do next
                }
                // Then update all everything else (projectiles, weather entities, etc)
                foreach (PhysicalInstance nextInstance in _otherInstances.Where(i => i.Sm.State != InstanceState.NONE)) // Need to avoid inanimate (i.e. potential) objects
                {
                    nextTimeDelta = Math.Min(nextTimeDelta, UpdateState(nextInstance, thisDelta));
                }
                // After all objects resolved, next pass involves checking if any mon still alive, check if game ends, etc
                bool monAmountReduced = false;
                for (int i = 0; i < _ingameMonInstances.Count; i++)
                {
                    PokemonInstance nextMon = _ingameMonInstances[i];
                    if (nextMon.HpPercent <= 0 || !_activeTrainers.Contains(nextMon.AssociatedTrainer)) // If mon has died or their trainer lost the game for any reason
                    {
                        monAmountReduced = true;
                        if (nextMon.IsBoss)
                        {
                            _activeTrainers.Remove(nextMon.AssociatedTrainer); // Remove this trainer from the set, they lost because bossmon lost
                        }
                        nextMon.AssociatedTile.Occupier = null; // Remove physically from battlefield
                        nextMon.AssociatedTile = null;
                        _ingameMonInstances.RemoveAt(i); // Remove this mon from queue
                        i--;
                    }
                }
                if (monAmountReduced) battleFinished = !RefreshAllTrainers(); // If battle ongoing, then do a check for all trainers to make sure all have the correct amount, and check if battle can continue
            }
            return _activeTrainers.Select(t => t.Team).Distinct().FirstOrDefault(); // Return the first (maybe unique) side still remaining
        }
        #region Init/Refresh
        /// <summary>
        /// Refreshes all trainer states, adds the mons to the field if needed as the trainer loses mons or whatever
        /// </summary>
        /// <returns>Whether the game can continue or is ended</returns>
        bool RefreshAllTrainers()
        {
            // Init each mon for a trainer until there's enough mons for them
            for (int i = 0; i < _activeTrainers.Count; i++)
            {
                TrainerInstance trainer = _activeTrainers[i];
                bool trainerStillAlive = UpdateTrainerMonsInField(trainer);
                if (!trainerStillAlive) // If trainer lost all their mons, then this trainer doesn't play anymore
                {
                    _activeTrainers.RemoveAt(i);
                    i--;
                }
            }
            bool gameContinues = _activeTrainers.Select(t => t.Team).Distinct().Count() > 1; // Game still on as long as there's more than 1 team still in the fight
            gameContinues &= (_parameters.FocusedSide == Side.ALL) || _activeTrainers.Any(t => t.Team == _parameters.FocusedSide); // Game will stop also if there's a focused side and no more trainer of this side
            return gameContinues;
        }
        /// <summary>
        /// Checks a trainer and keeps adding mons in the launchpad until the desired number of mons in the field is fulfilled (also checks if a trainer lost)
        /// </summary>
        /// <param name="trainer">Which trainer to update</param>
        /// <returns>Whether the trainer can continue</returns>
        bool UpdateTrainerMonsInField(TrainerInstance trainer)
        {
            int nMons = _ingameMonInstances.Where(p => p.AssociatedTrainer == trainer).Count(); // Check the already present mons in the field that are owned by this trainer
            List<Vector2D> thisTrainersLaunchpad = GetLaunchpadValidCoords(trainer.Team, trainer.AutoDistributeMons);
            while (nMons < trainer.MaxMonsInField) // If I can add more, I add
            {
                PokemonInstance nextMon = PrepareTrainersNextMon(trainer);
                if (nextMon != null) // If there's a valid mon to add, do so
                {
                    Tile validTile = thisTrainersLaunchpad.Select(GetTileIfValid).Where(t => t != null && t.Occupier == null).FirstOrDefault(); // Gets the first unoccupied valid tile
                    if (validTile == null) throw new Exception("No more tile to place Pokemon, this should not happen!");
                    // Apply mon to tile and tile to mon
                    validTile.Occupier = nextMon;
                    nextMon.AssociatedTile = validTile;
                    // Make the mon look center of field
                    nextMon.Sm.Facing = GetRelativeDirectionToPartition(validTile.Coord, Direction.CENTER_LINEAR_ABS, GetMasterPartition());
                    nextMon.Sm.MovementDirection = GetRelativeDirectionToPartition(validTile.Coord, Direction.CENTER_LINEAR_ABS, GetMasterPartition());
                    nMons++;
                }
                else // No mon to add
                {
                    break; // ok we end here then
                }
            }
            return nMons > 0; // Trainer still in the race if they have any mons still in there
        }
        /// <summary>
        /// If trainer can add a mon, gets it and prepares it
        /// </summary>
        /// <param name="trainer">Which trainer to get mon from</param>
        /// <returns>The mon, or null if there's none</returns>
        PokemonInstance PrepareTrainersNextMon(TrainerInstance trainer)
        {
            PokemonInstance mon = trainer.PokemonInTeam.Where(p => p.HpPercent > 0 && !_ingameMonInstances.Contains(p)).FirstOrDefault(); // Get all mons that can actually fight and not already init
            if (mon != null)
            {
                // If not null, can then initialize it
                mon.SpeciesOverride = null;
                mon.ShuffledMoveIndices = [.. Enumerable.Range(0, mon.ActiveMoves.Count)];
                RefreshMonMoves(mon);
                mon.MoveUses = [.. mon.ActiveMoves.Select(m => m.Uses)];
                // Then create a state machine for the mon and add into db
                _ingameMonInstances.Add(mon);
                mon.Sm = new InstanceStateMachine();
                // Status condition cleanup, remove all expired or ones that shouldn't persist between fights
                foreach (StatusCondition status in mon.StatusConditions.Where(kvp => !kvp.Key.Persists || kvp.Value <= 0).Select(kvp => kvp.Key))
                {
                    mon.StatusConditions.Remove(status);
                }
                // Afterwards, check sleep in particular since it's a status that actually affects the state
                if (mon.StatusConditions.TryGetValue(_sleepStatus, out int sleepDuration))
                {
                    mon.Sm.State = InstanceState.SLEEP; // In this case mon will begin at sleep and not start phase
                    mon.Sm.StateCounter = sleepDuration;
                }
            }
            return mon;
        }
        /// <summary>
        /// Refreshes a mon's moves, useful for when mon has used all it's options
        /// </summary>
        /// <param name="mon">Which mon to reset</param>
        void RefreshMonMoves(PokemonInstance mon)
        {
            GeneralUtilities.ShuffleList(mon.ShuffledMoveIndices, _rng); // Shuffle the moves and reset the picker index
            mon.NextMovePicker = 0;
        }
        /// <summary>
        /// Gets the tiles corresponding to a launchpad where to put mons
        /// </summary>
        /// <param name="side">Which side to try</param>
        /// <param name="autoArrange">If it's arranged evenly and in a pretty manner or just go in order</param>
        /// <returns>A list of tiles to try to place someone</returns>
        List<Vector2D> GetLaunchpadValidCoords(Side side, bool autoArrange)
        {
            Partition teamsLaunchpad = _namedPartitions[side];
            List<Vector2D> launchpadValidCoords = []; // Will check which are the valid tiles
            if (side == Side.BOTTOM || side == Side.TOP)
            {
                int y = (teamsLaunchpad.EndY + teamsLaunchpad.BegY) / 2; // Get the y point (fixed)
                for (int x = teamsLaunchpad.BegX; x <= teamsLaunchpad.EndX; x++)
                {
                    launchpadValidCoords.Add((x, y));
                }
            }
            else if (side == Side.LEFT || side == Side.RIGHT)
            {
                int x = (teamsLaunchpad.EndX + teamsLaunchpad.BegX) / 2; // Get the x point (fixed)
                for (int y = teamsLaunchpad.BegX; y <= teamsLaunchpad.EndY; y++)
                {
                    launchpadValidCoords.Add((x, y));
                }
            }
            else // Field is just the center partition
            {
                launchpadValidCoords = [.. teamsLaunchpad.GetAllTileCoords()];
                if (!autoArrange) GeneralUtilities.ShuffleList(launchpadValidCoords, _rng); // If not an even arrangement, at least randomize the coords
            }
            if (autoArrange) // Finally, if auto arranging, use my trademark (??) algorithm for evenly dividing and choosing the best next launchpad tile
            {
                // No idea if this works for any number though...
                List<Vector2D> arrangedCoords = [];
                List<List<Vector2D>> leftSideChunks;
                // Begin by creating initial seed list of leftchunk, which is centermost thing removed if list odd, otherwise just split
                int midway = launchpadValidCoords.Count / 2; // Get index of middle and beginning of right side
                if (launchpadValidCoords.Count % 2 != 0)
                {
                    arrangedCoords.Add(launchpadValidCoords[midway]);
                }
                leftSideChunks = [[.. launchpadValidCoords[..midway]]]; // Begin with a single midway chunk
                while (leftSideChunks.Count > 0) // While there's chunks left
                {
                    List<List<Vector2D>> newLeftChunks = [];
                    foreach (List<Vector2D> nextChunks in leftSideChunks) // Grab each chunk, split in half, add remaining to next
                    {
                        if (nextChunks.Count > 0) // Skip empty chunks naturally
                        {
                            midway = nextChunks.Count / 2;
                            Vector2D elem = nextChunks[midway];
                            int idx = launchpadValidCoords.IndexOf(elem); // find the opposing one
                            idx = launchpadValidCoords.Count - idx - 1; // Reflect
                            arrangedCoords.Add(elem);
                            arrangedCoords.Add(launchpadValidCoords[idx]);
                            // Finally create the new chunks for this
                            newLeftChunks.Add([.. nextChunks[..midway]]); // Left half
                            newLeftChunks.Add([.. nextChunks[(midway + 1)..]]); // Right half
                        }
                    }
                    leftSideChunks = newLeftChunks;
                }
                launchpadValidCoords = arrangedCoords; // ok now this is the result
            }
            return launchpadValidCoords;
        }
        #endregion
        #region State Machine Update
        /// <summary>
        /// Gets the move currently selected by a mon
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <returns>The move currently selected</returns>
        Move FetchMonCurrentMove(PokemonInstance mon)
        {
            return mon.ActiveMoves[FetchCurrentMoveIndex(mon)];
        }
        /// <summary>
        /// Gets the index of the move currently in place
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <returns>The index of the move currently in use this turn</returns>
        int FetchCurrentMoveIndex(PokemonInstance mon)
        {
            return mon.ShuffledMoveIndices[mon.NextMovePicker];
        }
        /// <summary>
        /// Returns the next update time for the instance, normally given by the state machine
        /// </summary>
        /// <returns>The next time delta when the instance does sth</returns>
        double GetNextUpdateTime(PhysicalInstance instance)
        {
            double nextUpdate;
            if (instance.Sm.State == InstanceState.PREPARATION) // Preparation is the prep of a move, and thus will begin at the move's bars and decrease by the load speed
            {
                PokemonInstance mon = (PokemonInstance)instance;
                nextUpdate = instance.Sm.StateCounter / GetMonMoveChargeSpeed(mon, true); // Bars left divided bars per sec (will return how many seconds it'll take). Use all mults
            }
            else // Otherwise it's just a timer
            {
                nextUpdate = instance.Sm.StateCounter; // Next update for unit
            }
            if (instance.Sm.State == InstanceState.PREPARATION || instance.Sm.State == InstanceState.TARGETING) // If this one can also do conscious movement, check when step will happen, compare which one sooner
            {
                PokemonInstance mon = (PokemonInstance)instance;
                double walkUpdate = 1 - instance.Sm.StepPercentage; // How much "steps" i need to do before moving
                if (walkUpdate < 0) walkUpdate = 0; // Capped to 0 to make the next step happen next one
                double speed = GetMonMvtSpeed(mon, true); // Use all mults
                walkUpdate /= speed; // This becomes the time needed for the next step
                nextUpdate = Math.Min(nextUpdate, walkUpdate); // The update is whichever's sooner
            }
            return nextUpdate;
        }
        /// <summary>
        /// Updates the state of a specific mon, including analyzing the state machine thoroughly
        /// </summary>
        /// <param name="instance">Instance to update</param>
        /// <param name="updateDelta">Update time for this next frame in seconds</param>
        /// <returns>This entity's next refresh time</returns>
        double UpdateState(PhysicalInstance instance, double updateDelta)
        {
            // First thing to do is check mobility of mon (see if need to enter new tile)
            if ((instance.Sm.State == InstanceState.TARGETING) || (instance.Sm.State == InstanceState.PREPARATION)) // If instance is allowed to plan its own movement, which for now is these states only
            {
                PokemonInstance mon = (PokemonInstance)instance;
                instance.Sm.StepPercentage += updateDelta * GetMonMvtSpeed(mon, true); // Speed times time is the distance it made. Use all mults
                bool performStep = instance.Sm.StepPercentage >= 1;
                if (performStep || instance.Sm.State == InstanceState.TARGETING) // meaning the mon needs to do a target
                {
                    Dictionary<TargetingContext, double> potentialTargets = GetMoveTargetingValues(mon, FetchMonCurrentMove(mon)); // This will find where mon can go/be to hit its move
                    TargetingContext chosenTarget = PlanMoveOptimiseEffect(mon, potentialTargets); // This one returns the best possible target
                    mon.Sm.Target = chosenTarget; // TODO smarter decisions ig
                    if (chosenTarget.Dir != Direction.NONE) // Face to where the move needs to, either for target or step
                    {
                        mon.Sm.MovementDirection = mon.Sm.Facing = chosenTarget.Dir;
                    }
                    if (performStep) // If needs to step
                    {
                        instance.Sm.StepPercentage -= 1; // Use the step action. Even if no step is needed, will just burn the reaction time and wait for next one
                        if (mon.AssociatedTile.Coord != chosenTarget.Coord) // If actually need to move, also do the step itself...
                        {
                            PerformStep(mon);
                        }
                    }
                }
            }
            // Execute whatever the current state needs to do
            ExecuteState(instance, updateDelta);
            // Should be good? Return the needed update time for this sm
            return GetNextUpdateTime(instance);
        }
        /// <summary>
        /// Executes a state from a given state machine, i.e. engine does what's expected from this state, if anything
        /// </summary>
        /// <param name="instance">id of entity whose state updates</param>
        /// <param name="updateDelta">Update delta, to decide what to do and also update the timer if needed</param>
        void ExecuteState(PhysicalInstance instance, double updateDelta)
        {
            switch (instance.Sm.State)
            {
                case InstanceState.START_PHASE:
                    instance.Sm.StateCounter -= updateDelta;
                    if (instance.Sm.StateCounter <= 0) // Time to go to prep stage!
                    {
                        // Time to switch into prep state, with the mon charging a move and all that
                        EnterNewState(instance, InstanceState.PREPARATION);
                    }
                    break;
                case InstanceState.END_PHASE:
                    instance.Sm.StateCounter -= updateDelta;
                    if (instance.Sm.StateCounter <= 0) // Time to go to start phase after applying end of turn effects and choosing next move
                    {
                        // TODO EOT effects
                        PokemonInstance mon = (PokemonInstance)instance;
                        mon.MoveUses[FetchCurrentMoveIndex(mon)]--; // Remove one use from this move
                        // Find next move to attempt
                        if (mon.MoveUses.Any(u => u != 0))
                        {
                            do
                            {
                                mon.NextMovePicker++;
                                if (mon.NextMovePicker >= mon.ShuffledMoveIndices.Count) // If already cycled, then need to start all over
                                {
                                    RefreshMonMoves(mon);
                                }
                            }
                            while (mon.MoveUses[FetchCurrentMoveIndex(mon)] == 0); // Continue trying to find move that can be used
                        }
                        else
                        {
                            DebugPermanentBreakpoint("A mon ran out of uses in all its moves?!");
                        }
                        EnterNewState(instance, InstanceState.START_PHASE);
                    }
                    break;
                case InstanceState.PREPARATION:
                    {
                        PokemonInstance mon = (PokemonInstance)instance;
                        instance.Sm.StateCounter -= updateDelta * GetMonMoveChargeSpeed(mon, true); // Just load the move bar. Use all mults
                        if (instance.Sm.StateCounter <= 0) // Once the mon charges all bars, the mon switches automatically to targeting mode
                        {
                            EnterNewState(instance, InstanceState.TARGETING);
                        }
                    }
                    break;
                case InstanceState.TARGETING:
                    {
                        // Mon (confirmed to be, in this state), target should've been calculated on beginning
                        PokemonInstance mon = (PokemonInstance)instance;
                        if (mon.Sm.Target.Coord == mon.AssociatedTile.Coord) // Move can now be performed, mon is in the correct place and is able to go!
                        {
                            EnterNewState(instance, InstanceState.USING_MOVE); // TODO: At some point, this becomes more complex as we need to ask the move what to do after locking target
                        }
                        else // Otherwise just continue waiting for the opportunity
                        {
                            DebugPermanentBreakpoint("A mon is ready to use a move but not yet in place!");
                            instance.Sm.StateCounter -= updateDelta;
                            if (instance.Sm.StateCounter <= 0) // Meaning the move reached a timeout and mon lost the window for targeting
                            {
                                EnterNewState(instance, InstanceState.END_PHASE);
                            }
                        }
                    }
                    break;
                case InstanceState.USING_MOVE:
                    {
                        PokemonInstance mon = (PokemonInstance)instance;
                        Move move = FetchMonCurrentMove((PokemonInstance)instance);
                        move.Cast(this, mon); // Finally, it is time to use the move and see what the effects are
                        // Continue with the SM which should automatically go to the next stage which may imply waiting or something
                        instance.Sm.StateCounter -= updateDelta;
                        if (instance.Sm.StateCounter <= 0) // TODO: Implement moves SM as moves get more comples
                        {
                            EnterNewState(instance, InstanceState.MOVE_FINISHED);
                        }
                    }
                    break;
                case InstanceState.MOVE_FINISHED:
                    instance.Sm.StateCounter -= updateDelta;
                    if (instance.Sm.StateCounter <= 0) // Move to end phase, nothing to do here
                    {
                        EnterNewState(instance, InstanceState.END_PHASE);
                    }
                    break;
                case InstanceState.FLINCH: // Flinch state will resume the state as if nothing happened (probably)
                    instance.Sm.StateCounter -= updateDelta;
                    if (instance.Sm.StateCounter <= 0) // Flinch ended, will restore state
                    {
                        // TODO Check with move if it's ok to restore, or instead jump elsewhere
                        RecoverFromInterruptedState(instance);
                    }
                    break;
                case InstanceState.KNOCKBACK:
                    instance.Sm.StateCounter -= updateDelta;
                    if (instance.Sm.StateCounter <= 0) // Time to step and advance KB state
                    {
                        bool step = PerformStep(instance);
                        instance.Sm.StateCounter = KNOCKBACK_SPEED; // Prepare for next one
                        // This is done in this order so that a KB of 1 insta advances, waits KNOCKBACK_SPEED, and then checks if ended afterwards (i.e. a mini flinch always and not paused after hit to start moving which looks weird)
                        if (!step || !instance.Sm.AuxVariables.TryGetValue(SmVariable.MOVEMENT_STATE_REMAINING_TILES, out int remainingKb) || remainingKb == 0) // Restore if reached end or for some reason there's no more kb
                        {
                            // Restoration like when flinching
                            RecoverFromInterruptedState(instance);
                        }
                        else
                        {
                            GeneralUtilities.AddtemToCountDictionary(instance.Sm.AuxVariables, SmVariable.MOVEMENT_STATE_REMAINING_TILES, -1); // Remove one tile of the kb tiles
                        }
                    }
                    break;
                case InstanceState.SLEEP:
                    instance.Sm.StateCounter -= updateDelta;
                    if (instance.Sm.StateCounter <= 0) // Time to wake up
                    {
                        // TODO Check with move if it's ok to restore, or instead jump elsewhere
                        ((PokemonInstance)instance).StatusConditions.Remove(_sleepStatus); // Remove sleep since it elapsed
                        if (instance.Sm.InterruptedState != InstanceState.NONE) // If there was a state before (e.g. recover from interrupt)
                        {
                            EnterNewState(instance, instance.Sm.InterruptedState); // Restores indirectly, by forcing state to start again
                        }
                        else
                        {
                            EnterNewState(instance, InstanceState.START_PHASE);
                        }
                        CleanInterruptState(instance.Sm);
                    }
                    break;
                case InstanceState.GROUND_CHARGE: // Very similar states, move until end and then will need to ask whichever move decided to do this
                case InstanceState.JUMPING:
                case InstanceState.BULLDOZING:
                case InstanceState.PROJECTILE:
                    instance.Sm.StateCounter -= updateDelta;
                    if (instance.Sm.StateCounter <= 0) // Time to do step
                    {
                        GeneralUtilities.AddtemToCountDictionary(instance.Sm.AuxVariables, SmVariable.MOVEMENT_STATE_REMAINING_TILES, -1); // Remove one tile of the kb tiles
                        bool step = PerformStep(instance);
                        instance.Sm.StateCounter = KNOCKBACK_SPEED; // TODO: NOT REALLY, EACH PROJ OR MOVEMENT THING NEEDS TO ASK FOR THE RIGHT VALUE, SOME FAST SOME SLOW
                        if (!step || !instance.Sm.AuxVariables.TryGetValue(SmVariable.MOVEMENT_STATE_REMAINING_TILES, out int remainingMvt) || remainingMvt == 0) // Restore if reached end or for some reason there's no more kb
                        {
                            // Notify end of state, otherwise this is an infinite loop
                        }
                    }
                    break;
                case InstanceState.NONE: // For inactive objects and the sort
                    break; // Does nothing
                // Move/Logic based states also do nothing but need to be constantly notifying the move/owner in order to eventually get unstuck from this
                // Unrecognised or unimplemented states go here and will throw until i do something about them
                default:
                    throw new Exception($"State {instance.Sm.State} not implemented");
            }
        }
        /// <summary>
        /// Enters a new state (puts the sm in the correct values)
        /// </summary>
        /// <param name="instance">Which instance</param>
        /// <param name="newState">Which state</param>
        void EnterNewState(PhysicalInstance instance, InstanceState newState)
        {
            instance.Sm.State = newState; // Apply new state
            switch (newState)
            {
                case InstanceState.START_PHASE:
                    instance.Sm.StateCounter = 0;
                    break;
                case InstanceState.END_PHASE:
                    instance.Sm.StateCounter = 0;
                    break;
                case InstanceState.PREPARATION:
                    // Prepare state to use movement, with chargin amount being the move bars needed and speed dependent, also restart movement
                    instance.Sm.StepPercentage = 0;
                    PokemonInstance mon = (PokemonInstance)instance;
                    mon.Sm.StateCounter = FetchMonCurrentMove(mon).Bars;
                    break;
                case InstanceState.TARGETING:
                    _forceUpdate = true; // A mon that enters target may be able to insta-hit opp if in right place so an update needs to be made to target + decide
                    instance.Sm.StateCounter = TARGET_PHASE_TIMEOUT; // Set targeting phase timeout
                    break;
                // States that do no extra stuff when they begin, either because their counters were already set or whatever
                // Coincidentally they're all move-related so the move can always re-set all the timers they want
                case InstanceState.USING_MOVE:
                case InstanceState.MOVE_FINISHED:
                case InstanceState.FLINCH:
                case InstanceState.KNOCKBACK:
                case InstanceState.SLEEP:
                case InstanceState.GROUND_CHARGE:
                case InstanceState.JUMPING:
                case InstanceState.BULLDOZING:
                case InstanceState.PROJECTILE:
                case InstanceState.NONE:
                    instance.Sm.StateCounter = 0;
                    break;
                default: // Unknown and unhandled states need to be consciously added
                    throw new Exception($"State {instance.Sm.State} not implemented");
            }
        }
        /// <summary>
        /// Recovers an instance from interrupted state
        /// </summary>
        /// <param name="instance"></param>
        void RecoverFromInterruptedState(PhysicalInstance instance)
        {
            instance.Sm.Facing = instance.Sm.InterruptedFacing;
            instance.Sm.State = instance.Sm.InterruptedState;
            instance.Sm.StateCounter = instance.Sm.InterruptedStateCounter;
            CleanInterruptState(instance.Sm);
        }
        /// <summary>
        /// Clears the interrupt state to NONE (avoid bugs?)
        /// </summary>
        /// <param name="sm"></param>
        void CleanInterruptState(InstanceStateMachine sm)
        {
            sm.InterruptedFacing = Direction.NONE;
            sm.InterruptedState = InstanceState.NONE;
            sm.InterruptedStateCounter = 0;
        }
        /// <summary>
        /// Makes instance perform a step in a direction
        /// </summary>
        /// <param name="instance">Instance to use</param>
        ///<returns>If it could perform step properly</returns>
        bool PerformStep(PhysicalInstance instance)
        {
            bool result = false;
            Vector2D newCoord = instance.AssociatedTile.Coord + Vector2D.GetLongDelta(instance.Sm.MovementDirection); // Calculate new tile
            Tile newTile = GetTileIfValid(newCoord);
            if (newTile != null && newTile.Occupier == null) // If there's a valid tile we can go to
            {
                // Switch tiles
                instance.AssociatedTile.Occupier = null;
                newTile.Occupier = instance;
                instance.AssociatedTile = newTile;
                result = true; // Step succesful
            }
            return result;
        }
        /// <summary>
        /// Applies the flinch state to a mon
        /// </summary>
        /// <param name="mon">Which mon</param>
        /// <param name="duration">How long the flinch will last (min)</param>
        /// <param name="flinchDirection">Direction where flinched mon is facing</param>
        /// <returns></returns>
        bool ApplyFlinch(PokemonInstance mon, double duration, Direction flinchDirection)
        {
            // If mon is already flinched, then it's not interrupted, the counter is just updated and flinch refreshed
            bool success = true;
            if (mon.Sm.State == InstanceState.FLINCH)
            {
                mon.Sm.Facing = flinchDirection;
                mon.Sm.StateCounter = Math.Max(mon.Sm.StateCounter, duration); // Just update duration to highest value (normally the largest)
            }
            // Sleep can't be interrupted, as the restoration of the state may be weird and we don't want to actually wake up on hit...
            else if (mon.Sm.State == InstanceState.SLEEP)
            {
                success = false;
            }
            else
            {
                if (mon.Sm.State == InstanceState.KNOCKBACK) // Knockback status is insta done and then replaced by flinch
                {
                    mon.Sm.AuxVariables.Remove(SmVariable.MOVEMENT_STATE_REMAINING_TILES); // Terminate knockback on the spot
                    RecoverFromInterruptedState(mon); // Recovers the mon state, cancelling the knockback
                }
                // Interrupt with flinch
                mon.Sm.InterruptedState = mon.Sm.State;
                mon.Sm.InterruptedFacing = mon.Sm.Facing;
                mon.Sm.InterruptedStateCounter = mon.Sm.StateCounter;
                // New state (flinch)
                mon.Sm.State = InstanceState.FLINCH;
                mon.Sm.Facing = flinchDirection;
                mon.Sm.StateCounter = duration;
            }
            return success;
        }
        #endregion
    }
}
