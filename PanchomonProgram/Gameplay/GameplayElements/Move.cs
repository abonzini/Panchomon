using Gameplay.GameEngine;
using System.Text;
using Utilities;

namespace Gameplay.GameplayElements
{
    public enum MoveCategory
    {
        STATUS,
        PHYSICAL,
        SPECIAL
    }
    public enum EffectType // How damage is calculated for a move
    {
        NONE, // No effect, or what's done won't involve the effect type variable (e.g. idle, heal bell)
        DAMAGE_FORMULA, // Damage formula is the classic pokemon-inspired one, (BP * A * mults)/ (2 * D)
        EXACT, // Exact damage to HP, replaces the damage formula and mults and subtracts directly from HP
        PROPORTIONAL // A proportion of HP before mult in percent (e.g. nature madness doing 50%, formula is Hp * Bp / 100)
    }
    public enum TargetingLocation
    {
        CASTER_REF, // Move targets tiles in front and side of the caster, can be many tiles, while they all apply simultaneously. Direction is always the caster's no matter the tile
        ARC, // Move can be used anywhere
        STRAIGHT_LINE, // Move targets a line projected from a start tile relative in orientation to front of caster
        RANGED_LINE, // Move targets a line but which is free to move within a range and not limited to the 8 cardinal directions
    }
    /// <summary>
    /// Defines how a move is targeted, the amount of estimated bp when this mode is used
    /// </summary>
    public class MoveTargetingMode // The default is the most common type, a forward instant tile
    {
        public TargetingLocation Mode = TargetingLocation.ARC;
        public int MinRange = 0; // These only apply for the targeting modes that don't involve absolute positions (i.e lines or w/e)
        public int MaxRange = int.MaxValue; // Arbitrarily large, i.e. infinite range but dont use maxvalue!!!!
        public List<Vector2D> TilesAffected; // This is relative to forward, backwards, etc relative to where user is (tiles) or the target (in other projectiles), first forward then lateral with + being right of
        public List<Direction> KnockBackDirection; // Moves that apply knockback have an extra step where each tile affected has KB. If 0 count, it's no knockback, a single value applies to all tiles. KB direction depends on the facing direction of the move, with up being the reference
        public List<double> BpApplied; // How much of the Bp this tile applies, in order to calculate (max) damage. If empty, all are 1, if single, applies to all
    }
    public class Move : GameplayElement
    {
        // Statics for common move definitions
        static readonly MoveTargetingMode _basicTargetingMode = new MoveTargetingMode() // This is the basic kind where mon just hits forward
        {
            Mode = TargetingLocation.CASTER_REF,
            TilesAffected = [(1, 0)]
        };
        // Properties
        public int SpeciesLearned = 0; // How many species learn this (i.e. determine if this is a signature move)
        public PokemonType Type = PokemonType.NONE;
        public MoveCategory Category = MoveCategory.STATUS;
        public int Bars = 3; // How many charging bars it takes
        public int EffectPower = 0; // I.e. BP or anything that helps to calculate the damage
        public EffectType EffectType = EffectType.DAMAGE_FORMULA;
        public MoveTargetingMode TargetingMode; // A null list means move doesn't target nor seeks target (e.g. target self)
        // Later on, execution hooks, etc
        public override string GetDescription()
        {
            StringBuilder fullString = new StringBuilder();
            fullString.Append($"{GeneralUtilities.ApaCapitalize(Type.ToString())}-type move ({GeneralUtilities.ApaCapitalize(Category.ToString())}) {new string('■', Bars)}. ");
            if (Category != MoveCategory.STATUS)
            {
                string damageTypeString = EffectType switch
                {
                    EffectType.NONE => "",
                    EffectType.DAMAGE_FORMULA => $"BP: {EffectPower}. ",
                    EffectType.EXACT => $"Deals Exactly {EffectPower} damage. ",
                    EffectType.PROPORTIONAL => $"Deals {EffectPower}% of target's HP. ",
                    _ => throw new Exception("Unrecognized damage type")
                };
                fullString.Append(damageTypeString);
            }
            fullString.Append(_description);
            return fullString.ToString();
        }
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
                TargetingMode = _basicTargetingMode
            };
        }
    }
}
