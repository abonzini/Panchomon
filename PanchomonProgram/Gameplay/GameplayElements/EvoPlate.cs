using Utilities;

namespace Gameplay.GameplayElements
{
    public class EvoPlate : GameplayElement
    {
        public PokemonType Type = PokemonType.NONE;
        public override string ToString()
        {
            return $"{Name} -> {Type}";
        }
        public static string GetEvoPlateOfType(PokemonType type)
        {
            string name = type switch
            {
                PokemonType.NORMAL => "Blank",
                PokemonType.FIGHTING => "Fist",
                PokemonType.FLYING => "Sky",
                PokemonType.POISON => "Toxic",
                PokemonType.GROUND => "Earth",
                PokemonType.ROCK => "Stone",
                PokemonType.BUG => "Insect",
                PokemonType.GHOST => "Spooky",
                PokemonType.STEEL => "Iron",
                PokemonType.FIRE => "Flame",
                PokemonType.WATER => "Splash",
                PokemonType.GRASS => "Meadow",
                PokemonType.ELECTRIC => "Zap",
                PokemonType.PSYCHIC => "Mind",
                PokemonType.ICE => "Icicle",
                PokemonType.DRAGON => "Draco",
                PokemonType.DARK => "Dread",
                PokemonType.FAIRY => "Pixie",
                PokemonType.NONE => GameplayElementsContainer.GameplayElementsContainer.GENERIC_TYPE_STRING,
                _ => "Unknown"
            };
            name += " Plate";
            return name;
        }
        public static IEnumerable<EvoPlate> GetAllEvoPlates()
        {
            Console.WriteLine("Getting all Evo Plates");
            foreach (PokemonType type in Enum.GetValues<PokemonType>())
            {
                string typeString = (type == PokemonType.NONE) ? GameplayElementsContainer.GameplayElementsContainer.GENERIC_TYPE_STRING : GeneralUtilities.ApaCapitalize(type.ToString());
                yield return new EvoPlate()
                {
                    Name = GetEvoPlateOfType(type),
                    Type = type,
                    _description = $"A {GeneralUtilities.ApaCapitalize(type.ToString())}-type evolution plate."
                };
            }
        }
    }
}
