namespace GameSimulator
{
    public partial class GameSimulator
    {
        // Timings and state machine
        const double TARGET_PHASE_TIMEOUT = 30; // Timeout until the mon ends prep stage without valid target
        const double BASE_FLINCH_DURATION = 1; // Basic flinch duration in seconds
        const double KNOCKBACK_SPEED = 4; // Knockback in tile/s
        // Stat formula
        const double MIN_MOVE_CHARGE_SPEED = 0.1; // So that bar charge is 0.1 + speed/500 bars per sec
        const double MOVE_CHARGE_CONSTANT = 500;
        const double EXTRA_MON_WEIGHT = 40; // Each mon will have extra weight when dealing with movement calcs
        const double HP_SCALING = 2; // For balance reasons an making games a bit more interesting (from ~2HKO into ~4HKO so all moves are used) HP after damage formula is "scaled". Also nerfs % damage and poison, etc
        // Damage formula
        const double MOVE_IMMUNITY_DAMAGE_TAKEN = 0.1;
        // Estimation & Pathfinding
        const double KNOCKBACK_BONUS_DAMAGE_ESTIMATION = 0.1; // Just for estimations, how much a target is scored by hitting w knockbacks
        const double PLAN_OVER_INSTANCE_PENALTY = 100; // Extra A* cost if planning over a thing that can move around
    }
}
