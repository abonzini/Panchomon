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
            return RaycastLine(start, start + Vector2D.GetLongDelta(direction), parameters); // I.e. a raycast line with the intercept corresponding to an adjacent tile in desired dir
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
    }
}
