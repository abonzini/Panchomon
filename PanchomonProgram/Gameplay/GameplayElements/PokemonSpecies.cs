namespace Gameplay.GameplayElements
{
    public class PokemonSpecies
    {
        public string Name = "";
        public List<PokemonType> Types = new List<PokemonType>();
        public PokemonSpecies Prevo = null;
        public List<PokemonSpecies> Evos = new List<PokemonSpecies>();
        public PokemonSpecies AlternativeOf = null;
        public List<PokemonSpecies> WildAlternatives = new List<PokemonSpecies>();
        public double[] Stats = new double[6]; // All stats, hopefully init to 0
        public int Rank = 1;
        public double Weight = 0.0f;
        public double Height = 0.0f;
        public HashSet<Move> Moveset = new HashSet<Move>();
        public HashSet<Move> SignatureMoves = new HashSet<Move>();
        public HashSet<Ability> Abilities = new HashSet<Ability>();
        public string ImageUrl = "";
        public override string ToString()
        {
            return Name;
        }
        // Some utility functions
        /// <summary>
        /// Function that digs until the end to find every single relative of the desired Pokemon Species (i.e. it finds all alternates and prevos)
        /// </summary>
        /// <param name="speciesCollection">The species to look for family</param>
        /// <returns>The complete family tree but no evos!</returns>
        public static HashSet<PokemonSpecies> GetFamilySet(IEnumerable<PokemonSpecies> speciesCollection)
        {
            HashSet<PokemonSpecies> resultingSpecies = [];
            foreach (PokemonSpecies species in speciesCollection)
            {
                resultingSpecies.Add(species);
                foreach (PokemonSpecies alt in species.WildAlternatives)
                {
                    resultingSpecies.UnionWith(GetFamilySet([alt]));
                }
                if (species.Prevo != null)
                {
                    resultingSpecies.UnionWith(GetFamilySet([species.Prevo]));
                }
            }
            return resultingSpecies;
        }
        /// <summary>
        /// Gets the family root of a specific mon (e.g. Bulbasaur/Ivysaur/Venusaur are all Bulbasaur family, etc)
        /// </summary>
        /// <returns>The Pokemon that serves as family root (e.g. the core guy)</returns>
        public PokemonSpecies GetFamilyRoot()
        {
            PokemonSpecies root = this;
            while (root.Prevo != null || root.AlternativeOf != null)
            {
                if (root.Prevo != null)
                {
                    if (root.Prevo == root) throw new Exception("Mon can't evolve from itself!");
                    root = root.Prevo;
                }
                else
                {
                    if (root.Prevo == root) throw new Exception("Mon can't be its own alternative!");
                    root = root.AlternativeOf;
                }
            }
            return root;
        }
    }
}
