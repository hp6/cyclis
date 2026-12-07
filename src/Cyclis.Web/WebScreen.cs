using Cyclis.Game;
using Microsoft.JSInterop;

namespace Cyclis.Web
{
    /// <summary>The browser's screen (see wwwroot/js/screen.js).</summary>
    sealed class WebScreen : IScreen
    {
        readonly IJSInProcessRuntime _js;

        public WebScreen(IJSRuntime js)
        {
            _js = (IJSInProcessRuntime)js;
            Touch = _js.Invoke<bool>("cyclisScreen.touch");
        }

        public float Density => _js.Invoke<float>("cyclisScreen.density");
        public bool Touch { get; }
    }
}
