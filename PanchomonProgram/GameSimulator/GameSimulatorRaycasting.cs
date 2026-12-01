using Gameplay.GameEngine;

namespace GameSimulator
{
    // This part deals with raycasting and tilewalking for aux game functionalities
    public partial class GameSimulator
    {
        class RaycastParams
        {
            public int L = int.MaxValue;
            public int Stride = 1;
            public Partition Bounds = null;
        }
        /// <summary>
        /// Returns all tiles walking from a coord (X,Y) in a specific direction, for targeting and stuff
        /// </summary>
        /// <param name="x">X coord, wont be evaluated</param>
        /// <param name="y">y coord, wont be evaluated</param>
        /// <param name="direction">Direction to follow</param>
        /// <param name="parameters">Raycast parameters if intending something more complex</param>
        /// <returns>Each tile in the path</returns>
        IEnumerable<Tile> RaycastDirection(int x, int y, Direction direction, RaycastParams parameters = null)
        {
            parameters ??= new RaycastParams(); // Basic ones if needed
            (int incX, int incY) = GetLongDelta(direction);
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
            int i = x + (parameters.Stride * incX);
            int j = y + (parameters.Stride * incY);
            int l = parameters.Stride - 1;
            while (i >= minX && i < maxX && j >= minY && j < maxY && l < parameters.L) // Iterate all tiles in that direction until EOB or max len
            {
                if (_grid[i, j] == null) break;
                yield return _grid[i, j];
                l += parameters.Stride;
                i += parameters.Stride * incX;
                j += parameters.Stride * incY;
            }
        }
        /// <summary>
        /// Returns all tiles walking from a coord (x0,y0) in a Bresenham-style line until reaching (xFinal, yFinal) or null on the way
        /// </summary>
        /// <param name="x0"></param>
        /// <param name="y0"></param>
        /// <param name="xFinal"></param>
        /// <param name="yFinal"></param>
        /// <param name="parameters"></param>
        /// <returns></returns>
        IEnumerable<Tile> RaycastLine(int x0, int y0, int xFinal, int yFinal, RaycastParams parameters = null)
        {
            parameters ??= new RaycastParams(); // Basic ones if needed
            // Calculate line slope and stuff
            int i = x0;
            int j = y0;
            int dx = Math.Abs(xFinal - x0);
            int dy = Math.Abs(yFinal - y0);
            int stepX = x0 < xFinal ? 1 : -1;
            int stepY = y0 < yFinal ? 1 : -1;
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
            while (i >= minX && i < maxX && j >= minY && j < maxY && l < parameters.L) // Iterate all tiles in that direction until EOB or max len
            {
                strideCounter++;
                if (strideCounter == parameters.Stride) // Time to register the next spot
                {
                    strideCounter %= parameters.Stride;
                    if (_grid[i, j] == null) break; // If landed on a null place, then its time to stop the whole thing
                    if (i != x0 || j != y0) // If not the initial tile
                    {
                        yield return _grid[i, j];
                    }
                }
                l++;
                // Calculation of next error and movement
                int e2 = 2 * err;
                if (e2 > -dy)
                {
                    err -= dy;
                    i += stepX;
                }
                if (e2 < dx)
                {
                    err += dx;
                    j += stepY;
                }
            }
        }
        /// <summary>
        /// Gets the direction corresponding to viewing a specific dx and dy
        /// </summary>
        /// <param name="dx"></param>
        /// <param name="dy"></param>
        /// <returns>Direction</returns>
        Direction GetViewDirection(int dx, int dy)
        {
            if (dx == 0 && dy == 0)
                return Direction.NONE;

            double angle = Math.Atan2(dy, dx) * (180.0 / Math.PI); // X+ right, Y+ down: 0 = Right, 90 = Down

            Direction dir;
            if (angle >= -22.5 && angle < 22.5) dir = Direction.E;
            else if (angle >= 22.5 && angle < 67.5) dir = Direction.SE;
            else if (angle >= 67.5 && angle < 112.5) dir = Direction.S;
            else if (angle >= 112.5 && angle < 157.5) dir = Direction.SW;
            else if (angle >= 157.5 || angle < -157.5) dir = Direction.W;
            else if (angle >= -157.5 && angle < -112.5) dir = Direction.NW;
            else if (angle >= -112.5 && angle < -67.5) dir = Direction.N;
            else dir = Direction.NE;
            return dir;
        }
        /// <summary>
        /// Gets the longitudinal delta X, Y from a direction in order to check "moving forward" while raycasting
        /// </summary>
        /// <param name="direction">Direction to check</param>
        /// <returns>Longitude delta positive term (subtract for the other one)</returns>
        (int, int) GetLongDelta(Direction direction)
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
        (int, int) GetLatDelta(Direction direction)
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
        Direction GetOppositeDirection(Direction direction)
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
    }
}
