using System;
using System.IO;
using Microsoft.Xna.Framework.Audio;

namespace Cyclis.Game
{
    /// <summary>
    /// The landing sound of each piece color and the bass drop for full rings.
    /// The files are embedded, so desktop and web load them the same way.
    /// </summary>
    public sealed class GameSounds
    {
        // In the order of the piece kinds: I O T S Z L J.
        static readonly string[] Colors = { "cyan", "yellow", "purple", "green", "red", "orange", "blue" };
        // Together with the music and a brick the drop would clip at full volume.
        const float ClearVolume = 0.8f;
        readonly SoundEffect[] _bricks, _clears;

        public GameSounds()
        {
            try
            {
                _bricks = Array.ConvertAll(Colors, c => Load("brick." + c));
                _clears = Array.ConvertAll(new[] { 1, 2, 3, 4 }, n => Load("clear." + n)); // bigger for more rings
            }
            catch (NoAudioHardwareException e)
            {
                _bricks = _clears = null;
                Console.Error.WriteLine("No sound: " + e.Message); // the game still works on a machine without audio
            }
        }

        static SoundEffect Load(string name)
        {
            name += ".wav";
            using Stream stream = typeof(GameSounds).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException("Sound is not embedded: " + name);
            return SoundEffect.FromStream(stream);
        }

        public void Brick(int kind) => _bricks?[kind].Play();

        public void Clear(int rings) => _clears?[Math.Clamp(rings, 1, _clears.Length) - 1].Play(ClearVolume, 0, 0);
    }
}
