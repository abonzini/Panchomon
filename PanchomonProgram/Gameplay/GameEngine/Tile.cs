using Gameplay.GameplayElements;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Gameplay.GameEngine
{
    /// <summary>
    /// How the cliff face looks like
    /// </summary>
    [JsonConverter(typeof(StringEnumConverter))]
    public enum CliffFace
    {
        NONE, // Non-rendered
        STONE,
        WATERFALL,
        TILE
    }
    public class Tile : GameplayElement
    {
        public CliffFace CliffFace { get; set; } = CliffFace.NONE;
        public Surface Surface = null;
        public TileEffect Effect = null;
        public PhysicalInstance Occupier = null;
        public readonly Vector2D Coord;
        public Tile(Vector2D coord)
        {
            Coord = coord;
        }
        /// <summary>
        /// Whether this surface can hinder movement, important when map generating in order to not put tiles that block the way passively or actively
        /// </summary>
        /// <returns>Whether this tile will alter movement to entities moving through it</returns>
        public bool IsMovementAffected()
        {
            return !(Surface.HindersMovement || (Occupier != null && Occupier.IsSolid)); // Tile not walkable depending on the surface or if it has an occupier
        }
        public bool CanSqueezeAround()
        {
            return (Occupier == null || Occupier.CanSqueezeAround); // Can squeeze if no occupier exists or if it allows squeezing
        }
        public override string ToString()
        {
            return $"{Coord} {Surface?.Name}{((Occupier != null) ? $": {Occupier}" : "")}";
        }
    }
}
