using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Cyclis.Game;
using Microsoft.Xna.Framework.Audio;
using NVorbis;

namespace Cyclis.Desktop
{
    /// <summary>Decodes the whole loop once, because a SoundEffect repeats without a gap (a Song does not promise that).</summary>
    sealed class DesktopMusic : IMusic, IDisposable
    {
        const float Volume = 0.8f;
        readonly Task<SoundEffect> _loading = Task.Run(Load);
        SoundEffectInstance _loop;
        readonly Stopwatch _clock = new Stopwatch(); // a SoundEffectInstance does not tell its position
        bool _failed;

        static SoundEffect Load()
        {
            using var reader = new VorbisReader(Path.Combine(AppContext.BaseDirectory, "music.ogg"));
            var samples = new float[reader.TotalSamples * reader.Channels];
            int count = 0, read;
            while ((read = reader.ReadSamples(samples, count, samples.Length - count)) > 0) count += read;
            var bytes = new byte[count * 2];
            for (int i = 0; i < count; i++)
                BitConverter.TryWriteBytes(bytes.AsSpan(i * 2), (short)(Math.Clamp(samples[i], -1f, 1f) * short.MaxValue));
            return new SoundEffect(bytes, reader.SampleRate, reader.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono);
        }

        public void Play()
        {
            if (_failed || !_loading.IsCompleted) return;
            if (_loading.IsFaulted)
            {
                _failed = true; // the game goes on without music
                Console.Error.WriteLine("No music: " + _loading.Exception.GetBaseException().Message);
                return;
            }
            if (_loop == null)
            {
                _loop = _loading.Result.CreateInstance();
                _loop.IsLooped = true;
                _loop.Volume = Volume;
            }
            if (_loop.State == SoundState.Paused) _loop.Resume();
            else if (_loop.State == SoundState.Stopped)
            {
                _loop.Play();
                _clock.Reset();
            }
            _clock.Start();
        }

        public void Pause()
        {
            if (_loop?.State != SoundState.Playing) return;
            _loop.Pause();
            _clock.Stop();
        }

        public void Rewind()
        {
            _loop?.Stop();
            _clock.Reset();
        }

        public double? Position => _clock.IsRunning ? _clock.Elapsed.TotalSeconds % _loading.Result.Duration.TotalSeconds : null;

        public void Dispose() => _loop?.Dispose();
    }
}
