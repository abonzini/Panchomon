namespace Gameplay.GameplayElements
{
    public partial class Move : GameplayElement
    {
        // Massive list of all of them and their effects (less friendly than storing in Json but allow for complex behaviours)
        public static IEnumerable<Move> GetAllMoves()
        {
            Console.WriteLine("Getting all Moves");
            yield return new Move()
            {
                Name = "Idle",
                Category = MoveCategory.STATUS,
                Type = PokemonType.NORMAL,
                Bars = 3,
                _description = "User skips their turn."
            };
            yield return new Move()
            {
                Name = "Return",
                Type = PokemonType.NORMAL,
                EffectPower = 102,
                Category = MoveCategory.PHYSICAL,
                EffectType = EffectType.DAMAGE_FORMULA,
                Bars = 3,
                TargetingMode = _basicTargetingMode,
                _castHook = BasicTargetingDamageApply
            };
        }
    }
}
