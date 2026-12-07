namespace Cyclis.Game
{
    /// <summary>What the platform knows about the screen. Without one, a pixel is a pixel and there is a keyboard.</summary>
    public interface IScreen
    {
        /// <summary>Drawn pixels for each pixel of the mouse and touch positions.</summary>
        float Density { get; }
        /// <summary>The main way to point is a finger.</summary>
        bool Touch { get; }
    }
}
