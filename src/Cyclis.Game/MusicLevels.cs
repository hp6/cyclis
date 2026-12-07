using System;
using System.IO;

namespace Cyclis.Game
{
    /// <summary>Loudness of the music by frequency band at every moment (made by tools/make_music_levels.py).</summary>
    public sealed class MusicLevels
    {
        readonly byte[] _data;
        readonly int _fps, _frames;

        public int Bands { get; }
        public double Length => _frames / (double)_fps;

        public MusicLevels()
        {
            using Stream stream = typeof(MusicLevels).Assembly.GetManifestResourceStream("music.levels")
                ?? throw new FileNotFoundException("music.levels is not embedded");
            using var reader = new BinaryReader(stream);
            if (new string(reader.ReadChars(4)) != "CYLV") throw new InvalidDataException("music.levels");
            Bands = reader.ReadInt32();
            _fps = reader.ReadInt32();
            _frames = reader.ReadInt32();
            _data = reader.ReadBytes(Bands * _frames);
            if (_data.Length != Bands * _frames) throw new EndOfStreamException("music.levels");
        }

        /// <summary>0 to 1, blended between frames and between bands.</summary>
        public float At(double seconds, float band)
        {
            double f = seconds * _fps;
            int frame = (int)Math.Floor(f);
            return Mix(Row(frame, band), Row(frame + 1, band), (float)(f - frame));
        }

        float Row(int frame, float band)
        {
            frame = ((frame % _frames) + _frames) % _frames;
            band = Math.Clamp(band, 0, Bands - 1);
            int b = Math.Min((int)band, Bands - 2);
            return Mix(_data[frame * Bands + b], _data[frame * Bands + b + 1], band - b) / 255f;
        }

        static float Mix(float a, float b, float t) => a + (b - a) * t;
    }
}
