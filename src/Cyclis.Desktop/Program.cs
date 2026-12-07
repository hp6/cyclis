using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Cyclis.Game;

namespace Cyclis.Desktop
{
    static class Program
    {
        // Options: --screenshot file.png  (save frame 60, then exit; used as a start check)
        // CYCLIS_SCORES=http://127.0.0.1:8787 uses another world score server (a local one while developing).
        static int Main(string[] args)
        {
            string shot = null;
            if (args.Length == 2 && args[0] == "--screenshot") shot = args[1];
            else if (args.Length > 0) { Console.Error.WriteLine("Usage: [--screenshot file.png]"); return 1; }
            using var music = new DesktopMusic();
            string server = Environment.GetEnvironmentVariable("CYCLIS_SCORES") ?? WorldScores.Address;
            using var game = new DesktopGame(shot, music, new FileScoreStore(), server);
            game.Run();
            return 0;
        }
    }

    sealed class DesktopGame : CyclisGame
    {
        readonly string _screenshot;
        int _frame;

        public DesktopGame(string screenshot, IMusic music, IScoreStore store, string server) : base(music, store, null, server)
        {
            _screenshot = screenshot;
            Window.Title = "Cyclis";
        }

        protected override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);
            if (_screenshot == null || ++_frame < 60) return;
            int w = GraphicsDevice.PresentationParameters.BackBufferWidth, h = GraphicsDevice.PresentationParameters.BackBufferHeight;
            var pixels = new Color[w * h];
            GraphicsDevice.GetBackBufferData(pixels);
            using var texture = new Texture2D(GraphicsDevice, w, h);
            texture.SetData(pixels);
            using FileStream file = File.Create(_screenshot);
            texture.SaveAsPng(file, w, h);
            Exit();
        }
    }
}
