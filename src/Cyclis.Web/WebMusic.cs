using Cyclis.Game;
using Microsoft.JSInterop;

namespace Cyclis.Web
{
    /// <summary>Plays the loop with the browser's own audio decoder (see wwwroot/js/music.js).</summary>
    sealed class WebMusic : IMusic
    {
        readonly IJSInProcessRuntime _js;
        bool? _playing;

        public WebMusic(IJSRuntime js) => _js = (IJSInProcessRuntime)js;

        public void Play() => Set(true);
        public void Pause() => Set(false);

        public void Rewind()
        {
            _js.InvokeVoid("cyclisMusic.rewind");
            _playing = false;
        }

        public double? Position
        {
            get
            {
                if (_playing != true) return null;
                double position = _js.Invoke<double>("cyclisMusic.position");
                return position < 0 ? null : position;
            }
        }

        void Set(bool playing)
        {
            if (_playing == playing) return;
            _playing = playing;
            _js.InvokeVoid("cyclisMusic.set", playing);
        }
    }
}
