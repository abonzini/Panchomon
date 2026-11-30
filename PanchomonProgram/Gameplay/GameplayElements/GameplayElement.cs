namespace Gameplay.GameplayElements
{
    /// <summary>
    /// All gameplay elements with a name a description
    /// </summary>
    public class GameplayElement
    {
        public virtual string Name { get; set; } = ""; // This means the name could technically be overriden
        protected string _description = "";
        public virtual string GetDescription()
        {
            return _description;
        }
        public override string ToString()
        {
            return Name;
        }
    }
}
