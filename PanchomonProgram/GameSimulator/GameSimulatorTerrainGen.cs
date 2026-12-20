using Gameplay.GameEngine;
using Gameplay.GameplayElementsContainer;
using Utilities;

namespace GameSimulator
{
    public partial class GameSimulator
    {
        public bool _debugTerrainGen = false; // Insane naming and accesibility for a var that should be const bool but its the best way to toggle it codewise
        // Structural elements
        const int LAUNCHPAD_DEPTH = 3; // Add 3 extra for launchpad
        const int BOARD_DIM = 15; // Board is 15x15 (plus launchpads)
        readonly Tile[,] _grid = new Tile[2 * LAUNCHPAD_DEPTH + BOARD_DIM, 2 * LAUNCHPAD_DEPTH + BOARD_DIM]; // All tiles are null but will be init
        readonly Dictionary<Side, Partition> _namedPartitions = new Dictionary<Side, Partition>(); // This will contain launchpads and also, specifically separated by side
        /// <summary>
        /// Gets a representation of the master partition in order to know more about life
        /// </summary>
        /// <returns></returns>
        Partition GetMasterPartition()
        {
            return new Partition(0, 0, _grid.GetLength(0) - 1, _grid.GetLength(1) - 1);
        }
        /// <summary>
        /// Gets a tile of grid, null if tile doesn't exist or OOB
        /// </summary>
        /// <param name="coord">Coord</param>
        /// <returns>Tile (if valid) or null</returns>
        Tile GetTileIfValid(Vector2D coord)
        {
            Tile theTile = null;
            if (coord.X >= 0 && coord.X < _grid.GetLength(0) && coord.Y >= 0 && coord.Y < _grid.GetLength(1))
            {
                theTile = _grid[coord.X, coord.Y];
            }
            return theTile;
        }
        /// <summary>
        /// Applies a brush to tile, overrides if "" does nothing if null. Applies ocuppier size tiling
        /// </summary>
        /// <param name="brush"></param>
        /// <param name="tileCoord">coord of tile to paint</param>
        void ApplyBrushToTile(TileBrush brush, Vector2D tileCoord)
        {
            if (!brush.DoesSomething) return;
            Tile tile = GetTileIfValid(tileCoord);
            if (brush.Occupier != null)
            {
                if (brush.Occupier == "")
                {
                    tile.Occupier = null;
                }
                else
                {
                    tile.Occupier = GameplayElementsContainer.GlobalData.PhysicalObjects[brush.Occupier].Clone();
                    tile.Occupier.AssociatedTile = tile;
                }
            }
            if (brush.TileEffect != null)
            {
                if (brush.TileEffect == "")
                {
                    tile.Effect = null;
                }
                else
                {
                    tile.Effect = GameplayElementsContainer.GlobalData.TileEffects[brush.TileEffect].Clone();
                    tile.Effect.AssociatedTile = tile;
                }
            }
            if (brush.TileSurface != null) tile.Surface = GameplayElementsContainer.GlobalData.Surfaces[brush.TileSurface]; // This should never be "no surface""
            if (brush.CliffFace != null) tile.CliffFace = brush.CliffFace == "" ? CliffFace.NONE : Enum.Parse<CliffFace>(brush.CliffFace);
        }
        /// <summary>
        /// Checks if placing the brush in a specific X,Y coord blocks the way. Useful to avoid adding roadblocks. This only checks up-down and left-right as most solids block diagonals anyway
        /// </summary>
        /// <param name="brush">Which brush is checked</param>
        /// <param name="coord">Coord where to check</param>
        /// <returns></returns>
        bool IsBrushBlockingWay(TileBrush brush, Vector2D coord)
        {
            if (brush.AffectsMovement && (GetTileIfValid(coord)?.IsMovementAffected() ?? false)) // If brush blocks the way, need a precautionary measure. If the tile already was blocker, then I don't care because this brush won't change that ig
            {
                // Need to check if the 3x3 area around brush is free
                bool[] topOccupied = new bool[3];
                bool[] bottomOccupied = new bool[3];
                bool[] leftOccupied = new bool[3];
                bool[] rightOccupied = new bool[3];
                bool topFree = true;
                bool bottomFree = true;
                bool leftFree = true;
                bool rightFree = true;
                // Quick pass to verify what's around
                int i, j, idx;
                for (i = coord.X - 1, idx = 0; i <= coord.X + 1; i++, idx++) // Check vertical occupancy
                {
                    j = coord.Y - 1;
                    topOccupied[idx] = !(GetTileIfValid((i, j))?.IsMovementAffected() ?? false); // Tile is occupied if tile oob, non init or it is init but is occupied
                    topFree &= !topOccupied[idx];
                    j = coord.Y + 1;
                    bottomOccupied[idx] = !(GetTileIfValid((i, j))?.IsMovementAffected() ?? false);
                    bottomFree &= !bottomOccupied[idx];
                }
                for (j = coord.Y - 1, idx = 0; j <= coord.Y + 1; j++, idx++) // Check horizontal occupancy
                {
                    i = coord.X - 1;
                    leftOccupied[idx] = !(GetTileIfValid((i, j))?.IsMovementAffected() ?? false);
                    leftFree &= !leftOccupied[idx];
                    i = coord.X + 1;
                    rightOccupied[idx] = !(GetTileIfValid((i, j))?.IsMovementAffected() ?? false);
                    rightFree &= !rightOccupied[idx];
                }
                // Now, check UD and LR occupance and the result will depend on whether the mon can move lr
                if ((!topOccupied[1] && !bottomOccupied[1]) && !(leftFree || rightFree))
                {
                    return true;
                }
                if ((!leftOccupied[1] && !rightOccupied[1]) && !(topFree || bottomFree))
                {
                    return true;
                }
                // The ones where the mon turns in an L shape
                if (!topOccupied[1] && !rightOccupied[1])
                {
                    bool longWayFree = bottomFree && leftFree;
                    bool shortWayFree = !topOccupied[2];
                    if (!(longWayFree || shortWayFree)) return true;
                }
                if (!topOccupied[1] && !leftOccupied[1])
                {
                    bool longWayFree = bottomFree && rightFree;
                    bool shortWayFree = !topOccupied[0];
                    if (!(longWayFree || shortWayFree)) return true;
                }
                if (!bottomOccupied[1] && !rightOccupied[1])
                {
                    bool longWayFree = topFree && leftFree;
                    bool shortWayFree = !bottomOccupied[2];
                    if (!(longWayFree || shortWayFree)) return true;
                }
                if (!bottomOccupied[1] && !leftOccupied[1])
                {
                    bool longWayFree = topFree && rightFree;
                    bool shortWayFree = !bottomOccupied[0];
                    if (!(longWayFree || shortWayFree)) return true;
                }
            }
            return false;
        }
        /// <summary>
        /// Initializes and draws battlefield, ready to start sim after
        /// </summary>
        void InitBattlefield()
        {
            PartitionSpace CurrentPartitionSpace = new PartitionSpace(); // Generate the macro level of child partitions
            List<Side> allSides = [Side.FIELD, Side.BOTTOM, Side.TOP, Side.LEFT, Side.RIGHT];
            foreach (Side side in allSides)
            {
                if (side == Side.FIELD || _parameters.SidesPresent.Contains(side)) // Only initialize field and launchpads for valid players
                {
                    // Create the corresponding side partition and add. Has -1 because beg-end is inclusive
                    Partition nextParty = side switch
                    {
                        Side.FIELD => new Partition(LAUNCHPAD_DEPTH, LAUNCHPAD_DEPTH, BOARD_DIM + LAUNCHPAD_DEPTH - 1, BOARD_DIM + LAUNCHPAD_DEPTH - 1),
                        Side.BOTTOM => new Partition(LAUNCHPAD_DEPTH, BOARD_DIM + LAUNCHPAD_DEPTH, BOARD_DIM + LAUNCHPAD_DEPTH - 1, BOARD_DIM + 2 * LAUNCHPAD_DEPTH - 1),
                        Side.TOP => new Partition(LAUNCHPAD_DEPTH, 0, BOARD_DIM + LAUNCHPAD_DEPTH - 1, LAUNCHPAD_DEPTH - 1),
                        Side.LEFT => new Partition(0, LAUNCHPAD_DEPTH, LAUNCHPAD_DEPTH - 1, BOARD_DIM + LAUNCHPAD_DEPTH - 1),
                        Side.RIGHT => new Partition(BOARD_DIM + LAUNCHPAD_DEPTH, LAUNCHPAD_DEPTH, BOARD_DIM + 2 * LAUNCHPAD_DEPTH - 1, BOARD_DIM + LAUNCHPAD_DEPTH - 1),
                        _ => throw new Exception($"The side {side} is not a valid trainer side, something happened"),
                    };
                    CurrentPartitionSpace.AddNewPartition(nextParty);
                    _namedPartitions.Add(side, nextParty); // The launchpads are added for additional launchpad-based ops
                    foreach (Vector2D coord in nextParty.GetAllTileCoords()) // Paint this square with the basic brush
                    {
                        _grid[coord.X, coord.Y] = new Tile(coord); // Instance tile
                        ApplyBrushToTile(_parameters.TerrainGenerator.BasicBrush, coord); // Apply the basic brush to this tile with all the things
                    }
                    if (_debugTerrainGen) DebugDrawGrid($"Generated Partition {side}");
                }
            }
            Partition world = new Partition(0, 0, BOARD_DIM + 2 * LAUNCHPAD_DEPTH - 1, BOARD_DIM + 2 * LAUNCHPAD_DEPTH - 1); // Should never be used as this risks getting out of bounds if careless, but it _is_ the parent of everything
            PropagateActions(_parameters.TerrainGenerator.PropagatorActions, CurrentPartitionSpace, world); // Now begin the iterative process of drawing the map
        }
        /// <summary>
        /// Propagates a series of tile propagation actions on the current partition list. This is the big one.
        /// If more parties are created, this function nests recursively, with the references 1,2, etc.
        /// </summary>
        /// <param name="actions">Which actions to perform on the parties</param>
        /// <param name="currentPartitions">Which partitions to apply the actions to. This may be edited while actions execute</param>
        void PropagateActions(List<TilePropagatorAction> actions, PartitionSpace currentPartitions, Partition parent)
        {
            if (actions == null) return; // Nothing to do here...
            if (_debugTerrainGen) DebugDrawGrid($"About to start next level of propagation");
            List<Partition> decoratedRooms = [];
            foreach (TilePropagatorAction action in actions)
            {
                List<Partition> identifiedRooms = [.. currentPartitions.GetPartitions().Where(p => p.Width > 1 && p.Height > 1 && !_namedPartitions.ContainsValue(p))];
                // Check which action to actually perform. Normally, it's the action itself but if it is templated, fetch the action instead from template db
                TilePropagatorAction nextAction = (action.Action == PropagationAction.TEMPLATE) ? GameplayElementsContainer.GlobalData.TemplatePropagationActions[action.Tags] : action;
                if (!string.IsNullOrEmpty(nextAction.Tags))
                {
                    string[] tags = [.. nextAction.Tags.Split(',').Select(t => t.Trim())];
                    if (tags.Any(t =>
                            (nextAction.Tags.Contains('¬') && _parameters.BattleTags.Contains(nextAction.Tags.Replace("¬", ""))) || // Tags with ¬ SHOULD NOT be here
                            (!nextAction.Tags.Contains('¬') && !_parameters.BattleTags.Contains(nextAction.Tags)) // Tags without ¬ NEED to be here
                        ))
                        continue; // Skip if tags conditions not satisfied
                }
                // Execute action
                List<Partition> targets = action.ChildTarget switch // Get all the partitions I'm going to work with
                {
                    PropagationTarget.BATTLE_FIELD => [_namedPartitions[Side.FIELD]],
                    PropagationTarget.EVERYWHERE => [GetMasterPartition()],
                    PropagationTarget.ALL_NON_LAUNCHPAD => [.. currentPartitions.GetPartitions().Where(p => (p.Id == (int)Side.FIELD) || !_namedPartitions.ContainsValue(p))], // Get field or any that's not a launchpad
                    PropagationTarget.RANDOM_ONE => [GeneralUtilities.GetRandomPick([.. currentPartitions.GetPartitions()], _rng)],
                    PropagationTarget.ALL_SHUFFLE => GeneralUtilities.ShuffleList([.. currentPartitions.GetPartitions()], _rng),
                    PropagationTarget.ALL_BLANK_ROOMS => [.. identifiedRooms.Where(p => !decoratedRooms.Contains(p))], // Get all that haven't been marked yet
                    PropagationTarget.N_BLANK_ROOM => [.. GeneralUtilities.ShuffleList([.. identifiedRooms.Where(p => !decoratedRooms.Contains(p))], _rng).Take((int)Math.Round(action.RoomDecorationPercent * identifiedRooms.Count))], // Get the first n random rooms that haven't been marked yet
                    PropagationTarget.ALL_SIMULTANEOUSLY => [currentPartitions.GetPartitions().First()], // It doesn't matter which one, just apply all
                    PropagationTarget.ALL_LAUNCHPAD => [.. _namedPartitions.Where(p => p.Key != Side.FIELD).Select(p => p.Value)],
                    PropagationTarget.INSETS => [.. currentPartitions.GetPartitions().Where(p => p.Id >= 1 && p.Id <= 9)], // The inset pair
                    PropagationTarget.ALL => [.. currentPartitions.GetPartitions()], // All
                    _ => [currentPartitions.GetPartition((int)action.ChildTarget)], // Otherwise try to cast and fuck it
                };
                // Party space can now be modified freely from this point onwards since targets was isolated. However user will need to be careful with op order as further tasks will also operate on generated partitions
                foreach (Partition target in targets) // About to perform the action on each part
                {
                    if (target == null) continue;
                    PartitionSpace newSpace = new PartitionSpace();
                    bool partitionStillExists = nextAction.Action switch
                    {
                        PropagationAction.SPLIT_LINE => LineDivide(target, nextAction, newSpace),
                        PropagationAction.SPLIT_ROOM => RectangularDivide(target, nextAction, newSpace),
                        PropagationAction.SPLIT_LINES => MultiLineDivide(target, nextAction, newSpace),
                        PropagationAction.FILL => FillPartition(target, nextAction), // A fill never generates more things so
                        PropagationAction.JOIN_PARTITIONS => JoinPartitionsInSpace(currentPartitions, nextAction), // Works to merge all current partitions
                        PropagationAction.PAINT_EVERYWHERE or PropagationAction.PAINT_AT_CENTER or PropagationAction.PAINT_AT_CORNER or PropagationAction.PAINT_AT_EDGES or PropagationAction.PAINT_MID_EDGES => Paint(target, nextAction, newSpace),
                        PropagationAction.PATH_FROM_PARTITION => DrawPath(target, nextAction, parent, newSpace),
                        PropagationAction.FLOOD_OFFSET => FloodExpand(target, nextAction), // Flood expansion
                        PropagationAction.FLOOD_DRY => FloodDry(target, nextAction),
                        _ => throw new Exception($"Unsupported partition action {nextAction.Action}")
                    };
                    if (newSpace.GetPartitionCount() > 0) // If the op caused more sub-partitions (childs) need to apply axtra actions and decide who remains
                    {
                        Partition newParent = nextAction.Action switch // Parent will actually depend on whether the action is a partition action or not
                        {
                            PropagationAction.SPLIT_LINE or
                            PropagationAction.SPLIT_ROOM or
                            PropagationAction.SPLIT_LINES => target, // These truly are subdivisions where they become the new parent
                            PropagationAction.FILL or
                            PropagationAction.JOIN_PARTITIONS or
                            PropagationAction.PAINT_EVERYWHERE or
                            PropagationAction.PAINT_AT_CENTER or
                            PropagationAction.PAINT_AT_CORNER or
                            PropagationAction.PAINT_AT_EDGES or
                            PropagationAction.PAINT_MID_EDGES or
                            PropagationAction.PATH_FROM_PARTITION or
                            PropagationAction.FLOOD_OFFSET or
                            PropagationAction.FLOOD_DRY => parent, // These don't, bound parent is the same, useful for raycasting
                            _ => throw new Exception($"Unsupported partition action {nextAction.Action}")
                        };
                        PropagateActions(nextAction.PartitionActions, newSpace, newParent); // Apply further actions to the new spaces that were created
                        if (!partitionStillExists) // If this action caused this partition to be split or removed
                        {
                            currentPartitions.RemovePartition(target); // Then, removes parent since it was subdivided
                            currentPartitions.MergeSpace(newSpace); // Apply the new space to the merge space
                        }
                    }
                    if (_debugTerrainGen) DebugDrawGrid($"After {nextAction.Action} on partition {target.Id}");
                    if (action.ChildTarget == PropagationTarget.ALL_BLANK_ROOMS || action.ChildTarget == PropagationTarget.N_BLANK_ROOM)
                    {
                        decoratedRooms.Add(target);
                    }
                }
            }
        }
        /// <summary>
        /// Applies a specific brush to a line or rectangular area in the map
        /// </summary>
        /// <param name="brush">Which brush to apply</param>
        /// <param name="minX">Min X</param>
        /// <param name="minY">Min Y</param>
        /// <param name="maxX">Max X</param>
        /// <param name="maxY">Max Y</param>
        void ApplyBrushToRectangularRegion(TileBrush brush, int minX, int minY, int maxX, int maxY)
        {
            if (!brush.DoesSomething) return;
            for (int i = minX; i <= maxX; i++)
            {
                for (int j = minY; j <= maxY; j++)
                {
                    ApplyBrushToTile(brush, (i, j));
                }
            }
        }
        /// <summary>
        /// Applies a brush only on rectangular borders, so that remaining drawing is a O
        /// </summary>
        /// <param name="brush">Brush to apply</param>
        /// <param name="startX">Offset to begin</param>
        /// <param name="startY">Offset to begin</param>
        /// <param name="width">Size inclusive</param>
        /// <param name="height">Size inclusive</param>
        void ApplyBrushToRectangularBorders(TileBrush brush, int startX, int startY, int width, int height)
        {
            // Do it in 2 parts, first = and then || on the rest lol
            if (!brush.DoesSomething) return;
            for (int i = startX; i < startX + width; i++)
            {
                ApplyBrushToTile(brush, (i, startY));
                ApplyBrushToTile(brush, (i, startY + height - 1));
            }
            for (int i = startY + 1; i < startY + height - 1; i++) // Remaining ones are smaller
            {
                ApplyBrushToTile(brush, (startX, i));
                ApplyBrushToTile(brush, (startX + width - 1, i));
            }
        }
        SplitOrientation GetAbsolutePartitionOrientation(Partition partition, SplitOrientation orientation)
        {
            return orientation switch
            {
                SplitOrientation.ANY => GeneralUtilities.GetRandomPick([SplitOrientation.HORIZONTAL, SplitOrientation.VERTICAL], _rng), // Random 50-50 chance
                SplitOrientation.HORIZONTAL => SplitOrientation.HORIZONTAL,
                SplitOrientation.VERTICAL => SplitOrientation.VERTICAL,
                SplitOrientation.LARGEST => (partition.Width > partition.Height) ? SplitOrientation.HORIZONTAL : SplitOrientation.VERTICAL, // Partition the largest one
                SplitOrientation.ANY_WEIGHTED => (GeneralUtilities.GetRandomWeightedIndex([partition.Width, partition.Height], _rng) == 0) ? SplitOrientation.HORIZONTAL : SplitOrientation.VERTICAL, // If width has more weight ot vice versa
                _ => throw new Exception($"{orientation} is not a valid known orientation")
            }; // The orientation i'll use depends on the desired parameter
        }
        /// <summary>
        /// Adds a partition to a space if the dimensions make sense
        /// </summary>
        /// <param name="minX">Dimension</param>
        /// <param name="maxX">Dimension</param>
        /// <param name="minY">Dimension</param>
        /// <param name="maxY">Dimension</param>
        /// <param name="spaceToAddTo">Where to add</param>
        /// <param name="desiredIndex">Index to use (or default one)</param>
        static void AddPartitionIfValid(int minX, int maxX, int minY, int maxY, PartitionSpace spaceToAddTo, int desiredIndex = -1)
        {
            if (minX <= maxX && minY <= maxY) // If square exists, i.e. the partition line is such that there's still a part square, then generate it
            {
                spaceToAddTo.AddNewPartition(new Partition(minX, minY, maxX, maxY), desiredIndex);
            }
        }
        /// <summary>
        /// Divides a partition over a line
        /// </summary>
        /// <param name="partition">Which partition to divide</param>
        /// <param name="parameters">The parameter for this split, measured in actions</param>
        /// <param name="newPartitions">The Place where all new sub partitions is added, for extra stuff</param>
        /// <returns>Whether the element operated on still exists</returns>
        bool LineDivide(Partition partition, TilePropagatorAction parameters, PartitionSpace newPartitions)
        {
            // Begin with the line examination, which tile does it begin? Horizontal-Vertical is flipped since it refers to the "line" orientation not the length of the rectangle
            SplitOrientation orientation = GetAbsolutePartitionOrientation(partition, parameters.SplitOrientation);
            TileBrush brush = parameters.Brush;
            int brushSize = brush.DoesSomething ? 1 : 0;
            int dimension = GeneralUtilities.GetRandomDecayingInt(partition.GetAbsoluteOffset(parameters.DimensionalParameters[0].Min, orientation, brushSize),
                partition.GetAbsoluteOffset(parameters.DimensionalParameters[0].Max, orientation, brushSize),
                parameters.DimensionalParameters[0].Decay, _rng);
            // Apply the draw
            (int minX, int maxX) = (orientation == SplitOrientation.VERTICAL) ? (partition.BegX, partition.EndX) : (dimension, dimension); // Determine how x and y move
            (int minY, int maxY) = (orientation == SplitOrientation.HORIZONTAL) ? (partition.BegY, partition.EndY) : (dimension, dimension);
            ApplyBrushToRectangularRegion(brush, minX, minY, maxX, maxY);
            // Partition 0, from square until line (left/up)
            (minX, maxX) = (orientation == SplitOrientation.VERTICAL) ? (partition.BegX, partition.EndX) : (partition.BegX, dimension - brushSize);
            (minY, maxY) = (orientation == SplitOrientation.HORIZONTAL) ? (partition.BegY, partition.EndY) : (partition.BegY, dimension - brushSize);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 0);
            // Partition 1, from line until end (right/down)
            (minX, maxX) = (orientation == SplitOrientation.VERTICAL) ? (partition.BegX, partition.EndX) : (dimension + 1, partition.EndX);
            (minY, maxY) = (orientation == SplitOrientation.HORIZONTAL) ? (partition.BegY, partition.EndY) : (dimension + 1, partition.EndY);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 1);
            // Finally, returns whether this part should be removed
            return !brush.AffectsMovement;
        }
        /// <summary>
        /// Divides a partition by placing a square with a wall in the middle, results in 9 partitions somehow, since the division is the square itself plus its potential 8 neighbors.
        /// Partition order is 0 for the generated one, plus 1-8 from topleft
        /// </summary>
        /// <param name="partition">Which partition to divide</param>
        /// <param name="parameters">The parameter for this split, measured in actions</param>
        /// <param name="newPartitions">The Place where all new sub partitions is added, for extra stuff</param>
        /// <returns>Whether the element operated on still exists</returns>
        bool RectangularDivide(Partition partition, TilePropagatorAction parameters, PartitionSpace newPartitions)
        {
            // Begin with the square examination, whats the dimension, and the offset? Get all, for X, Y
            SplitOrientation orientation = GetAbsolutePartitionOrientation(partition, parameters.SplitOrientation);
            // Converting potential relative dims into absolute X,Y ones (retainign which one's the main)
            PropagationDimension nextDim = (orientation == SplitOrientation.HORIZONTAL) ? parameters.DimensionalParameters[0] : parameters.DimensionalParameters[1];
            int xDim = GeneralUtilities.GetRandomDecayingInt(partition.GetAbsoluteDimension(nextDim.Min, SplitOrientation.HORIZONTAL),
                partition.GetAbsoluteDimension(nextDim.Max, SplitOrientation.HORIZONTAL),
                nextDim.Decay, _rng);
            nextDim = (orientation == SplitOrientation.VERTICAL) ? parameters.DimensionalParameters[0] : parameters.DimensionalParameters[1];
            int yDim = GeneralUtilities.GetRandomDecayingInt(partition.GetAbsoluteDimension(nextDim.Min, SplitOrientation.VERTICAL),
                partition.GetAbsoluteDimension(nextDim.Max, SplitOrientation.VERTICAL),
                nextDim.Decay, _rng);
            nextDim = (orientation == SplitOrientation.HORIZONTAL) ? parameters.DimensionalParameters[2] : parameters.DimensionalParameters[3];
            int xBase = GeneralUtilities.GetRandomDecayingInt(partition.GetAbsoluteOffset(nextDim.Min, SplitOrientation.HORIZONTAL, xDim),
                partition.GetAbsoluteOffset(nextDim.Max, SplitOrientation.HORIZONTAL, xDim),
                nextDim.Decay, _rng);
            nextDim = (orientation == SplitOrientation.VERTICAL) ? parameters.DimensionalParameters[2] : parameters.DimensionalParameters[3];
            int yBase = GeneralUtilities.GetRandomDecayingInt(partition.GetAbsoluteOffset(nextDim.Min, SplitOrientation.VERTICAL, yDim),
                partition.GetAbsoluteOffset(nextDim.Max, SplitOrientation.VERTICAL, yDim),
                nextDim.Decay, _rng);
            // Finally, crop the square dimension so it never ever exceeds parent partition
            xDim = Math.Min(xDim, partition.Width - (xBase - partition.BegX));
            yDim = Math.Min(yDim, partition.Height - (yBase - partition.BegY));
            // Apply the draw of the wall
            TileBrush brush = parameters.Brush;
            ApplyBrushToRectangularBorders(brush, xBase, yBase, xDim, yDim);
            // Then partition the 9 spaces with the center one being 0. Mind the brush size as this sets the wall size, there may not be a wall
            int brushSize = brush.DoesSomething ? 1 : 0;
            // Partition 0 is the inside of the box
            (int minX, int maxX) = (xBase + brushSize, xBase + xDim - brushSize - 1); // An inset of the walls
            (int minY, int maxY) = (yBase + brushSize, yBase + yDim - brushSize - 1);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 0);
            // Then the funny 8 ones all around
            // 1 = tl
            (minX, maxX) = (partition.BegX, xBase - 1);
            (minY, maxY) = (partition.BegY, yBase - 1);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 1);
            // 2 = t
            (minX, maxX) = (xBase, xBase + xDim - 1);
            (minY, maxY) = (partition.BegY, yBase - 1);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 2);
            // 3 = tr
            (minX, maxX) = (xBase + xDim, partition.EndX);
            (minY, maxY) = (partition.BegY, yBase - 1);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 3);
            // 4 = l
            (minX, maxX) = (partition.BegX, xBase - 1);
            (minY, maxY) = (yBase, yBase + yDim - 1);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 4);
            // 5 = r
            (minX, maxX) = (xBase + xDim, partition.EndX);
            (minY, maxY) = (yBase, yBase + yDim - 1);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 5);
            // 6 = bl
            (minX, maxX) = (partition.BegX, xBase - 1);
            (minY, maxY) = (yBase + yDim, partition.EndY);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 6);
            // 7 = tl
            (minX, maxX) = (xBase, xBase + xDim - 1);
            (minY, maxY) = (yBase + yDim, partition.EndY);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 7);
            // 8 = tl
            (minX, maxX) = (xBase + xDim, partition.EndX);
            (minY, maxY) = (yBase + yDim, partition.EndY);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions, 8);
            // Finally, returns whether this part should be removed
            return !brush.AffectsMovement;
        }
        /// <summary>
        /// Divides the current partition into multiple N divisions which may then be offset slightly
        /// </summary>
        /// <param name="partition">Partition to divide</param>
        /// <param name="parameters">Params</param>
        /// <param name="newPartitions">Place where all new paritions will be put</param>
        /// <returns>Whether the element operated on still exists</returns>
        bool MultiLineDivide(Partition partition, TilePropagatorAction parameters, PartitionSpace newPartitions)
        {
            // Begin with the line examination, which tile does it begin? Horizontal-Vertical is flipped since it refers to the "line" orientation not the length of the rectangle
            SplitOrientation orientation = GetAbsolutePartitionOrientation(partition, parameters.SplitOrientation);
            TileBrush brush = parameters.Brush;
            int brushSize = brush.DoesSomething ? 1 : 0;
            if ((parameters.DimensionalParameters[0].Min >= 1) ^ (parameters.DimensionalParameters[0].Max >= 1)) // XOR to verify that both elements are in the same side of 1
            {
                throw new Exception("For a split the param min/max need to both be an integer or both be a fraction!");
            }
            PropagationDimension dim = parameters.DimensionalParameters[0];
            int n = (dim.Min >= 1) ?
                GeneralUtilities.GetRandomDecayingInt(
                    (int)Math.Round(dim.Min),
                    (int)Math.Round(dim.Max),
                    dim.Decay, _rng) :
                GeneralUtilities.GetRandomDecayingInt( // Would be kinda stupid to do it this way. This split is better with integers
                    (int)Math.Round(1 / dim.Max),
                    (int)Math.Round(1 / dim.Min),
                    dim.Decay, _rng);
            int w = (orientation == SplitOrientation.VERTICAL) ? partition.Height : partition.Width; // Need to get w for limiting w properly
            n = Math.Clamp(n, 1, (w + brushSize) / (brushSize + 1)); // Limit N to realistic amount
            // Begin split
            int minX;
            int maxX;
            int minY;
            int maxY;
            double step = 1.0 / n; // How much the step'll be
            int offsetMax = orientation == SplitOrientation.HORIZONTAL ? partition.Width : partition.Height; // This gets us the width/height of the rectangle before subdividing
            offsetMax /= 2 * n; // Limit the max value for an offset to avoid potential for overlaps
            int remainingChunkIndex = partition.GetAbsoluteOffset(0, orientation, brushSize); // Get the index to start parititoning
            for (int i = 0; i < n - 1; i++) // Need to partition using n-1 walls
            {
                // Where would the wall be located in absolute terms?
                double nextWallLocation = step * (i + 1);
                int wallIndex = partition.GetAbsoluteOffset(nextWallLocation, orientation, brushSize);
                // Add some noise offset
                dim = parameters.DimensionalParameters[1];
                int offsetNoise = (dim.Max >= 1) ?
                GeneralUtilities.GetRandomDecayingInt((int)Math.Round(dim.Min), (int)Math.Round(dim.Max), dim.Decay, _rng) :
                GeneralUtilities.GetRandomDecayingInt(dim.Min * offsetMax, dim.Max * offsetMax, dim.Decay, _rng);
                offsetNoise = Math.Clamp(offsetNoise, 0, offsetMax); // Clamp it to avoid excessive overlapping and stuff
                wallIndex += GeneralUtilities.GetRandomBool(0.5, _rng) ? offsetNoise : -offsetNoise; // Add or remove this offset
                // Apply the next draw
                (minX, maxX) = (orientation == SplitOrientation.VERTICAL) ? (partition.BegX, partition.EndX) : (wallIndex, wallIndex); // Determine how x and y move
                (minY, maxY) = (orientation == SplitOrientation.HORIZONTAL) ? (partition.BegY, partition.EndY) : (wallIndex, wallIndex);
                ApplyBrushToRectangularRegion(brush, minX, minY, maxX, maxY);
                // Draw the next partition
                (minX, maxX) = (orientation == SplitOrientation.VERTICAL) ? (partition.BegX, partition.EndX) : (remainingChunkIndex, wallIndex - 1);
                (minY, maxY) = (orientation == SplitOrientation.HORIZONTAL) ? (partition.BegY, partition.EndY) : (remainingChunkIndex, wallIndex - 1);
                AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions);
                remainingChunkIndex = wallIndex + brushSize; // Continue after the wall with the next one
            }
            // After last wall, a final partition may remain
            (minX, maxX) = (orientation == SplitOrientation.VERTICAL) ? (partition.BegX, partition.EndX) : (remainingChunkIndex, partition.EndX);
            (minY, maxY) = (orientation == SplitOrientation.HORIZONTAL) ? (partition.BegY, partition.EndY) : (remainingChunkIndex, partition.EndY);
            AddPartitionIfValid(minX, maxX, minY, maxY, newPartitions);
            // Finally, returns whether this part should be removed
            return !brush.AffectsMovement;
        }
        /// <summary>
        /// Fills a partition with a brush, invalidates it if the brush is non-movement
        /// </summary>
        /// <param name="partition">Which partition to fill</param>
        /// <param name="parameters">Params</param>
        /// <returns>Whether the element operated on exists as a valid partition</returns>
        bool FillPartition(Partition partition, TilePropagatorAction parameters)
        {
            bool partitionKill = parameters.Brush.AffectsMovement; // A brush that serves as a wall would kill the partition if it fills it
            ApplyBrushToRectangularRegion(parameters.Brush, partition.BegX, partition.BegY, partition.EndX, partition.EndY);
            if (partitionKill)
            {
                partition.Alive = false; // Affects the path connections
            }
            return !partitionKill;
        }
        /// <summary>
        /// Joins all the partitions inside the desired space to join
        /// </summary>
        /// <param name="spaceToJoin">Which space to join</param>
        /// <param name="parameters">Parameters that define how the partitions are joined</param>
        /// <returns>Always true, this operation never removes partitions</returns>
        bool JoinPartitionsInSpace(PartitionSpace spaceToJoin, TilePropagatorAction parameters)
        {
            if (parameters.ChildTarget != PropagationTarget.ALL_SIMULTANEOUSLY) throw new Exception("This action is meant to be used on all simultaneously. If this is not the case, something has gone wrong.");
            // Get partitions to join and a map of tiles and which partition it belongs to
            List<Partition> partitions = [.. spaceToJoin.GetPartitions()]; // Get all partitions, raw, need to check what joins to what
            Dictionary<Vector2D, int> tilePartDict = new Dictionary<Vector2D, int>();
            Dictionary<int, int> connectionsPerNode = new Dictionary<int, int>();
            foreach (Partition partition in partitions)
            {
                foreach (Vector2D coord in partition.GetAllTileCoords())
                {
                    tilePartDict.Add(coord, partition.Id);
                }
                connectionsPerNode[partition.Id] = 0; // All parts begin unjoined
            }
            // Now the data structs needed for the tree
            HashSet<(int, int, int, Direction)> potentialConnections = new HashSet<(int, int, int, Direction)>(); // Contains all the potential valid connections that could be attempted. Id1->Id2, Distance, which direction from Id1
            Dictionary<(int, int), List<Vector2D>> potentialConectionValidStarts = new Dictionary<(int, int), List<Vector2D>>(); // Valid starts for joining 2 rectangles
            HashSet<(int, Vector2D, Direction)> knownPartitionStarts = new HashSet<(int, Vector2D, Direction)>();
            double sortingExponent = parameters.DimensionalParameters[0].Decay;
            for (int i = 0; i < partitions.Count; i++) // Check each part with each part
            {
                Partition partSource = partitions[i];
                if (!partSource.Alive) continue; // No joining dead partitions
                for (int j = i + 1; j < partitions.Count; j++)
                {
                    Partition partDest = partitions[j];
                    if (!partDest.Alive) continue; // No joining dead partitions
                    if (spaceToJoin.GetSetParent(partSource.Id) == spaceToJoin.GetSetParent(partDest.Id)) continue; // Also, won't join partitions that are already joined at the beginning of this op (because they were purposely joined as part of a previous one)
                    // Check if there's chance of overlap, and which tiles will do that, cause a raycast in each
                    (Direction connectionDirection, int overlapMin, int overlapMax) = partSource.GetRaycastableTowards(partDest);
                    if (connectionDirection != Direction.NONE)
                    {
                        // Ok they may join
                        (int minX, int maxX) = connectionDirection switch
                        {
                            Direction.N or Direction.S => (overlapMin, overlapMax),
                            Direction.E => (partSource.EndX, partSource.EndX),
                            Direction.W => (partSource.BegX, partSource.BegX),
                            _ => throw new Exception("Invalid straight direction")
                        };
                        (int minY, int maxY) = connectionDirection switch
                        {
                            Direction.E or Direction.W => (overlapMin, overlapMax),
                            Direction.N => (partSource.BegY, partSource.BegY),
                            Direction.S => (partSource.EndY, partSource.EndY),
                            _ => throw new Exception("Invalid straight direction")
                        };
                        // Some extra stuff to make sure we don't do degenerate tunnelling
                        Vector2D latDelta = Vector2D.GetLatDelta(connectionDirection);
                        // Check all tiles until I find at least 1 that touches, get the distance
                        for (int x = minX; x <= maxX; x++)
                        {
                            for (int y = minY; y <= maxY; y++)
                            {
                                Vector2D nextOrigin = (x, y);
                                int distance = 0;
                                (int, Vector2D, Direction) pathToCheck = (partSource.Id, nextOrigin, connectionDirection);
                                if (knownPartitionStarts.Contains(pathToCheck)) continue; // Skip if path outcome known
                                foreach (Tile nextTile in RaycastDirection(nextOrigin, connectionDirection))
                                {
                                    Vector2D coord = nextTile.Coord;
                                    if (!tilePartDict.TryGetValue(coord, out int tileOwnerPart)) // Check if no valid partition reached yet...
                                    {
                                        // Small trick to avoid tunneling longitudinally through a wall, accidentally connecting up to 4 rooms. Ideally can only tunnel if tunnel ONLY connects two
                                        bool canTunnel = !tilePartDict.ContainsKey(coord + latDelta); // Basically, if tile dict marks adj tiles as non-owned, then its safe to tunnel as we won't accidentally join rooms
                                        canTunnel &= !tilePartDict.ContainsKey(coord - latDelta);
                                        if (canTunnel)
                                        {
                                            distance++;
                                        }
                                        else
                                        {
                                            knownPartitionStarts.Add(pathToCheck);
                                            break; // Else, need to abort this tunneling proposal, check the next path, whatever. Mark this path as known too
                                        }
                                    }
                                    else // Check if tile arrived to destination. Even if not, it will have arrived somewhere so may aswell register this path to avoid overtesting
                                    {
                                        // Found a potential one! Add if they're not already joined ofc
                                        if (spaceToJoin.GetSetParent(partSource.Id) != spaceToJoin.GetSetParent(tileOwnerPart)) // This connection is only tryable if they'd bridge the gaps, won't recconect rooms already joined earlier
                                        {
                                            if (distance > 0) // If they "could" be joined at some distance by a brush tunnel
                                            {
                                                potentialConnections.Add((partSource.Id, tileOwnerPart, distance, connectionDirection));
                                                if (!potentialConectionValidStarts.TryGetValue((partSource.Id, tileOwnerPart), out List<Vector2D> sourcesList))
                                                {
                                                    sourcesList = new List<Vector2D>();
                                                    potentialConectionValidStarts.Add((partSource.Id, tileOwnerPart), sourcesList);
                                                }
                                                sourcesList.Add(nextOrigin);
                                            }
                                            else // If they're touching, just connect the disjoint sets
                                            {
                                                spaceToJoin.Join(partSource.Id, tileOwnerPart);
                                                connectionsPerNode[partSource.Id]++;
                                                connectionsPerNode[tileOwnerPart]++;
                                            }
                                        }
                                        knownPartitionStarts.Add(pathToCheck); // In any case we know where this leads now so we don't need to check this path again
                                        knownPartitionStarts.Add((tileOwnerPart, coord, Vector2D.GetOppositeDirection(connectionDirection))); // We also know that this path on the way back will end the same way so one less thing to check
                                        break; // Done, next path
                                    }
                                }
                            }
                        }
                    }
                }
            }
            // At this point I have a list of all the potential connections from everywhere to everywhere, so now it's time to sort by better and start joining. Distance negative to sort small distances first
            List<(int, int, int, Direction)> bestConnections = [.. potentialConnections.OrderBy(c => GeneralUtilities.GetSortableRandomWeight(Math.Pow(-c.Item3, sortingExponent), _rng))];
            foreach ((int, int, int, Direction) potentialConnection in bestConnections) // Now connect, one by one
            {
                // The elements that would force a path to be drawn no matter what
                double redundancyChance = 0;
                int nextNodesMinConnection = 1;
                PropagationDimension dimensionalParam = parameters.DimensionalParameters[1];
                if (dimensionalParam.Min >= 1 && dimensionalParam.Max >= 1)
                {
                    nextNodesMinConnection = GeneralUtilities.GetRandomDecayingInt(dimensionalParam.Min, dimensionalParam.Max, dimensionalParam.Decay, _rng);
                }
                else if (dimensionalParam.Min < 1 && dimensionalParam.Max < 1)
                {
                    redundancyChance = GeneralUtilities.GetRandomDecayingFloat(dimensionalParam.Min, dimensionalParam.Max, dimensionalParam.Decay, _rng);
                }
                else
                {
                    throw new Exception("Redundancy or forced min number, can't have a mix!");
                }
                bool forceDraw = (spaceToJoin.GetSetParent(potentialConnection.Item1) != spaceToJoin.GetSetParent(potentialConnection.Item2)); // Unjoined sets are always forced to join
                if (!forceDraw) // If not needed, can still try the other params for luck
                {
                    if (connectionsPerNode[potentialConnection.Item1] < nextNodesMinConnection || connectionsPerNode[potentialConnection.Item2] < nextNodesMinConnection)
                    {
                        forceDraw = true; // Will need to force min for these nodes anyway so do it
                    }
                    else // Otherwise just try the luck with the redundancy chance
                    {
                        forceDraw = GeneralUtilities.GetRandomBool(redundancyChance, _rng);
                    }
                }
                // Will join these 2 spaces if they are from disjoint sets OR we allow redundances
                if (forceDraw)
                {
                    List<Vector2D> possibleStarts = potentialConectionValidStarts[(potentialConnection.Item1, potentialConnection.Item2)];
                    GeneralUtilities.ShuffleList(possibleStarts, _rng); // Shuffle it, so we get random option
                    // FirstEvaluate that path can be made, and if so, apply it
                    bool connectionMade = false;
                    for (int i = 0; !connectionMade && i < possibleStarts.Count; i++) // Keep going until run out of possible connections or satisfied quota
                    {
                        Vector2D nextPossibleStart = possibleStarts[i];
                        Vector2D latDelta = Vector2D.GetLatDelta(potentialConnection.Item4); // Will check tunnels as I draw them because new tunnels may disallow some paths
                        List<Vector2D> tunnelingCoords = []; // These are the tiles we need to apply brush to
                        foreach (Tile nextTile in RaycastDirection(nextPossibleStart, potentialConnection.Item4)) // Start the raycast
                        {
                            Vector2D coord = nextTile.Coord;
                            if (!tilePartDict.TryGetValue(coord, out int tileOwnerPart))
                            {
                                bool canTunnel = !tilePartDict.ContainsKey(coord + latDelta); // Avoid adjacent tunnels to the same place (for visuals)
                                canTunnel &= !tilePartDict.ContainsKey(coord - latDelta);
                                if (canTunnel)
                                {
                                    tunnelingCoords.Add(coord); // Can do this one
                                }
                                else // If path broke due to tunneling, then try the next...
                                {
                                    break;
                                }
                            }
                            else if (tileOwnerPart == potentialConnection.Item1 || tileOwnerPart == potentialConnection.Item2) // If tile arrived to whatever it needed to
                            {
                                // Then thats it, path is completed
                                connectionMade = true; // An extra connection made
                                int id = spaceToJoin.Join(potentialConnection.Item1, potentialConnection.Item2); // Join the partitions if they weren't yet
                                connectionsPerNode[potentialConnection.Item1]++;
                                connectionsPerNode[potentialConnection.Item2]++;
                                foreach (Vector2D coordToPaint in tunnelingCoords) // Paint all the coords that need to be painted
                                {
                                    ApplyBrushToTile(parameters.Brush, coordToPaint);
                                    tilePartDict[coordToPaint] = id;
                                }
                                break;
                            }
                            else // Path is not able to continue, so will need to try something else ig
                            {
                                break;
                            }
                        }
                    }
                }
            }
            // And thats it? By the end here everything should be joined methink
            return true;
        }
        /// <summary>
        /// Paints a partition. Painting attempts to add decorative patterns all over but never blocks the way no matter the brush, this may result in painting less than expected
        /// </summary>
        /// <param name="partition">Which partition to paint</param>
        /// <param name="parameters">The parameter for this split, measured in actions</param>
        /// <param name="newPartitions">Each painted tile adds a mini partition to the system meant to be used if need to use these as anchors to extend, but they're not actual partitions</param>
        /// <returns>True. Even if this generates "partitions" they will never override the parent partition</returns>
        bool Paint(Partition partition, TilePropagatorAction parameters, PartitionSpace newPartitions)
        {
            // Find the geometries of this
            int midpointX = partition.GetAbsoluteOffset(0.5, SplitOrientation.HORIZONTAL, 1); // Just using these helper functions with brush size 1 to get the center quicker
            int midpointY = partition.GetAbsoluteOffset(0.5, SplitOrientation.VERTICAL, 1);
            int maxOffset = Math.Min(partition.Width / 2, partition.Height / 2); // Offset is to avoid overlapping stuff
            // Get params
            int offset = 0;
            if (parameters.DimensionalParameters.Count > 1)
            {
                PropagationDimension offsetDim = parameters.DimensionalParameters[1];
                offset = (offsetDim.Max < 1) ? // Check how much offsets the draw gets
                    GeneralUtilities.GetRandomDecayingInt(maxOffset * offsetDim.Min, maxOffset * offsetDim.Max, offsetDim.Decay, _rng) :
                    GeneralUtilities.GetRandomDecayingInt(offsetDim.Min, offsetDim.Max, offsetDim.Decay, _rng);
            }
            // Now see which points are paintable and how many needed
            List<Vector2D> allPaintableCoords;
            switch (parameters.Action)
            {
                case PropagationAction.PAINT_EVERYWHERE:
                    allPaintableCoords = [.. partition.GetAllTileCoords()]; // All tiles are free game
                    // No offset is needed
                    break;
                case PropagationAction.PAINT_AT_EDGES:
                    allPaintableCoords = [];
                    // Add all the parts from the side too, no corners
                    for (int i = partition.BegX + 1; i < partition.EndX; i++)
                    {
                        if (parameters.DirectionsToApply.Contains(Direction.N))
                        {
                            allPaintableCoords.Add((i, partition.BegY + offset));
                        }
                        if (parameters.DirectionsToApply.Contains(Direction.S))
                        {
                            allPaintableCoords.Add((i, partition.EndY - offset));
                        }
                    }
                    for (int i = partition.BegY + 1; i < partition.EndY; i++)
                    {
                        if (parameters.DirectionsToApply.Contains(Direction.E))
                        {
                            allPaintableCoords.Add((partition.EndX - offset, i));
                        }
                        if (parameters.DirectionsToApply.Contains(Direction.W))
                        {
                            allPaintableCoords.Add((partition.BegX + offset, i));
                        }
                    }
                    break;
                case PropagationAction.PAINT_AT_CORNER:
                    allPaintableCoords = [];
                    if (parameters.DirectionsToApply.Contains(Direction.NE))
                    {
                        allPaintableCoords.Add((partition.EndX - offset, partition.BegY + offset));
                    }
                    if (parameters.DirectionsToApply.Contains(Direction.SE))
                    {
                        allPaintableCoords.Add((partition.EndX - offset, partition.EndY - offset));
                    }
                    if (parameters.DirectionsToApply.Contains(Direction.NW))
                    {
                        allPaintableCoords.Add((partition.BegX + offset, partition.BegY + offset));
                    }
                    if (parameters.DirectionsToApply.Contains(Direction.SW))
                    {
                        allPaintableCoords.Add((partition.BegX + offset, partition.EndY - offset));
                    }
                    break;
                case PropagationAction.PAINT_AT_CENTER:
                    allPaintableCoords = [(midpointX, midpointY)];
                    // No offset
                    break;
                case PropagationAction.PAINT_MID_EDGES:
                    allPaintableCoords = [];
                    if (parameters.DirectionsToApply.Contains(Direction.N))
                    {
                        allPaintableCoords.Add((midpointX, partition.BegY + offset));
                    }
                    if (parameters.DirectionsToApply.Contains(Direction.S))
                    {
                        allPaintableCoords.Add((midpointX, partition.EndY - offset));
                    }
                    if (parameters.DirectionsToApply.Contains(Direction.E))
                    {
                        allPaintableCoords.Add((partition.EndX - offset, midpointY));
                    }
                    if (parameters.DirectionsToApply.Contains(Direction.W))
                    {
                        allPaintableCoords.Add((partition.BegX + offset, midpointY));
                    }
                    break;
                default:
                    throw new Exception("Invalid parameter to decide where to paint");
            }
            // Now that points are defined, need to do a second cleanup stage of only the points I can actually legally add. Also make sure they're still within bounds
            allPaintableCoords = [.. allPaintableCoords.Where(c => c.X >= partition.BegX && c.Y >= partition.BegY && c.X <= partition.EndX && c.Y <= partition.EndY)];
            allPaintableCoords = [.. allPaintableCoords.Where(c => _grid[c.X, c.Y].IsMovementAffected() && (parameters.Aggressive || (!IsBrushBlockingWay(parameters.Brush, c))))];
            GeneralUtilities.ShuffleList(allPaintableCoords, _rng); // Shufflerino to be random
            // Check the rest of params
            PropagationDimension dim = parameters.DimensionalParameters[0];
            int n = (dim.Max < 1) ? // Check how much i need to paint in this partition
                GeneralUtilities.GetRandomDecayingInt(allPaintableCoords.Count * dim.Min, allPaintableCoords.Count * dim.Max, dim.Decay, _rng) :
                GeneralUtilities.GetRandomDecayingInt(dim.Min, dim.Max, dim.Decay, _rng);
            n = Math.Clamp(n, 0, allPaintableCoords.Count); // Absolutely max amount of things that can be painted are @ the perimeter
            // Finally, paint. I've determined that since I don't paint illegal things, there's no case where a prev illegal tile becomes legal, so can just paint in order
            int numberPainted = 0;
            for (int i = 0; numberPainted < n && i < allPaintableCoords.Count; i++)
            {
                Vector2D coord = allPaintableCoords[i];
                if (parameters.Aggressive || (!IsBrushBlockingWay(parameters.Brush, coord))) // To avoid successive brush applications to block the path, check again before attempting
                {
                    ApplyBrushToTile(parameters.Brush, coord);
                    AddPartitionIfValid(coord.X, coord.X, coord.Y, coord.Y, newPartitions); // Also, add this small 1x1 square to the list of stuff I did, to be used in future propagations
                    numberPainted++;
                }
            }
            return true;
        }
        /// <summary>
        /// Draws a path stemming from the source
        /// </summary>
        /// <param name="source"></param>
        /// <param name="parameters"></param>
        /// <param name="parent"></param>
        /// <param name="newPartitions"></param>
        /// <returns></returns>
        bool DrawPath(Partition source, TilePropagatorAction parameters, Partition parent, PartitionSpace newPartitions)
        {
            // Quick length checking for all the desired starts
            int midpointX = source.GetAbsoluteOffset(0.5, SplitOrientation.HORIZONTAL, 1);
            int midpointY = source.GetAbsoluteOffset(0.5, SplitOrientation.VERTICAL, 1);
            foreach (Direction nextDirection in parameters.DirectionsToApply)
            {
                // Need to define where is the direction. As some are relative, need to check which way they'll result in
                Direction dir = nextDirection;
                if (dir >= Direction.END_CARDINAL)
                {
                    bool absoluteRef = (dir == Direction.CENTER_HORIZONTAL_ABS || dir == Direction.CENTER_DIAGONAL_ABS || dir == Direction.CENTER_LINEAR_ABS || dir == Direction.CENTER_VERTICAL_ABS);
                    Partition partRef = absoluteRef ? GetMasterPartition() : parent;
                    dir = GetRelativeDirectionToPartition((midpointX, midpointY), dir, partRef);
                }
                RaycastParams auxParams = new RaycastParams()
                {
                    Bounds = parent,
                };
                Vector2D begCoord = dir switch
                {
                    Direction.N => (midpointX, source.EndY),
                    Direction.NE => (source.EndX, source.BegY),
                    Direction.E => (source.EndX, midpointY),
                    Direction.SE => (source.EndX, source.EndY),
                    Direction.S => (midpointX, source.EndY),
                    Direction.SW => (source.BegX, source.EndY),
                    Direction.W => (source.EndX, midpointY),
                    Direction.NW => (source.BegX, source.BegY),
                    _ => throw new Exception("Invalid direction for anchoring"),
                };
                int maxLength = 0;
                foreach (Tile nextTile in RaycastDirection(begCoord, dir, auxParams))
                {
                    if (nextTile.IsMovementAffected()) // If valid tile to continue walk
                    {
                        maxLength++;
                    }
                    else // Otherwise, reached the end of the nice valid tiles
                    {
                        break;
                    }
                }
                // Now that we know len, we can actually perform the draw, get the missing params
                // This will control the length
                PropagationDimension dim = parameters.DimensionalParameters[0];
                int length;
                if (Math.Abs(dim.Min) < 1)
                {
                    length = GeneralUtilities.GetRandomDecayingInt(maxLength * Math.Abs(dim.Min), maxLength * Math.Abs(dim.Max), dim.Decay, _rng);

                }
                else // Either positive or negative
                {
                    length = GeneralUtilities.GetRandomDecayingInt(dim.Min < 0 ? maxLength - dim.Min : dim.Min, dim.Max < 0 ? maxLength - dim.Max : dim.Max, dim.Decay, _rng);
                }
                length = Math.Clamp(length, 0, maxLength);
                // Now the stride, as in the distance
                dim = parameters.DimensionalParameters[1];
                int stride = (dim.Min < 1) ? // Absolute stride vs relative to len
                    GeneralUtilities.GetRandomDecayingInt(length * dim.Min, length * dim.Max, dim.Decay, _rng) :
                    GeneralUtilities.GetRandomDecayingInt(dim.Min, dim.Max, dim.Decay, _rng);
                if (stride < 1) stride = 1;
                // Finally, the anchored stride, which determines every how many steps there'll be a new anchor
                dim = parameters.DimensionalParameters[2];
                int estimatedNumSteps = length / stride;
                int anchorStride = (dim.Min < 1) ?
                    GeneralUtilities.GetRandomDecayingInt(estimatedNumSteps * dim.Min, estimatedNumSteps * dim.Max, dim.Decay, _rng) :
                    GeneralUtilities.GetRandomDecayingInt(dim.Min, dim.Max, dim.Decay, _rng);
                if (anchorStride > estimatedNumSteps) anchorStride = estimatedNumSteps; // Worst case, if you didn't want anchor, just ignore and don't use it
                if (anchorStride < 1) anchorStride = 1;
                // Ok! now do the raycast, and apply
                int stepCount = 0;
                auxParams.maxL = length;
                auxParams.Stride = stride;
                foreach (Tile nextTile in RaycastDirection(begCoord, dir, auxParams)) // The actual raycast
                {
                    if (parameters.Aggressive || !IsBrushBlockingWay(parameters.Brush, nextTile.Coord))
                    {
                        stepCount++;
                        ApplyBrushToTile(parameters.Brush, nextTile.Coord);
                        if (stepCount >= anchorStride) // Time to involve the next anchor!
                        {
                            AddPartitionIfValid(nextTile.Coord.X, nextTile.Coord.X, nextTile.Coord.Y, nextTile.Coord.Y, newPartitions);
                            stepCount = 0;
                        }
                    }
                }
            }
            return true; // This tool is not powerful enough to know whether it partitioned space further, unfortunately. It definitely should avoid closing spaces tho
        }
        /// <summary>
        /// Given a partition, returns a direction relative to the desired "Diration" w.r.t. it
        /// </summary>
        /// <param name="where">Where to start from</param>
        /// <param name="dir">Relative direction</param>
        /// <param name="partRef">Reference partition</param>
        /// <returns>A direction relative to it</returns>
        private static Direction GetRelativeDirectionToPartition(Vector2D where, Direction dir, Partition partRef)
        {
            int parentMidpointX = partRef.GetAbsoluteOffset(0.5, SplitOrientation.HORIZONTAL, 1);
            int parentMidpointY = partRef.GetAbsoluteOffset(0.5, SplitOrientation.VERTICAL, 1);
            int horizDistance = where.X - parentMidpointX;
            int vertDistance = where.Y - parentMidpointY;
            bool isLeft = horizDistance < 0;
            bool isAbove = vertDistance < 0;
            dir = dir switch
            {
                Direction.CENTER_HORIZONTAL or Direction.CENTER_HORIZONTAL_ABS => isLeft ? Direction.E : Direction.W,
                Direction.CENTER_VERTICAL or Direction.CENTER_VERTICAL_ABS => isAbove ? Direction.S : Direction.N,
                Direction.CENTER_LINEAR or Direction.CENTER_LINEAR_ABS => (Math.Abs(horizDistance) > Math.Abs(vertDistance)) ? (isLeft ? Direction.E : Direction.W) : (isAbove ? Direction.S : Direction.N),
                Direction.CENTER_DIAGONAL or Direction.CENTER_DIAGONAL_ABS => (isLeft) ? (isAbove ? Direction.SE : Direction.NE) : (isAbove ? Direction.SW : Direction.NW),
                _ => dir // This wouldn't happen
            };
            return dir;
        }

        /// <summary>
        /// Expands a specific tile corresponding to a brush. Tiles that hinder movement can't be overriden, this means no other hinderers or objects on it. Brush in this case means a surface brush
        /// </summary>
        /// <param name="bounds">Bounds where the brush will be checked and performed</param>
        /// <param name="parameters">Params for expansion</param>
        /// <returns>False, as this doesn't generate partitions in any case</returns>
        bool FloodExpand(Partition bounds, TilePropagatorAction parameters)
        {
            TileBrush brush = parameters.Brush;
            Surface brushSurface = GameplayElementsContainer.GlobalData.Surfaces[brush.TileSurface];
            // First, check within bounds what tiles will be expandable, to avoid re-searching whole space
            HashSet<Vector2D> allFloodedCoords = [];
            foreach (Vector2D coord in bounds.GetAllTileCoords())
            {
                Tile nextTile = GetTileIfValid(coord);
                if (nextTile != null && nextTile.Surface == brushSurface) // If there's a surface match, will be valid candidate for flood fill
                {
                    allFloodedCoords.Add(coord);
                }
            }
            // Now begin flood
            int minDepth = (int)Math.Round(parameters.DimensionalParameters[0].Min < 1 ? Math.Sqrt(bounds.Surface) * parameters.DimensionalParameters[0].Min : parameters.DimensionalParameters[0].Min);
            int maxDepth = (int)Math.Round(parameters.DimensionalParameters[0].Max < 1 ? Math.Sqrt(bounds.Surface) * parameters.DimensionalParameters[0].Max : parameters.DimensionalParameters[0].Max);
            double decay = parameters.DimensionalParameters[0].Decay;
            for (int depth = 1; depth <= maxDepth; depth++) // Do all depths until max
            {
                double floodChance = Math.Pow(decay, depth - minDepth); // Decay makes more layers less frequent exponentially. Chances for lesser will always be >1 in theory...
                HashSet<Vector2D> floodedCoordsAtDepth = [.. allFloodedCoords]; // Copy since otherwise it'd fill infinitely
                foreach (Vector2D floodedCord in floodedCoordsAtDepth)
                {
                    HashSet<Vector2D> coordsToCheck = [(floodedCord.X + 1, floodedCord.Y), (floodedCord.X, floodedCord.Y + 1), (floodedCord.X - 1, floodedCord.Y), (floodedCord.X, floodedCord.Y - 1)]; // Only pure adjacents are checked for filling, not diagonals
                    foreach (Vector2D coord in coordsToCheck.Where(c => !floodedCoordsAtDepth.Contains(c)))
                    {
                        if (coord.X >= bounds.BegX && coord.X <= bounds.EndX && coord.Y >= bounds.BegY && coord.Y <= bounds.EndY) // Only check cells within the bounds desired (e.g. not dry stealing from launchpads!)
                        {
                            Tile nextTile = GetTileIfValid(coord);
                            if (nextTile != null && nextTile.IsMovementAffected() && (parameters.Aggressive || !IsBrushBlockingWay(brush, coord))) // Candidate for painting only if tile extists, is walkable, and, in non-aggresive floods, there's no blocked path
                            {
                                if (GeneralUtilities.GetRandomBool(floodChance, _rng)) // ok, if floodable, check if the statistics lets us do it
                                {
                                    ApplyBrushToTile(brush, coord);
                                    allFloodedCoords.Add(coord); // This tile is now flooded too
                                }
                            }
                        }
                    }
                }
            }
            return false; // This tool won't be able to generate new partitions even in aggressive mode, so use carefully and usually by the end
        }
        /// <summary>
        /// Dries tiles of a specific tile corresponding to a brush. The drying is done in layers. Drying copies surface/cliff and removes objects/effects if aggressive
        /// </summary>
        /// <param name="bounds">Bounds where the brush will be checked and performed</param>
        /// <param name="parameters">Params for expansion</param>
        /// <returns>False, as this doesn't generate partitions in any case</returns>
        bool FloodDry(Partition bounds, TilePropagatorAction parameters)
        {
            TileBrush brush = parameters.Brush;
            Surface brushSurface = GameplayElementsContainer.GlobalData.Surfaces[brush.TileSurface];
            // First, check within bounds what tiles are candidates for removal
            HashSet<Vector2D> coordsToDry = [];
            foreach (Vector2D coord in bounds.GetAllTileCoords())
            {
                Tile nextTile = GetTileIfValid(coord);
                if (nextTile != null && nextTile.Surface == brushSurface) // If there's a surface match, will be valid candidate for flood fill
                {
                    coordsToDry.Add(coord);
                }
            }
            // Now begin drying
            int minDepth = (int)Math.Round(parameters.DimensionalParameters[0].Min < 1 ? Math.Sqrt(bounds.Surface) * parameters.DimensionalParameters[0].Min : parameters.DimensionalParameters[0].Min);
            int maxDepth = (int)Math.Round(parameters.DimensionalParameters[0].Max < 1 ? Math.Sqrt(bounds.Surface) * parameters.DimensionalParameters[0].Max : parameters.DimensionalParameters[0].Max);
            double decay = parameters.DimensionalParameters[0].Decay;
            for (int depth = 1; depth <= maxDepth; depth++) // Do all depths until max
            {
                double dryChance = Math.Pow(decay, depth - minDepth); // Decay makes more layers less frequent exponentially. Chances for lesser will always be >1 in theory...
                foreach (Vector2D coord in coordsToDry)
                {
                    HashSet<Vector2D> coordsToCheck = [(coord.X + 1, coord.Y), (coord.X, coord.Y + 1), (coord.X - 1, coord.Y), (coord.X, coord.Y - 1)]; // Only pure adjacents are checked for drying, not diagonals
                    List<Tile> overrideCandidates = [];
                    foreach (Vector2D cand in coordsToCheck)
                    {
                        if (cand.X >= bounds.BegX && cand.X <= bounds.EndX && cand.Y >= bounds.BegY && cand.Y <= bounds.EndY) // Only check cells within the bounds desired (e.g. not dry stealing from launchpads!)
                        {
                            Tile tile = GetTileIfValid(cand);
                            if (tile != null && !coordsToDry.Contains(cand)) // If tile is "different" (and valid)
                            {
                                overrideCandidates.Add(tile);
                            }
                        }
                    }
                    if (overrideCandidates.Count > 0) // If the tile has any dryable neighbors, can try apply dry
                    {
                        if (GeneralUtilities.GetRandomBool(dryChance, _rng)) // ok, if dryable, check if the statistics lets us do it
                        {
                            Tile overrideTile = GeneralUtilities.GetRandomPick(overrideCandidates, _rng); // Choose which tile will be used to override
                            Tile tileToOverride = GetTileIfValid(coord);
                            if (parameters.Aggressive) // Aggressive param also removes occupiers (e.g. for tunneling)
                            {
                                tileToOverride.Occupier = null;
                                tileToOverride.Effect = null;
                            }
                            tileToOverride.Surface = overrideTile.Surface;
                            tileToOverride.CliffFace = overrideTile.CliffFace;
                            coordsToDry.Remove(coord); // This tile is now dry and is now removed
                        }
                    }
                }
            }
            return false; // No partitions generated at all
        }
    }
}
