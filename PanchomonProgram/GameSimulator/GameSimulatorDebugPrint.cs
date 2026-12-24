using Gameplay.GameEngine;

namespace GameSimulator
{
    public partial class GameSimulator
    {
        /// <summary>
        /// Gets a font color given a background color
        /// </summary>
        /// <param name="bg">Background color</param>
        /// <returns>The Fg color that is most visible</returns>
        static ConsoleColor GetFontColor(ConsoleColor bg)
        {
            return bg switch
            {
                ConsoleColor.Black => ConsoleColor.White,
                ConsoleColor.DarkBlue => ConsoleColor.White,
                ConsoleColor.DarkGreen => ConsoleColor.White,
                ConsoleColor.DarkCyan => ConsoleColor.White,
                ConsoleColor.DarkRed => ConsoleColor.White,
                ConsoleColor.DarkMagenta => ConsoleColor.White,
                ConsoleColor.DarkYellow => ConsoleColor.Black,
                ConsoleColor.Gray => ConsoleColor.Black,
                ConsoleColor.DarkGray => ConsoleColor.White,
                ConsoleColor.Blue => ConsoleColor.White,
                ConsoleColor.Green => ConsoleColor.Black,
                ConsoleColor.Cyan => ConsoleColor.Black,
                ConsoleColor.Red => ConsoleColor.White,
                ConsoleColor.Magenta => ConsoleColor.White,
                ConsoleColor.Yellow => ConsoleColor.Black,
                ConsoleColor.White => ConsoleColor.Black,
                _ => throw new Exception("Invalid console color"),
            };
        }
        /// <summary>
        /// Draws the game grid as is currently visible, with its elements
        /// </summary>
        /// <param name="description">What to print in the end</param>
        /// <param name="specialTiles">hashset of tiles that will be colored red to highlight (e.g. debug path planning n stuff)</param>
        void DebugDrawGrid(string description = "", HashSet<Vector2D> specialTiles = null)
        {
            Console.Clear();
            int xSize = _grid.GetLength(0);
            int ySize = _grid.GetLength(1);
            for (int i = 0; i < xSize; i++)
            {
                for (int j = 0; j < ySize; j++)
                {
                    Tile nextTile = _grid[i, j];
                    if (nextTile != null)
                    {
                        // First, the grid
                        Console.BackgroundColor = nextTile.Surface.DebugColor;
                        if (specialTiles != null && specialTiles.Contains(nextTile.Coord)) Console.BackgroundColor = ConsoleColor.Red;
                        Console.ForegroundColor = GetFontColor(nextTile.Surface.DebugColor);
                        Console.SetCursorPosition(i, j);
                        char objectDebug = (nextTile.Occupier != null) ? nextTile.Occupier.DebugChar : ' ';
                        Console.Write(objectDebug);
                    }
                }
            }
            Console.BackgroundColor = ConsoleColor.Black;
            Console.ForegroundColor = ConsoleColor.White;
            Console.SetCursorPosition(0, ySize + 1);
            if (!string.IsNullOrWhiteSpace(description))
            {
                Console.WriteLine(description);
            }
        }
        /// <summary>
        /// Basically to mark areas of interest in code where I want it to stop until I check what I'm interested in
        /// </summary>
        /// <param name="str">Str to print</param>
        void DebugPermanentBreakpoint(string str)
        {
            Console.WriteLine($"[DEBUG PERMANENT BREAKPOINT]: {str}");
            Console.ReadLine();
        }
    }
}
