namespace Gameplay.GameEngine
{
    public record struct Vector2D(int X, int Y)
    {
        // Addition
        public static Vector2D operator +(Vector2D a, Vector2D b) => new(a.X + b.X, a.Y + b.Y);
        public static Vector2D operator -(Vector2D a, Vector2D b) => new(a.X - b.X, a.Y - b.Y);

        // Times constant (supports both vector * scalar and scalar * vector)
        public static Vector2D operator *(Vector2D v, int k) => new(v.X * k, v.Y * k);
        public static Vector2D operator *(int k, Vector2D v) => new(v.X * k, v.Y * k);
        // L∞ distanc (Chebyshev) as the max of the sides
        public readonly int LinfModule => Math.Max(Math.Abs(X), Math.Abs(Y));

        // Understand Tuple => Vector
        public static implicit operator Vector2D((int x, int y) tuple) => new(tuple.x, tuple.y);

        public override readonly string ToString()
        {
            return $"({X},{Y})";
        }

        static readonly Dictionary<Vector2D, Direction> _viewDirectionLut = []; // To save a little bit time
        /// <summary>
        /// Gets the direction corresponding to viewing a specific dx and dy
        /// </summary>
        /// <param name="vector">Direction represented by a vector</param>
        /// <returns>Direction</returns>
        public static Direction GetFacingDirection(Vector2D vector)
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
        public static Vector2D GetLongDelta(Direction direction)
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
        public static Vector2D GetLatDelta(Direction direction)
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
        public static Direction GetOppositeDirection(Direction direction)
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
        public static int GetRotationSteps(Direction reference, Direction dir)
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
        public static int GetRotationSteps(Direction dir)
        {
            return GetRotationSteps(Direction.N, dir);
        }
        /// <summary>
        /// Rotates a desired direction by a number of CC steps
        /// </summary>
        /// <param name="dir">Dir to rotate</param>
        /// <param name="steps">CC steps</param>
        /// <returns>New direction</returns>
        public static Direction RotateClockwise(Direction dir, int steps)
        {
            int first = (int)Direction.N;
            int count = (int)Direction.NW - (int)Direction.N + 1;
            int newDir = ((int)dir - first) + steps;
            newDir = ((newDir % count) + count) % count; // Allows negative steps
            newDir += first;
            return (Direction)newDir;
        }
    }
}
