using Utilities;

namespace Gameplay.GameplayElements
{
    public class Essence : GameplayElement
    {
        public PokemonType Type = PokemonType.NONE;
        public static IEnumerable<Essence> GetAllEssences()
        {
            Console.WriteLine("Getting all Essences");
            foreach (PokemonType type in Enum.GetValues<PokemonType>())
            {
                string typeString = (type == PokemonType.NONE) ? GameplayElementsContainer.GameplayElementsContainer.GENERIC_TYPE_STRING : GeneralUtilities.ApaCapitalize(type.ToString());
                yield return new Essence()
                {
                    Name = $"{typeString} Essence",
                    Type = type,
                    _description = $"A {GeneralUtilities.ApaCapitalize(type.ToString())}-type essence."
                };
            }
        }
    }
}
