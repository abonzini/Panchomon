using Gameplay.GameEngine;
using Gameplay.GameplayElements;
using Gameplay.GameplayElementsContainer;

namespace GameSimulator
{
    public partial class GameSimulator
    {
        /// <summary>
        /// Applies damage formula as Caster -> Move -> Receiver and the Bp mod in case other stuff is needed
        /// </summary>
        /// <param name="moveUsed">Which move was used</param>
        /// <param name="caster">Who casted it</param>
        /// <param name="receiver">Who receives it</param>
        /// <param name="bpMod">Any BP mods applied to the basic BP that will otherwise be used</param>
        /// <returns>The damage in HitPoints done to the receiving mon</returns>
        double DamageFormula(Move moveUsed, PokemonInstance caster, PokemonInstance receiver, double bpMod)
        {
            double absoluteDamage = 0; // Absolute damage in Hit Points
            double typeModifier = 1;
            double receiverHp = GetMonStat(receiver, MonStat.HP, true);
            foreach (PokemonType type in receiver.GetRealSpecies().Types) // How much extra (or less) damage the mon gets due to move type. Here because immunities also happen
            {
                typeModifier *= GameplayElementsContainer.GlobalData.DefensiveTypeChart[type][moveUsed.Type];
            }
            if (moveUsed.Type == PokemonType.GROUND && !receiver.IsGrounded()) // Special interaction, non-grounded mons don't receive ground damage
            {
                typeModifier *= 0;
            }
            switch (moveUsed.EffectType)
            {
                case EffectType.DAMAGE_FORMULA:
                    // Typical case, then the (simplified formula) is Bp * BpMod * Attacking Stat * Defending Stat * all the other shit
                    if (typeModifier < MOVE_IMMUNITY_DAMAGE_TAKEN) typeModifier = MOVE_IMMUNITY_DAMAGE_TAKEN; // Avoid infinite battles by always taking damage no matter how small
                    absoluteDamage = moveUsed.EffectPower * bpMod;
                    absoluteDamage *= typeModifier;
                    absoluteDamage *= GetMonStat(caster, moveUsed.GetAttackingStat(), true); // Multiply by caster's damaging stat (declared by the move)
                    absoluteDamage /= GetMonStat(receiver, moveUsed.GetDefendingStat(), true); // Same for defending stat
                    if (caster.GetRealSpecies().Types.Contains(moveUsed.Type)) // Stab
                    {
                        absoluteDamage *= 1.5;
                    }
                    break;
                case EffectType.EXACT:
                    typeModifier = Math.Clamp(typeModifier, MOVE_IMMUNITY_DAMAGE_TAKEN, 1); // Doesn't use type mult
                    absoluteDamage = moveUsed.EffectPower * bpMod; // Exact times bpMod
                    absoluteDamage *= typeModifier;
                    break;
                case EffectType.PROPORTIONAL:
                    typeModifier = Math.Clamp(typeModifier, MOVE_IMMUNITY_DAMAGE_TAKEN, 1);
                    absoluteDamage = moveUsed.EffectPower * bpMod * receiverHp; // Proportional damage is essentially a percentage of the enemy HP
                    absoluteDamage *= typeModifier;
                    break;
                case EffectType.NONE:
                    throw new Exception("This damage case is not handled by damage formula");
            }
            // At this point, we know the HP of the receiver to be subtracted, so we just return the proportional based on hp%
            return absoluteDamage;
        }
        bool ApplyDamage(PokemonInstance receiver, double damage)
        {
            double monHp = GetMonStat(receiver, MonStat.HP, true);
            receiver.HpPercent -= damage / (HP_SCALING * monHp);
            return receiver.HpPercent <= 0;
        }
    }
}
