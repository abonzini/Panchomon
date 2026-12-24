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
        RIPPLE_FROM_CASTER, // Ripples from caster in a "circular" flood fill of sorts in different radius values
        DOUBLE_LINE, // Like a line, but shot by caster in 2 parallel lines instead
        TRIPLE_LINE, // Like a line, but shot by caster in 3 parallel lines instead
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
        // Aux functions
        /// <summary>
        /// Helper IEnumerable that gets all (absolute) tile coords as well as BP and KB
        /// </summary>
        /// <param name="source">Tile coord where effect is estimated</param>
        /// <param name="dir">Direction the effect is "facing" (usually caster)</param>
        /// <returns></returns>
        public IEnumerable<(Vector2D, double, Direction)> GetAffectedTileEffects(Vector2D source, Direction dir)
        {
            for (int i = 0; i < TilesAffected.Count; i++) // Check each affected tile
            {
                // For this tile, check the BP and knockback
                double bp = BpApplied?.Count switch
                {
                    null or 0 => 1,
                    1 => BpApplied[0],
                    _ => BpApplied[i],
                };
                Direction kb = KnockBackDirection?.Count switch
                {
                    null or 0 => Direction.NONE,
                    1 => KnockBackDirection[0],
                    _ => KnockBackDirection[i],
                };
                // Now examine the tile itself, who gets hit
                Vector2D nextAffectedRelative = TilesAffected[i];
                (int forwardOffset, int latOffset) = (nextAffectedRelative.X, nextAffectedRelative.Y);
                // Create delta X and Y relative to reference tile
                Vector2D longDelta = Vector2D.GetLongDelta(dir);
                Vector2D latDelta = Vector2D.GetLatDelta(dir);
                Vector2D nextAffectedTile = source + (longDelta * forwardOffset) + (latDelta * latOffset);
                Direction kbDir = (kb != Direction.NONE) ? Vector2D.RotateClockwise(dir, Vector2D.GetRotationSteps(dir, kb)) : Direction.NONE; // This is the KB dir where the entity will be launched, assume infinite dist
                yield return (nextAffectedTile, bp, kbDir);
            }
        }
    }
    public partial class Move : GameplayElement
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
        public double OnHitFlinchKbDuration = 1; // How much time of the base flinch time this move will apply to targets hit (0 if move doesn't flinch)
        public MonStat? SelfBoostOffStat = null; // If move has a self boost stat, meaning it boosts atk or spatk, this var holds which
        public int Uses = -1; // How many times the move can be used, -1 or any negative for infinite uses
        // Hooks
        #region CAST HOOK
        /// <summary>
        /// Requests the move to be used/casted
        /// </summary>
        /// <param name="gameSim">Game sim agent to make requests to, such as ask for damage in tile(s) or request creation of beams</param>
        /// <param name="caster">Who casted the move, to check params and other things</param>
        public void Cast(IGameSimulatorApi gameSim, PokemonInstance caster)
        {
            _castHook(this, gameSim, caster);
        }
        Action<Move, IGameSimulatorApi, PokemonInstance> _castHook { get; set; } = delegate (Move move, IGameSimulatorApi gameSim, PokemonInstance caster) { }; // Hook to be used as move, may be as wacky as we want, by default a hook that does nothing
        /// <summary>
        /// The absolute most basic damage calc, which applies to most non-projectile moves, simply grab the tiles defined in TargetingMode and request applying damage to all with the corresponding BP mod and Kb without crazy logic
        /// </summary>
        /// <param name="move">Which move to apply (and check area)</param>
        /// <param name="gameSim">Game sim to do damage requests</param>
        /// <param name="caster">Caster of move if additional things are required</param>
        static void BasicTargetingDamageApply(Move move, IGameSimulatorApi gameSim, PokemonInstance caster)
        {
            // Simply iterate through the targeting mode, which already contains tentative BP 
            foreach ((Vector2D tile, double bpMod, Direction kbDir) in move.TargetingMode.GetAffectedTileEffects(caster.AssociatedTile.Coord, caster.Sm.Facing))
            {
                gameSim.RequestMoveDamageAtTile(tile, move, caster, bpMod, kbDir);
            }
        }
        #endregion
        #region GET STATS FOR DAMAGE HOOKS
        // The basic ones just returns according to
        public MonStat GetAttackingStat()
        {
            return _getAttackingStatHook(this);
        }
        Func<Move, MonStat> _getAttackingStatHook { get; set; } = delegate (Move move)
        {
            return (move.Category == MoveCategory.PHYSICAL) ? MonStat.ATK : MonStat.SPATK;
        };
        public MonStat GetDefendingStat()
        {
            return _getDefendingStatHook(this);
        }
        Func<Move, MonStat> _getDefendingStatHook { get; set; } = delegate (Move move)
        {
            return (move.Category == MoveCategory.PHYSICAL) ? MonStat.DEF : MonStat.SPDEF;
        };
        #endregion
        // Aux Methods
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
    }
}
