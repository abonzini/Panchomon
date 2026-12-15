namespace GameSimulator
{
    public partial class GameSimulator
    {
        const double TARGET_PHASE_TIMEOUT = 30; /// 10 sec until the mon ends prep stage without valid target
        const double MIN_MOVE_CHARGE_SPEED = 0.1; // So that bar charge is 0.1 + speed/500 bars per sec
        const double MOVE_CHARGE_CONSTANT = 500;
        const double EXTRA_MON_WEIGHT = 40; // Each mon will have 40kg extra weight when dealing with movement calcs
        const double KNOCKBACK_BONUS_DAMAGE_ESTIMATION = 0.1; // Just for estimations, how much a target is scored by hitting w knockbacks
        const double PLAN_OVER_INSTANCE_PENALTY = 100; // Extra A* cost if planning over a thing that can move around
        const double KNOCKBACK_SPEED = 4; // 4 tile/s knockback, requires a lot of balancing
        const double MOVE_IMMUNITY_DAMAGE_TAKEN = 0.1;
    }
}
