using Gameplay.GameEngine;

namespace GameSimulator
{
    // This part deals with raycasting and tilewalking for aux game functionalities
    public partial class GameSimulator
    {
        class RaycastParams
        {
            public int minL = 0; // Exclusive
            public int maxL = int.MaxValue; // Inclusive
            public int Stride = 1;
            public Partition Bounds = null;
            public bool LimitedDiagonal = false;
        }
        /// <summary>
        /// Returns all tiles walking from a coord (X,Y) in a specific direction, for targeting and stuff
        /// </summary>
        /// <param name="start">coord of start, wont be evaluated</param>
        /// <param name="direction">Direction to follow</param>
        /// <param name="parameters">Raycast parameters if intending something more complex</param>
        /// <returns>Each tile in the path</returns>
        IEnumerable<Tile> RaycastDirection(Vector2D start, Direction direction, RaycastParams parameters = null)
        {
            return RaycastLine(start, start + GetLongDelta(direction), parameters); // I.e. a raycast line with the intercept corresponding to an adjacent tile in desired dir
        }
        /// <summary>
        /// Returns all tiles walking from a coord (x0,y0) in a Bresenham-style line until reaching (xFinal, yFinal) or null on the way
        /// </summary>
        /// <param name="start">Coord of starting tile (won't be returned)</param>
        /// <param name="intercept">Direction of tile which will be intercepted (keeping in mind the raycast will continue until it reaches bound/length/oob conditions)</param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        IEnumerable<Tile> RaycastLine(Vector2D start, Vector2D intercept, RaycastParams parameters = null)
        {
            parameters ??= new RaycastParams(); // Basic ones if needed
            // Calculate line slope and stuff
            Vector2D dVector = intercept - start;
            if (dVector == (0, 0)) throw new Exception("Raycast has no meaning");
            int stepX = (dVector.X > 0) ? 1 : -1;
            int stepY = (dVector.Y > 0) ? 1 : -1;
            int dx = Math.Abs(dVector.X);
            int dy = Math.Abs(dVector.Y);
            int err = dx - dy;
            // Bounds
            int minX = 0;
            int minY = 0;
            int maxX = _grid.GetLength(0);
            int maxY = _grid.GetLength(1);
            if (parameters.Bounds != null)
            {
                // Bounds are always within grid right? So these become the new limits
                minX = parameters.Bounds.BegX;
                minY = parameters.Bounds.BegY;
                maxX = parameters.Bounds.EndX + 1;
                maxY = parameters.Bounds.EndY + 1;
            }
            int strideCounter = 0;
            int l = 0;
            Vector2D nextTile = start;
            while (nextTile.X >= minX && nextTile.X < maxX && nextTile.Y >= minY && nextTile.Y < maxY && l <= parameters.maxL) // Iterate all tiles in that direction until EOB or max len
            {
                Tile tile = GetTileIfValid(nextTile);
                if (l > parameters.minL) // If time to begin the raycast
                {
                    strideCounter++;
                    if (strideCounter == parameters.Stride) // Time to register the next spot
                    {
                        strideCounter %= parameters.Stride;
                        if (tile == null) break; // If landed on a null place, then its time to stop the whole thing
                        yield return tile; // Won't return the start tile because even when minL == 0 this isn't executed
                    }
                }
                l++;
                // Calculation of next error and movement
                int e2 = 2 * err;
                bool incX = false;
                bool incY = false;
                if (e2 > -dy)
                {
                    err -= dy;
                    incX = true;
                }
                if (e2 < dx)
                {
                    err += dx;
                    incY = true;
                }
                if (incX && incY) // If both are incremented, diagonal movement
                {
                    // Get the 2 adjc tiles i need to squeeze through for diag movement
                    Tile adj1 = GetTileIfValid(nextTile + (stepX, 0));
                    Tile adj2 = GetTileIfValid(nextTile + (0, stepY));
                    bool t1Blocked = adj1 != null && !adj1.CanSqueezeAround();
                    bool t2Blocked = adj2 != null && !adj2.CanSqueezeAround();
                    if (parameters.LimitedDiagonal && (t1Blocked || t2Blocked)) // If diagonal is limited, and one of the non diag doesn't allow squeezing, end the whole thing
                    {
                        yield break;
                    }
                    else // Otherwise move on to next tile, which is valid
                    {
                        nextTile += (stepX, stepY);
                    }
                }
                else if (incX)
                {
                    nextTile.X += stepX;
                }
                else if (incY)
                {
                    nextTile.Y += stepY;
                }
                else
                {
                    throw new Exception("Infinite loop raycast");
                }
            }
        }
        static readonly Dictionary<Vector2D, Direction> _viewDirectionLut = []; // To save a little bit time
        /// <summary>
        /// Gets the direction corresponding to viewing a specific dx and dy
        /// </summary>
        /// <param name="vector">Direction represented by a vector</param>
        /// <returns>Direction</returns>
        static Direction GetFacingDirection(Vector2D vector)
        {
            if (!_viewDirectionLut.TryGetValue(vector, out Direction dir))
            {
                if (vector.X == 0 && vector.Y == 0)
                {
                    dir = Direction.NONE;
                }
                else
                {
                    double angle = Math.Atan2(vector.Y, vector.X) * (180.0 / Math.PI); // X+ right, Y+ down: 0 = Right, 90 = Down
                    if (angle >= -22.5 && angle < 22.5) dir = Direction.E;
                    else if (angle >= 22.5 && angle < 67.5) dir = Direction.SE;
                    else if (angle >= 67.5 && angle < 112.5) dir = Direction.S;
                    else if (angle >= 112.5 && angle < 157.5) dir = Direction.SW;
                    else if (angle >= 157.5 || angle < -157.5) dir = Direction.W;
                    else if (angle >= -157.5 && angle < -112.5) dir = Direction.NW;
                    else if (angle >= -112.5 && angle < -67.5) dir = Direction.N;
                    else dir = Direction.NE;
                }
                _viewDirectionLut.Add(vector, dir);
            }
            return dir;
        }
        /// <summary>
        /// Gets the longitudinal delta X, Y from a direction in order to check "moving forward" while raycasting
        /// </summary>
        /// <param name="direction">Direction to check</param>
        /// <returns>Longitude delta positive term (subtract for the other one)</returns>
        static Vector2D GetLongDelta(Direction direction)
        {
            return direction switch
            {
                Direction.N => (0, -1),
                Direction.NE => (1, -1),
                Direction.E => (1, 0),
                Direction.SE => (1, 1),
                Direction.S => (0, 1),
                Direction.SW => (-1, 1),
                Direction.W => (-1, 0),
                Direction.NW => (-1, -1),
                _ => throw new Exception("Invalid direction to check movement"),
            };
        }
        /// <summary>
        /// Gets the lateral delta X, Y from a direction in order to check adjacency while raycasting
        /// </summary>
        /// <param name="direction">Direction to check</param>
        /// <returns>Lateral delta positive term (subtract for the other one)</returns>
        static Vector2D GetLatDelta(Direction direction)
        {
            return direction switch
            {
                Direction.N => (1, 0),
                Direction.NE => (1, 1),
                Direction.E => (0, 1),
                Direction.SE => (1, -1),
                Direction.S => (1, 0),
                Direction.SW => (1, 1),
                Direction.W => (0, 1),
                Direction.NW => (1, -1),
                _ => throw new Exception("Invalid direction to check movement"),
            };
        }
        /// <summary>
        /// Returns a dir opposite to the desired onw
        /// </summary>
        /// <param name="direction">Dir to check</param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        /// <exception cref="Exception"></exception>
        static Direction GetOppositeDirection(Direction direction)
        {
            return direction switch
            {
                Direction.N => Direction.S,
                Direction.NE => Direction.SW,
                Direction.E => Direction.W,
                Direction.SE => Direction.NW,
                Direction.S => Direction.N,
                Direction.SW => Direction.NE,
                Direction.W => Direction.E,
                Direction.NW => Direction.SE,
                _ => throw new Exception("Invalid direction to check movement"),
            };
        }
        /// <summary>
        /// Returns how many steps clockwise a ref needs to rotate to reach an angle
        /// </summary>
        /// <param name="reference">Reference (start)</param>
        /// <param name="dir">End</param>
        /// <returns>How many CC steps from ref-end</returns>
        static int GetRotationSteps(Direction reference, Direction dir)
        {
            int enumOffset = (int)Direction.N;
            int start = (int)reference - enumOffset;
            int end = (int)dir - enumOffset;
            int diff = end - start;
            if (diff > 4) // If this, then CC is better (and smaller)
            {
                diff -= 8;
            }
            else if (diff < -4)
            {
                diff += 8;
            }
            else
            {
                // Diff already optimal
            }
            return diff;
        }
        /// <summary>
        /// GetRotationSteps with N as the base reference
        /// </summary>
        /// <param name="dir">Angle resulting as a rotation from</param>
        /// <returns>How many CC rotations from N to dir</returns>
        static int GetRotationSteps(Direction dir)
        {
            return GetRotationSteps(Direction.N, dir);
        }
        /// <summary>
        /// Rotates a desired direction by a number of CC steps
        /// </summary>
        /// <param name="dir">Dir to rotate</param>
        /// <param name="steps">CC steps</param>
        /// <returns>New direction</returns>
        static Direction RotateClockwise(Direction dir, int steps)
        {
            int first = (int)Direction.N;
            int count = (int)Direction.NW - (int)Direction.N;
            int newDir = ((int)dir - first) + steps;
            newDir %= count;
            newDir += first;
            return (Direction)newDir;
        }
    }
}
