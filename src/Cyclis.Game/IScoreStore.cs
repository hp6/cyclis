namespace Cyclis.Game
{
    /// <summary>Keeps small texts between sessions (the top scores, the player's name). Each host stores them in its own place.</summary>
    public interface IScoreStore
    {
        string Load(string key); // null if there is nothing yet
        void Save(string key, string text);
    }
}
