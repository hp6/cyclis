using System;
using Microsoft.JSInterop;
using Microsoft.Xna.Framework;

namespace Cyclis.Web.Pages
{
    public partial class Index
    {
        Microsoft.Xna.Framework.Game _game;

        protected override void OnAfterRender(bool firstRender)
        {
            base.OnAfterRender(firstRender);

            if (firstRender)
            {
                JsRuntime.InvokeAsync<object>("initRenderJS", DotNetObjectReference.Create(this));
            }
        }

        [JSInvokable]
        public void TickDotNet()
        {
            // init game
            if (_game == null)
            {
                string server = ((IJSInProcessRuntime)JsRuntime).Invoke<string>("cyclisScores.server") ?? Cyclis.Game.WorldScores.Address;
                _game = new Cyclis.Game.CyclisGame(new WebMusic(JsRuntime), new WebScoreStore(JsRuntime), new WebScreen(JsRuntime), server);
                // The browser paces the frames. Waiting in Tick would block the page and miss some of them.
                _game.IsFixedTimeStep = false;
                _game.InactiveSleepTime = TimeSpan.Zero;
                _game.Run();
            }

            // run gameloop
            _game.Tick();
        }

    }
}
