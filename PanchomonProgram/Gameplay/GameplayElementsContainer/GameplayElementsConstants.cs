namespace Gameplay.GameplayElementsContainer
{
    public partial class GameplayElementsContainer
    {
        // Formatting and names
        public const string GENERIC_TYPE_STRING = "<Type>";
        // General gameplay stuff
        public const int NUM_BATTLE_MOVES = 4; /// Each mon will have 4 moves at most
        public const int MIN_N_SIG_MOVES = 2; /// How many min sig moves to attempt to give, since some mons have so many then they'd only have sig moves. Try reach some balance with "neutral" moves
        public const int SIGNATURE_MOVE_MAX_USERS = 3; /// How many families have a sig move so it's still considered signature? This is so mons that had a sig but was kinda distributed after can still equip more frequently
        // General gameplay param
        public const int SHINY_CHANCE = 500; /// Shiny chance of 1 in 500
        public const int DEFAULT_BATTLE_NMONS = 3; /// Tournaments are 3v3 and only 3 mon total per team, same for wild mons
        public const int DEFAULT_JEWELRY_DURATION = 3; /// Unsure how I'll deal with jewelry, default 3
        public const int AMULET_COIN_IMP_MULT = 2; /// Amulet coin has a 2x multiplier to cashhh (effect is resolved in prizes unfort)
        public const int TRAINER_SALARY = 2; /// IMP Salary for trainers in tournament
        // Dungeon stuff
        public const int DUNGEON_NUM_FLOORS = 3; /// Each dungeon will always have 3 floors
        public const int DUNGEON_ROOMS_PER_FLOOR = 5; /// Each dungeon floor has 5 rooms (some hardcoding too)
        public const int MAX_SIMULTANEOUS_ROOM_PICKS = 5; /// How many rooms max we'll get per room choice
        public const int DUNGEON_ENCOUNTER_ROOM = 1; /// Pokemon encounter happens in 2nd room
        public const int DUNGEON_BOSS_ROOM = 3; /// Boss encounter happens in 4th room...
        public const int DUNGEON_FINAL_BOSS_ROOM = 4; /// ...except final boss which is in last room of dung
    }
}

