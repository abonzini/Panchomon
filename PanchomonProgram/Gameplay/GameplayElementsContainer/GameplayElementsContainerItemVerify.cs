using Gameplay.GameplayElements;
using Utilities;

namespace Gameplay.GameplayElementsContainer
{
    public enum ItemType
    {
        UNKNOWN,
        IMP,
        ESSENCE,
        EVO_PLATE,
        GUMMY,
        HELD_ITEM,
        JEWELRY,
        KEY_ITEM,
        MOVE_DISK,
        POKE_BALL,
        SANDWICH,
        POKEMON,
        FAVOUR,
        FAVOUR_RANK,
        FAVOUR_GACHA
    }
    public partial class GameplayElementsContainer
    {
        /// <summary>
        /// Given an item name, query everything until the item type is found, useful to pull from correct lookup and put it in the correct bag
        /// </summary>
        /// <param name="itemName">Name of item being queried</param>
        /// <returns></returns>
        public ItemType GetItemType(string itemName)
        {
            // Go step by step until a suitable place is found
            ItemType resultingType;
            // Check one by one (this also adds move disks and sandwiches to lookup!
            if (Essences.ContainsKey(itemName)) resultingType = ItemType.ESSENCE;
            else if (EvoPlates.ContainsKey(itemName)) resultingType = ItemType.EVO_PLATE;
            else if (Gummies.ContainsKey(itemName)) resultingType = ItemType.GUMMY;
            else if (KeyItems.ContainsKey(itemName)) resultingType = ItemType.KEY_ITEM;
            else if (Jewelries.ContainsKey(itemName)) resultingType = ItemType.JEWELRY;
            else if (HeldItems.ContainsKey(itemName)) resultingType = ItemType.HELD_ITEM;
            else if (GetMoveDisk(itemName) != null) resultingType = ItemType.MOVE_DISK;
            else if (PokeBalls.ContainsKey(itemName)) resultingType = ItemType.POKE_BALL;
            else if (Dex.ContainsKey(itemName)) resultingType = ItemType.POKEMON;
            else if (GetSandwich(itemName) != null) resultingType = ItemType.SANDWICH;
            else if (itemName.ToLower().Contains("imp")) resultingType = ItemType.IMP;
            else if (AllNpcTrainers.ContainsKey(itemName)) resultingType = ItemType.FAVOUR;
            else if (Enum.TryParse<TrainerRank>(itemName, out _)) resultingType = ItemType.FAVOUR_RANK;
            else if (itemName.ToLower() == "favour gacha") resultingType = ItemType.FAVOUR_GACHA;
            else resultingType = ItemType.UNKNOWN;
            // Return findings
            return resultingType;
        }
        /// <summary>
        /// Gives an item to a trainer, sorts the item type too
        /// </summary>
        /// <param name="prizeName">String name of prize</param>
        /// <param name="trainer">The trainer to give it to</param>
        /// <param name="count">How many of them (default 1)</param>
        /// <returns>The actual prize given to the trainer (or an empty string if prize wasn't added)</returns>
        public string GivePrizeToTrainer(string prizeName, TrainerEntity trainer, int count = 1)
        {
            int auxCount = 0;
            bool shinyPrize = false; // If somehow prize has a star (shiny mon)
            string actualPrize;
            if (prizeName.Contains('★'))
            {
                shinyPrize = true;
                prizeName = prizeName.Split('★')[0].Trim(); // Get the actual word then
            }
            ItemType itemType = GetItemType(prizeName);
            switch (itemType)
            {
                case ItemType.IMP:
                    int impMultiplier = (trainer.EquippedJewelry != null) ? trainer.EquippedJewelry.GetImpMultiplier() : 1;
                    auxCount = trainer.Imp += impMultiplier * count * int.Parse(prizeName.ToLower().Split("imp")[0]);
                    actualPrize = $"{impMultiplier * count} IMP"; // Prize is the imp given
                    break;
                case ItemType.ESSENCE:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.Essences, Essences[prizeName], count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName} x{count}" : prizeName;
                    break;
                case ItemType.EVO_PLATE:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.EvoPlates, EvoPlates[prizeName], count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName} x{count}" : prizeName;
                    break;
                case ItemType.GUMMY:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.Gummies, Gummies[prizeName], count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName} x{count}" : prizeName;
                    break;
                case ItemType.HELD_ITEM:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.HeldItems, HeldItems[prizeName], count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName} x{count}" : prizeName;
                    break;
                case ItemType.JEWELRY:
                    trainer.EquippedJewelry = Jewelries[prizeName];
                    auxCount = trainer.EquippedJewelryUses = DEFAULT_JEWELRY_DURATION;
                    actualPrize = trainer.EquippedJewelry.Name;
                    break;
                case ItemType.KEY_ITEM:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.KeyItems, KeyItems[prizeName], count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName} x{count}" : prizeName;
                    break;
                case ItemType.MOVE_DISK:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.MoveDisks, GetMoveDisk(prizeName), count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName} x{count}" : prizeName;
                    break;
                case ItemType.POKE_BALL:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.PokeBalls, PokeBalls[prizeName], count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName} x{count}" : prizeName;
                    break;
                case ItemType.SANDWICH:
                    {
                        for (auxCount = 0; auxCount < count && trainer.Sandwiches.Count < TrainerEntity.MAX_NUMBER_BAG; auxCount++)
                        {
                            Sandwich sando = GetSandwich(prizeName);
                            trainer.Sandwiches.Add(sando);
                        }
                        actualPrize = auxCount > 1 ? $"{prizeName} x{auxCount}" : prizeName;
                    }
                    break;
                case ItemType.POKEMON:
                    {
                        PokemonEntity newMon = new PokemonEntity()
                        {
                            Species = Dex[prizeName],
                            PokeBall = PokeBalls["Poke Ball"], // Pokeball unless specified otherwise
                            IsShiny = shinyPrize
                        };
                        RandomizePokemon(newMon, CommonRng);
                        if (trainer.Pokemon.Count < TrainerEntity.MAX_NUMBER_POKEMON) // Add to party if there's space
                        {
                            trainer.Pokemon.Add(newMon);
                            auxCount++;
                        }
                        else if (trainer.BoxedMons.Count < TrainerEntity.MAX_NUMBER_BAG) // Add to box otherwise if space
                        {
                            string idBase = prizeName + trainer.Name;
                            string fullId = idBase;
                            int numberOfTries = 1;
                            while (BoxedMons.ContainsKey(fullId)) // Create box mon id until there's a new one
                            {
                                numberOfTries++;
                                fullId = idBase + numberOfTries.ToString();
                            }
                            BoxedMons.Add(fullId, newMon);
                            trainer.BoxedMons.Add(fullId);
                            auxCount++;
                        }
                        else
                        {
                            // Can't add more mons unfort
                        }
                    }
                    actualPrize = prizeName; // We haven't dealt with multiple mon prizes
                    break;
                case ItemType.FAVOUR:
                    auxCount = GeneralUtilities.AddtemToCountDictionary(trainer.Favours, AllNpcTrainers[prizeName], count, TrainerEntity.MAX_NUMBER_BAG);
                    actualPrize = count > 1 ? $"{prizeName}'s Favour x{count}" : $"{prizeName}'s Favour";
                    break;
                case ItemType.FAVOUR_RANK:
                case ItemType.FAVOUR_GACHA:
                    {
                        List<string> favoursGained = [];
                        HashSet<TrainerRank> filteredRanks = [.. Enum.GetValues<TrainerRank>()];
                        if (itemType == ItemType.FAVOUR_RANK)
                        {
                            filteredRanks = [Enum.Parse<TrainerRank>(prizeName)];
                        }
                        List<NpcTrainer> favourPool = [.. AllNpcTrainers.Values.Where(t => filteredRanks.Contains(t.TrainerRank))];
                        GeneralUtilities.ShuffleList(favourPool, CommonRng);
                        for (auxCount = 0; auxCount < count && auxCount < favourPool.Count; auxCount++)
                        {
                            GeneralUtilities.AddtemToCountDictionary(trainer.Favours, favourPool[auxCount], count, TrainerEntity.MAX_NUMBER_BAG);
                            favoursGained.Add(favourPool[auxCount].Name + "'s Favour");
                        }
                        actualPrize = string.Join(", ", favoursGained);
                    }
                    break;
                case ItemType.UNKNOWN:
                default:
                    throw new Exception($"Item {prizeName} not recognized as valid item");
            }
            return auxCount > 0 ? actualPrize : "";
        }
    }
}
