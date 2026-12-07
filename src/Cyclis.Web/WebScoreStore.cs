using Cyclis.Game;
using Microsoft.JSInterop;

namespace Cyclis.Web
{
    /// <summary>Keeps the scores and the name in this browser (see wwwroot/js/scores.js).</summary>
    sealed class WebScoreStore : IScoreStore
    {
        readonly IJSInProcessRuntime _js;

        public WebScoreStore(IJSRuntime js) => _js = (IJSInProcessRuntime)js;

        public string Load(string key) => _js.Invoke<string>("cyclisScores.load", key);
        public void Save(string key, string text) => _js.InvokeVoid("cyclisScores.save", key, text);
    }
}
