using Gameplay.GameplayElements;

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
    }
    /// <summary>
    /// The type of things that are actually phisically located on a tile, one per tile
    /// </summary>
    public class PhysicalInstance : GameplayElement
    {
        public Tile AssociatedTile; /// Contains coordinates of object to see where the object is
        public virtual char DebugChar { get; set; }
        public virtual bool IsSolid { get; set; } = true; // Most objects are solid so units will not be able to plan through it
        public virtual bool CanSqueezeAround { get; set; } = false; // Even if solid, some objects may allow diagonal movement "through" them
        public virtual bool Immovable { get; set; } = true; // Objects that can be moved won't be used for damage calcs
        // Fields that are reset or calculated during battle
        public InstanceStateMachine Sm; // Its sm
        // Methods
        public PhysicalInstance Clone()
        {
            return (PhysicalInstance)MemberwiseClone();
        }
    }
}
