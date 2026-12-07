namespace Cyclis.Game
{
    /// <summary>Looping background music. Each host plays it in its own way.</summary>
    public interface IMusic
    {
        /// <summary>Starts the loop, or goes on after a pause. Called again and again without harm.</summary>
        void Play();
        void Pause();

        /// <summary>Stops and goes back to the start of the loop; the next <see cref="Play"/> starts there.</summary>
        void Rewind();

        /// <summary>The moment that is heard now, in seconds from the start of the loop; null if nothing plays.</summary>
        double? Position { get; }
    }
}
